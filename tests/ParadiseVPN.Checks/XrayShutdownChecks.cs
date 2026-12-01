using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using ParadiseVPN.Core.Vpn;

static class XrayShutdownChecks
{
    public static async Task Run(Action<bool, string> check)
    {
        var executable = FindXray();
        check(executable is not null, "Bundled xray.exe is available for the exit-path check");
        if (executable is null)
            return;

        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        var directory = Path.Combine(Path.GetTempPath(), "ParadiseVPN-xray-stop-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var configPath = Path.Combine(directory, "config.json");
        await File.WriteAllTextAsync(configPath,
            "{\"log\":{\"loglevel\":\"warning\"},\"inbounds\":[{\"listen\":\"127.0.0.1\",\"port\":" + port +
            ",\"protocol\":\"socks\",\"settings\":{\"udp\":false}}],\"outbounds\":[{\"protocol\":\"freedom\",\"tag\":\"direct\"}]}");

        XrayProcessControl.Started? started = null;
        ChildProcessJob? job = null;
        var stderr = new StringBuilder();
        try
        {
            started = XrayProcessControl.Start(executable, Path.GetDirectoryName(executable)!, ["run", "-config", configPath]);
            job = new ChildProcessJob();
            job.Attach(started.Value.Process);
            var errorPump = PumpAsync(started.Value.Error, stderr);
            var outputPump = PumpAsync(started.Value.Output, null);
            await Task.Delay(800);
            check(!started.Value.Process.HasExited, "Xray stayed running before the exit request. " + stderr);
            if (started.Value.Process.HasExited)
                return;

            var result = XrayProcessControl.Stop(started.Value.Process, job, TimeSpan.FromSeconds(5), restoreCallerConsole: true);
            job = null;
            try { await Task.WhenAll(outputPump, errorPump); } catch { }
            check(started.Value.Process.HasExited, "Xray process ended after the exit request");
            check(result.ExitedNormally && started.Value.Process.ExitCode == 0,
                $"Xray left through its normal exit path before any kill fallback (normal={result.ExitedNormally}, code={started.Value.Process.ExitCode}, requestError={XrayProcessControl.LastRequestError}). {stderr}");
        }
        finally
        {
            if (started is { } running)
            {
                if (job is not null)
                    XrayProcessControl.Stop(running.Process, job, TimeSpan.FromSeconds(2), restoreCallerConsole: true);
                running.Output.Dispose();
                running.Error.Dispose();
                running.Process.Dispose();
            }
            try { Directory.Delete(directory, true); } catch { }
        }
    }

    private static async Task PumpAsync(StreamReader reader, StringBuilder? sink)
    {
        while (await reader.ReadLineAsync() is { } line)
            sink?.AppendLine(line);
    }

    private static string? FindXray()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "src", "ParadiseVPN.App", "Xray", "xray.exe");
            if (File.Exists(candidate))
                return candidate;
        }
        return null;
    }
}
