using System.Runtime.InteropServices;
using System.Text;

namespace ParadiseVPN.App;

internal static class StartupDiagnostics
{
    private const uint MbIconError = 0x00000010;
    private const uint MbOk = 0x00000000;
    private static readonly object SyncRoot = new();

    public static string LogPath { get; } = CreateLogPath();

    public static void Write(string stage, Exception? exception = null)
    {
        try
        {
            var message = new StringBuilder()
                .Append(DateTimeOffset.Now.ToString("O"))
                .Append(" [")
                .Append(Environment.ProcessId)
                .Append("] ")
                .AppendLine(stage);

            if (exception is not null)
                AppendException(message, exception, 0);

            lock (SyncRoot)
            {
                var directory = Path.GetDirectoryName(LogPath);
                if (!string.IsNullOrWhiteSpace(directory))
                    Directory.CreateDirectory(directory);
                File.AppendAllText(LogPath, message.ToString());
            }
        }
        catch
        {
            // Diagnostics must never become another startup failure.
        }
    }

    public static void ShowFatal(string stage, Exception exception)
    {
        Write(stage, exception);
        try
        {
            MessageBoxW(
                IntPtr.Zero,
                $"Paradise VPN could not start.\n\n{exception.Message}\n\nDetails: {LogPath}",
                "Paradise VPN",
                MbOk | MbIconError);
        }
        catch
        {
        }
    }

    private static string CreateLogPath()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
            localAppData = Path.GetTempPath();
        return Path.Combine(localAppData, "ParadiseVPN", "logs", "startup.log");
    }

    private static void AppendException(StringBuilder message, Exception exception, int depth)
    {
        message
            .Append(' ', depth * 2)
            .Append(exception.GetType().FullName)
            .Append(" (0x")
            .Append(exception.HResult.ToString("X8"))
            .Append("): ")
            .AppendLine(exception.Message)
            .AppendLine(exception.StackTrace ?? "<no stack trace>");

        if (exception.InnerException is not null)
            AppendException(message, exception.InnerException, depth + 1);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr window, string text, string caption, uint type);
}
