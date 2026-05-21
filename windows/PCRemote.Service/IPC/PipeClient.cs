using System.IO.Pipes;
using System.Text;
using PCRemote.Core.Models;

namespace PCRemote.Service.IPC;

public static class PipeClient
{
    public static void Send(string command)
    {
        try
        {
            using var client = new NamedPipeClientStream(
                ".",
                ServicePipeNames.CommandPipe,
                PipeDirection.Out);

            client.Connect(1000);

            var bytes = Encoding.UTF8.GetBytes(command);
            client.Write(bytes, 0, bytes.Length);
        }
        catch
        {
        }
    }
}
