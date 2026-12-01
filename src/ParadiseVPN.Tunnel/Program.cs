using System.Diagnostics;
using System.IO.Pipes;
using ParadiseVPN.Core.Vpn;
using System.Text.Json;
using ParadiseVPN.Core.Models;

namespace ParadiseVPN.Tunnel;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        Trace.WriteLine("Tunnel Helper started.");
        var options = ParseArguments(args);
        if (!options.TryGetValue("pipe", out var pipeName) ||
            !options.TryGetValue("token", out var token) ||
            !pipeName.StartsWith("ParadiseVPN-", StringComparison.Ordinal) ||
            !Guid.TryParseExact(pipeName["ParadiseVPN-".Length..], "N", out _) || token.Length != 44)
        {
            Trace.WriteLine("Invalid command line: required arguments are missing.");
            return 2;
        }

        using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try
        {
            var helperDirectory = TunnelSafety.RequireProtectedInstall(AppContext.BaseDirectory);
            var installPath = Path.GetDirectoryName(helperDirectory)!;
            if (!Path.GetFileName(helperDirectory).Equals("Tunnel", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Unexpected helper directory.");
            var expected = Path.Combine(installPath, "ParadiseVPN.exe");
            TunnelSafety.RequireRegularPath(expected);
            await pipe.ConnectAsync(timeout.Token);
            using var caller = Process.GetProcessById(TunnelSafety.ServerProcessId(pipe));
            // MainModule can be unavailable for a process under a different account.
            if (!string.Equals(caller.MainModule?.FileName, expected, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Unexpected tunnel pipe server.");
        }
        catch
        {
            Trace.WriteLine("Could not connect to the application named pipe.");
            return 3;
        }

        Trace.WriteLine("Named pipe connected.");

        using var reader = new StreamReader(pipe, leaveOpen: true);
        using var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
        var messages = new TunnelMessageReader(reader, TunnelSafety.MaxRequestChars);
        var install = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))!;
        foreach (var key in Environment.GetEnvironmentVariables().Keys.OfType<string>())
            if (key.StartsWith("XRAY_", StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith("xray.", StringComparison.OrdinalIgnoreCase))
                Environment.SetEnvironmentVariable(key, null);
        await using var xray = new XrayProcess(Path.Combine(install, "Xray"));

        while (pipe.IsConnected)
        {
            string? line;
            try
            {
                line = await messages.ReadAsync();
            }
            catch
            {
                break;
            }
            if (line is null)
                break;

            TunnelResponse response;
            try
            {
                var command = JsonSerializer.Deserialize<TunnelEnvelope>(line);
                if (command is null || !ConstantTimeEquals(command.Token, token))
                {
                    response = new TunnelResponse(false, "rejected", "Недействительный токен helper-процесса.");
                }
                else
                {
                    response = command.Command switch
                    {
                        "connect" when !string.IsNullOrWhiteSpace(command.Payload) =>
                            await xray.StartAsync(command.Payload),
                        "disconnect" => await StopAsync(xray),
                        "status" => new TunnelResponse(true, xray.IsRunning ? "connected" : "disconnected"),
                        _ => new TunnelResponse(false, "error", "Неизвестная команда.")
                    };
                }
            }
            catch (Exception exception)
            {
                Trace.WriteLine($"Command failed: {exception.GetType().Name}");
                response = new TunnelResponse(false, "error", "Tunnel configuration or startup rejected.");
            }

            try
            {
                await writer.WriteLineAsync(JsonSerializer.Serialize(response));
            }
            catch
            {
                break;
            }

            if (response.State == "disconnected")
                break;
        }

        await xray.StopAsync();
        Trace.WriteLine("Tunnel Helper stopped.");
        return 0;
    }

    private static async Task<TunnelResponse> StopAsync(XrayProcess xray)
    {
        await xray.StopAsync();
        return new TunnelResponse(true, "disconnected");
    }

    private static bool ConstantTimeEquals(string left, string right)
    {
        var leftBytes = System.Text.Encoding.UTF8.GetBytes(left);
        var rightBytes = System.Text.Encoding.UTF8.GetBytes(right);
        return leftBytes.Length == rightBytes.Length &&
               System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }

    private static Dictionary<string, string> ParseArguments(string[] args)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index + 1 < args.Length; index += 2)
        {
            if (args[index].StartsWith("--", StringComparison.Ordinal))
                result[args[index][2..]] = args[index + 1];
        }
        return result;
    }
}
