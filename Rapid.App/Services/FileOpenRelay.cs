using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace Rapid.App.Services;

/// <summary>Same-user activation relay. Files and links remain untrusted and require confirmation.</summary>
internal static class FileOpenRelay
{
    private static string PipeName => "Rapid.FileOpen.v1." + Convert.ToHexString(
        System.Text.Encoding.UTF8.GetBytes(Environment.UserName));
    internal static string[] Supported(IEnumerable<string> arguments) => arguments.Where(a =>
        a.Length <= 32768 && (a.StartsWith("magnet:?", StringComparison.OrdinalIgnoreCase)
        || (!a.StartsWith('-') && (a.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase)
        || a.EndsWith(".magnet", StringComparison.OrdinalIgnoreCase))))).Take(32).ToArray();

    internal static void Send(string[] paths)
    {
        using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
        pipe.Connect(5000);
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(paths));
        if (bytes.Length > 131072) throw new IOException("Too many torrent links to open at once.");
        using var writer = new BinaryWriter(pipe);
        writer.Write(bytes.Length); writer.Write(bytes); writer.Flush();
    }

    internal static async Task ListenAsync(Action<string[]> received, CancellationToken token)
    {
        while (!token.IsCancellationRequested) {
            try {
                await using var pipe = new NamedPipeServerStream(PipeName, PipeDirection.In, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(token);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromSeconds(5));
                var header = new byte[4]; await pipe.ReadExactlyAsync(header, timeout.Token);
                var length = BitConverter.ToInt32(header);
                if (length is < 2 or > 131072) continue;
                var bytes = new byte[length]; await pipe.ReadExactlyAsync(bytes, timeout.Token);
                var values = JsonSerializer.Deserialize<string[]>(bytes);
                if (values is not null) received(Supported(values.Where(v => v is not null)));
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception ex) when (ex is IOException or JsonException or OperationCanceledException) { App.Log("File activation relay could not read a request."); }
        }
    }
}
