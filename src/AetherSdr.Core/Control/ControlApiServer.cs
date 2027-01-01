using System.Net.Sockets;
using System.Text;

namespace AetherSdr.Core.Control;

public sealed class ControlApiServer : TcpServerBase
{
    private readonly IControlHandler _handler;

    public ControlApiServer(IControlHandler handler, int port = 7356) : base(port)
    {
        _handler = handler;
    }

    protected override async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        var stream = client.GetStream();
        var reader = new BufferedNetworkReader(stream);
        var firstLine = await reader.ReadLineAsync(ct).ConfigureAwait(false);
        if (firstLine == null) return;

        if (firstLine.StartsWith("GET ", StringComparison.OrdinalIgnoreCase) ||
            firstLine.StartsWith("POST ", StringComparison.OrdinalIgnoreCase) ||
            firstLine.StartsWith("OPTIONS ", StringComparison.OrdinalIgnoreCase))
        {
            var request = new StringBuilder();
            request.Append(firstLine).Append("\r\n");
            while (true)
            {
                var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                if (line == null || line.Length == 0) break;
                request.Append(line).Append("\r\n");
                if (request.Length > 65536) break;
            }

            request.Append("\r\n");
            var text = request.ToString();
            WebSocketProtocol.TryParseHandshake(text, out _, out var path, out var isWebSocket);
            if (isWebSocket && (path == "/ws" || path == "/" || path.Length == 0))
            {
                using var session = await WebSocketSession.AcceptAsync(reader, stream, text, ct).ConfigureAwait(false);
                if (session == null) return;
                await session.SendTextAsync(ControlProtocol.BuildStateEvent(_handler.GetState()), ct).ConfigureAwait(false);
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
                var readTask = ReadWebSocketLoopAsync(session, linked.Token);
                var pushTask = PushWebSocketStateLoopAsync(session, linked.Token);
                var completed = await Task.WhenAny(readTask, pushTask).ConfigureAwait(false);
                linked.Cancel();
                try { await Task.WhenAll(readTask, pushTask).ConfigureAwait(false); } catch { }
                return;
            }

            var body = ControlProtocol.SerializeState(_handler.GetState());
            var bodyBytes = Encoding.UTF8.GetBytes(body);
            var isStatePath = path.StartsWith("/api/state", StringComparison.OrdinalIgnoreCase) || path == "/";
            var status = isStatePath ? "200 OK" : "404 Not Found";
            var response = "HTTP/1.1 " + status + "\r\n" +
                           "Content-Type: application/json; charset=utf-8\r\n" +
                           "Content-Length: " + bodyBytes.Length + "\r\n" +
                           "Connection: close\r\n\r\n" +
                           (isStatePath ? body : "{\"ok\":false,\"error\":\"Not found\"}");
            var responseBytes = Encoding.UTF8.GetBytes(response);
            await stream.WriteAsync(responseBytes, ct).ConfigureAwait(false);
            await stream.FlushAsync(ct).ConfigureAwait(false);
            return;
        }

        await ProcessLineAsync(stream, firstLine, ct).ConfigureAwait(false);
        while (!ct.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
            if (line == null) break;
            if (string.IsNullOrWhiteSpace(line)) continue;
            await ProcessLineAsync(stream, line, ct).ConfigureAwait(false);
        }
    }

    private async Task ProcessLineAsync(NetworkStream stream, string line, CancellationToken ct)
    {
        var response = ControlProtocol.Execute(line, _handler, out _);
        var bytes = Encoding.UTF8.GetBytes(response + "\n");
        await stream.WriteAsync(bytes, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    private async Task ReadWebSocketLoopAsync(WebSocketSession session, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && session.IsOpen)
        {
            var text = await session.ReceiveTextAsync(ct).ConfigureAwait(false);
            if (text == null) break;
            var response = ControlProtocol.Execute(text, _handler, out _);
            await session.SendTextAsync(response, ct).ConfigureAwait(false);
        }
    }

    private async Task PushWebSocketStateLoopAsync(WebSocketSession session, CancellationToken ct)
    {
        var last = ControlProtocol.SerializeState(_handler.GetState());
        while (!ct.IsCancellationRequested && session.IsOpen)
        {
            await Task.Delay(500, ct).ConfigureAwait(false);
            var current = ControlProtocol.SerializeState(_handler.GetState());
            if (string.Equals(current, last, StringComparison.Ordinal)) continue;
            last = current;
            await session.SendTextAsync(ControlProtocol.BuildStateEvent(_handler.GetState()), ct).ConfigureAwait(false);
        }
    }
}
