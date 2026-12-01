using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

namespace ParadiseVPN.Core.Vpn;

public static class TunnelSafety
{
    public const int MaxRequestChars = 12 * 1024 * 1024;

    public static string RequireProtectedInstall(string directory)
    {
        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        var programFiles = Path.TrimEndingDirectorySeparator(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
        if (string.IsNullOrEmpty(programFiles) ||
            !fullPath.StartsWith(programFiles + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Install Paradise VPN under Program Files before using TUN mode.");

        for (var path = fullPath; !path.Equals(programFiles, StringComparison.OrdinalIgnoreCase);
             path = Path.GetDirectoryName(path)!)
            RequireRegularPath(path);
        return fullPath;
    }

    public static void RequireRegularPath(string path)
    {
        var attributes = File.GetAttributes(path);
        if ((attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("A VPN component is on a redirected filesystem path.");
        // WindowsApps is managed by the package installer. The app can read its own
        // package but may lack READ_CONTROL on the parent WindowsApps directory.
        var windowsApps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
        if (path.Equals(windowsApps, StringComparison.OrdinalIgnoreCase)) return;

        var security = (attributes & FileAttributes.Directory) != 0
            ? (FileSystemSecurity)new DirectoryInfo(path).GetAccessControl(AccessControlSections.Access)
            : new FileInfo(path).GetAccessControl(AccessControlSections.Access);
        const FileSystemRights modify = FileSystemRights.WriteData | FileSystemRights.AppendData |
            FileSystemRights.WriteAttributes | FileSystemRights.WriteExtendedAttributes |
            FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles |
            FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;
        foreach (FileSystemAccessRule rule in security.GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            if (rule.AccessControlType != AccessControlType.Allow ||
                (rule.PropagationFlags & PropagationFlags.InheritOnly) != 0 ||
                (rule.FileSystemRights & modify) == 0)
                continue;
            var sid = ((SecurityIdentifier)rule.IdentityReference).Value;
            if (sid is not ("S-1-5-18" or "S-1-5-32-544" or
                "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464"))
                throw new InvalidDataException("An unprivileged account can modify a VPN component.");
        }
    }

    public static void RequireProtectedHelperTree(string directory)
    {
        RequireRegularPath(directory);
        foreach (var path in Directory.EnumerateFileSystemEntries(directory))
        {
            RequireRegularPath(path);
            if (Directory.Exists(path)) RequireProtectedHelperTree(path);
        }
    }

    public static void VerifyRuntime(string directory)
    {
        RequireProtectedInstall(directory);
        using var manifest = typeof(TunnelSafety).Assembly.GetManifestResourceStream("ParadiseVPN.Xray.RuntimeHashes")
            ?? throw new InvalidDataException("Missing Xray integrity manifest.");
        var hashes = JsonSerializer.Deserialize<Dictionary<string, string>>(manifest)
            ?? throw new InvalidDataException("Invalid Xray integrity manifest.");
        foreach (var file in new[] { "xray.exe", "wintun.dll", "geoip.dat", "geosite.dat" })
            VerifyFile(directory, file, hashes[file]);
    }

    private static void VerifyFile(string directory, string name, string expected)
    {
        var path = Path.Combine(directory, name);
        RequireRegularPath(path);
        using var stream = File.OpenRead(path);
        if (!Convert.ToHexStringLower(SHA256.HashData(stream)).Equals(expected, StringComparison.Ordinal))
            throw new InvalidDataException($"Integrity verification failed for {name}.");
    }

    public static bool IsExpectedClient(NamedPipeServerStream pipe, int processId) =>
        GetNamedPipeClientProcessId(pipe.SafePipeHandle, out var actual) && actual == (uint)processId;

    public static int ServerProcessId(NamedPipeClientStream pipe) =>
        GetNamedPipeServerProcessId(pipe.SafePipeHandle, out var id) ? checked((int)id) :
            throw new IOException("Could not identify the tunnel pipe server.");

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint clientProcessId);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint serverProcessId);
}

public sealed class TunnelMessageReader(StreamReader reader, int maxChars)
{
    private readonly char[] _buffer = new char[4096];
    private int _offset;
    private int _count;

    public async Task<string?> ReadAsync(CancellationToken cancellationToken = default)
    {
        var line = new StringBuilder();
        while (true)
        {
            if (_offset == _count)
            {
                _count = await reader.ReadAsync(_buffer.AsMemory(), cancellationToken);
                _offset = 0;
                if (_count == 0)
                {
                    if (line.Length == 0) return null;
                    throw new IOException("Incomplete tunnel message.");
                }
            }
            var end = Array.IndexOf(_buffer, '\n', _offset, _count - _offset);
            var length = (end < 0 ? _count : end) - _offset;
            if (length > maxChars - line.Length) throw new InvalidDataException("Tunnel message is too large.");
            line.Append(_buffer, _offset, length);
            _offset += length;
            if (end >= 0)
            {
                _offset++;
                return line.ToString().TrimEnd('\r');
            }
        }
    }
}
