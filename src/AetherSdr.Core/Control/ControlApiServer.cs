using System.Net.Sockets;
using System.Text;

namespace AetherSdr.Core.Control;

public sealed class ControlApiServer : TcpServerBase
{
    private readonly IControlHandler _handler;
    private readonly string? _token;

    public ControlApiServer(IControlHandler handler, int port = 7356, string? token = null) : base(port)
    {
        _handler = handler;
        _token = string.IsNullOrWhiteSpace(token) ? null : token.Trim();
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
            var method = firstLine.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToUpperInvariant() ?? "GET";
            var contentLength = 0;
            if (int.TryParse(WebSocketProtocol.GetHeader(text, "Content-Length"), out var parsedLength) && parsedLength > 0)
            {
                contentLength = Math.Min(parsedLength, 65536);
            }

            var requestBody = string.Empty;
            if (contentLength > 0)
            {
                var bodyBuffer = new byte[contentLength];
                if (!await reader.ReadExactAsync(bodyBuffer, ct).ConfigureAwait(false))
                {
                    return;
                }

                requestBody = Encoding.UTF8.GetString(bodyBuffer);
            }

            WebSocketProtocol.TryParseHandshake(text, out _, out var path, out var isWebSocket);
            var pathOnly = WebSocketProtocol.GetPath(path);
            var origin = WebSocketProtocol.GetHeader(text, "Origin");
            if (!WebSocketProtocol.IsOriginAllowed(origin))
            {
                await WriteHttpAsync(stream, "403 Forbidden", ControlProtocol.SerializeResponse(false, string.Empty, null, "Origin not allowed."), "application/json; charset=utf-8", null, ct).ConfigureAwait(false);
                return;
            }

            if (method == "OPTIONS")
            {
                await WriteHttpAsync(stream, "204 No Content", string.Empty, "text/plain; charset=utf-8", origin, ct).ConfigureAwait(false);
                return;
            }

            var tokenAuthorized = WebSocketProtocol.IsTokenAuthorized(text, path, _token) ||
                                  (method == "POST" && WebSocketProtocol.TokensMatch(ControlProtocol.GetRequestToken(requestBody), _token));
            if (!tokenAuthorized)
            {
                await WriteHttpAsync(stream, "401 Unauthorized", ControlProtocol.SerializeResponse(false, string.Empty, null, "Unauthorized."), "application/json; charset=utf-8", origin, ct).ConfigureAwait(false);
                return;
            }

            if (isWebSocket && (pathOnly == "/ws" || pathOnly == "/"))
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

            if (method == "POST" && pathOnly.StartsWith("/api/command", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(requestBody))
                {
                    await WriteHttpAsync(stream, "400 Bad Request", ControlProtocol.SerializeResponse(false, string.Empty, null, "Empty request."), "application/json; charset=utf-8", origin, ct).ConfigureAwait(false);
                    return;
                }

                var commandResponse = ControlProtocol.Execute(requestBody, _handler, out _);
                await WriteHttpAsync(stream, "200 OK", commandResponse, "application/json; charset=utf-8", origin, ct).ConfigureAwait(false);
                return;
            }

            if (method == "GET" && (pathOnly.StartsWith("/api/state", StringComparison.OrdinalIgnoreCase) || pathOnly == "/"))
            {
                var stateBody = ControlProtocol.SerializeState(_handler.GetState());
                await WriteHttpAsync(stream, "200 OK", stateBody, "application/json; charset=utf-8", origin, ct).ConfigureAwait(false);
                return;
            }

            await WriteHttpAsync(stream, "404 Not Found", "{\"ok\":false,\"error\":\"Not found\"}", "application/json; charset=utf-8", origin, ct).ConfigureAwait(false);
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
        if (_token != null && !WebSocketProtocol.TokensMatch(ControlProtocol.GetRequestToken(line), _token))
        {
            var unauthorized = ControlProtocol.SerializeResponse(false, string.Empty, null, "Unauthorized: include a valid token.");
            var unauthorizedBytes = Encoding.UTF8.GetBytes(unauthorized + "\n");
            await stream.WriteAsync(unauthorizedBytes, ct).ConfigureAwait(false);
            await stream.FlushAsync(ct).ConfigureAwait(false);
            return;
        }

        var response = ControlProtocol.Execute(line, _handler, out _);
        var bytes = Encoding.UTF8.GetBytes(response + "\n");
        await stream.WriteAsync(bytes, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    private static async Task WriteHttpAsync(NetworkStream stream, string status, string body, string contentType, string? origin, CancellationToken ct)
    {
        var bodyBytes = Encoding.UTF8.GetBytes(body);
        var headers = new StringBuilder();
        headers.Append("HTTP/1.1 ").Append(status).Append("\r\n");
        headers.Append("Content-Type: ").Append(contentType).Append("\r\n");
        headers.Append("Content-Length: ").Append(bodyBytes.Length).Append("\r\n");
        headers.Append("Connection: close\r\n");
        if (!string.IsNullOrWhiteSpace(origin))
        {
            headers.Append("Access-Control-Allow-Origin: ").Append(origin).Append("\r\n");
            headers.Append("Vary: Origin\r\n");
            headers.Append("Access-Control-Allow-Methods: GET, POST, OPTIONS\r\n");
            headers.Append("Access-Control-Allow-Headers: Content-Type, Authorization, X-Aether-Token\r\n");
            headers.Append("Access-Control-Max-Age: 600\r\n");
        }

        headers.Append("\r\n");
        var headerBytes = Encoding.UTF8.GetBytes(headers.ToString());
        await stream.WriteAsync(headerBytes, ct).ConfigureAwait(false);
        if (bodyBytes.Length > 0)
        {
            await stream.WriteAsync(bodyBytes, ct).ConfigureAwait(false);
        }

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
