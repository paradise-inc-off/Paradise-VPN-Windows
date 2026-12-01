using System.Diagnostics;
using ParadiseVPN.Core.Models;
using ParadiseVPN.Core.Vpn;

namespace ParadiseVPN.Tunnel;

internal sealed class XrayProcess : IAsyncDisposable
{
    private readonly string _runtimeDirectory;
    private Process? _process;
    private ChildProcessJob? _job;
    private StreamReader? _output;
    private StreamReader? _error;

    public XrayProcess(string runtimeDirectory)
    {
        _runtimeDirectory = Path.GetFullPath(runtimeDirectory);

    }

    public bool IsRunning => _process is { HasExited: false };

    public async Task<TunnelResponse> StartAsync(string configJson)
    {
        if (IsRunning)
            return new TunnelResponse(true, "connected");

        XrayConfigPolicy.ValidateTunnel(configJson);
        TunnelSafety.VerifyRuntime(_runtimeDirectory);
        var executable = Path.Combine(_runtimeDirectory, "xray.exe");
        if (!await XrayProcessControl.ValidateConfigAsync(executable, _runtimeDirectory, configJson))
            return new TunnelResponse(false, "error", "Xray отклонил конфигурацию.");

        _job = new ChildProcessJob();
        XrayProcessControl.Started started;
        try
        {
            started = XrayProcessControl.Start(executable, _runtimeDirectory,
                ["run", "-format", "json", "-config", "stdin:"], keepInputOpen: true);
        }
        catch
        {
            _job.Dispose();
            _job = null;
            throw;
        }

        _process = started.Process;
        _output = started.Output;
        _error = started.Error;
        try
        {
            _job.Attach(_process);
        }
        catch (Exception exception)
        {
            started.Input?.Dispose();
            await StopAsync();
            return new TunnelResponse(false, "error", exception.Message);
        }

        _ = XrayProcessControl.DrainAsync(_output);
        _ = XrayProcessControl.DrainAsync(_error);
        try
        {
            await XrayProcessControl.WriteConfigAsync(started, configJson).WaitAsync(TimeSpan.FromSeconds(15));
        }
        catch
        {
            await StopAsync();
            throw;
        }
        await Task.Delay(900);
        if (_process.HasExited)
        {
            var message = "Xray завершился сразу после запуска. / Xray exited during startup.";
            await StopAsync();
            return new TunnelResponse(false, "error", message);
        }

        Trace.WriteLine($"Xray started with PID {_process.Id}.");
        return new TunnelResponse(true, "connected");
    }

    public async Task StopAsync()
    {
        var process = _process;
        var job = _job;
        var output = _output;
        var error = _error;
        _process = null;
        _job = null;
        _output = null;
        _error = null;
        try
        {
            if (process is not null)
            {
                var result = XrayProcessControl.Stop(process, job, TimeSpan.FromSeconds(5));
                Trace.WriteLine(result.ExitedNormally
                    ? "Xray exited through its normal path."
                    : "Xray did not exit in time; kill fallback was used.");
            }
            else
            {
                job?.Dispose();
            }
        }
        finally
        {
            output?.Dispose();
            error?.Dispose();
            process?.Dispose();
        }
        await Task.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await StopAsync();
}
