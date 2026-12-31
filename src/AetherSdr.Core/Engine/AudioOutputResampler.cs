using NAudio.Dsp;

namespace AetherSdr.Core.Engine;

public sealed class AudioOutputResampler
{
    private const int Channels = 2;

    private readonly int _inputRate;
    private readonly int _outputRate;
    private readonly WdlResampler _resampler = new();
    private float[] _outputFloats = new float[4096];
    private byte[] _outputBytes = new byte[8192];

    public AudioOutputResampler(int inputRate, int outputRate)
    {
        _inputRate = inputRate > 0 ? inputRate : SdrEngine.AudioSampleRate;
        _outputRate = outputRate > 0 ? outputRate : _inputRate;
        _resampler.SetMode(interp: true, 2, sinc: false);
        _resampler.SetFilterParms();
        _resampler.SetFeedMode(wantInputDriven: true);
        _resampler.SetRates(_inputRate, _outputRate);
    }

    public int Process(short[] input, int inputFrames, out byte[] bytes, out int byteCount)
    {
        if (inputFrames <= 0)
        {
            bytes = Array.Empty<byte>();
            byteCount = 0;
            return 0;
        }

        var capacity = (int)Math.Ceiling(inputFrames * (double)_outputRate / _inputRate) + 64;
        var requiredFloats = capacity * Channels;
        if (_outputFloats.Length < requiredFloats)
        {
            _outputFloats = new float[requiredFloats];
        }

        var requested = _resampler.ResamplePrepare(inputFrames, Channels, out var inBuffer, out var inOffset);
        var framesToCopy = Math.Min(inputFrames, requested);
        for (var i = 0; i < framesToCopy; i++)
        {
            var inputOffset = i * Channels;
            var targetOffset = inOffset + inputOffset;
            inBuffer[targetOffset] = input[inputOffset] / 32768f;
            inBuffer[targetOffset + 1] = input[inputOffset + 1] / 32768f;
        }

        var outputFrames = _resampler.ResampleOut(_outputFloats, 0, framesToCopy, capacity, Channels);
        var samples = outputFrames * Channels;
        if (_outputBytes.Length < samples * 2)
        {
            _outputBytes = new byte[samples * 2];
        }

        for (var i = 0; i < samples; i++)
        {
            var sample = (short)Math.Clamp((int)Math.Round(_outputFloats[i] * 32767f), -32768, 32767);
            _outputBytes[i * 2] = (byte)(sample & 0xFF);
            _outputBytes[i * 2 + 1] = (byte)((sample >> 8) & 0xFF);
        }

        bytes = _outputBytes;
        byteCount = samples * 2;
        return outputFrames;
    }
}
