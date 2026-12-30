using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Tests;

public class RdsTests
{
    private const int OffsetA = 0x0FC;
    private const int OffsetB = 0x198;
    private const int OffsetC = 0x168;
    private const int OffsetCPrime = 0x350;
    private const int OffsetD = 0x1B4;
    private const double RdsBitRate = 1187.5;
    private const double TwoPi = 2.0 * Math.PI;

    [Fact]
    public void RdsDecoder_DecodesProgramServiceRadioTextPtyAndClock()
    {
        const int pi = 0x1234;
        const int pty = 10;
        var groups = new List<int[]>();
        var ps = "TEST FM ";
        for (var segment = 0; segment < 4; segment++)
        {
            var d = (ps[segment * 2] << 8) | ps[segment * 2 + 1];
            groups.Add(BuildGroup(pi, GroupB(0, false, pty, segment), 0xE0E0, d));
        }

        var rt = "Hello RDS!\r ";
        for (var segment = 0; segment < 3; segment++)
        {
            var c = (rt[segment * 4] << 8) | rt[segment * 4 + 1];
            var d = (rt[segment * 4 + 2] << 8) | rt[segment * 4 + 3];
            groups.Add(BuildGroup(pi, GroupB(2, false, pty, segment), c, d));
        }

        var (mjd, hour, minute, sense, offset) = (60310, 12, 34, 0, 0);
        var ctB = GroupB(4, false, pty, (mjd >> 15) & 0x3);
        var ctC = ((mjd & 0x7FFF) << 1) | ((hour >> 4) & 1);
        var ctD = ((hour & 0xF) << 12) | ((minute & 0x3F) << 6) | ((sense & 1) << 5) | (offset & 0x1F);
        groups.Add(BuildGroup(pi, ctB, ctC, ctD));

        var waveform = SynthesizeBaseband(groups, 256000.0, cycles: 3);
        var decoder = new RdsDecoder(256000.0);
        decoder.Process(waveform);

        var state = decoder.State;
        Assert.True(state.Synced, "RDS decoder did not synchronize.");
        Assert.Equal(pi, state.PiCode);
        Assert.Equal("TEST FM", state.ProgramService);
        Assert.Equal("Hello RDS!", state.RadioText);
        Assert.Equal(pty, state.ProgramType);
        Assert.Equal("Pop Music", state.ProgramTypeName);
        Assert.NotNull(state.Clock);
        Assert.Equal(new DateOnly(2024, 1, 1), DateOnly.FromDateTime(state.Clock!.Value.DateTime));
        Assert.Equal(12, state.Clock.Value.Hour);
        Assert.Equal(34, state.Clock.Value.Minute);
        Assert.Equal(TimeSpan.Zero, state.Clock.Value.Offset);
        Assert.True(state.GroupsDecoded >= 8);
    }

    [Fact]
    public void RdsDecoder_DecodesVersionBProgramServiceAndRadioText()
    {
        const int pi = 0x5678;
        const int pty = 4;
        var groups = new List<int[]>();
        var ps = "RDS B FM";
        for (var segment = 0; segment < 4; segment++)
        {
            var d = (ps[segment * 2] << 8) | ps[segment * 2 + 1];
            groups.Add(BuildGroup(pi, GroupB(0, true, pty, segment), pi, d));
        }

        var rt = "Short RT\r   ";
        for (var segment = 0; segment < 4; segment++)
        {
            var d = (rt[segment * 2] << 8) | rt[segment * 2 + 1];
            groups.Add(BuildGroup(pi, GroupB(2, true, pty, segment), pi, d));
        }

        var waveform = SynthesizeBaseband(groups, 256000.0, cycles: 3);
        var decoder = new RdsDecoder(256000.0);
        decoder.Process(waveform);

        Assert.True(decoder.State.Synced);
        Assert.Equal(pi, decoder.State.PiCode);
        Assert.Equal("RDS B FM", decoder.State.ProgramService);
        Assert.Equal("Short RT", decoder.State.RadioText);
        Assert.Equal(pty, decoder.State.ProgramType);
        Assert.Equal("Sport", decoder.State.ProgramTypeName);
    }

    [Fact]
    public void RdsClock_DecodesOffsetAndRejectsInvalidValues()
    {
        var (mjd, hour, minute, sense, offset) = (60310, 23, 59, 1, 3);
        var blockB = ((mjd >> 15) & 0x3);
        var blockC = ((mjd & 0x7FFF) << 1) | ((hour >> 4) & 1);
        var blockD = ((hour & 0xF) << 12) | ((minute & 0x3F) << 6) | ((sense & 1) << 5) | (offset & 0x1F);

        Assert.True(RdsClock.TryDecode(blockB, blockC, blockD, out var clock));
        Assert.Equal(new DateTimeOffset(2024, 1, 1, 23, 59, 0, TimeSpan.FromMinutes(-90)), clock);

        Assert.False(RdsClock.TryDecode(blockB, blockC, 24 << 12 | blockD, out _));
        Assert.False(RdsClock.TryDecode(blockB, blockC, blockD | 25, out _));
    }

    [Fact]
    public void RdsCrc_MatchesBlockOffsetsAndDetectsCorruption()
    {
        var data = 0x1234;
        var check = RdsCrc.Compute(data) ^ OffsetA;
        Assert.Equal(OffsetA, RdsCrc.Compute(data) ^ check);
        Assert.NotEqual(OffsetB, RdsCrc.Compute(data) ^ check);

        var parser = new RdsGroupParser();
        var blocks = new[]
        {
            (data << 10) | (RdsCrc.Compute(data) ^ OffsetA),
            (0x0400 << 10) | (RdsCrc.Compute(0x0400) ^ OffsetB),
            (0x1111 << 10) | (RdsCrc.Compute(0x1111) ^ OffsetC),
            (0x2222 << 10) | (RdsCrc.Compute(0x2222) ^ OffsetD),
        };
        foreach (var block in blocks)
        {
            for (var bit = 25; bit >= 0; bit--)
            {
                parser.FeedBit(((block >> bit) & 1) != 0);
            }
        }

        Assert.True(parser.State.Synced);
        Assert.Equal(data, parser.State.PiCode);
    }

    [Fact]
    public void FmStereoDecoder_DecodesRdsFromCompositeMpxAndStillWorksInMono()
    {
        const int pi = 0x2345;
        const int pty = 10;
        var groups = new List<int[]>();
        var ps = "MPX RDS ";
        for (var segment = 0; segment < 4; segment++)
        {
            var d = (ps[segment * 2] << 8) | ps[segment * 2 + 1];
            groups.Add(BuildGroup(pi, GroupB(0, false, pty, segment), 0xE0E0, d));
        }

        var rt = "Composite!\r  ";
        for (var segment = 0; segment < 3; segment++)
        {
            var c = (rt[segment * 4] << 8) | rt[segment * 4 + 1];
            var d = (rt[segment * 4 + 2] << 8) | rt[segment * 4 + 3];
            groups.Add(BuildGroup(pi, GroupB(2, false, pty, segment), c, d));
        }

        const double rate = 256000.0;
        var chips = EncodeBiphase(groups, cycles: 3);
        var samples = (int)Math.Ceiling((chips.Count + 2400.0) * rate / (2.0 * RdsBitRate));
        var inputI = new float[samples];
        var inputQ = new float[samples];
        var outputL = new float[samples];
        var outputR = new float[samples];
        var phase = 0.0;
        var pilotPhase = 0.0;
        const double pilotStep = TwoPi * 19000.0 / rate;
        const double rdsStep = TwoPi * 57000.0 / rate;
        var rdsPhase = 0.0;
        for (var n = 0; n < samples; n++)
        {
            var chipIndex = n - 1200;
            var rdsChip = 0.0;
            if (chipIndex >= 0)
            {
                var chip = (int)Math.Floor(chipIndex * (2.0 * RdsBitRate) / rate);
                if (chip < chips.Count) rdsChip = chips[chip];
            }

            var mpx = 0.35 * Math.Sin(TwoPi * 1000.0 * n / rate)
                + 0.09 * Math.Cos(pilotPhase)
                + 0.08 * rdsChip * Math.Cos(rdsPhase);
            phase += TwoPi * 75000.0 * mpx / rate;
            inputI[n] = (float)Math.Cos(phase);
            inputQ[n] = (float)Math.Sin(phase);
            pilotPhase += pilotStep;
            rdsPhase += rdsStep;
        }

        var decoder = new FmStereoDecoder(rate, FmDeEmphasisMode.Off);
        decoder.Process(inputI, inputQ, outputL, outputR, stereoEnabled: true);
        Assert.True(decoder.StereoLocked);
        Assert.True(decoder.RdsState.Synced);
        Assert.Equal("MPX RDS", decoder.RdsState.ProgramService);
        Assert.Equal("Composite!", decoder.RdsState.RadioText);

        var monoDecoder = new FmStereoDecoder(rate, FmDeEmphasisMode.Off);
        var monoL = new float[samples];
        var monoR = new float[samples];
        monoDecoder.Process(inputI, inputQ, monoL, monoR, stereoEnabled: false);
        Assert.False(monoDecoder.StereoLocked);
        Assert.True(monoDecoder.RdsState.Synced);
        Assert.Equal("MPX RDS", monoDecoder.RdsState.ProgramService);
    }

    [Fact]
    public void Demodulator_WFM_DecodesRdsFromCompositeMpx()
    {
        const int pi = 0x2345;
        const int pty = 10;
        var groups = new List<int[]>();
        var ps = "DEMO FM ";
        for (var segment = 0; segment < 4; segment++)
        {
            var d = (ps[segment * 2] << 8) | ps[segment * 2 + 1];
            groups.Add(BuildGroup(pi, GroupB(0, false, pty, segment), 0xE0E0, d));
        }

        var rt = "Full chain!\r ";
        for (var segment = 0; segment < 3; segment++)
        {
            var c = (rt[segment * 4] << 8) | rt[segment * 4 + 1];
            var d = (rt[segment * 4 + 2] << 8) | rt[segment * 4 + 3];
            groups.Add(BuildGroup(pi, GroupB(2, false, pty, segment), c, d));
        }

        const double rate = 2_048_000.0;
        var chips = EncodeBiphase(groups, cycles: 3);
        var samples = (int)Math.Ceiling(rate * (chips.Count / (2.0 * RdsBitRate) + 0.2));
        var raw = new byte[samples * 2];
        var phase = 0.0;
        for (var n = 0; n < samples; n++)
        {
            var t = n / rate;
            var chipIndex = (int)Math.Floor(t * 2.0 * RdsBitRate);
            var rdsChip = chipIndex >= 0 && chipIndex < chips.Count ? chips[chipIndex] : 0.0;
            var mpx = 0.35 * Math.Sin(TwoPi * 1000.0 * t)
                      + 0.09 * Math.Cos(TwoPi * 19000.0 * t)
                      + 0.06 * rdsChip * Math.Cos(TwoPi * 57000.0 * t);
            phase += TwoPi * 75000.0 * mpx / rate;
            raw[n * 2] = ToByte(0.8 * Math.Cos(phase));
            raw[n * 2 + 1] = ToByte(0.8 * Math.Sin(phase));
        }

        var demod = new Demodulator(rate, DemodMode.WFM, 200000.0);
        var audioL = new float[32768];
        var audioR = new float[32768];
        var stereoLocked = false;
        for (var offset = 0; offset < samples; offset += 16384)
        {
            var block = Math.Min(16384, samples - offset);
            demod.Process(
                raw.AsSpan(offset * 2, block * 2),
                0,
                audioL,
                audioR,
                out _,
                out stereoLocked,
                swapIq: false,
                fmStereoEnabled: true,
                dcOffset: default);
        }

        var state = demod.RdsState;
        Assert.True(stereoLocked, "FM stereo did not lock in full WFM chain.");
        Assert.True(state.Synced, "RDS did not synchronize through full WFM chain.");
        Assert.Equal(pi, state.PiCode);
        Assert.Equal("DEMO FM", state.ProgramService);
        Assert.Equal("Full chain!", state.RadioText);
        Assert.Equal("Pop Music", state.ProgramTypeName);
    }

    private static byte ToByte(double value) =>
        (byte)Math.Clamp(Math.Round((value + 1.0) * 127.5), 0, 255);

    private static int GroupB(int groupType, bool versionB, int pty, int low5) =>
        ((groupType & 0xF) << 12) | ((versionB ? 1 : 0) << 11) | (1 << 10) | ((pty & 0x1F) << 5) | (low5 & 0x1F);

    private static int[] BuildGroup(int pi, int blockB, int blockC, int blockD)
    {
        var versionB = ((blockB >> 11) & 1) != 0;
        return new[]
        {
            EncodeBlock(pi, OffsetA),
            EncodeBlock(blockB, OffsetB),
            EncodeBlock(blockC, versionB ? OffsetCPrime : OffsetC),
            EncodeBlock(blockD, OffsetD),
        };
    }

    private static int EncodeBlock(int data, int offset) =>
        ((data & 0xFFFF) << 10) | (RdsCrc.Compute(data) ^ offset);

    private static float[] SynthesizeBaseband(IReadOnlyList<int[]> groups, double rate, int cycles)
    {
        var chips = EncodeBiphase(groups, cycles);
        var samples = (int)Math.Ceiling((chips.Count + 2000.0) * rate / (2.0 * RdsBitRate));
        var result = new float[samples];
        for (var n = 0; n < samples; n++)
        {
            var chipIndex = n - 1000;
            if (chipIndex < 0) continue;
            var chip = (int)Math.Floor(chipIndex * (2.0 * RdsBitRate) / rate);
            if (chip < chips.Count) result[n] = (float)(0.6 * chips[chip]);
        }

        return result;
    }

    private static List<bool> EncodeDataBits(IReadOnlyList<int[]> groups, int cycles)
    {
        var bits = new List<bool>();
        for (var cycle = 0; cycle < cycles; cycle++)
        {
            foreach (var group in groups)
            {
                foreach (var block in group)
                {
                    for (var bit = 25; bit >= 0; bit--)
                    {
                        bits.Add(((block >> bit) & 1) != 0);
                    }
                }
            }
        }

        return bits;
    }

    private static List<double> EncodeBiphase(IReadOnlyList<int[]> groups, int cycles)
    {
        var dataBits = EncodeDataBits(groups, cycles);
        var chips = new List<double>(dataBits.Count * 2);
        var previousDiff = false;
        foreach (var dataBit in dataBits)
        {
            var diff = dataBit ^ previousDiff;
            previousDiff = diff;
            if (diff)
            {
                chips.Add(1.0);
                chips.Add(-1.0);
            }
            else
            {
                chips.Add(-1.0);
                chips.Add(1.0);
            }
        }

        return chips;
    }
}
