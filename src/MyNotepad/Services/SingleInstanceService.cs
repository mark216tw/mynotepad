using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace MyNotepad.Services;

public sealed record LaunchRequest(List<string> FilePaths, int? GoToLine);

public sealed class SingleInstanceService : IDisposable
{
    private readonly string _mutexName;
    private readonly string _pipeName;
    private Mutex? _mutex;
    private CancellationTokenSource? _cts;
    private Task? _serverTask;

    public bool IsPrimaryInstance { get; private set; }

    public event Action<LaunchRequest>? LaunchRequestReceived;

    public SingleInstanceService(string? instanceKey = null)
    {
        var key = instanceKey ?? $"MyNotepad_{Environment.UserName}";
        _mutexName = $@"Local\{key}_Mutex";
        _pipeName = $"{key}_Pipe";
    }

    public bool TryAcquirePrimary()
    {
        _mutex = new Mutex(initiallyOwned: true, _mutexName, out var createdNew);
        IsPrimaryInstance = createdNew;
        return createdNew;
    }

    public void StartListening()
    {
        if (!IsPrimaryInstance)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        _serverTask = Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(
                        _pipeName,
                        PipeDirection.In,
                        NamedPipeServerStream.MaxAllowedServerInstances,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous);

                    await server.WaitForConnectionAsync(token).ConfigureAwait(false);

                    using var reader = new StreamReader(server, Encoding.UTF8);
                    var json = await reader.ReadToEndAsync(token).ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        var request = JsonSerializer.Deserialize<LaunchRequest>(json);
                        if (request is not null)
                        {
                            LaunchRequestReceived?.Invoke(request);
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    // Continue listening on transient pipe errors
                }
            }
        }, token);
    }

    public bool SendArgsToPrimary(string[] args, int timeoutMs = 2000)
    {
        var request = ParseArgs(args);
        var json = JsonSerializer.Serialize(request);

        try
        {
            using var client = new NamedPipeClientStream(".", _pipeName, PipeDirection.Out);
            client.Connect(timeoutMs);

            using var writer = new StreamWriter(client, new UTF8Encoding(false));
            writer.Write(json);
            writer.Flush();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static LaunchRequest ParseArgs(string[] args)
    {
        var files = new List<string>();
        int? lineNumber = null;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (string.IsNullOrWhiteSpace(arg))
            {
                continue;
            }

            if (arg.StartsWith("-n", StringComparison.OrdinalIgnoreCase) && arg.Length > 2)
            {
                if (int.TryParse(arg[2..], out var parsed) && parsed > 0)
                {
                    lineNumber = parsed;
                    continue;
                }
            }

            if (arg.Equals("-n", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                if (int.TryParse(args[i + 1], out var parsed) && parsed > 0)
                {
                    lineNumber = parsed;
                    i++;
                    continue;
                }
            }

            if (!arg.StartsWith('-'))
            {
                try
                {
                    files.Add(Path.GetFullPath(arg));
                }
                catch
                {
                    files.Add(arg);
                }
            }
        }

        return new LaunchRequest(files, lineNumber);
    }

    public void Dispose()
    {
        try
        {
            _cts?.Cancel();
        }
        catch
        {
            // Ignore cancellation errors
        }

        _cts?.Dispose();
        _cts = null;

        if (_mutex is not null)
        {
            if (IsPrimaryInstance)
            {
                try
                {
                    _mutex.ReleaseMutex();
                }
                catch
                {
                    // Ignore release error on shutdown
                }
            }

            _mutex.Dispose();
            _mutex = null;
        }
    }
}
