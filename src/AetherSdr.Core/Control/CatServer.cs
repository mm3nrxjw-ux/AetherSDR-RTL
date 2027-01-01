using System.Net.Sockets;
using System.Text;

namespace AetherSdr.Core.Control;

public sealed class CatServer : TcpServerBase
{
    private readonly IControlHandler _handler;

    public CatServer(IControlHandler handler, int port = 4532) : base(port)
    {
        _handler = handler;
    }

    protected override async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        var stream = client.GetStream();
        var reader = new BufferedNetworkReader(stream);
        while (!ct.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
            if (line == null) break;
            if (string.IsNullOrWhiteSpace(line)) continue;
            var response = CatProtocol.ProcessLine(line, _handler, out var close);
            if (!string.IsNullOrEmpty(response))
            {
                var bytes = Encoding.UTF8.GetBytes(response + "\n");
                await stream.WriteAsync(bytes, ct).ConfigureAwait(false);
                await stream.FlushAsync(ct).ConfigureAwait(false);
            }

            if (close) break;
        }
    }
}
