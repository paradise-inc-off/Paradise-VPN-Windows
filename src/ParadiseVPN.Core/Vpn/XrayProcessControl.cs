using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace ParadiseVPN.Core.Vpn;

/// <summary>
/// Starts Xray in its own hidden console process group and asks that group to exit
/// before any kill. The kill-on-close job must be disposed only after that exit.
/// </summary>
public static class XrayProcessControl
{
    public readonly record struct Started(Process Process, StreamReader Output, StreamReader Error, StreamWriter? Input);
    public readonly record struct StopResult(bool ExitedNormally);
    public static int LastRequestError { get; private set; }

    public static Started Start(string fileName, string workingDirectory, IReadOnlyList<string> arguments, bool keepInputOpen = false)
    {
        if (!File.Exists(fileName))
            throw new FileNotFoundException("Не найден xray.exe.", fileName);
        var stdoutRead = IntPtr.Zero;
        var stdoutWrite = IntPtr.Zero;
        var stderrRead = IntPtr.Zero;
        var stderrWrite = IntPtr.Zero;
        var stdinRead = IntPtr.Zero;
        var stdinWrite = IntPtr.Zero;
        try
        {
            var security = new SecurityAttributes
            {
                nLength = Marshal.SizeOf<SecurityAttributes>(),
                bInheritHandle = 1
            };
            if (!CreatePipe(out stdoutRead, out stdoutWrite, ref security, 0) ||
                !CreatePipe(out stderrRead, out stderrWrite, ref security, 0) ||
                !CreatePipe(out stdinRead, out stdinWrite, ref security, 0))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Cannot create Xray pipes.");
            if (!SetHandleInformation(stdoutRead, HandleFlagInherit, 0) ||
                !SetHandleInformation(stderrRead, HandleFlagInherit, 0) ||
                !SetHandleInformation(stdinWrite, HandleFlagInherit, 0))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Cannot isolate Xray pipe handles.");

            var startup = new StartupInfo
            {
                cb = Marshal.SizeOf<StartupInfo>(),
                dwFlags = StartfUseShowWindow | StartfUseStdHandles,
                wShowWindow = SwHide,
                hStdInput = stdinRead,
                hStdOutput = stdoutWrite,
                hStdError = stderrWrite
            };
            var command = new StringBuilder();
            command.Append(Quote(fileName));
            foreach (var argument in arguments)
            {
                command.Append(' ');
                command.Append(Quote(argument));
            }
            // A new console and process group lets CTRL_BREAK reach Xray's normal signal path.
            // CREATE_NO_WINDOW has no console, so that event cannot be delivered.
            if (!CreateProcess(fileName, command, IntPtr.Zero, IntPtr.Zero, true,
                    CreateNewConsole | CreateNewProcessGroup, IntPtr.Zero, workingDirectory, ref startup, out var info))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Cannot start Xray.");

            CloseHandle(stdinRead);
            if (!keepInputOpen) { CloseHandle(stdinWrite); stdinWrite = IntPtr.Zero; }
            CloseHandle(stdoutWrite);
            CloseHandle(stderrWrite);
            stdinRead = stdoutWrite = stderrWrite = IntPtr.Zero;

            Process process;
            try
            {
                process = Process.GetProcessById(info.dwProcessId);
            }
            catch
            {
                TerminateProcess(info.hProcess, 1);
                throw;
            }
            finally
            {
                CloseHandle(info.hProcess);
                CloseHandle(info.hThread);
            }

            try
            {
                var output = new StreamReader(new FileStream(new SafeFileHandle(stdoutRead, true), FileAccess.Read, 4096, false), Encoding.UTF8);
                var error = new StreamReader(new FileStream(new SafeFileHandle(stderrRead, true), FileAccess.Read, 4096, false), Encoding.UTF8);
                stdoutRead = stderrRead = IntPtr.Zero;
                StreamWriter? input = null;
                if (keepInputOpen)
                {
                    input = new StreamWriter(new FileStream(new SafeFileHandle(stdinWrite, true), FileAccess.Write, 4096, false), new UTF8Encoding(false));
                    stdinWrite = IntPtr.Zero;
                }
                return new Started(process, output, error, input);
            }
            catch
            {
                try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
                process.Dispose();
                throw;
            }
        }
        finally
        {
            foreach (var handle in new[] { stdoutRead, stdoutWrite, stderrRead, stderrWrite, stdinRead, stdinWrite })
                if (handle != IntPtr.Zero) CloseHandle(handle);
        }
    }

    public static Task WriteConfigAsync(Started started, string config) => Task.Run(() =>
    {
        using var input = started.Input ?? throw new IOException("Xray stdin was not redirected.");
        input.Write(config);
    });

    public static async Task DrainAsync(StreamReader reader)
    {
        using (reader)
        {
            try { await reader.BaseStream.CopyToAsync(Stream.Null); }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
        }
    }

    public static async Task<bool> ValidateConfigAsync(
        string executable, string runtime, string config, CancellationToken cancellationToken = default)
    {
        var started = Start(executable, runtime, ["run", "-test", "-format", "json", "-config", "stdin:"], keepInputOpen: true);
        using var process = started.Process;
        var drain = Task.WhenAll(DrainAsync(started.Output), DrainAsync(started.Error));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            await WriteConfigAsync(started, config).WaitAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            await drain.WaitAsync(timeout.Token);
            return process.ExitCode == 0;
        }
        finally
        {
            if (!process.HasExited) Stop(process, null, TimeSpan.FromSeconds(2));
        }
    }

    public static StopResult Stop(Process process, ChildProcessJob? job, TimeSpan gracefulWait, bool restoreCallerConsole = false)
    {
        var exitedNormally = false;
        try
        {
            if (process.HasExited)
            {
                exitedNormally = true;
            }
            else
            {
                var signaled = false;
                try
                {
                    signaled = RequestNormalExit(process, restoreCallerConsole);
                }
                catch
                {
                    signaled = false;
                }
                if (signaled && process.WaitForExit(gracefulWait))
                    exitedNormally = true;
                else if (!process.HasExited)
                {
                    try { process.Kill(entireProcessTree: true); } catch { }
                    if (!process.HasExited)
                        process.WaitForExit(gracefulWait);
                }
            }
        }
        finally
        {
            // Disposing the job kills anything still inside it. That must follow the normal exit or the kill fallback.
            try { job?.Dispose(); } catch { }
        }
        return new StopResult(exitedNormally && process.HasExited);
    }

    public static bool RequestNormalExit(Process process, bool restoreCallerConsole = false)
    {
        if (process.HasExited) return true;
        EnsureIgnoreHandler();
        LastRequestError = 0;
        // A redirected parent can still own a console while GetConsoleWindow is empty.
        // AttachConsole then fails with access denied until that console is released.
        var callerHadWindow = GetConsoleWindow() != IntPtr.Zero;
        FreeConsole();
        try
        {
            if (!AttachConsole((uint)process.Id))
            {
                LastRequestError = Marshal.GetLastWin32Error();
                return false;
            }
            try
            {
                var signaled = GenerateConsoleCtrlEvent(CtrlBreakEvent, (uint)process.Id);
                if (!signaled) LastRequestError = Marshal.GetLastWin32Error();
                return signaled;
            }
            finally
            {
                FreeConsole();
            }
        }
        finally
        {
            if (callerHadWindow && restoreCallerConsole)
                RestoreCallerConsole();
        }
    }

    private static void EnsureIgnoreHandler()
    {
        if (Interlocked.Exchange(ref HandlerInstalled, 1) == 0)
            SetConsoleCtrlHandler(IgnoreCtrlBreak, true);
    }

    private static void RestoreCallerConsole()
    {
        if (GetConsoleWindow() != IntPtr.Zero || !AllocConsole())
            return;
        Rebind(-10, GenericRead | GenericWrite);
        Rebind(-11, GenericWrite);
        Rebind(-12, GenericWrite);
        try
        {
            Console.SetIn(new StreamReader(Console.OpenStandardInput()));
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
            Console.SetError(new StreamWriter(Console.OpenStandardError()) { AutoFlush = true });
        }
        catch
        {
        }
    }

    private static void Rebind(int standardHandle, uint access)
    {
        var handle = CreateFile("CONOUT$", access, ShareRead | ShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        if (standardHandle == -10)
        {
            if (handle != InvalidHandle) CloseHandle(handle);
            handle = CreateFile("CONIN$", access, ShareRead | ShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        }
        if (handle != InvalidHandle)
            SetStdHandle(standardHandle, handle);
    }

    private static string Quote(string value)
    {
        if (value.Length == 0) return "\"\"";
        if (value.IndexOfAny([' ', '\t', '"']) < 0) return value;
        var builder = new StringBuilder(value.Length + 2);
        builder.Append('"');
        var slashes = 0;
        foreach (var character in value)
        {
            if (character == '\\') { slashes++; continue; }
            if (character == '"') { builder.Append('\\', slashes * 2 + 1); builder.Append('"'); slashes = 0; continue; }
            if (slashes > 0) { builder.Append('\\', slashes); slashes = 0; }
            builder.Append(character);
        }
        if (slashes > 0) builder.Append('\\', slashes * 2);
        builder.Append('"');
        return builder.ToString();
    }

    private static int HandlerInstalled;
    private static readonly ConsoleCtrlDelegate IgnoreCtrlBreak = static ctrlType => ctrlType is 0 or 1;
    private delegate bool ConsoleCtrlDelegate(uint ctrlType);

    private const uint CreateNewConsole = 0x00000010;
    private const uint CreateNewProcessGroup = 0x00000200;
    private const int StartfUseShowWindow = 0x00000001;
    private const int StartfUseStdHandles = 0x00000100;
    private const short SwHide = 0;
    private const uint CtrlBreakEvent = 1;
    private const uint HandleFlagInherit = 1;
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint ShareRead = 1;
    private const uint ShareWrite = 2;
    private const uint OpenExisting = 3;
    private static readonly IntPtr InvalidHandle = new(-1);

    [StructLayout(LayoutKind.Sequential)]
    private struct SecurityAttributes
    {
        public int nLength;
        public IntPtr lpSecurityDescriptor;
        public int bInheritHandle;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int cb;
        public IntPtr lpReserved;
        public IntPtr lpDesktop;
        public IntPtr lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow;
        public short cbReserved2;
        public IntPtr lpReserved2;
        public IntPtr hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public IntPtr hProcess;
        public IntPtr hThread;
        public int dwProcessId;
        public int dwThreadId;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcess(string? applicationName, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes, bool inheritHandles, uint flags, IntPtr environment, string currentDirectory, ref StartupInfo startupInfo, out ProcessInformation information);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CreatePipe(out IntPtr readPipe, out IntPtr writePipe, ref SecurityAttributes attributes, uint size);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetHandleInformation(IntPtr handle, uint mask, uint flags);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool TerminateProcess(IntPtr process, uint exitCode);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(uint processId);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FreeConsole();
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AllocConsole();
    [DllImport("kernel32.dll")]
    private static extern IntPtr GetConsoleWindow();
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GenerateConsoleCtrlEvent(uint eventId, uint processGroupId);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetConsoleCtrlHandler(ConsoleCtrlDelegate? handler, bool add);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetStdHandle(int standardHandle, IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFile(string fileName, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
}
