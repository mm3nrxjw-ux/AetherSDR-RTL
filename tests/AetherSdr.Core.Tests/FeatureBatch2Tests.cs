using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using AetherSdr.Core.Control;
using AetherSdr.Core.Dsp;
using AetherSdr.Core.Engine;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class FeatureBatch2Tests
{
    private const double TwoPi = 2.0 * Math.PI;

    [Fact]
    public void SquelchPolicy_HandlesModesThresholdsAndToneMatching()
    {
        Assert.Equal(SquelchMode.Level, SquelchPolicy.NormalizeMode((SquelchMode)99));
        Assert.True(SquelchPolicy.TryParseMode("CTCSS", out var ctcss));
        Assert.Equal(SquelchMode.Ctcss, ctcss);
        Assert.True(SquelchPolicy.TryParseMode("dcs", out var dcs));
        Assert.Equal(SquelchMode.Dcs, dcs);
        Assert.Equal(-100.0, SquelchPolicy.NormalizeThreshold(-500));
        Assert.Equal(0.0, SquelchPolicy.NormalizeThreshold(20));
        Assert.Equal("OFF", SquelchPolicy.FormatThreshold(-100));
        Assert.Equal("CTCSS 100.0 Hz", SquelchPolicy.FormatSummary(SquelchMode.Ctcss, -100, 100, "023"));
        Assert.Equal("DCS 023", SquelchPolicy.FormatSummary(SquelchMode.Dcs, -100, 100, "023"));
        Assert.Equal("Squelch off", SquelchPolicy.FormatSummary(SquelchMode.Off, -50, 100, "023"));

        Assert.True(SquelchPolicy.IsOpen(SquelchMode.Off, 0, -120, 0, "", 100, "023"));
        Assert.True(SquelchPolicy.IsOpen(SquelchMode.Level, -80, -70, 0, "", 100, "023"));
        Assert.False(SquelchPolicy.IsOpen(SquelchMode.Level, -80, -90, 0, "", 100, "023"));
        Assert.False(SquelchPolicy.IsOpen(SquelchMode.Ctcss, -100, -50, 0, "", 100, "023"));
        Assert.True(SquelchPolicy.IsOpen(SquelchMode.Ctcss, -100, -50, 100.5, "", 100, "023"));
        Assert.False(SquelchPolicy.IsOpen(SquelchMode.Ctcss, -100, -50, 103.5, "", 100, "023"));
        Assert.True(SquelchPolicy.IsOpen(SquelchMode.Dcs, -100, -50, 0, "023", 100, "023"));
        Assert.False(SquelchPolicy.IsOpen(SquelchMode.Dcs, -100, -50, 0, "025", 100, "023"));
    }

    [Fact]
    public void ToneSquelchPolicy_NormalizesTonesAndCodes()
    {
        Assert.Equal(50, ToneSquelchPolicy.CtcssTones.Length);
        Assert.Contains("023", ToneSquelchPolicy.DcsCodes);
        Assert.Contains("754", ToneSquelchPolicy.DcsCodes);
        Assert.Equal(100.0, ToneSquelchPolicy.NormalizeCtcss(100.9));
        Assert.Equal(100.0, ToneSquelchPolicy.NormalizeCtcss(-1));
        Assert.Equal(67.0, ToneSquelchPolicy.NormalizeCtcss(67.2));
        Assert.Equal("100.0 Hz", ToneSquelchPolicy.FormatCtcss(100));
        Assert.Equal("023", ToneSquelchPolicy.NormalizeDcs("23"));
        Assert.Equal("023", ToneSquelchPolicy.NormalizeDcs("bogus"));
        Assert.True(ToneSquelchPolicy.MatchesCtcss(100.9, 100.0));
        Assert.False(ToneSquelchPolicy.MatchesCtcss(103.5, 100.0));
        Assert.True(ToneSquelchPolicy.MatchesDcs("23", "023"));
        Assert.False(ToneSquelchPolicy.MatchesDcs("025", "023"));
        Assert.Equal("CTCSS 100.0 Hz", ToneSquelchPolicy.FormatSummary(SquelchMode.Ctcss, 100, "023"));
        Assert.Equal("DCS 023", ToneSquelchPolicy.FormatSummary(SquelchMode.Dcs, 100, "23"));
    }

    [Fact]
    public void DcsCodec_RoundTripsGolayWordsAndRejectsBadInput()
    {
        Assert.True(DcsCodec.TryParseCode("023", out var code23));
        Assert.Equal(19, code23);
        Assert.Equal("023", DcsCodec.FormatCode(code23));
        Assert.False(DcsCodec.TryParseCode("089", out _));
        Assert.False(DcsCodec.TryParseCode("", out _));
        Assert.False(DcsCodec.TryParseCode("1234", out _));

        foreach (var text in new[] { "023", "025", "754", "000", "777" })
        {
            var code = DcsCodec.ParseCode(text);
            var word = DcsCodec.EncodeWord(code);
            Assert.True(DcsCodec.TryDecodeWord(word, out var decoded));
            Assert.Equal(code, decoded);
            Assert.Equal(text, DcsCodec.FormatCode(decoded));
        }

        var good = DcsCodec.EncodeWord(code23);
        Assert.False(DcsCodec.TryDecodeWord(good ^ 1u, out _));
        Assert.False(DcsCodec.TryDecodeWord(good | (1u << 23), out _));
    }

    [Fact]
    public void CtcssDcsDecoder_DetectsCtcssToneAndClearsOnReset()
    {
        const double rate = 32000.0;
        var decoder = new CtcssDcsDecoder();
        var samples = new float[(int)(rate * 1.8)];
        var random = new Random(7);
        for (var i = 0; i < samples.Length; i++)
        {
            var t = i / rate;
            var noise = (random.NextDouble() - 0.5) * 0.02;
            samples[i] = (float)(0.15 * Math.Sin(TwoPi * 100.0 * t) + noise);
        }

        for (var offset = 0; offset < samples.Length; offset += 320)
        {
            var length = Math.Min(320, samples.Length - offset);
            decoder.Process(samples.AsSpan(offset, length), rate);
        }

        Assert.True(decoder.HasTone, $"CTCSS not detected; detected={decoder.DetectedCtcssHz}");
        Assert.True(Math.Abs(decoder.DetectedCtcssHz - 100.0) < 0.5, $"Detected {decoder.DetectedCtcssHz}");
        Assert.Equal(string.Empty, decoder.DetectedDcsCode);
        decoder.Reset();
        Assert.False(decoder.HasTone);
        Assert.Equal(0.0, decoder.DetectedCtcssHz);
    }

    [Fact]
    public void CtcssDcsDecoder_DetectsDcsCodeFromBpskStream()
    {
        const double rate = 32000.0;
        var code = DcsCodec.ParseCode("023");
        var word = DcsCodec.EncodeWord(code);
        var bits = new int[46];
        for (var i = 0; i < 23; i++)
        {
            bits[i] = (int)((word >> (22 - i)) & 1u);
            bits[23 + i] = bits[i];
        }

        var decoder = new CtcssDcsDecoder();
        var samples = new float[(int)(rate * 2.0)];
        for (var i = 0; i < samples.Length; i++)
        {
            var t = i / rate;
            var bitIndex = (int)Math.Floor(t * 134.4) % 46;
            var sign = bits[bitIndex] == 1 ? 1.0 : -1.0;
            samples[i] = (float)(0.3 * sign * Math.Sin(TwoPi * 134.4 * t));
        }

        for (var offset = 0; offset < samples.Length; offset += 400)
        {
            var length = Math.Min(400, samples.Length - offset);
            decoder.Process(samples.AsSpan(offset, length), rate);
        }

        Assert.Equal("023", decoder.DetectedDcsCode);
        Assert.False(decoder.HasTone);
    }

    [Fact]
    public void Demodulator_NfmExposesSubAudioForToneDecoding()
    {
        const double sampleRate = 2_048_000.0;
        var demodulator = new Demodulator(sampleRate, DemodMode.NFM, 12_500, 16384);
        var bytes = new byte[32768];
        var audioL = new float[8192];
        var audioR = new float[8192];
        var phase = 0.0;
        for (var block = 0; block < 4; block++)
        {
            for (var n = 0; n < 16384; n++)
            {
                var t = (block * 16384 + n) / sampleRate;
                var deviation = 500.0 * Math.Sin(TwoPi * 100.0 * t);
                phase += TwoPi * deviation / sampleRate;
                var i = 127.5 + 90.0 * Math.Cos(phase);
                var q = 127.5 + 90.0 * Math.Sin(phase);
                bytes[n * 2] = (byte)Math.Clamp((int)Math.Round(i), 0, 255);
                bytes[n * 2 + 1] = (byte)Math.Clamp((int)Math.Round(q), 0, 255);
            }

            var frames = demodulator.Process(bytes, 0, audioL, audioR, out _, out _);
            Assert.True(frames > 0);
            Assert.True(demodulator.SubAudioCount > 0);
            Assert.Equal(32000.0, demodulator.SubAudioSampleRate, 1);
        }

        var am = new Demodulator(sampleRate, DemodMode.AM, 10_000, 16384);
        for (var n = 0; n < 16384; n++)
        {
            bytes[n * 2] = 190;
            bytes[n * 2 + 1] = 127;
        }

        am.Process(bytes, 0, audioL, audioR, out _, out _);
        Assert.Equal(0, am.SubAudioCount);
    }

    [Fact]
    public void RepeaterShiftPolicy_ComputesAndFormatsOffsets()
    {
        Assert.True(RepeaterShiftPolicy.TryParseMode("+", out var plus));
        Assert.Equal(RepeaterShiftMode.Plus, plus);
        Assert.True(RepeaterShiftPolicy.TryParseMode("minus", out var minus));
        Assert.Equal(RepeaterShiftMode.Minus, minus);
        Assert.Equal(RepeaterShiftPolicy.DefaultOffsetHz, RepeaterShiftPolicy.NormalizeOffsetHz(double.NaN));
        Assert.Equal(RepeaterShiftPolicy.MinOffsetHz, RepeaterShiftPolicy.NormalizeOffsetHz(1));
        Assert.Equal(27_781_250 + 600_000, RepeaterShiftPolicy.ShiftedFrequency(27_781_250, RepeaterShiftMode.Plus, 600_000));
        Assert.Equal(27_781_250 - 600_000, RepeaterShiftPolicy.ShiftedFrequency(27_781_250, RepeaterShiftMode.Minus, 600_000));
        Assert.Equal(27_781_250, RepeaterShiftPolicy.ShiftedFrequency(27_781_250, RepeaterShiftMode.Simplex, 600_000));
        Assert.Equal("Simplex · TX = RX", RepeaterShiftPolicy.FormatSummary(RepeaterShiftMode.Simplex, 600_000, 27_781_250));
        var summary = RepeaterShiftPolicy.FormatSummary(RepeaterShiftMode.Plus, 600_000, 27_781_250);
        Assert.Contains("+ 600 kHz", summary);
        Assert.Contains("28.381250 MHz", summary);
    }

    [Fact]
    public void SpectrumMarkerPolicy_FormatsMarkersDeltaAndBandwidth()
    {
        Assert.Equal("27.781250 MHz", SpectrumMarkerPolicy.FormatFrequency(27_781_250));
        Assert.Equal("Δ +12.500 kHz", SpectrumMarkerPolicy.FormatDelta(27_781_250, 27_793_750));
        Assert.Equal("Δ −1.500000 MHz", SpectrumMarkerPolicy.FormatDelta(29_000_000, 27_500_000));
        Assert.Equal("Δ +500.0 Hz", SpectrumMarkerPolicy.FormatDelta(1000, 1500));
        Assert.Equal("10.000 kHz", SpectrumMarkerPolicy.FormatBandwidth(10_000));
        var edges = SpectrumMarkerPolicy.BandwidthEdges(27_781_250, 10_000);
        Assert.Equal(27_776_250, edges.LowHz);
        Assert.Equal(27_786_250, edges.HighHz);
        var marker = SpectrumMarkerPolicy.FormatBandwidthMarker(27_781_250, 10_000);
        Assert.Contains("BW 10.000 kHz", marker);
        Assert.Contains("27.776250 MHz", marker);
        Assert.Equal("Markers: none", SpectrumMarkerPolicy.FormatMarkerSummary(null, null));
        Assert.Equal("A 27.781250 MHz", SpectrumMarkerPolicy.FormatMarkerSummary(27_781_250, null));
        Assert.Equal("B 28.000000 MHz", SpectrumMarkerPolicy.FormatMarkerSummary(null, 28_000_000));
        var both = SpectrumMarkerPolicy.FormatMarkerSummary(27_781_250, 27_793_750);
        Assert.Contains("A 27.781250 MHz", both);
        Assert.Contains("B 27.793750 MHz", both);
        Assert.Contains("Δ +12.500 kHz", both);
    }

    [Fact]
    public void WaterfallColorMap_SerializesParsesAndBuildsPalette()
    {
        Assert.Equal(6, WaterfallColorMap.DefaultStops.Length);
        var serialized = WaterfallColorMap.Serialize(WaterfallColorMap.DefaultStops);
        Assert.True(WaterfallColorMap.IsValid(serialized));
        Assert.True(WaterfallColorMap.TryParse(serialized, out var parsed));
        Assert.Equal(6, parsed.Count);
        Assert.Equal(0.0, parsed[0].Position);
        Assert.Equal(1.0, parsed[^1].Position);
        Assert.Equal(WaterfallColorMap.DefaultStops[0].R, parsed[0].R);
        Assert.False(WaterfallColorMap.TryParse("bad", out _));
        Assert.False(WaterfallColorMap.TryParse("0:#GGGGGG;1:#FFFFFF", out _));
        Assert.False(WaterfallColorMap.TryParse("0:#000000", out _));

        var stops = new[]
        {
            new WaterfallColorStop(0.0, 10, 20, 30),
            new WaterfallColorStop(1.0, 200, 210, 220),
        };
        var palette = WaterfallColorMap.BuildBgra(stops, 0, 1, 0, 1);
        Assert.Equal(256 * 4, palette.Length);
        Assert.Equal(30, palette[0]);
        Assert.Equal(20, palette[1]);
        Assert.Equal(10, palette[2]);
        Assert.Equal(255, palette[3]);
        Assert.Equal(220, palette[255 * 4]);
        Assert.Equal(210, palette[255 * 4 + 1]);
        Assert.Equal(200, palette[255 * 4 + 2]);
        var shifted = WaterfallColorMap.BuildBgra(stops, 120, 1, 0, 1);
        Assert.NotEqual(palette[255 * 4], shifted[255 * 4]);
        var normalized = WaterfallColorMap.Normalize(new[]
        {
            new WaterfallColorStop(2.0, 1, 2, 3),
            new WaterfallColorStop(-1.0, 4, 5, 6),
            new WaterfallColorStop(0.5, 7, 8, 9),
        });
        Assert.Equal(3, normalized.Count);
        Assert.Equal(0.0, normalized[0].Position);
        Assert.Equal(1.0, normalized[^1].Position);
    }

    [Fact]
    public void ScanHistoryLog_FormatsRowsAndPath()
    {
        var timestamp = new DateTimeOffset(2026, 2, 3, 4, 5, 6, TimeSpan.Zero);
        var row = new ScanHistoryRow(timestamp, 145_500_000, "NFM", -42.3, "Band", "Signal");
        var line = ScanHistoryLog.FormatRow(row);
        Assert.Equal("2026-02-03 04:05:06,145.500000,NFM,-42.3,Band,Signal", line);
        Assert.Equal("Timestamp,FrequencyMHz,Mode,SignalDbfs,Source,Kind", ScanHistoryLog.Header);
        Assert.Equal(6, line.Split(',').Length);
        Assert.Equal(@"C:\Users\test\Documents\Logs\scan-history-20260203-040506.csv",
            ScanHistoryLog.CreateDefaultPath(@"C:\Users\test\Documents", timestamp));
    }

    [Fact]
    public void ScheduledActionPolicy_ValidatesSerializesAndDescribes()
    {
        Assert.True(ScheduledActionPolicy.TryValidate("07:30", ScheduledActionType.StartRecording, "", out var start, out _));
        Assert.Equal("07:30", start.Time);
        Assert.True(ScheduledActionPolicy.TryValidate("18:00", ScheduledActionType.TuneFrequency, "27.78125", out var tune, out _));
        Assert.Equal("27.78125", tune.Parameter);
        Assert.True(ScheduledActionPolicy.TryValidate("18:05", ScheduledActionType.TuneFrequency, "145.5 MHz", out var tune2, out _));
        Assert.Equal("145.5", tune2.Parameter);
        Assert.False(ScheduledActionPolicy.TryValidate("25:00", ScheduledActionType.StartReceiver, "", out _, out var error));
        Assert.Contains("24-hour", error);
        Assert.False(ScheduledActionPolicy.TryValidate("07:00", ScheduledActionType.TuneFrequency, "abc", out _, out _));

        var text = ScheduledActionPolicy.Serialize(new[] { start, tune2, start });
        Assert.Equal("07:30|StartRecording|;18:05|TuneFrequency|145.5", text);
        var parsed = ScheduledActionPolicy.Parse(text + ";bad;07:00|Bogus|x");
        Assert.Equal(2, parsed.Count);
        Assert.Equal("07:30 · Start recording", ScheduledActionPolicy.FormatDescription(parsed[0]));
        Assert.Contains("Tune to 145.500000 MHz", ScheduledActionPolicy.FormatDescription(parsed[1]));
        var now = new DateTime(2026, 2, 3, 7, 30, 15);
        Assert.True(ScheduledActionPolicy.IsDue(start, now));
        Assert.False(ScheduledActionPolicy.IsDue(start, now.AddMinutes(1)));
        Assert.Equal("20260203|07:30|StartRecording|", ScheduledActionPolicy.DueKey(start, now));
    }

    [Fact]
    public void ProfileStore_ListsImportsExportsAndDeletesInDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), $"aethersdr-profiles-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var sourceDir = Path.Combine(root, "source");
            Directory.CreateDirectory(sourceDir);
            var source = Path.Combine(sourceDir, "portable.json");
            var settings = new AppSettings { VfoFrequencyHz = 145_500_000, Mode = DemodMode.NFM, SquelchMode = SquelchMode.Ctcss, CtcssToneHz = 100 };
            SettingsStore.Save(settings, source);

            var imported = ProfileStore.Import(source, "Home", Path.Combine(root, "profiles"));
            Assert.True(File.Exists(imported));
            Assert.Equal("Home", ProfileStore.DisplayName(imported));
            Assert.Equal(new[] { "Home" }, ProfileStore.ListProfiles(Path.Combine(root, "profiles")));
            var loaded = ProfileStore.Load(imported);
            Assert.Equal(145_500_000, loaded.VfoFrequencyHz);
            Assert.Equal(SquelchMode.Ctcss, loaded.SquelchMode);
            Assert.Equal(100, loaded.CtcssToneHz);

            var exported = Path.Combine(root, "exported", "copy.json");
            ProfileStore.Export(imported, exported);
            Assert.True(File.Exists(exported));
            Assert.Equal(145_500_000, ProfileStore.Load(exported).VfoFrequencyHz);

            Assert.True(ProfileStore.Delete(imported));
            Assert.False(File.Exists(imported));
            Assert.Empty(ProfileStore.ListProfiles(Path.Combine(root, "profiles")));
            Assert.Equal(Path.Combine(root, "source", "portable.json"), ProfileStore.ResolvePath(source));
            Assert.Equal("My Profile", ProfileStore.DisplayName(ProfileStore.ResolvePath("My Profile")));
            var startup = new AppSettings { StartupProfile = source };
            Assert.Equal(Path.GetFullPath(source), ProfileStore.ResolveStartupProfilePath(startup));
            Assert.Null(ProfileStore.ResolveStartupProfilePath(new AppSettings { StartupProfile = "missing-profile-name" }));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    [Fact]
    public void IniSettings_RoundTripsRemainingBatchSettings()
    {
        var customMap = WaterfallColorMap.Serialize(WaterfallColorMap.DefaultStops);
        var settings = new AppSettings
        {
            SquelchMode = SquelchMode.Dcs,
            CtcssToneHz = 123.0,
            DcsCode = "025",
            RepeaterShift = RepeaterShiftMode.Minus,
            RepeaterOffsetHz = 5_000_000,
            BandwidthMarkersEnabled = false,
            MarkerAFrequencyHz = 27_781_250,
            MarkerBFrequencyHz = 27_793_750,
            WaterfallCustomMap = customMap,
            ScanHistoryLogEnabled = true,
            ScheduledActions = "07:30|StartRecording|;18:05|TuneFrequency|145.5",
            StartupProfile = "Home",
            ControlApiEnabled = true,
            ControlApiPort = 7357,
            TciEnabled = true,
            TciPort = 50002,
            CatEnabled = true,
            CatPort = 4533,
        };

        var ini = IniSettings.Write(settings);
        var loaded = IniSettings.Parse(ini);
        Assert.Equal(SquelchMode.Dcs, loaded.SquelchMode);
        Assert.Equal(123.0, loaded.CtcssToneHz);
        Assert.Equal("025", loaded.DcsCode);
        Assert.Equal(RepeaterShiftMode.Minus, loaded.RepeaterShift);
        Assert.Equal(5_000_000, loaded.RepeaterOffsetHz);
        Assert.False(loaded.BandwidthMarkersEnabled);
        Assert.Equal(27_781_250, loaded.MarkerAFrequencyHz);
        Assert.Equal(27_793_750, loaded.MarkerBFrequencyHz);
        Assert.Equal(customMap, loaded.WaterfallCustomMap);
        Assert.True(loaded.ScanHistoryLogEnabled);
        Assert.Equal(settings.ScheduledActions, loaded.ScheduledActions);
        Assert.Equal("Home", loaded.StartupProfile);
        Assert.True(loaded.ControlApiEnabled);
        Assert.Equal(7357, loaded.ControlApiPort);
        Assert.True(loaded.TciEnabled);
        Assert.Equal(50002, loaded.TciPort);
        Assert.True(loaded.CatEnabled);
        Assert.Equal(4533, loaded.CatPort);
        Assert.Contains("[Control]", ini);
        Assert.Contains("SquelchMode=Dcs", ini);
        Assert.Contains("RepeaterShift=Minus", ini);
        Assert.Contains("BandwidthMarkersEnabled=false", ini);
    }

    [Fact]
    public void WebSocketProtocol_HandshakeAndFrameRoundTrip()
    {
        Assert.Equal("s3pPLMBiTxaQ9kYGzzhZRbK+xOo=", WebSocketProtocol.ComputeAcceptKey("dGhlIHNhbXBsZSBub25jZQ=="));
        var request = "GET /ws HTTP/1.1\r\nHost: localhost\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n\r\n";
        Assert.True(WebSocketProtocol.TryParseHandshake(request, out var key, out var path, out var isWebSocket));
        Assert.True(isWebSocket);
        Assert.Equal("/ws", path);
        Assert.Equal("dGhlIHNhbXBsZSBub25jZQ==", key);

        var masked = WebSocketProtocol.BuildTextFrame("hello", masked: true, maskKey: new byte[] { 1, 2, 3, 4 });
        Assert.True(WebSocketProtocol.TryParseFrame(masked, out var frame, out var consumed));
        Assert.True(frame.Fin);
        Assert.Equal(0x1, frame.Opcode);
        Assert.True(frame.Masked);
        Assert.Equal("hello", Encoding.UTF8.GetString(frame.Payload));
        Assert.Equal(masked.Length, consumed);

        var payload = new byte[300];
        Array.Fill(payload, (byte)'x');
        var longFrame = WebSocketProtocol.BuildFrame(0x2, payload);
        Assert.True(WebSocketProtocol.TryParseFrame(longFrame, out var parsedLong, out var longConsumed));
        Assert.Equal(300, parsedLong.Payload.Length);
        Assert.Equal(longFrame.Length, longConsumed);
        Assert.False(WebSocketProtocol.TryParseFrame(new byte[] { 0x81 }, out _, out _));
    }

    [Fact]
    public void ControlProtocol_ExecutesCommands()
    {
        var handler = new FakeControlHandler();
        var response = ControlProtocol.Execute("{\"command\":\"ping\"}", handler, out var ok);
        Assert.True(ok);
        using (var doc = JsonDocument.Parse(response))
        {
            Assert.True(doc.RootElement.GetProperty("ok").GetBoolean());
            Assert.Equal("pong", doc.RootElement.GetProperty("result").GetString());
        }

        response = ControlProtocol.Execute("{\"command\":\"set_frequency\",\"frequencyMHz\":145.5}", handler, out ok);
        Assert.True(ok);
        Assert.Equal(145_500_000, handler.State.FrequencyHz);
        using (var doc = JsonDocument.Parse(response))
        {
            Assert.Equal(145_500_000, doc.RootElement.GetProperty("state").GetProperty("frequencyHz").GetDouble());
        }

        Assert.Contains("\"ok\":true", ControlProtocol.Execute("{\"command\":\"set_mode\",\"mode\":\"NFM\",\"bandwidthHz\":12500}", handler, out ok));
        Assert.Equal(DemodMode.NFM, handler.LastMode);
        Assert.Equal(12500, handler.LastBandwidth);
        Assert.Contains("\"ok\":true", ControlProtocol.Execute("{\"command\":\"set_volume\",\"volume\":40}", handler, out ok));
        Assert.Equal(0.4, handler.State.Volume, 3);
        Assert.Contains("\"ok\":true", ControlProtocol.Execute("{\"command\":\"set_mute\",\"muted\":true}", handler, out ok));
        Assert.True(handler.State.Muted);
        Assert.Contains("\"ok\":true", ControlProtocol.Execute("{\"command\":\"set_squelch\",\"squelchDb\":-70}", handler, out ok));
        Assert.Equal(-70, handler.State.SquelchDb);
        Assert.Contains("\"ok\":true", ControlProtocol.Execute("{\"command\":\"set_squelch_mode\",\"mode\":\"CTCSS\",\"ctcssHz\":100}", handler, out ok));
        Assert.Equal(SquelchMode.Ctcss, handler.LastSquelchMode);
        Assert.Equal(100, handler.LastCtcss);
        Assert.Contains("\"ok\":true", ControlProtocol.Execute("{\"command\":\"set_repeater\",\"shift\":\"+\",\"offsetKhz\":600}", handler, out ok));
        Assert.Equal(RepeaterShiftMode.Plus, handler.LastRepeaterMode);
        Assert.Equal(600_000, handler.LastRepeaterOffset);
        Assert.Contains("\"ok\":true", ControlProtocol.Execute("{\"command\":\"stop\"}", handler, out ok));
        Assert.False(handler.State.Running);
        Assert.Contains("\"ok\":true", ControlProtocol.Execute("{\"command\":\"start\"}", handler, out ok));
        Assert.True(handler.State.Running);
        Assert.Contains("\"ok\":true", ControlProtocol.Execute("{\"command\":\"get_state\"}", handler, out ok));
        Assert.DoesNotContain("\"ok\":true", ControlProtocol.Execute("{\"command\":\"bogus\"}", handler, out ok));
        Assert.False(ok);
        Assert.DoesNotContain("\"ok\":true", ControlProtocol.Execute("not json", handler, out ok));
        Assert.False(ok);
    }

    [Fact]
    public void TciProtocol_ProcessesCommandsAndFormatsState()
    {
        var handler = new FakeControlHandler();
        var initial = TciProtocol.BuildInitialState(handler.GetState());
        Assert.StartsWith("ready;", initial);
        Assert.Contains("vfo:0,0,27781250;", initial);
        Assert.Contains("modulation:0,NFM;", initial);
        Assert.Contains("trx:0,true;", initial);

        var result = TciProtocol.Process("vfo:0,0,145500000;modulation:0,AM;volume:0,50;squelch:0,-70;", handler);
        Assert.True(result.StateChanged, $"changed={result.StateChanged} count={result.Responses.Count} freq={handler.State.FrequencyHz}");
        Assert.Contains("vfo:0,0,145500000;", result.Responses);
        Assert.Contains("modulation:0,AM;", result.Responses);
        Assert.Contains("volume:0,50;", result.Responses);
        Assert.Contains("squelch:0,-70;", result.Responses);
        Assert.Equal(145_500_000, handler.State.FrequencyHz);
        Assert.Equal(DemodMode.AM, handler.LastMode);
        Assert.Equal(0.5, handler.State.Volume, 3);
        Assert.Equal(-70, handler.State.SquelchDb);

        result = TciProtocol.Process("rx_filter_band:0,300,2700;", handler);
        Assert.True(result.StateChanged);
        Assert.Equal(DemodMode.AM, handler.LastMode);
        Assert.Equal(2400, handler.LastBandwidth);

        result = TciProtocol.Process("stop;", handler);
        Assert.Contains("trx:0,false;", result.Responses);
        Assert.False(handler.State.Running);
        result = TciProtocol.Process("trx:0,true;", handler);
        Assert.Contains("trx:0,true;", result.Responses);
        Assert.True(handler.State.Running);
        result = TciProtocol.Process("ready;", handler);
        Assert.Contains("ready;", result.Responses);
        Assert.True(TciProtocol.TryParseMode("DIGU", out var usb));
        Assert.Equal(DemodMode.USB, usb);
        Assert.Equal("CW", TciProtocol.MapMode(DemodMode.CW));
    }

    [Fact]
    public void CatProtocol_ProcessesRigctlCommands()
    {
        var handler = new FakeControlHandler();
        Assert.Equal("27781250", CatProtocol.ProcessLine("f", handler, out _));
        Assert.Equal("RPRT 0", CatProtocol.ProcessLine("F 145500000", handler, out _));
        Assert.Equal(145_500_000, handler.State.FrequencyHz);
        Assert.Equal("FM 12500", CatProtocol.ProcessLine("m", handler, out _));
        Assert.Equal("RPRT 0", CatProtocol.ProcessLine("M USB 2400", handler, out _));
        Assert.Equal(DemodMode.USB, handler.LastMode);
        Assert.Equal(2400, handler.LastBandwidth);
        Assert.Equal("USB 2400", CatProtocol.ProcessLine("m", handler, out _));
        Assert.Equal("VFOA", CatProtocol.ProcessLine("v", handler, out _));
        Assert.Equal("RPRT 0", CatProtocol.ProcessLine("V VFOA", handler, out _));
        Assert.Equal("0", CatProtocol.ProcessLine("t", handler, out _));
        Assert.Equal("RPRT 0", CatProtocol.ProcessLine("T 0", handler, out _));
        Assert.Equal("RPRT 0", CatProtocol.ProcessLine("L AF 0.25", handler, out _));
        Assert.Equal(0.25, handler.State.Volume, 3);
        Assert.Equal("RPRT 0", CatProtocol.ProcessLine("L SQL -60", handler, out _));
        Assert.Equal(-60, handler.State.SquelchDb);
        Assert.Equal("RPRT 0", CatProtocol.ProcessLine("L AF 75", handler, out _));
        Assert.Equal(0.75, handler.State.Volume, 3);
        Assert.Equal("RPRT -1", CatProtocol.ProcessLine("M BOGUS 2400", handler, out _));
        Assert.Equal("RPRT -1", CatProtocol.ProcessLine("F abc", handler, out _));
        Assert.Contains("145500000", CatProtocol.ProcessLine("\\dump_state", handler, out _));
        Assert.Equal("VFOA", CatProtocol.ProcessLine("\\get_vfo", handler, out _));
        Assert.Equal("CHKVFO 1", CatProtocol.ProcessLine("\\chk_vfo", handler, out _));
        var quit = CatProtocol.ProcessLine("q", handler, out var close);
        Assert.True(close);
        Assert.Equal(string.Empty, quit);
    }

    [Fact]
    public async Task ControlServers_HandleTcpWebSocketTciAndCat()
    {
        var handler = new FakeControlHandler();
        var apiPort = GetFreePort();
        var wsPort = GetFreePort();
        var tciPort = GetFreePort();
        var catPort = GetFreePort();
        using var apiServer = new ControlApiServer(handler, apiPort);
        using var wsServer = new ControlApiServer(handler, wsPort);
        using var tciServer = new TciServer(handler, tciPort);
        using var catServer = new CatServer(handler, catPort);
        apiServer.Start();
        wsServer.Start();
        tciServer.Start();
        catServer.Start();
        Assert.True(apiServer.IsRunning);
        Assert.True(tciServer.IsRunning);
        Assert.True(catServer.IsRunning);

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, apiPort).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteLineAsync(stream, "{\"command\":\"set_frequency\",\"frequencyHz\":145500000}");
            var line = await ReadLineAsync(stream);
            using var doc = JsonDocument.Parse(line);
            Assert.True(doc.RootElement.GetProperty("ok").GetBoolean());
            Assert.Equal(145_500_000, doc.RootElement.GetProperty("state").GetProperty("frequencyHz").GetDouble());
            await WriteLineAsync(stream, "{\"command\":\"get_state\"}");
            var stateLine = await ReadLineAsync(stream);
            Assert.Contains("145500000", stateLine);
        }

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, wsPort).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteRawAsync(stream, "GET /ws HTTP/1.1\r\nHost: localhost\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n\r\n");
            var headers = await ReadHeadersAsync(stream);
            Assert.Contains("101 Switching Protocols", headers);
            Assert.Contains(WebSocketProtocol.ComputeAcceptKey("dGhlIHNhbXBsZSBub25jZQ=="), headers);
            var initial = await ReadWebSocketTextAsync(stream);
            Assert.Contains("\"event\":\"state\"", initial);
            await WriteRawAsync(stream, WebSocketProtocol.BuildTextFrame("{\"command\":\"set_mode\",\"mode\":\"AM\"}", masked: true));
            var response = await ReadWebSocketTextAsync(stream);
            using var doc = JsonDocument.Parse(response);
            Assert.True(doc.RootElement.GetProperty("ok").GetBoolean());
            Assert.Equal("AM", doc.RootElement.GetProperty("state").GetProperty("mode").GetString());
        }

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, tciPort).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteRawAsync(stream, "GET / HTTP/1.1\r\nHost: localhost\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n\r\n");
            var headers = await ReadHeadersAsync(stream);
            Assert.Contains("101 Switching Protocols", headers);
            var initial = await ReadWebSocketTextAsync(stream);
            Assert.Contains("ready;", initial);
            Assert.Contains("vfo:0,0,", initial);
            await WriteRawAsync(stream, WebSocketProtocol.BuildTextFrame("vfo:0,0,145500000;", masked: true));
            var response = await ReadWebSocketTextAsync(stream);
            Assert.Contains("vfo:0,0,145500000;", response);
            Assert.Equal(145_500_000, handler.State.FrequencyHz);
        }

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, catPort).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteLineAsync(stream, "f");
            Assert.Equal("145500000", await ReadLineAsync(stream));
            await WriteLineAsync(stream, "M NFM 12500");
            Assert.Equal("RPRT 0", await ReadLineAsync(stream));
            await WriteLineAsync(stream, "m");
            Assert.Equal("FM 12500", await ReadLineAsync(stream));
            await WriteLineAsync(stream, "q");
        }

        var hostHandler = new FakeControlHandler();
        var host = new ControlServerHost();
        var hostApiPort = GetFreePort();
        var hostTciPort = GetFreePort();
        var hostCatPort = GetFreePort();
        host.Configure(hostHandler, new ControlServerOptions(true, hostApiPort, true, hostTciPort, true, hostCatPort));
        Assert.True(host.ApiRunning);
        Assert.True(host.TciRunning);
        Assert.True(host.CatRunning);
        host.Stop();
        Assert.False(host.ApiRunning);
        Assert.False(host.TciRunning);
        Assert.False(host.CatRunning);
        host.Dispose();
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static async Task WriteLineAsync(Stream stream, string line)
    {
        var bytes = Encoding.UTF8.GetBytes(line + "\n");
        await stream.WriteAsync(bytes);
        await stream.FlushAsync();
    }

    private static async Task WriteRawAsync(Stream stream, string text) =>
        await WriteRawAsync(stream, Encoding.UTF8.GetBytes(text));

    private static async Task WriteRawAsync(Stream stream, byte[] bytes)
    {
        await stream.WriteAsync(bytes);
        await stream.FlushAsync();
    }

    private static async Task<string> ReadLineAsync(Stream stream)
    {
        var bytes = new List<byte>();
        var one = new byte[1];
        while (true)
        {
            var read = await stream.ReadAsync(one).AsTask().WaitAsync(TimeSpan.FromSeconds(3));
            if (read <= 0) break;
            if (one[0] == (byte)'\n') break;
            bytes.Add(one[0]);
        }

        if (bytes.Count > 0 && bytes[^1] == (byte)'\r') bytes.RemoveAt(bytes.Count - 1);
        return Encoding.UTF8.GetString(bytes.ToArray());
    }

    private static async Task<string> ReadHeadersAsync(Stream stream)
    {
        var builder = new StringBuilder();
        var one = new byte[1];
        while (!builder.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
        {
            var read = await stream.ReadAsync(one).AsTask().WaitAsync(TimeSpan.FromSeconds(3));
            if (read <= 0) break;
            builder.Append((char)one[0]);
        }

        return builder.ToString();
    }

    private static async Task<byte[]> ReadExactAsync(Stream stream, int count)
    {
        var buffer = new byte[count];
        var offset = 0;
        while (offset < count)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset, count - offset)).AsTask().WaitAsync(TimeSpan.FromSeconds(3));
            if (read <= 0) throw new IOException("Unexpected end of stream");
            offset += read;
        }

        return buffer;
    }

    private static async Task<string> ReadWebSocketTextAsync(Stream stream)
    {
        var header = await ReadExactAsync(stream, 2);
        var opcode = header[0] & 0x0F;
        long length = header[1] & 0x7F;
        if (length == 126)
        {
            var ext = await ReadExactAsync(stream, 2);
            length = (ext[0] << 8) | ext[1];
        }
        else if (length == 127)
        {
            var ext = await ReadExactAsync(stream, 8);
            length = 0;
            for (var i = 0; i < 8; i++) length = (length << 8) | ext[i];
        }

        var payload = await ReadExactAsync(stream, (int)length);
        Assert.Equal(0x1, opcode);
        return Encoding.UTF8.GetString(payload);
    }

    [Fact]
    public void WebSocketProtocol_ValidatesOriginAndToken()
    {
        Assert.True(WebSocketProtocol.IsOriginAllowed(null));
        Assert.True(WebSocketProtocol.IsOriginAllowed("http://localhost:3000"));
        Assert.True(WebSocketProtocol.IsOriginAllowed("http://127.0.0.1:7356"));
        Assert.True(WebSocketProtocol.IsOriginAllowed("http://[::1]:5000"));
        Assert.True(WebSocketProtocol.IsOriginAllowed("https://localhost"));
        Assert.False(WebSocketProtocol.IsOriginAllowed("https://example.com"));
        Assert.False(WebSocketProtocol.IsOriginAllowed("http://localhost.example.com"));
        Assert.False(WebSocketProtocol.IsOriginAllowed("null"));
        Assert.False(WebSocketProtocol.IsOriginAllowed("file:///C:/index.html"));
        Assert.Equal("/ws", WebSocketProtocol.GetPath("/ws?token=abc"));
        Assert.Equal("/", WebSocketProtocol.GetPath(string.Empty));
        Assert.Equal("abc", WebSocketProtocol.GetQueryParameter("/ws?token=abc", "token"));

        var request = "GET /ws?token=abc HTTP/1.1\r\nHost: localhost\r\nOrigin: http://localhost:3000\r\n" +
                      "Authorization: Bearer secret\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n" +
                      "Sec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n\r\n";
        Assert.Equal("http://localhost:3000", WebSocketProtocol.GetHeader(request, "Origin"));
        Assert.True(WebSocketProtocol.IsTokenAuthorized(request, "/ws?token=abc", "secret"));
        Assert.False(WebSocketProtocol.IsTokenAuthorized("GET /ws HTTP/1.1\r\nOrigin: http://localhost\r\n\r\n", "/ws?token=wrong", "secret"));
        Assert.True(WebSocketProtocol.IsTokenAuthorized("GET /ws?token=secret HTTP/1.1\r\n\r\n", "/ws?token=secret", "secret"));
        Assert.True(WebSocketProtocol.IsTokenAuthorized("GET /ws HTTP/1.1\r\nX-Aether-Token: secret\r\n\r\n", "/ws", "secret"));
        Assert.True(WebSocketProtocol.IsTokenAuthorized("GET /ws HTTP/1.1\r\n\r\n", "/ws", null));
        Assert.False(WebSocketProtocol.IsTokenAuthorized("GET /ws HTTP/1.1\r\n\r\n", "/ws", "secret"));
        Assert.True(WebSocketProtocol.TokensMatch("secret", "secret"));
        Assert.False(WebSocketProtocol.TokensMatch("secret", "Secret"));
        Assert.Equal("abc", ControlProtocol.GetRequestToken("{\"command\":\"ping\",\"token\":\"abc\"}"));
        Assert.Null(ControlProtocol.GetRequestToken("not json"));
    }

    [Fact]
    public async Task ControlServers_EnforceOriginAndToken()
    {
        var handler = new FakeControlHandler();
        var apiPort = GetFreePort();
        var tciPort = GetFreePort();
        using var apiServer = new ControlApiServer(handler, apiPort, "api-secret");
        using var tciServer = new TciServer(handler, tciPort, "tci-secret");
        apiServer.Start();
        tciServer.Start();

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, apiPort).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteRawAsync(stream, "GET /api/state HTTP/1.1\r\nHost: localhost\r\n\r\n");
            Assert.Contains("401 Unauthorized", await ReadHeadersAsync(stream));
        }

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, apiPort).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteRawAsync(stream, "GET /api/state HTTP/1.1\r\nHost: localhost\r\nOrigin: https://evil.example\r\nAuthorization: Bearer api-secret\r\n\r\n");
            Assert.Contains("403 Forbidden", await ReadHeadersAsync(stream));
        }

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, apiPort).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteRawAsync(stream, "GET /api/state?token=api-secret HTTP/1.1\r\nHost: localhost\r\nOrigin: http://127.0.0.1:3000\r\n\r\n");
            var headers = await ReadHeadersAsync(stream);
            Assert.Contains("200 OK", headers);
        }

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, apiPort).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteLineAsync(stream, "{\"command\":\"ping\"}");
            var unauthorized = await ReadLineAsync(stream);
            Assert.Contains("\"ok\":false", unauthorized);
            Assert.Contains("Unauthorized", unauthorized);
            await WriteLineAsync(stream, "{\"command\":\"ping\",\"token\":\"wrong\"}");
            Assert.Contains("Unauthorized", await ReadLineAsync(stream));
            await WriteLineAsync(stream, "{\"command\":\"ping\",\"token\":\"api-secret\"}");
            Assert.Contains("\"ok\":true", await ReadLineAsync(stream));
        }

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, apiPort).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteRawAsync(stream, "GET /ws?token=api-secret HTTP/1.1\r\nHost: localhost\r\nOrigin: https://evil.example\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n\r\n");
            Assert.Contains("403 Forbidden", await ReadHeadersAsync(stream));
        }

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, apiPort).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteRawAsync(stream, "GET /ws?token=api-secret HTTP/1.1\r\nHost: localhost\r\nOrigin: http://localhost:3000\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n\r\n");
            Assert.Contains("101 Switching Protocols", await ReadHeadersAsync(stream));
            Assert.Contains("\"event\":\"state\"", await ReadWebSocketTextAsync(stream));
            await WriteRawAsync(stream, WebSocketProtocol.BuildTextFrame("{\"command\":\"ping\"}", masked: true));
            Assert.Contains("\"result\":\"pong\"", await ReadWebSocketTextAsync(stream));
        }

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, tciPort).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteRawAsync(stream, "GET / HTTP/1.1\r\nHost: localhost\r\nOrigin: https://evil.example\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n\r\n");
            Assert.Contains("403 Forbidden", await ReadHeadersAsync(stream));
        }

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, tciPort).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteRawAsync(stream, "GET /?token=tci-secret HTTP/1.1\r\nHost: localhost\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n\r\n");
            Assert.Contains("101 Switching Protocols", await ReadHeadersAsync(stream));
            Assert.Contains("ready;", await ReadWebSocketTextAsync(stream));
        }

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, tciPort).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteRawAsync(stream, "auth:wrong;");
            Assert.Equal("error:unauthorized;", await ReadLineAsync(stream));
        }

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, tciPort).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteRawAsync(stream, "auth:tci-secret;");
            Assert.Contains("ready;", await ReadLineAsync(stream));
            await WriteRawAsync(stream, "vfo:0,0,145500000;");
            Assert.Contains("vfo:0,0,145500000;", await ReadLineAsync(stream));
            Assert.Equal(145_500_000, handler.State.FrequencyHz);
        }
    }

    [Fact]
    public async Task ControlServerHost_RollsBackFailedApplyAndKeepsUnaffectedServers()
    {
        using var busy = new TcpListener(IPAddress.Loopback, 0);
        busy.Start();
        var busyPort = ((IPEndPoint)busy.LocalEndpoint).Port;
        var apiPort = GetFreePort();
        while (apiPort == busyPort) apiPort = GetFreePort();
        var tciPort = GetFreePort();
        while (tciPort == busyPort || tciPort == apiPort) tciPort = GetFreePort();

        var handler = new FakeControlHandler();
        using var host = new ControlServerHost();
        host.Configure(handler, new ControlServerOptions(true, apiPort, true, tciPort, false, 4532));
        Assert.True(host.ApiRunning);
        Assert.True(host.TciRunning);

        var ex = Assert.Throws<InvalidOperationException>(() =>
            host.Configure(handler, new ControlServerOptions(true, apiPort, true, busyPort, false, 4532)));
        Assert.Contains("Previous configuration restored", ex.Message);
        Assert.True(host.ApiRunning);
        Assert.True(host.TciRunning);
        Assert.NotNull(host.ActiveOptions);
        Assert.Equal(apiPort, host.ActiveOptions!.ApiPort);
        Assert.Equal(tciPort, host.ActiveOptions.TciPort);

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, apiPort).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteLineAsync(stream, "{\"command\":\"ping\"}");
            Assert.Contains("\"ok\":true", await ReadLineAsync(stream));
        }

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, tciPort).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            Assert.Contains("ready;", await ReadLineAsync(stream));
        }

        Assert.ThrowsAny<Exception>(() =>
            host.Configure(handler, new ControlServerOptions(false, 7356, true, busyPort, false, 4532)));
        Assert.True(host.ApiRunning);
        Assert.True(host.TciRunning);
        Assert.Equal(apiPort, host.ActiveOptions!.ApiPort);
        Assert.Equal(tciPort, host.ActiveOptions.TciPort);

        host.Stop();
        Assert.False(host.ApiRunning);
        Assert.False(host.TciRunning);
        Assert.Null(host.ActiveOptions);
    }

    [Fact]
    public async Task TcpServerBase_RaisesErrorWhenClientHandlerFails()
    {
        var port = GetFreePort();
        using var server = new ThrowingServer(port);
        var error = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        server.Error += message => error.TrySetResult(message);
        server.Start();
        Assert.True(server.IsRunning);
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port).WaitAsync(TimeSpan.FromSeconds(3));
        var message = await error.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Contains("boom", message);
    }

    private sealed class ThrowingServer : TcpServerBase
    {
        public ThrowingServer(int port) : base(port)
        {
        }

        protected override Task HandleClientAsync(TcpClient client, CancellationToken ct) =>
            throw new InvalidOperationException("boom");
    }

    private sealed class FakeControlHandler : IControlHandler
    {
        public ControlState State { get; private set; } = new()
        {
            FrequencyHz = 27_781_250,
            CenterFrequencyHz = 27_781_250,
            Mode = "NFM",
            BandwidthHz = 12_500,
            Volume = 0.7,
            Muted = false,
            SquelchDb = -100,
            Running = true,
            SignalDbfs = -50,
        };

        public DemodMode LastMode { get; private set; } = DemodMode.NFM;
        public double? LastBandwidth { get; private set; }
        public SquelchMode LastSquelchMode { get; private set; } = SquelchMode.Level;
        public double LastCtcss { get; private set; } = 100;
        public RepeaterShiftMode LastRepeaterMode { get; private set; } = RepeaterShiftMode.Simplex;
        public double LastRepeaterOffset { get; private set; } = 600_000;

        public ControlState GetState() => State;

        public bool SetFrequency(double frequencyHz)
        {
            State = State with { FrequencyHz = frequencyHz };
            return true;
        }

        public bool SetMode(DemodMode mode, double? bandwidthHz)
        {
            LastMode = mode;
            LastBandwidth = bandwidthHz;
            State = State with { Mode = mode.ToString(), BandwidthHz = bandwidthHz ?? State.BandwidthHz };
            return true;
        }

        public bool SetVolume(double volume)
        {
            State = State with { Volume = volume };
            return true;
        }

        public bool SetMuted(bool muted)
        {
            State = State with { Muted = muted };
            return true;
        }

        public bool SetSquelch(double dbfs)
        {
            State = State with { SquelchDb = dbfs };
            return true;
        }

        public bool SetSquelchMode(SquelchMode mode, double ctcssHz, string? dcsCode)
        {
            LastSquelchMode = mode;
            LastCtcss = ctcssHz;
            State = State with { SquelchMode = mode.ToString(), CtcssHz = ctcssHz, DcsCode = dcsCode ?? State.DcsCode };
            return true;
        }

        public bool SetRepeaterShift(RepeaterShiftMode mode, double offsetHz)
        {
            LastRepeaterMode = mode;
            LastRepeaterOffset = offsetHz;
            State = State with { RepeaterShift = mode.ToString(), RepeaterOffsetHz = offsetHz };
            return true;
        }

        public bool StartReceiver()
        {
            State = State with { Running = true };
            return true;
        }

        public bool StopReceiver()
        {
            State = State with { Running = false };
            return true;
        }

        public bool SetPtt(bool transmit)
        {
            State = State with { Ptt = transmit };
            return true;
        }

        public bool SetRit(double offsetHz)
        {
            State = State with { RitOffsetHz = offsetHz, RitEnabled = Math.Abs(offsetHz) >= 0.5 };
            return true;
        }

        public bool SetSplit(bool enabled)
        {
            State = State with { Split = enabled };
            return true;
        }
    }
}
