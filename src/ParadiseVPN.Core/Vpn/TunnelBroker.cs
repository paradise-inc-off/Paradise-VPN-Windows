using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text.Json;
using ParadiseVPN.Core.Models;

namespace ParadiseVPN.Core.Vpn;

public sealed class TunnelBroker : IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private NamedPipeServerStream? _pipe;
    private StreamReader? _reader;
    private TunnelMessageReader? _messages;
    private StreamWriter? _writer;
    private Process? _helper;
    private string? _token;

    public bool IsConnected { get; private set; }

    public async Task<bool> CheckRunningAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!IsConnected || _helper is null || _helper.HasExited) return IsConnected = false;
            var response = await SendAsync("status", null, cancellationToken);
            return IsConnected = response.Success && response.State == "connected";
        }
        catch
        {
            IsConnected = false;
            await CleanupAsync(); // Pipe loss makes the helper terminate its owned core.
            return false;
        }
        finally { _gate.Release(); }
    }

    public async Task ConnectAsync(string xrayConfig, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (IsConnected)
                return;
            if (_helper is not null) await CleanupAsync();
            await StartHelperAsync(cancellationToken);
            var response = await SendAsync("connect", xrayConfig, cancellationToken);
            if (!response.Success)
                throw new InvalidOperationException(response.Message ?? "Не удалось запустить VPN-туннель.");
            IsConnected = true;
        }
        catch
        {
            IsConnected = false;
            await CleanupAsync();
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_pipe?.IsConnected == true)
                await SendAsync("disconnect", null, cancellationToken);
        }
        finally
        {
            IsConnected = false;
            try { await CleanupAsync(); }
            finally { _gate.Release(); }
        }
    }

    private async Task StartHelperAsync(CancellationToken cancellationToken)
    {
        var installPath = TunnelSafety.RequireProtectedInstall(AppContext.BaseDirectory);
        TunnelSafety.RequireProtectedHelperTree(Path.Combine(installPath, "Tunnel"));
        var pipeName = $"ParadiseVPN-{Guid.NewGuid():N}";
        _token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        _pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

        var helperPath = Path.Combine(installPath, "Tunnel", "ParadiseVPN.Tunnel.exe");
        TunnelSafety.RequireRegularPath(helperPath);
        TunnelSafety.RequireRegularPath(Path.ChangeExtension(helperPath, ".dll"));

        var runtimePath = Path.Combine(AppContext.BaseDirectory, "Xray");
        var missingRuntimeFiles = new[] { "xray.exe", "wintun.dll", "geoip.dat", "geosite.dat" }
            .Where(name => !File.Exists(Path.Combine(runtimePath, name)))
            .ToArray();
        if (missingRuntimeFiles.Length > 0)
        {
            throw new FileNotFoundException(
                $"Не установлен Xray Runtime ({string.Join(", ", missingRuntimeFiles)}). " +
                "Откройте PowerShell в папке проекта и выполните scripts\\Get-Xray.ps1, затем пересоберите решение.");
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = helperPath,
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
            Arguments = $"--pipe {Quote(pipeName)} --token {Quote(_token!)}"
        };

        try
        {
            // ShellExecute can wait for UAC. Keep the desktop dispatcher free while Windows asks for consent.
            _helper = await Task.Run(() => Process.Start(startInfo), cancellationToken)
                ?? throw new InvalidOperationException("Не удалось запустить Tunnel Helper.");
        }
        catch (Win32Exception exception) when (exception.NativeErrorCode == 1223)
        {
            throw new OperationCanceledException("Подключение отменено в окне UAC.", exception);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(90));
        try
        {
            var connectionTask = _pipe.WaitForConnectionAsync(timeout.Token);
            var helperExitTask = _helper.WaitForExitAsync(timeout.Token);
            var completed = await Task.WhenAny(connectionTask, helperExitTask);
            if (completed == helperExitTask && !_pipe.IsConnected)
            {
                throw new InvalidOperationException(
                    $"Tunnel Helper завершился до подключения (код {_helper.ExitCode}). " +
                    "Проверьте, что приложение установлено в Program Files и файлы helper не изменены.");
            }
            await connectionTask;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(
                "Tunnel Helper не ответил. Подтвердите запрос контроля учётных записей Windows (UAC) и повторите подключение.");
        }
        if (!TunnelSafety.IsExpectedClient(_pipe, _helper.Id))
            throw new IOException("Unexpected client on the tunnel pipe.");
        _reader = new StreamReader(_pipe, leaveOpen: true);
        _messages = new TunnelMessageReader(_reader, 16 * 1024);
        _writer = new StreamWriter(_pipe, leaveOpen: true) { AutoFlush = true };
    }

    private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";

    private async Task<TunnelResponse> SendAsync(string command, string? payload, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(command == "connect" ? 30 : 10));
        cancellationToken = timeout.Token;
        if (_writer is null || _messages is null || _token is null)
            throw new InvalidOperationException("Tunnel Helper не подключён.");
        var envelope = JsonSerializer.Serialize(new TunnelEnvelope(_token, command, payload));
        if (envelope.Length > TunnelSafety.MaxRequestChars) throw new InvalidDataException("Tunnel message is too large.");
        await _writer.WriteLineAsync(envelope.AsMemory(), cancellationToken);
        var line = await _messages.ReadAsync(cancellationToken)
            ?? throw new IOException("Tunnel Helper закрыл соединение.");
        return JsonSerializer.Deserialize<TunnelResponse>(line)
            ?? throw new IOException("Tunnel Helper вернул некорректный ответ.");
    }

    private async Task CleanupAsync()
    {
        var helper = _helper;
        var pipe = _pipe;
        var writer = _writer;
        var reader = _reader;
        _writer = null;
        _reader = null;
        _messages = null;
        _pipe = null;
        _token = null;
        // Close the pipe first so cleanup proceeds even if the helper has already disconnected.
        pipe?.Dispose();
        try { writer?.Dispose(); } catch (IOException) { } catch (ObjectDisposedException) { }
        reader?.Dispose();
        if (helper is null) return;

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        try
        {
            await helper.WaitForExitAsync(timeout.Token);
            helper.Dispose();
            _helper = null;
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            throw new TimeoutException("Tunnel Helper did not stop in time.");
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();
        _gate.Dispose();
    }
}
