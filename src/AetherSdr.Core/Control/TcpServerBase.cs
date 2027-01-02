using System.Net;
using System.Net.Sockets;

namespace AetherSdr.Core.Control;

public abstract class TcpServerBase : IDisposable
{
    private readonly TcpListener _listener;
    private TcpListener? _listener6;
    private CancellationTokenSource? _cts;
    private Task? _acceptTask;
    private Task? _acceptTask6;
    private volatile bool _running;

    protected TcpServerBase(int port)
    {
        if (port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
        Port = port;
        _listener = new TcpListener(IPAddress.Loopback, port);
    }

    public int Port { get; }
    public bool IsRunning => _running;
    public event Action<string>? Error;

    public void Start()
    {
        if (IsRunning) return;
        var cts = new CancellationTokenSource();
        _cts = cts;
        _listener.Start();
        TcpListener? listener6 = null;
        try
        {
            listener6 = new TcpListener(IPAddress.IPv6Loopback, Port);
            listener6.Server.DualMode = false;
            listener6.Start();
        }
        catch (Exception ex) when (ex is SocketException or NotSupportedException or InvalidOperationException)
        {
            listener6 = null;
        }

        _listener6 = listener6;
        _running = true;
        _acceptTask = Task.Run(() => AcceptLoopAsync(_listener, cts));
        if (listener6 != null) _acceptTask6 = Task.Run(() => AcceptLoopAsync(listener6, cts));
    }

    public void Stop()
    {
        _running = false;
        var cts = _cts;
        _cts = null;
        if (cts == null) return;
        try { cts.Cancel(); } catch { }
        try { _listener.Stop(); } catch { }
        try { _listener6?.Stop(); } catch { }
        var acceptTask = _acceptTask;
        _acceptTask = null;
        if (acceptTask != null)
        {
            try { acceptTask.Wait(500); } catch { }
        }

        var acceptTask6 = _acceptTask6;
        _acceptTask6 = null;
        if (acceptTask6 != null)
        {
            try { acceptTask6.Wait(500); } catch { }
        }

        _listener6 = null;
        cts.Dispose();
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationTokenSource cts)
    {
        var ct = cts.Token;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    if (!ct.IsCancellationRequested) Error?.Invoke(ex.Message);
                    break;
                }

                _ = Task.Run(() => HandleClientSafeAsync(client, ct), ct);
            }
        }
        finally
        {
            if (ReferenceEquals(_cts, cts) && listener == _listener && _listener6 == null) _running = false;
        }
    }

    private async Task HandleClientSafeAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        {
            try
            {
                await HandleClientAsync(client, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
            catch (IOException)
            {
            }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested) Error?.Invoke(ex.Message);
            }
        }
    }

    protected abstract Task HandleClientAsync(TcpClient client, CancellationToken ct);

    public void Dispose()
    {
        Stop();
    }
}

internal sealed class BufferedNetworkReader
{
    private readonly Stream _stream;
    private readonly byte[] _buffer = new byte[8192];
    private int _position;
    private int _length;

    public BufferedNetworkReader(Stream stream)
    {
        _stream = stream;
    }

    public int BufferedCount => _length - _position;

    public ReadOnlySpan<byte> PeekedBytes => _buffer.AsSpan(_position, _length - _position);

    public async Task<int> PeekAsync(int timeoutMs, CancellationToken ct)
    {
        if (BufferedCount > 0) return BufferedCount;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Math.Max(1, timeoutMs));
        try
        {
            _position = 0;
            _length = await _stream.ReadAsync(_buffer.AsMemory(0, _buffer.Length), timeout.Token).ConfigureAwait(false);
            return _length;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return 0;
        }
    }

    public async Task<int> ReadAsync(Memory<byte> destination, CancellationToken ct)
    {
        if (BufferedCount > 0)
        {
            var count = Math.Min(destination.Length, BufferedCount);
            _buffer.AsSpan(_position, count).CopyTo(destination.Span);
            _position += count;
            return count;
        }

        return await _stream.ReadAsync(destination, ct).ConfigureAwait(false);
    }

    public async Task<bool> ReadExactAsync(Memory<byte> destination, CancellationToken ct)
    {
        var offset = 0;
        while (offset < destination.Length)
        {
            var read = await ReadAsync(destination.Slice(offset), ct).ConfigureAwait(false);
            if (read <= 0) return false;
            offset += read;
        }

        return true;
    }

    public async Task<string?> ReadLineAsync(CancellationToken ct)
    {
        var bytes = new List<byte>(128);
        var one = new byte[1];
        while (bytes.Count < 65536)
        {
            var read = await ReadAsync(one, ct).ConfigureAwait(false);
            if (read <= 0) return bytes.Count == 0 ? null : System.Text.Encoding.UTF8.GetString(bytes.ToArray());
            if (one[0] == (byte)'\n')
            {
                if (bytes.Count > 0 && bytes[^1] == (byte)'\r') bytes.RemoveAt(bytes.Count - 1);
                return System.Text.Encoding.UTF8.GetString(bytes.ToArray());
            }

            bytes.Add(one[0]);
        }

        return System.Text.Encoding.UTF8.GetString(bytes.ToArray());
    }
}
