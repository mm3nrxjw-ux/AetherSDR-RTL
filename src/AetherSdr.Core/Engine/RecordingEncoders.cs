using CUETools.Codecs;
using CUETools.Codecs.FLAKE;
using NAudio.Wave;
using OggVorbisEncoder;

namespace AetherSdr.Core.Engine;

public interface IRecordingEncoder : IDisposable
{
    long EncodedBytes { get; }
    void Write(short[] samples, int sampleCount);
    void Complete();
}

public static class RecordingEncoderFactory
{
    public const int Channels = 2;
    public const int BitsPerSample = 16;

    public static IRecordingEncoder Create(RecordingFormat format, string path, int sampleRate)
    {
        format = RecordingFormatPolicy.Normalize(format);
        return format switch
        {
            RecordingFormat.Flac => new FlacRecordingEncoder(path, sampleRate),
            RecordingFormat.Ogg => new OggRecordingEncoder(path, sampleRate),
            _ => new WavRecordingEncoder(path, sampleRate),
        };
    }
}

internal sealed class WavRecordingEncoder : IRecordingEncoder
{
    private readonly FileStream _stream;
    private readonly WaveFileWriter _writer;

    public WavRecordingEncoder(string path, int sampleRate)
    {
        _stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        _writer = new WaveFileWriter(_stream, new WaveFormat(sampleRate, RecordingEncoderFactory.BitsPerSample, RecordingEncoderFactory.Channels));
    }

    public long EncodedBytes => _stream.Position;

    public void Write(short[] samples, int sampleCount)
    {
        _writer.WriteSamples(samples, 0, sampleCount);
    }

    public void Complete()
    {
        _writer.Flush();
    }

    public void Dispose()
    {
        _writer.Dispose();
    }
}

internal sealed class FlacRecordingEncoder : IRecordingEncoder
{
    private const int MaxChunkFrames = 8192;

    private readonly string _path;
    private readonly FileStream _stream;
    private readonly FlakeWriter _writer;
    private readonly AudioBuffer _buffer;
    private long _encodedBytes;
    private bool _completed;

    public FlacRecordingEncoder(string path, int sampleRate)
    {
        _path = path;
        _stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        var pcm = new AudioPCMConfig(RecordingEncoderFactory.BitsPerSample, RecordingEncoderFactory.Channels, sampleRate);
        _writer = new FlakeWriter(path, _stream, pcm) { CompressionLevel = 5 };
        _buffer = new AudioBuffer(pcm, MaxChunkFrames);
    }

    public long EncodedBytes => _encodedBytes;

    public void Write(short[] samples, int sampleCount)
    {
        var frames = sampleCount / RecordingEncoderFactory.Channels;
        var position = 0;
        while (position < frames)
        {
            var count = Math.Min(MaxChunkFrames, frames - position);
            _buffer.Length = count;
            var target = _buffer.Samples;
            for (var i = 0; i < count; i++)
            {
                var offset = (position + i) * 2;
                target[i, 0] = samples[offset];
                target[i, 1] = samples[offset + 1];
            }

            _writer.Write(_buffer);
            if (_stream.CanSeek) _encodedBytes = _stream.Position;
            position += count;
        }
    }

    public void Complete()
    {
        if (_completed) return;
        _completed = true;
        _writer.Close();
        try
        {
            _encodedBytes = new FileInfo(_path).Length;
        }
        catch
        {
            // Keep the last known byte count if the file cannot be inspected.
        }
    }

    public void Dispose()
    {
        try
        {
            if (!_completed)
            {
                _completed = true;
                _writer.Close();
            }
        }
        catch
        {
            // Ignore finalization failures while cleaning up a failed recording.
        }

        try
        {
            _writer.Dispose();
        }
        catch
        {
            // Ignore close failures after the stream has already been closed.
        }

        _stream.Dispose();
    }
}

internal sealed class OggRecordingEncoder : IRecordingEncoder
{
    private const int ChunkFrames = 1024;

    private readonly FileStream _stream;
    private readonly VorbisInfo _info;
    private readonly OggStream _ogg;
    private readonly ProcessingState _processing;
    private readonly float[][] _channelBuffers;
    private long _encodedBytes;
    private bool _completed;

    public OggRecordingEncoder(string path, int sampleRate)
    {
        _stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        _info = VorbisInfo.InitVariableBitRate(RecordingEncoderFactory.Channels, sampleRate, 0.5f);
        var comments = new Comments();
        comments.AddTag("ENCODER", "AetherSDR");
        _ogg = new OggStream(Environment.TickCount);
        _ogg.PacketIn(HeaderPacketBuilder.BuildInfoPacket(_info));
        _ogg.PacketIn(HeaderPacketBuilder.BuildCommentsPacket(comments));
        _ogg.PacketIn(HeaderPacketBuilder.BuildBooksPacket(_info));
        FlushPages(force: true);
        _processing = ProcessingState.Create(_info);
        _channelBuffers = new float[RecordingEncoderFactory.Channels][];
        for (var ch = 0; ch < _channelBuffers.Length; ch++)
        {
            _channelBuffers[ch] = new float[ChunkFrames];
        }
    }

    public long EncodedBytes => _encodedBytes;

    public void Write(short[] samples, int sampleCount)
    {
        var frames = sampleCount / RecordingEncoderFactory.Channels;
        var position = 0;
        while (position < frames)
        {
            var count = Math.Min(ChunkFrames, frames - position);
            for (var i = 0; i < count; i++)
            {
                var offset = (position + i) * 2;
                _channelBuffers[0][i] = samples[offset] / 32768f;
                _channelBuffers[1][i] = samples[offset + 1] / 32768f;
            }

            _processing.WriteData(_channelBuffers, count, 0);
            DrainPackets();
            position += count;
        }
    }

    public void Complete()
    {
        if (_completed) return;
        _completed = true;
        _processing.WriteEndOfStream();
        DrainPackets();
        FlushPages(force: true);
        _stream.Flush();
    }

    private void DrainPackets()
    {
        while (_processing.PacketOut(out var packet))
        {
            _ogg.PacketIn(packet);
            FlushPages(force: false);
        }
    }

    private void FlushPages(bool force)
    {
        while (_ogg.PageOut(out var page, force))
        {
            _stream.Write(page.Header, 0, page.Header.Length);
            _stream.Write(page.Body, 0, page.Body.Length);
            _encodedBytes = _stream.Position;
        }
    }

    public void Dispose()
    {
        try
        {
            if (!_completed)
            {
                Complete();
            }
        }
        catch
        {
            // Ignore finalization failures while cleaning up a failed recording.
        }

        _stream.Dispose();
    }
}
