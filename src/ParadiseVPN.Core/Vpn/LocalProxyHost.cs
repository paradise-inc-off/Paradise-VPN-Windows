using System.Diagnostics;

namespace ParadiseVPN.Core.Vpn;

public sealed class LocalProxyHost : IAsyncDisposable
{
    public const string Endpoint = "127.0.0.1:10809";

    private readonly object _gate = new();
    private Process? _process;
    private ChildProcessJob? _job;

    public bool IsRunning => _process is { HasExited: false };

    public async Task ConnectAsync(string configJson, CancellationToken cancellationToken = default)
    {
        if (IsRunning)
            return;

        try
        {
            var runtime = Path.Combine(AppContext.BaseDirectory, "Xray");
            var executable = Path.Combine(runtime, "xray.exe");
            if (!File.Exists(executable))
                throw new FileNotFoundException("Не найден xray.exe. Пересоберите приложение после scripts\\Get-Xray.ps1.", executable);

            if (!await XrayProcessControl.ValidateConfigAsync(executable, runtime, configJson, cancellationToken))
                throw new InvalidOperationException("Xray отклонил конфигурацию прокси.");

            var started = XrayProcessControl.Start(executable, runtime,
                ["run", "-format", "json", "-config", "stdin:"], keepInputOpen: true);
            _job = new ChildProcessJob();
            _process = started.Process;
            try
            {
                _job.Attach(_process);
            }
            catch
            {
                started.Input?.Dispose();
                started.Output.Dispose();
                started.Error.Dispose();
                throw;
            }
            AppendLog($"Local proxy started with PID {_process.Id}.");
            _ = XrayProcessControl.DrainAsync(started.Output);
            _ = XrayProcessControl.DrainAsync(started.Error);
            await XrayProcessControl.WriteConfigAsync(started, configJson).WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);

            await Task.Delay(700, cancellationToken);
            if (_process.HasExited)
                throw new InvalidOperationException("Локальный прокси завершился сразу после запуска.");

            SystemProxySettings.Enable(Endpoint);
        }
        catch
        {
            SystemProxySettings.Restore();
            CleanupProcess();
            throw;
        }
    }

    public Task DisconnectAsync()
    {
        SystemProxySettings.Restore();
        CleanupProcess();
        return Task.CompletedTask;
    }

    private void CleanupProcess()
    {
        lock (_gate)
        {
            var process = _process;
            var job = _job;
            _process = null;
            _job = null;
            if (process is not null)
            {
                try
                {
                    var result = XrayProcessControl.Stop(process, job, TimeSpan.FromSeconds(5));
                    if (!result.ExitedNormally && !process.HasExited)
                        throw new TimeoutException("Xray did not stop within five seconds.");
                }
                finally
                {
                    process.Dispose();
                }
            }
            else
            {
                job?.Dispose();
            }
        }
    }

    private static void AppendLog(string message)
    {
        var directories = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "ParadiseVPN", "logs"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ParadiseVPN", "logs")
        };
        foreach (var directory in directories)
        {
            try
            {
                Directory.CreateDirectory(directory);
                File.AppendAllText(Path.Combine(directory, "xray.log"), $"{DateTimeOffset.Now:O} {message}{Environment.NewLine}");
                return;
            }
            catch
            {
            }
        }
    }

    public async ValueTask DisposeAsync() => await DisconnectAsync();
}
