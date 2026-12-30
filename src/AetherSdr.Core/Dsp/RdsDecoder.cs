namespace AetherSdr.Core.Dsp;

public sealed record RdsState(
    bool Synced,
    int PiCode,
    string ProgramService,
    string RadioText,
    int ProgramType,
    string ProgramTypeName,
    DateTimeOffset? Clock,
    long GroupsDecoded)
{
    public static RdsState Empty { get; } = new(false, 0, string.Empty, string.Empty, 0, string.Empty, null, 0);
}

public static class RdsProgramType
{
    private static readonly string[] Names =
    {
        "None",
        "News",
        "Current Affairs",
        "Information",
        "Sport",
        "Education",
        "Drama",
        "Culture",
        "Science",
        "Varied",
        "Pop Music",
        "Rock Music",
        "Easy Listening",
        "Light Classical",
        "Serious Classical",
        "Other Music",
        "Weather",
        "Finance",
        "Children's Programmes",
        "Social Affairs",
        "Religion",
        "Phone In",
        "Travel",
        "Leisure",
        "Jazz Music",
        "Country Music",
        "National Music",
        "Oldies Music",
        "Folk Music",
        "Documentary",
        "Alarm Test",
        "Alarm",
    };

    public static string GetName(int programType) =>
        programType >= 0 && programType < Names.Length ? Names[programType] : "Unknown";
}

public static class RdsCrc
{
    private const int Polynomial = 0x5B9;

    public static int Compute(int data)
    {
        var value = (data & 0xFFFF) << 10;
        for (var bit = 25; bit >= 10; bit--)
        {
            if ((value & (1 << bit)) != 0)
            {
                value ^= Polynomial << (bit - 10);
            }
        }

        return value & 0x3FF;
    }
}

public static class RdsClock
{
    public static bool TryDecode(int blockB, int blockC, int blockD, out DateTimeOffset clock)
    {
        clock = default;
        var mjd = ((blockB & 0x3) << 15) | ((blockC >> 1) & 0x7FFF);
        var hour = ((blockC & 0x1) << 4) | ((blockD >> 12) & 0xF);
        var minute = (blockD >> 6) & 0x3F;
        var sense = (blockD >> 5) & 0x1;
        var offsetHalfHours = blockD & 0x1F;
        if (hour > 23 || minute > 59 || offsetHalfHours > 24) return false;
        if (!TryMjdToDate(mjd, out var date)) return false;

        var offset = TimeSpan.FromMinutes((sense == 1 ? -1 : 1) * offsetHalfHours * 30);
        clock = new DateTimeOffset(date.Year, date.Month, date.Day, hour, minute, 0, offset);
        return true;
    }

    public static bool TryMjdToDate(int mjd, out DateOnly date)
    {
        date = default;
        if (mjd < 15020 || mjd > 65535) return false;
        var yp = (int)((mjd - 15078.2) / 365.25);
        var mp = (int)((mjd - 14956.1 - (int)(yp * 365.25)) / 30.6001);
        var day = mjd - 14956 - (int)(yp * 365.25) - (int)(mp * 30.6001);
        var k = mp is 14 or 15 ? 1 : 0;
        var year = 1900 + yp + k;
        var month = mp - 1 - 12 * k;
        if (month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)) return false;
        date = new DateOnly(year, month, day);
        return true;
    }
}

public static class RdsText
{
    public static char Decode(byte value)
    {
        if (value == 0x0D) return '\r';
        if (value is >= 0x20 and <= 0x7E) return (char)value;
        return ' ';
    }
}

public sealed class RdsGroupParser
{
    private const int OffsetA = 0x0FC;
    private const int OffsetB = 0x198;
    private const int OffsetC = 0x168;
    private const int OffsetCPrime = 0x350;
    private const int OffsetD = 0x1B4;

    private readonly char[] _ps = new char[8];
    private readonly char[] _rt = new char[64];
    private int _psMask;
    private int _rtMask;
    private bool _hasRtMode;
    private bool _rtVersionB;
    private bool _rtAB;
    private int _expectedBlock;
    private uint _window;
    private int _bitCount;
    private bool _aligned;
    private int _invalidBlocks;
    private int _blockA;
    private int _blockB;
    private int _blockC;
    private int _pi;
    private int _pty;
    private DateTimeOffset? _clock;
    private long _groupsDecoded;

    public RdsState State { get; private set; } = RdsState.Empty;

    public void Reset()
    {
        Array.Clear(_ps);
        Array.Clear(_rt);
        _psMask = 0;
        _rtMask = 0;
        _hasRtMode = false;
        _rtVersionB = false;
        _rtAB = false;
        _expectedBlock = 0;
        _window = 0;
        _bitCount = 0;
        _aligned = false;
        _invalidBlocks = 0;
        _blockA = _blockB = _blockC = 0;
        _pi = 0;
        _pty = 0;
        _clock = null;
        _groupsDecoded = 0;
        State = RdsState.Empty;
    }

    public void FeedBit(bool bit)
    {
        _window = ((_window << 1) | (bit ? 1u : 0u)) & 0x3FFFFFFu;
        if (!_aligned)
        {
            if (Syndrome(_window) == OffsetA)
            {
                _aligned = true;
                _bitCount = 0;
                _invalidBlocks = 0;
                FeedBlock((int)_window);
            }

            return;
        }

        _bitCount++;
        if (_bitCount == 26)
        {
            _bitCount = 0;
            FeedBlock((int)_window);
        }
    }

    private static int Syndrome(uint block) =>
        RdsCrc.Compute((int)((block >> 10) & 0xFFFF)) ^ (int)(block & 0x3FF);

    public void FeedBlock(int block)
    {
        block &= 0x3FFFFFF;
        var data = (block >> 10) & 0xFFFF;
        var check = block & 0x3FF;
        var syndrome = Syndrome((uint)block);

        var offset = syndrome switch
        {
            OffsetA => 0,
            OffsetB => 1,
            OffsetC => 2,
            OffsetCPrime => 3,
            OffsetD => 4,
            _ => -1,
        };
        if (offset < 0)
        {
            _expectedBlock = 0;
            _invalidBlocks++;
            if (_invalidBlocks >= 6) _aligned = false;
            return;
        }

        _invalidBlocks = 0;

        if (offset == 0)
        {
            _blockA = data;
            _expectedBlock = 1;
            return;
        }

        if (_expectedBlock == 1 && offset == 1)
        {
            _blockB = data;
            _expectedBlock = 2;
            return;
        }

        if (_expectedBlock == 2)
        {
            var versionB = ((_blockB >> 11) & 1) != 0;
            var expected = versionB ? 3 : 2;
            if (offset == expected)
            {
                _blockC = data;
                _expectedBlock = 3;
                return;
            }

            _expectedBlock = 0;
            return;
        }

        if (_expectedBlock == 3 && offset == 4)
        {
            _expectedBlock = 0;
            ProcessGroup(_blockA, _blockB, _blockC, data);
            return;
        }

        _expectedBlock = 0;
    }

    private void ProcessGroup(int blockA, int blockB, int blockC, int blockD)
    {
        _groupsDecoded++;
        _pi = blockA;
        _pty = (blockB >> 5) & 0x1F;
        var groupType = (blockB >> 12) & 0xF;
        var versionB = ((blockB >> 11) & 1) != 0;

        if (groupType == 0)
        {
            ProcessProgramService(blockB, blockD);
        }
        else if (groupType == 2)
        {
            if (versionB)
            {
                ProcessRadioText2B(blockB, blockD);
            }
            else
            {
                ProcessRadioText2A(blockB, blockC, blockD);
            }
        }
        else if (groupType == 4 && !versionB)
        {
            if (RdsClock.TryDecode(blockB, blockC, blockD, out var clock))
            {
                _clock = clock;
            }
        }

        Publish();
    }

    private void ProcessProgramService(int blockB, int blockD)
    {
        var segment = blockB & 0x3;
        _ps[segment * 2] = RdsText.Decode((byte)(blockD >> 8));
        _ps[segment * 2 + 1] = RdsText.Decode((byte)(blockD & 0xFF));
        _psMask |= 1 << segment;
    }

    private void ProcessRadioText2A(int blockB, int blockC, int blockD)
    {
        PrepareRadioText(blockB, versionB: false);
        var segment = blockB & 0xF;
        _rt[segment * 4] = RdsText.Decode((byte)(blockC >> 8));
        _rt[segment * 4 + 1] = RdsText.Decode((byte)(blockC & 0xFF));
        _rt[segment * 4 + 2] = RdsText.Decode((byte)(blockD >> 8));
        _rt[segment * 4 + 3] = RdsText.Decode((byte)(blockD & 0xFF));
        _rtMask |= 1 << segment;
    }

    private void ProcessRadioText2B(int blockB, int blockD)
    {
        PrepareRadioText(blockB, versionB: true);
        var segment = blockB & 0xF;
        _rt[segment * 2] = RdsText.Decode((byte)(blockD >> 8));
        _rt[segment * 2 + 1] = RdsText.Decode((byte)(blockD & 0xFF));
        _rtMask |= 1 << segment;
    }

    private void PrepareRadioText(int blockB, bool versionB)
    {
        var ab = ((blockB >> 4) & 1) != 0;
        if (!_hasRtMode || versionB != _rtVersionB || ab != _rtAB)
        {
            Array.Clear(_rt);
            _rtMask = 0;
            _hasRtMode = true;
            _rtVersionB = versionB;
            _rtAB = ab;
        }
    }

    private void Publish()
    {
        var programService = _psMask == 0xF ? new string(_ps).TrimEnd(' ') : string.Empty;
        var radioText = BuildRadioText();
        State = new RdsState(
            true,
            _pi,
            programService,
            radioText,
            _pty,
            RdsProgramType.GetName(_pty),
            _clock,
            _groupsDecoded);
    }

    private string BuildRadioText()
    {
        if (_rtMask == 0) return string.Empty;
        var chars = new char[_rt.Length];
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = _rt[i] == '\0' ? ' ' : _rt[i];
        }

        var text = new string(chars);
        var end = text.IndexOf('\r');
        if (end >= 0) text = text[..end];
        return text.TrimEnd(' ');
    }
}

/// <summary>
/// RDS/RBDS baseband decoder: 57 kHz biphase signal recovery, differential decoding,
/// block CRC/offset synchronization, and PS/RT/PTY/CT group parsing.
/// </summary>
public sealed class RdsDecoder
{
    private const double BitRate = 1187.5;
    private const double TwoPi = 2.0 * Math.PI;

    private readonly BiquadCascade _lowPass;
    private readonly BiquadCascade _highPass;
    private readonly double _halfStep;
    private readonly RdsGroupParser _parser0 = new();
    private readonly RdsGroupParser _parser1 = new();

    private double _phase;
    private double _previousPhase;
    private float _midValue;
    private double _midDistance = double.MaxValue;
    private float _previousFiltered;
    private bool _hasPreviousFiltered;
    private float _previousHalfBit;
    private bool _hasPreviousHalfBit;
    private long _halfBitIndex;
    private bool _previousDiff0;
    private bool _previousDiff1;

    public RdsDecoder(double sampleRate)
    {
        if (!(sampleRate > 0.0)) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        _lowPass = BiquadCascade.ButterworthLowPass(4, Math.Min(3000.0, sampleRate * 0.4), sampleRate);
        _highPass = BiquadCascade.ButterworthHighPass(2, Math.Min(100.0, sampleRate * 0.02), sampleRate);
        _halfStep = 2.0 * BitRate / sampleRate;
    }

    public RdsState State { get; private set; } = RdsState.Empty;

    public void Reset()
    {
        _lowPass.Reset();
        _highPass.Reset();
        _parser0.Reset();
        _parser1.Reset();
        _phase = 0.0;
        _previousPhase = 0.0;
        _midValue = 0f;
        _midDistance = double.MaxValue;
        _previousFiltered = 0f;
        _hasPreviousFiltered = false;
        _previousHalfBit = 0f;
        _hasPreviousHalfBit = false;
        _halfBitIndex = 0;
        _previousDiff0 = false;
        _previousDiff1 = false;
        State = RdsState.Empty;
    }

    public void Process(ReadOnlySpan<float> samples)
    {
        for (var i = 0; i < samples.Length; i++)
        {
            ProcessSample(samples[i]);
        }
    }

    public void ProcessSample(float sample)
    {
        if (!float.IsFinite(sample)) sample = 0f;
        var filtered = _highPass.Process(_lowPass.Process(sample));
        var phase = _phase;

        if (_hasPreviousFiltered)
        {
            var previous = _previousFiltered;
            if ((previous < 0f && filtered >= 0f) || (previous > 0f && filtered <= 0f))
            {
                var denominator = previous - filtered;
                if (Math.Abs(denominator) > 1e-12)
                {
                    var t = previous / denominator;
                    var crossingPhase = _previousPhase + t * _halfStep;
                    var error = crossingPhase - Math.Round(crossingPhase);
                    phase -= error * 0.05;
                    if (phase < 0.0) phase = 0.0;
                    else if (phase >= 1.0) phase = 1.0 - 1e-9;
                }
            }
        }

        _previousFiltered = filtered;
        _hasPreviousFiltered = true;
        _previousPhase = phase;

        var distance = Math.Abs(phase - 0.5);
        if (distance < _midDistance)
        {
            _midDistance = distance;
            _midValue = filtered;
        }

        var nextPhase = phase + _halfStep;
        if (nextPhase >= 1.0)
        {
            nextPhase -= Math.Floor(nextPhase);
            var value = _midValue;
            _midValue = 0f;
            _midDistance = double.MaxValue;
            ProcessHalfBit(value);
        }

        _phase = nextPhase;
    }

    private void ProcessHalfBit(float value)
    {
        if (_hasPreviousHalfBit)
        {
            var symbol = _previousHalfBit - value;
            if ((_halfBitIndex & 1) == 1)
            {
                FeedSymbol(symbol, _parser0, ref _previousDiff0);
            }
            else
            {
                FeedSymbol(symbol, _parser1, ref _previousDiff1);
            }

            UpdateActiveState();
        }

        _previousHalfBit = value;
        _hasPreviousHalfBit = true;
        _halfBitIndex++;
    }

    private static void FeedSymbol(float symbol, RdsGroupParser parser, ref bool previousDiff)
    {
        var diff = symbol > 0f;
        var data = diff ^ previousDiff;
        previousDiff = diff;
        parser.FeedBit(data);
    }

    private void UpdateActiveState()
    {
        var state0 = _parser0.State;
        var state1 = _parser1.State;
        RdsState active;
        if (state0.Synced && state1.Synced)
        {
            active = state0.GroupsDecoded >= state1.GroupsDecoded ? state0 : state1;
        }
        else if (state0.Synced)
        {
            active = state0;
        }
        else if (state1.Synced)
        {
            active = state1;
        }
        else
        {
            active = RdsState.Empty;
        }

        if (!ReferenceEquals(State, active))
        {
            State = active;
        }
    }
}
