namespace AetherSdr.Core.Engine;

/// <summary>Lock-protected power-of-two byte ring buffer between the USB callback and the DSP thread.</summary>
public sealed class ByteRingBuffer
{
    private readonly byte[] _buffer;
    private readonly int _mask;
    private readonly object _sync = new();
    private long _writePosition;
    private long _readPosition;
    private long _droppedBytes;

    public ByteRingBuffer(int capacity)
    {
        if (capacity < 1024 || (capacity & (capacity - 1)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be a power of two >= 1024.");
        }

        _buffer = new byte[capacity];
        _mask = capacity - 1;
    }

    public int Capacity => _buffer.Length;

    public int Available
    {
        get
        {
            lock (_sync)
            {
                return (int)(_writePosition - _readPosition);
            }
        }
    }

    public long DroppedBytes => Interlocked.Read(ref _droppedBytes);

    public int Write(ReadOnlySpan<byte> data)
    {
        if (data.Length == 0) return 0;

        lock (_sync)
        {
            var free = _buffer.Length - (int)(_writePosition - _readPosition);
            if (free <= 0)
            {
                Interlocked.Add(ref _droppedBytes, data.Length);
                return 0;
            }

            var toWrite = Math.Min(data.Length, free);
            var writeIndex = (int)(_writePosition & _mask);
            var first = Math.Min(toWrite, _buffer.Length - writeIndex);
            data.Slice(0, first).CopyTo(_buffer.AsSpan(writeIndex, first));
            if (toWrite > first)
            {
                data.Slice(first, toWrite - first).CopyTo(_buffer.AsSpan(0, toWrite - first));
            }

            _writePosition += toWrite;
            if (toWrite < data.Length)
            {
                Interlocked.Add(ref _droppedBytes, data.Length - toWrite);
            }

            return toWrite;
        }
    }

    public int Read(Span<byte> destination)
    {
        if (destination.Length == 0) return 0;

        lock (_sync)
        {
            var available = (int)(_writePosition - _readPosition);
            if (available <= 0) return 0;

            var toRead = Math.Min(destination.Length, available);
            var readIndex = (int)(_readPosition & _mask);
            var first = Math.Min(toRead, _buffer.Length - readIndex);
            _buffer.AsSpan(readIndex, first).CopyTo(destination.Slice(0, first));
            if (toRead > first)
            {
                _buffer.AsSpan(0, toRead - first).CopyTo(destination.Slice(first, toRead - first));
            }

            _readPosition += toRead;
            return toRead;
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _writePosition = 0;
            _readPosition = 0;
        }
    }
}
