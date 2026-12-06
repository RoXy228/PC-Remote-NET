using System.IO;
using System.IO.Pipes;
using System.Text;

namespace PCRemote.WPF.IPC;

internal static class AppActivationPipe
{
    private const string PipeName = "PCRemoteActivationPipe";

    public static void Start(Func<string, Task> handler)
    {
        _ = Task.Run(async () =>
        {
            while (true)
            {
                try
                {
                    using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await server.WaitForConnectionAsync();
                    using var reader = new StreamReader(server, Encoding.UTF8);
                    var value = await reader.ReadToEndAsync();
                    if (!string.IsNullOrWhiteSpace(value))
                        await handler(value.Trim());
                }
                catch
                {
                    await Task.Delay(250);
                }
            }
        });
    }

    public static async Task<bool> TrySendAsync(string value)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await client.ConnectAsync(timeout.Token);
            using var writer = new StreamWriter(client, new UTF8Encoding(false)) { AutoFlush = true };
            await writer.WriteAsync(value);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Forwards an activation from a short-lived secondary process.  This
    /// synchronous wrapper is intentional: the secondary WPF process exits
    /// immediately after OnStartup, so a fire-and-forget async write can be
    /// terminated before the primary instance receives the URI.
    /// </summary>
    public static bool TrySend(string value)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            client.Connect(2000);
            using var writer = new StreamWriter(client, new UTF8Encoding(false))
            {
                AutoFlush = true
            };
            writer.Write(value);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
