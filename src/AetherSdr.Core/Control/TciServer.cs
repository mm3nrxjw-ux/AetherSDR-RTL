using System.Net.Sockets;
using System.Text;

namespace AetherSdr.Core.Control;

public sealed class TciServer : TcpServerBase
{
    private readonly IControlHandler _handler;
    private readonly string? _token;

    public TciServer(IControlHandler handler, int port = 50001, string? token = null) : base(port)
    {
        _handler = handler;
        _token = string.IsNullOrWhiteSpace(token) ? null : token.Trim();
    }

    protected override async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        var stream = client.GetStream();
        var reader = new BufferedNetworkReader(stream);
        var peek = await reader.PeekAsync(250, ct).ConfigureAwait(false);
        var peeked = reader.PeekedBytes;
        var isHttp = peek >= 4 && peeked.Length >= 4 &&
                     peeked[0] == (byte)'G' && peeked[1] == (byte)'E' && peeked[2] == (byte)'T' && peeked[3] == (byte)' ';
        if (isHttp)
        {
            var request = await reader.ReadLineAsync(ct).ConfigureAwait(false);
            if (request == null) return;
            var headers = new StringBuilder();
            headers.Append(request).Append("\r\n");
            while (true)
            {
                var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                if (line == null || line.Length == 0) break;
                headers.Append(line).Append("\r\n");
                if (headers.Length > 65536) break;
            }

            headers.Append("\r\n");
            var text = headers.ToString();
            WebSocketProtocol.TryParseHandshake(text, out _, out var path, out _);
            if (!WebSocketProtocol.IsOriginAllowed(WebSocketProtocol.GetHeader(text, "Origin")))
            {
                await WriteHttpErrorAsync(stream, "403 Forbidden", "Origin not allowed.", ct).ConfigureAwait(false);
                return;
            }

            if (!WebSocketProtocol.IsTokenAuthorized(text, path, _token))
            {
                await WriteHttpErrorAsync(stream, "401 Unauthorized", "Unauthorized.", ct).ConfigureAwait(false);
                return;
            }

            using var session = await WebSocketSession.AcceptAsync(reader, stream, text, ct).ConfigureAwait(false);
            if (session == null) return;
            await session.SendTextAsync(TciProtocol.BuildInitialState(_handler.GetState()), ct).ConfigureAwait(false);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var readTask = ReadWebSocketLoopAsync(session, linked.Token);
            var pushTask = PushWebSocketStateLoopAsync(session, linked.Token);
            await Task.WhenAny(readTask, pushTask).ConfigureAwait(false);
            linked.Cancel();
            try { await Task.WhenAll(readTask, pushTask).ConfigureAwait(false); } catch { }
            return;
        }

        var authenticated = _token == null;
        if (authenticated)
        {
            await SendLineAsync(stream, TciProtocol.BuildInitialState(_handler.GetState()), ct).ConfigureAwait(false);
        }

        var pending = new StringBuilder();
        var buffer = new byte[4096];
        while (!ct.IsCancellationRequested)
        {
            var read = await reader.ReadAsync(buffer, ct).ConfigureAwait(false);
            if (read <= 0) break;
            pending.Append(Encoding.UTF8.GetString(buffer, 0, read));
            while (true)
            {
                var text = pending.ToString();
                var separator = text.IndexOf(';');
                if (separator < 0) break;
                var command = text[..(separator + 1)];
                pending.Remove(0, separator + 1);
                if (!authenticated)
                {
                    if (TryExtractAuthToken(command, out var providedToken) &&
                        WebSocketProtocol.TokensMatch(providedToken, _token))
                    {
                        authenticated = true;
                        await SendLineAsync(stream, TciProtocol.BuildInitialState(_handler.GetState()), ct).ConfigureAwait(false);
                    }
                    else
                    {
                        await SendLineAsync(stream, "error:unauthorized;", ct).ConfigureAwait(false);
                        return;
                    }

                    continue;
                }

                var result = TciProtocol.Process(command, _handler);
                if (result.Responses.Count == 0) continue;
                await SendLineAsync(stream, string.Concat(result.Responses), ct).ConfigureAwait(false);
            }
        }
    }

    private static async Task SendLineAsync(NetworkStream stream, string line, CancellationToken ct)
    {
        var bytes = Encoding.UTF8.GetBytes(line + "\n");
        await stream.WriteAsync(bytes, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    private static async Task WriteHttpErrorAsync(NetworkStream stream, string status, string message, CancellationToken ct)
    {
        var bodyBytes = Encoding.UTF8.GetBytes(message);
        var response = "HTTP/1.1 " + status + "\r\n" +
                       "Content-Type: text/plain; charset=utf-8\r\n" +
                       "Content-Length: " + bodyBytes.Length + "\r\n" +
                       "Connection: close\r\n\r\n" + message;
        var responseBytes = Encoding.UTF8.GetBytes(response);
        await stream.WriteAsync(responseBytes, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    private static bool TryExtractAuthToken(string command, out string token)
    {
        token = string.Empty;
        var trimmed = command.Trim();
        if (!trimmed.StartsWith("auth", StringComparison.OrdinalIgnoreCase)) return false;
        if (trimmed.Length <= 4) return false;
        var separator = trimmed[4];
        if (separator != ':' && separator != ',' && !char.IsWhiteSpace(separator)) return false;
        var value = trimmed[5..].Trim();
        if (value.EndsWith(';')) value = value[..^1].Trim();
        if (value.Length == 0) return false;
        token = value;
        return true;
    }

    private async Task ReadWebSocketLoopAsync(WebSocketSession session, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && session.IsOpen)
        {
            var text = await session.ReceiveTextAsync(ct).ConfigureAwait(false);
            if (text == null) break;
            var result = TciProtocol.Process(text, _handler);
            if (result.Responses.Count > 0)
            {
                await session.SendTextAsync(string.Concat(result.Responses), ct).ConfigureAwait(false);
            }
        }
    }

    private async Task PushWebSocketStateLoopAsync(WebSocketSession session, CancellationToken ct)
    {
        var last = TciProtocol.BuildStateUpdate(_handler.GetState());
        while (!ct.IsCancellationRequested && session.IsOpen)
        {
            await Task.Delay(500, ct).ConfigureAwait(false);
            var current = TciProtocol.BuildStateUpdate(_handler.GetState());
            if (string.Equals(current, last, StringComparison.Ordinal)) continue;
            last = current;
            await session.SendTextAsync(current, ct).ConfigureAwait(false);
        }
    }
}
