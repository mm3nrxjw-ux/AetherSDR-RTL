using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace AetherSdr.Core.Control;

public sealed record WebSocketFrame(bool Fin, int Opcode, bool Masked, byte[] Payload);

public static class WebSocketProtocol
{
    public const string HandshakeGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

    public static string ComputeAcceptKey(string key)
    {
        var bytes = Encoding.UTF8.GetBytes((key ?? string.Empty).Trim() + HandshakeGuid);
        return Convert.ToBase64String(SHA1.HashData(bytes));
    }

    public static bool TryParseHandshake(string? request, out string key, out string path, out bool isWebSocket)
    {
        key = string.Empty;
        path = "/";
        isWebSocket = false;
        if (string.IsNullOrWhiteSpace(request)) return false;
        var lines = request.Replace("\r\n", "\n").Split('\n');
        if (lines.Length == 0) return false;
        var requestLine = lines[0].Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (requestLine.Length >= 2) path = requestLine[1];
        var upgrade = false;
        foreach (var line in lines.Skip(1))
        {
            var separator = line.IndexOf(':');
            if (separator <= 0) continue;
            var name = line[..separator].Trim();
            var value = line[(separator + 1)..].Trim();
            if (name.Equals("Sec-WebSocket-Key", StringComparison.OrdinalIgnoreCase)) key = value;
            else if (name.Equals("Upgrade", StringComparison.OrdinalIgnoreCase) &&
                     value.Contains("websocket", StringComparison.OrdinalIgnoreCase)) upgrade = true;
        }

        isWebSocket = upgrade && key.Length > 0;
        return true;
    }

    public static string GetPath(string? pathOrQuery)
    {
        if (string.IsNullOrWhiteSpace(pathOrQuery)) return "/";
        var value = pathOrQuery.Trim();
        var queryIndex = value.IndexOf('?');
        if (queryIndex >= 0) value = value[..queryIndex];
        return value.Length == 0 ? "/" : value;
    }

    public static string? GetHeader(string? request, string name)
    {
        if (string.IsNullOrWhiteSpace(request) || string.IsNullOrWhiteSpace(name)) return null;
        var lines = request.Replace("\r\n", "\n").Split('\n');
        foreach (var line in lines.Skip(1))
        {
            var separator = line.IndexOf(':');
            if (separator <= 0) continue;
            if (!line[..separator].Trim().Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
            return line[(separator + 1)..].Trim();
        }

        return null;
    }

    public static string? GetQueryParameter(string? pathOrQuery, string name)
    {
        if (string.IsNullOrWhiteSpace(pathOrQuery) || string.IsNullOrWhiteSpace(name)) return null;
        var queryIndex = pathOrQuery.IndexOf('?');
        if (queryIndex < 0) return null;
        var query = pathOrQuery[(queryIndex + 1)..];
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var separator = pair.IndexOf('=');
                var key = separator >= 0 ? pair[..separator] : pair;
                var value = separator >= 0 ? pair[(separator + 1)..] : string.Empty;
                if (!Uri.UnescapeDataString(key).Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
                return Uri.UnescapeDataString(value);
            }
            catch (UriFormatException)
            {
                continue;
            }
        }

        return null;
    }

    public static bool IsLoopbackOrigin(string? origin)
    {
        if (string.IsNullOrWhiteSpace(origin)) return false;
        var value = origin.Trim();
        if (value.Equals("null", StringComparison.OrdinalIgnoreCase)) return false;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)) return false;
        if (!uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return uri.IsLoopback;
    }

    public static bool IsOriginAllowed(string? origin) =>
        string.IsNullOrWhiteSpace(origin) || IsLoopbackOrigin(origin);

    public static bool TokensMatch(string? provided, string? expected)
    {
        if (string.IsNullOrEmpty(expected)) return true;
        if (provided == null) return false;
        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        var providedHash = SHA256.HashData(Encoding.UTF8.GetBytes(provided));
        return CryptographicOperations.FixedTimeEquals(expectedHash, providedHash);
    }

    public static bool IsTokenAuthorized(string? request, string? pathOrQuery, string? requiredToken)
    {
        if (string.IsNullOrEmpty(requiredToken)) return true;
        var authorization = GetHeader(request, "Authorization");
        if (!string.IsNullOrEmpty(authorization) &&
            authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) &&
            TokensMatch(authorization[7..].Trim(), requiredToken))
        {
            return true;
        }

        if (TokensMatch(GetHeader(request, "X-Aether-Token"), requiredToken)) return true;
        return TokensMatch(GetQueryParameter(pathOrQuery, "token"), requiredToken);
    }

    public static byte[] BuildFrame(int opcode, ReadOnlySpan<byte> payload, bool masked = false, byte[]? maskKey = null)
    {
        var length = payload.Length;
        using var stream = new MemoryStream();
        stream.WriteByte((byte)(0x80 | (opcode & 0x0F)));
        var maskBit = masked ? 0x80 : 0x00;
        if (length < 126)
        {
            stream.WriteByte((byte)(maskBit | length));
        }
        else if (length <= 65535)
        {
            stream.WriteByte((byte)(maskBit | 126));
            stream.WriteByte((byte)(length >> 8));
            stream.WriteByte((byte)(length & 0xFF));
        }
        else
        {
            stream.WriteByte((byte)(maskBit | 127));
            for (var shift = 56; shift >= 0; shift -= 8) stream.WriteByte((byte)((long)length >> shift));
        }

        if (masked)
        {
            var key = maskKey is { Length: 4 } ? maskKey : new byte[] { 0x12, 0x34, 0x56, 0x78 };
            stream.Write(key, 0, 4);
            var maskedPayload = new byte[length];
            for (var i = 0; i < length; i++) maskedPayload[i] = (byte)(payload[i] ^ key[i & 3]);
            stream.Write(maskedPayload, 0, maskedPayload.Length);
        }
        else
        {
            stream.Write(payload);
        }

        return stream.ToArray();
    }

    public static byte[] BuildTextFrame(string text, bool masked = false, byte[]? maskKey = null) =>
        BuildFrame(0x1, Encoding.UTF8.GetBytes(text ?? string.Empty), masked, maskKey);

    public static byte[] BuildCloseFrame(bool masked = false) => BuildFrame(0x8, new byte[] { 0x03, 0xE8 }, masked);

    public static byte[] BuildPongFrame(ReadOnlySpan<byte> payload, bool masked = false) => BuildFrame(0xA, payload, masked);

    public static bool TryParseFrame(ReadOnlySpan<byte> buffer, out WebSocketFrame frame, out int bytesConsumed)
    {
        frame = new WebSocketFrame(true, 0, false, Array.Empty<byte>());
        bytesConsumed = 0;
        if (buffer.Length < 2) return false;
        var fin = (buffer[0] & 0x80) != 0;
        var opcode = buffer[0] & 0x0F;
        var masked = (buffer[1] & 0x80) != 0;
        long length = buffer[1] & 0x7F;
        var offset = 2;
        if (length == 126)
        {
            if (buffer.Length < offset + 2) return false;
            length = (buffer[offset] << 8) | buffer[offset + 1];
            offset += 2;
        }
        else if (length == 127)
        {
            if (buffer.Length < offset + 8) return false;
            length = 0;
            for (var i = 0; i < 8; i++) length = (length << 8) | buffer[offset + i];
            offset += 8;
        }

        if (length < 0 || length > 1_048_576) return false;
        byte[]? mask = null;
        if (masked)
        {
            if (buffer.Length < offset + 4) return false;
            mask = buffer.Slice(offset, 4).ToArray();
            offset += 4;
        }

        if (buffer.Length < offset + length) return false;
        var payload = buffer.Slice(offset, (int)length).ToArray();
        if (mask != null)
        {
            for (var i = 0; i < payload.Length; i++) payload[i] ^= mask[i & 3];
        }

        frame = new WebSocketFrame(fin, opcode, masked, payload);
        bytesConsumed = offset + (int)length;
        return true;
    }
}

public sealed class WebSocketSession : IDisposable
{
    private readonly BufferedNetworkReader _reader;
    private readonly NetworkStream _stream;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private int _closed;

    private WebSocketSession(BufferedNetworkReader reader, NetworkStream stream)
    {
        _reader = reader;
        _stream = stream;
    }

    public bool IsOpen => Volatile.Read(ref _closed) == 0;

    internal static async Task<WebSocketSession?> AcceptAsync(
        BufferedNetworkReader reader,
        NetworkStream stream,
        string request,
        CancellationToken ct)
    {
        if (!WebSocketProtocol.TryParseHandshake(request, out var key, out _, out var isWebSocket) || !isWebSocket) return null;
        var accept = WebSocketProtocol.ComputeAcceptKey(key);
        var response = "HTTP/1.1 101 Switching Protocols\r\n" +
                       "Upgrade: websocket\r\n" +
                       "Connection: Upgrade\r\n" +
                       "Sec-WebSocket-Accept: " + accept + "\r\n\r\n";
        var bytes = Encoding.ASCII.GetBytes(response);
        await stream.WriteAsync(bytes, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
        return new WebSocketSession(reader, stream);
    }

    public async Task SendTextAsync(string text, CancellationToken ct)
    {
        if (!IsOpen) return;
        var frame = WebSocketProtocol.BuildTextFrame(text);
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!IsOpen) return;
            await _stream.WriteAsync(frame, ct).ConfigureAwait(false);
            await _stream.FlushAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task SendFrameAsync(int opcode, byte[] payload, CancellationToken ct)
    {
        if (!IsOpen) return;
        var frame = WebSocketProtocol.BuildFrame(opcode, payload);
        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!IsOpen) return;
            await _stream.WriteAsync(frame, ct).ConfigureAwait(false);
            await _stream.FlushAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task<string?> ReceiveTextAsync(CancellationToken ct)
    {
        using var message = new MemoryStream();
        var receivingText = false;
        while (IsOpen)
        {
            var header = new byte[2];
            if (!await _reader.ReadExactAsync(header, ct).ConfigureAwait(false)) return null;
            var fin = (header[0] & 0x80) != 0;
            var opcode = header[0] & 0x0F;
            var masked = (header[1] & 0x80) != 0;
            long length = header[1] & 0x7F;
            if (length == 126)
            {
                var ext = new byte[2];
                if (!await _reader.ReadExactAsync(ext, ct).ConfigureAwait(false)) return null;
                length = (ext[0] << 8) | ext[1];
            }
            else if (length == 127)
            {
                var ext = new byte[8];
                if (!await _reader.ReadExactAsync(ext, ct).ConfigureAwait(false)) return null;
                length = 0;
                for (var i = 0; i < 8; i++) length = (length << 8) | ext[i];
            }

            if (length < 0 || length > 1_048_576) return null;
            byte[]? mask = null;
            if (masked)
            {
                mask = new byte[4];
                if (!await _reader.ReadExactAsync(mask, ct).ConfigureAwait(false)) return null;
            }

            var payload = new byte[(int)length];
            if (payload.Length > 0 && !await _reader.ReadExactAsync(payload, ct).ConfigureAwait(false)) return null;
            if (mask != null)
            {
                for (var i = 0; i < payload.Length; i++) payload[i] ^= mask[i & 3];
            }

            if (opcode == 0x8)
            {
                Interlocked.Exchange(ref _closed, 1);
                return null;
            }

            if (opcode == 0x9)
            {
                await SendFrameAsync(0xA, payload, ct).ConfigureAwait(false);
                continue;
            }

            if (opcode == 0xA) continue;
            if (opcode == 0x1)
            {
                message.SetLength(0);
                message.Write(payload, 0, payload.Length);
                receivingText = true;
                if (fin) return Encoding.UTF8.GetString(message.ToArray());
            }
            else if (opcode == 0x0 && receivingText)
            {
                message.Write(payload, 0, payload.Length);
                if (fin) return Encoding.UTF8.GetString(message.ToArray());
            }
        }

        return null;
    }

    public void Dispose()
    {
        Interlocked.Exchange(ref _closed, 1);
        _writeLock.Dispose();
    }
}
