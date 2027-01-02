using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using AetherSdr.Core.Control;
using AetherSdr.Core.Dsp;
using AetherSdr.Core.Engine;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Tests;

public class EnhancementBatchTests
{
    [Fact]
    public void ScheduledActionPolicy_DayModesCatchUpEnabledAndRoundTrip()
    {
        Assert.True(ScheduledActionPolicy.TryValidate(
            "07:30",
            ScheduledActionType.StartRecording,
            "",
            enabled: false,
            ScheduledDayMode.Weekdays,
            catchUpMinutes: 12,
            out var action,
            out var error));
        Assert.Equal(string.Empty, error);
        Assert.False(action.Enabled);
        Assert.Equal(ScheduledDayMode.Weekdays, action.DayMode);
        Assert.Equal(12, action.CatchUpMinutes);
        var serialized = ScheduledActionPolicy.Serialize(new[] { action });
        Assert.Equal("07:30|StartRecording||0|Weekdays|12", serialized);
        var parsed = ScheduledActionPolicy.Parse(serialized);
        Assert.Single(parsed);
        Assert.Equal(action, parsed[0]);
        Assert.Contains("Weekdays", ScheduledActionPolicy.FormatDescription(parsed[0]));
        Assert.Contains("Disabled", ScheduledActionPolicy.FormatDescription(parsed[0]));

        var weekday = new DateTime(2026, 2, 4, 7, 35, 0);
        Assert.True(ScheduledActionPolicy.TryGetDueOccurrence(action with { Enabled = true }, weekday, out var occurrence));
        Assert.Equal(new DateTime(2026, 2, 4, 7, 30, 0), occurrence);
        Assert.False(ScheduledActionPolicy.TryGetDueOccurrence(action with { Enabled = true }, weekday.AddMinutes(8), out _));
        var saturday = new DateTime(2026, 2, 7, 7, 30, 0);
        Assert.False(ScheduledActionPolicy.IsDayAllowed(action, saturday));
        Assert.False(ScheduledActionPolicy.TryGetDueOccurrence(action with { Enabled = true }, saturday, out _));
        Assert.False(ScheduledActionPolicy.TryGetDueOccurrence(action, weekday, out _));
        var weekend = action with { Enabled = true, DayMode = ScheduledDayMode.Weekends };
        Assert.True(ScheduledActionPolicy.TryGetDueOccurrence(weekend, saturday, out _));
        var next = ScheduledActionPolicy.NextOccurrence(action with { Enabled = true }, weekday.AddMinutes(1));
        Assert.Equal(new DateTime(2026, 2, 5, 7, 30, 0), next);

        Assert.False(ScheduledActionPolicy.TryValidate(
            "07:30", ScheduledActionType.StartReceiver, "", true, (ScheduledDayMode)99, 5, out _, out var dayError));
        Assert.Contains("day", dayError);

        var legacy = ScheduledActionPolicy.Parse("07:30|StartRecording|;18:05|TuneFrequency|145.5");
        Assert.Equal(2, legacy.Count);
        Assert.Equal("07:30|StartRecording|;18:05|TuneFrequency|145.5", ScheduledActionPolicy.Serialize(legacy));
        Assert.True(ScheduledActionPolicy.TryGetDueOccurrence(legacy[0], new DateTime(2026, 2, 4, 7, 33, 0), out _));
    }

    [Fact]
    public void ToneSquelchPolicy_PolarityFilterAndFormatting()
    {
        Assert.Equal(DcsPolarity.Normal, ToneSquelchPolicy.NormalizePolarity((DcsPolarity)99));
        Assert.True(ToneSquelchPolicy.TryParsePolarity("inverted", out var parsed));
        Assert.Equal(DcsPolarity.Inverted, parsed);
        Assert.False(ToneSquelchPolicy.TryParsePolarity("sideways", out _));
        Assert.Equal("Inverted", ToneSquelchPolicy.PolarityLabel(DcsPolarity.Inverted));
        Assert.True(ToneSquelchPolicy.MatchesDcs("023", "23", detectedInverted: true, DcsPolarity.Inverted));
        Assert.False(ToneSquelchPolicy.MatchesDcs("023", "23", detectedInverted: false, DcsPolarity.Inverted));
        Assert.False(ToneSquelchPolicy.MatchesDcs("023", "23", detectedInverted: true, DcsPolarity.Normal));
        Assert.True(ToneSquelchPolicy.ToneFilterMatches(SquelchMode.Ctcss, 100.0, "", false, 100.0, "023", DcsPolarity.Normal));
        Assert.False(ToneSquelchPolicy.ToneFilterMatches(SquelchMode.Ctcss, 88.5, "", false, 100.0, "023", DcsPolarity.Normal));
        Assert.True(ToneSquelchPolicy.ToneFilterMatches(SquelchMode.Dcs, 0, "023", true, 100.0, "023", DcsPolarity.Inverted));
        Assert.False(ToneSquelchPolicy.ToneFilterMatches(SquelchMode.Dcs, 0, "023", false, 100.0, "023", DcsPolarity.Inverted));
        Assert.True(ToneSquelchPolicy.ToneFilterMatches(SquelchMode.Level, 0, "", false, 100.0, "023", DcsPolarity.Normal));
        Assert.Equal("CTCSS 100.0 Hz", ToneSquelchPolicy.FormatDetectedTone(100.0, "", false));
        Assert.Equal("DCS 023 (inverted)", ToneSquelchPolicy.FormatDetectedTone(0, "23", true));
        Assert.Equal("DCS 023", ToneSquelchPolicy.FormatDetectedTone(0, "023", false));
        Assert.Equal("DCS 023 (inverted)", SquelchPolicy.FormatSummary(SquelchMode.Dcs, -100, 100, "023", DcsPolarity.Inverted));
    }

    [Fact]
    public void SquelchPolicy_ToneModesGateOnToneAndPolarity()
    {
        Assert.True(SquelchPolicy.IsOpen(SquelchMode.Ctcss, -40, -120, 100.0, "", 100.0, "023"));
        Assert.False(SquelchPolicy.IsOpen(SquelchMode.Ctcss, -40, -10, 88.5, "", 100.0, "023"));
        Assert.True(SquelchPolicy.IsOpen(SquelchMode.Dcs, -40, -120, 0, "023", 100.0, "023", true, DcsPolarity.Inverted));
        Assert.False(SquelchPolicy.IsOpen(SquelchMode.Dcs, -40, -10, 0, "023", 100.0, "023", false, DcsPolarity.Inverted));
        Assert.True(SquelchPolicy.IsOpen(SquelchMode.Level, -40, -30, 0, "", 100.0, "023"));
        Assert.False(SquelchPolicy.IsOpen(SquelchMode.Level, -40, -50, 0, "", 100.0, "023"));
        Assert.True(SquelchPolicy.IsOpen(SquelchMode.Off, 0, -120, 0, "", 100.0, "023"));
    }

    [Fact]
    public void ProfileStore_RenameDuplicateAutoSelectAndMissingStartup()
    {
        var root = Path.Combine(Path.GetTempPath(), $"aethersdr-enhance-profiles-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var bands = BandPlanStore.CreateDefaults();
            var bandIndex = bands.FindIndex(band => 145_500_000 >= band.StartHz && 145_500_000 <= band.EndHz);
            Assert.True(bandIndex >= 0);
            var pathA = Path.Combine(root, "VHF.json");
            SettingsStore.Save(new AppSettings
            {
                VfoFrequencyHz = 145_500_000,
                BandPlan = BandPlanStore.Serialize(bands),
                BandIndex = bandIndex,
                PinnedDeviceSerial = "RTL-ABC",
            }, pathA);
            var pathB = Path.Combine(root, "Other.json");
            SettingsStore.Save(new AppSettings { VfoFrequencyHz = 27_781_250, PinnedDeviceSerial = "RTL-XYZ" }, pathB);

            Assert.Equal("VHF", ProfileStore.DisplayName(Path.Combine(root, "VHF.json")));
            Assert.Equal(pathA, ProfileStore.AutoSelectProfile(145_500_000, "", byBand: true, bySerial: false, root));
            Assert.Null(ProfileStore.AutoSelectProfile(145_500_000, "", byBand: false, bySerial: false, root));
            Assert.Equal(pathA, ProfileStore.AutoSelectProfile(0, "rtl-abc", byBand: false, bySerial: true, root));
            Assert.Equal(pathB, ProfileStore.AutoSelectProfile(0, "RTL-XYZ", byBand: false, bySerial: true, root));

            var renamed = ProfileStore.Rename("Other", "Renamed", root);
            Assert.True(File.Exists(renamed));
            Assert.False(File.Exists(pathB));
            var duplicate = ProfileStore.Duplicate("VHF", "VHF copy", root);
            Assert.True(File.Exists(duplicate));
            Assert.Equal(27_781_250, ProfileStore.Load(renamed).VfoFrequencyHz);

            var missing = new AppSettings { StartupProfile = "does-not-exist" };
            Assert.True(ProfileStore.IsStartupProfileMissing(missing));
            Assert.False(ProfileStore.IsStartupProfileMissing(new AppSettings()));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    [Fact]
    public void MemoryBankStore_ExportsCsvWithEscaping()
    {
        var banks = new[]
        {
            new MemoryBank
            {
                Name = "Air, \"Public\"",
                Channels = new List<MemoryChannel>
                {
                    new() { Name = "Tower", FrequencyHz = 121_500_000 },
                    new() { Name = "Ground", FrequencyHz = 121_900_000 },
                },
            },
            new MemoryBank { Name = "Empty", Channels = new List<MemoryChannel>() },
        };
        var csv = MemoryBankStore.ExportCsv(banks);
        var lines = csv.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("Bank,Name,FrequencyMHz", lines[0]);
        Assert.Equal("\"Air, \"\"Public\"\"\",Tower,121.500000", lines[1]);
        Assert.Equal("\"Air, \"\"Public\"\"\",Ground,121.900000", lines[2]);
        Assert.Equal(3, lines.Length);
    }

    [Fact]
    public void RecordingLibrary_ScansAndSearchesAudioAndIq()
    {
        var root = Path.Combine(Path.GetTempPath(), $"aethersdr-recordings-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var wavPath = Path.Combine(root, "airband.wav");
            File.WriteAllBytes(wavPath, new byte[64]);
            RecordingMetadataStore.TryWrite(wavPath, new RecordingMetadata
            {
                RecordingFile = "airband.wav",
                FrequencyHz = 121_500_000,
                Mode = "AM",
                Format = "WAV",
                StartTime = new DateTimeOffset(2026, 2, 3, 4, 5, 6, TimeSpan.Zero),
                DurationSeconds = 65,
                DeviceName = "RTL-SDR",
            }, out _);

            var iqPath = Path.Combine(root, "capture.iq");
            File.WriteAllBytes(iqPath, new byte[1024]);
            IqRecordingMetadataStore.TryWrite(iqPath, new IqRecordingMetadata
            {
                RecordingFile = "capture.iq",
                SampleRateHz = 2_048_000,
                CenterFrequencyHz = 145_500_000,
                VfoFrequencyHz = 145_500_000,
                Mode = "NFM",
                StartTime = new DateTimeOffset(2026, 2, 4, 4, 5, 6, TimeSpan.Zero),
                DurationSeconds = 120,
                DeviceName = "RTL-SDR",
            }, out _);
            File.WriteAllText(Path.Combine(root, "ignore.txt"), "not a recording");

            var entries = RecordingLibrary.Scan(root);
            Assert.Equal(2, entries.Count);
            var iq = entries.Single(entry => entry.Kind == RecordingKind.Iq);
            Assert.Equal("capture.iq", iq.FileName);
            Assert.Equal(145.5, iq.FrequencyMHz, 6);
            Assert.Equal("NFM", iq.Mode);
            Assert.Equal(120, iq.DurationSeconds, 3);
            Assert.Contains("2:00", iq.DisplayText);
            Assert.Contains("145.500000 MHz", iq.DisplayText);
            var audio = entries.Single(entry => entry.Kind == RecordingKind.Audio);
            Assert.Equal("WAV", audio.Format);
            Assert.Equal(65, audio.DurationSeconds, 3);
            Assert.Contains("1:05", audio.DisplayText);

            var search = RecordingLibrary.Search(entries, "145.5 nfm");
            Assert.Single(search);
            Assert.Equal("capture.iq", search[0].FileName);
            Assert.Equal(2, RecordingLibrary.Search(entries, " ").Count);
            Assert.Empty(RecordingLibrary.Search(entries, "ads-b"));
            Assert.Equal("0:00", RecordingLibraryEntry.FormatDuration(0));
            Assert.Equal("1:02:03", RecordingLibraryEntry.FormatDuration(3723));
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); } catch { }
        }
    }

    [Fact]
    public void ControlProtocol_PttRitSplitCommands()
    {
        var handler = new TestHandler();
        Assert.Contains("\"ok\":true", ControlProtocol.Execute("{\"command\":\"set_ptt\",\"transmit\":true}", handler, out var ok));
        Assert.True(ok);
        Assert.True(handler.State.Ptt);
        Assert.Contains("\"ptt\":true", ControlProtocol.SerializeState(handler.GetState()));
        Assert.Contains("\"ok\":true", ControlProtocol.Execute("{\"command\":\"set_rit\",\"offsetHz\":-250}", handler, out ok));
        Assert.True(ok);
        Assert.Equal(-250, handler.State.RitOffsetHz);
        Assert.True(handler.State.RitEnabled);
        Assert.Contains("\"ok\":true", ControlProtocol.Execute("{\"command\":\"set_rit\",\"offsetHz\":0}", handler, out ok));
        Assert.False(handler.State.RitEnabled);
        Assert.Contains("\"ok\":true", ControlProtocol.Execute("{\"command\":\"set_split\",\"split\":true}", handler, out ok));
        Assert.True(handler.State.Split);
        Assert.DoesNotContain("\"ok\":true", ControlProtocol.Execute("{\"command\":\"set_ptt\"}", handler, out ok));
        Assert.False(ok);
    }

    [Fact]
    public void CatProtocol_ExtendedCommands()
    {
        var handler = new TestHandler();
        var caps = CatProtocol.ProcessLine("\\dump_caps", handler, out _);
        Assert.Contains("Can set frequency: Y", caps);
        Assert.Contains("Can set rit: Y", caps);
        Assert.Contains("AetherSDR", CatProtocol.ProcessLine("\\get_info version", handler, out _));
        Assert.Equal("AetherSDR", CatProtocol.ProcessLine("\\get_info model", handler, out _));
        Assert.Contains("PTT 0", CatProtocol.ProcessLine("\\get_info status", handler, out _));
        Assert.Equal("RPRT 0", CatProtocol.ProcessLine("\\set_freq 145500000", handler, out _));
        Assert.Equal(145_500_000, handler.State.FrequencyHz);
        Assert.Equal("RPRT 0", CatProtocol.ProcessLine("\\set_mode NFM 12500", handler, out _));
        Assert.Equal("RPRT 0", CatProtocol.ProcessLine("\\set_vfo VFOA", handler, out _));
        Assert.Equal("RPRT -1", CatProtocol.ProcessLine("\\set_vfo VFOB", handler, out _));
        Assert.Equal("0", CatProtocol.ProcessLine("\\get_ptt", handler, out _));
        Assert.Equal("RPRT 0", CatProtocol.ProcessLine("\\set_ptt 1", handler, out _));
        Assert.Equal("1", CatProtocol.ProcessLine("\\get_ptt", handler, out _));
        Assert.Equal("0", CatProtocol.ProcessLine("\\get_rit", handler, out _));
        Assert.Equal("RPRT 0", CatProtocol.ProcessLine("\\set_rit -300", handler, out _));
        Assert.Equal("-300", CatProtocol.ProcessLine("\\get_rit", handler, out _));
        Assert.Equal("0 VFOA", CatProtocol.ProcessLine("\\get_split_vfo", handler, out _));
        Assert.Equal("RPRT 0", CatProtocol.ProcessLine("\\set_split_vfo 1", handler, out _));
        Assert.Equal("1 VFOA", CatProtocol.ProcessLine("\\get_split_vfo", handler, out _));
        Assert.Equal("1", CatProtocol.ProcessLine("t", handler, out _));
        Assert.Equal("RPRT 0", CatProtocol.ProcessLine("T 0", handler, out _));
        Assert.Equal("0", CatProtocol.ProcessLine("t", handler, out _));
        Assert.Equal("RPRT 0", CatProtocol.ProcessLine("J +100", handler, out _));
        Assert.Equal("100", CatProtocol.ProcessLine("j", handler, out _));
        Assert.Equal("RPRT 0", CatProtocol.ProcessLine("Z 1", handler, out _));
        Assert.Equal("1", CatProtocol.ProcessLine("z", handler, out _));
        Assert.Equal("RPRT -1", CatProtocol.ProcessLine("\\set_freq abc", handler, out _));
        Assert.Equal("RPRT -1", CatProtocol.ProcessLine("\\set_ptt maybe", handler, out _));
    }

    [Fact]
    public void TciProtocol_ProtocolMetadataAndStreamCommands()
    {
        var handler = new TestHandler();
        var initial = TciProtocol.BuildInitialState(handler.GetState());
        Assert.Contains("protocol:1.0;", initial);
        Assert.Contains("device:AetherSDR;", initial);
        Assert.Contains("audio_stream_sample_type:float32;", initial);
        Assert.Contains("audio_stream_samples_per_second:48000;", initial);
        Assert.Contains("audio_stream_channels:2;", initial);
        Assert.Contains("iq_sample_type:float32;", initial);
        Assert.Contains("iq_samples_per_second:2048000;", initial);
        Assert.Contains("iq_stream_channels:2;", initial);

        var result = TciProtocol.Process(
            "protocol;device;audio_start;audio_stop;iq_start;iq_stop;keepalive;spots;audio_stream_sample_type;audio_stream_samples_per_second;audio_stream_channels;iq_sample_type;iq_samples_per_second;iq_stream_channels;",
            handler);
        Assert.Contains("protocol:1.0;", result.Responses);
        Assert.Contains("device:AetherSDR;", result.Responses);
        Assert.Contains("audio_start;", result.Responses);
        Assert.Contains("audio_stop;", result.Responses);
        Assert.Contains("iq_start;", result.Responses);
        Assert.Contains("iq_stop;", result.Responses);
        Assert.Contains("keepalive;", result.Responses);
        Assert.Contains("spots;", result.Responses);
        Assert.Contains("audio_stream_sample_type:float32;", result.Responses);
        Assert.Contains("audio_stream_samples_per_second:48000;", result.Responses);
        Assert.Contains("audio_stream_channels:2;", result.Responses);
        Assert.Contains("iq_sample_type:float32;", result.Responses);
        Assert.Contains("iq_samples_per_second:2048000;", result.Responses);
        Assert.Contains("iq_stream_channels:2;", result.Responses);
        Assert.False(result.StateChanged);

        result = TciProtocol.Process("spot:0,145500000,145.500,test;spot_delete:0,0;spot_clear;", handler);
        Assert.False(result.StateChanged);
        Assert.Empty(result.Responses);

        result = TciProtocol.Process("rx_filter_band:0,300,2700;", handler);
        Assert.Contains("rx_filter_band:0,300,2700;", result.Responses);
        Assert.True(result.StateChanged);
        Assert.Equal(2400, handler.State.BandwidthHz);
    }

    [Fact]
    public void KeyboardShortcuts_NewDefaultsRoundTrip()
    {
        var defaults = KeyboardShortcuts.Defaults();
        foreach (var action in new[]
                 {
                     ShortcutAction.ShowAbout,
                     ShortcutAction.ShowProfiles,
                     ShortcutAction.ShowScheduledActions,
                     ShortcutAction.ScanTones,
                     ShortcutAction.CycleSquelchMode,
                     ShortcutAction.SetMarkerA,
                     ShortcutAction.SetMarkerB,
                     ShortcutAction.ClearMarkers,
                 })
        {
            Assert.True(defaults.ContainsKey(action));
            Assert.True(KeyboardShortcuts.TryNormalize(defaults[action], out var canonical));
            Assert.False(string.IsNullOrWhiteSpace(canonical));
        }

        var settings = new AppSettings
        {
            ShortcutShowAbout = "Ctrl+F1",
            ShortcutShowProfiles = "Ctrl+P",
            ShortcutShowScheduledActions = "Ctrl+Shift+A",
            ShortcutScanTones = "Ctrl+T",
            ShortcutCycleSquelchMode = "Ctrl+Q",
            ShortcutSetMarkerA = "Ctrl+Shift+1",
            ShortcutSetMarkerB = "Ctrl+Shift+2",
            ShortcutClearMarkers = "Ctrl+Shift+3",
        };
        var read = KeyboardShortcuts.Read(settings);
        Assert.Equal("Ctrl+F1", read[ShortcutAction.ShowAbout]);
        Assert.Equal("Ctrl+Shift+3", read[ShortcutAction.ClearMarkers]);
        var target = new AppSettings();
        KeyboardShortcuts.Write(target, read);
        Assert.Equal("Ctrl+T", target.ShortcutScanTones);
        Assert.Equal("Ctrl+Q", target.ShortcutCycleSquelchMode);
        Assert.Equal("Ctrl+P", target.ShortcutShowProfiles);
        Assert.Equal("Ctrl+Shift+A", target.ShortcutShowScheduledActions);
        Assert.Equal("Ctrl+Shift+1", target.ShortcutSetMarkerA);
    }

    [Fact]
    public async Task ControlApiServer_HttpCorsPostAndIpv6Loopback()
    {
        var handler = new TestHandler();
        var port = GetFreePort();
        using var server = new ControlApiServer(handler, port, token: "secret");
        server.Start();
        Assert.True(server.IsRunning);

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, port).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteAsync(stream,
                "OPTIONS /api/command HTTP/1.1\r\nHost: localhost\r\nOrigin: http://localhost:3000\r\n" +
                "Access-Control-Request-Method: POST\r\nAccess-Control-Request-Headers: content-type\r\nConnection: close\r\n\r\n");
            var response = await ReadToEndAsync(stream);
            Assert.Contains("HTTP/1.1 204 No Content", response);
            Assert.Contains("Access-Control-Allow-Origin: http://localhost:3000", response);
            Assert.Contains("Access-Control-Allow-Methods: GET, POST, OPTIONS", response);
        }

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, port).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            var body = "{\"command\":\"set_ptt\",\"transmit\":true,\"token\":\"secret\"}";
            await WriteAsync(stream,
                "POST /api/command HTTP/1.1\r\nHost: localhost\r\nOrigin: http://127.0.0.1:7356\r\n" +
                "Content-Type: application/json\r\nConnection: close\r\n" +
                $"Content-Length: {Encoding.UTF8.GetByteCount(body)}\r\n\r\n{body}");
            var response = await ReadToEndAsync(stream);
            Assert.Contains("HTTP/1.1 200 OK", response);
            Assert.Contains("\"ok\":true", response);
            Assert.Contains("\"ptt\":true", response);
            Assert.True(handler.State.Ptt);
        }

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, port).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteAsync(stream,
                "GET /api/state?token=secret HTTP/1.1\r\nHost: localhost\r\nOrigin: http://localhost:3000\r\nConnection: close\r\n\r\n");
            var response = await ReadToEndAsync(stream);
            Assert.Contains("HTTP/1.1 200 OK", response);
            Assert.Contains("\"ptt\":true", response);
        }

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, port).WaitAsync(TimeSpan.FromSeconds(3));
            var stream = client.GetStream();
            await WriteAsync(stream,
                "GET /api/state HTTP/1.1\r\nHost: localhost\r\nOrigin: https://evil.example\r\nConnection: close\r\n\r\n");
            var response = await ReadToEndAsync(stream);
            Assert.Contains("HTTP/1.1 403 Forbidden", response);
            Assert.DoesNotContain("Access-Control-Allow-Origin", response);
        }

        try
        {
            using var client6 = new TcpClient(AddressFamily.InterNetworkV6);
            await client6.ConnectAsync(IPAddress.IPv6Loopback, port).WaitAsync(TimeSpan.FromSeconds(2));
            var stream = client6.GetStream();
            await WriteAsync(stream,
                "GET /api/state?token=secret HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n");
            var response = await ReadToEndAsync(stream);
            Assert.Contains("HTTP/1.1 200 OK", response);
        }
        catch (SocketException)
        {
            // IPv6 loopback may be unavailable on some CI hosts; the IPv4 path is still verified.
        }
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static async Task WriteAsync(Stream stream, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        await stream.WriteAsync(bytes);
        await stream.FlushAsync();
    }

    private static async Task<string> ReadToEndAsync(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        return await reader.ReadToEndAsync().WaitAsync(TimeSpan.FromSeconds(5));
    }

    private sealed class TestHandler : IControlHandler
    {
        public ControlState State { get; private set; } = new()
        {
            FrequencyHz = 27_781_250,
            CenterFrequencyHz = 27_781_250,
            Mode = "NFM",
            BandwidthHz = 12_500,
            Volume = 0.7,
            SquelchDb = -100,
            Running = true,
            SignalDbfs = -50,
            SampleRateHz = 2_048_000,
            AudioSampleRateHz = 48_000,
        };

        public ControlState GetState() => State;

        public bool SetFrequency(double frequencyHz)
        {
            State = State with { FrequencyHz = frequencyHz };
            return true;
        }

        public bool SetMode(DemodMode mode, double? bandwidthHz)
        {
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
            State = State with { SquelchMode = mode.ToString(), CtcssHz = ctcssHz, DcsCode = dcsCode ?? State.DcsCode };
            return true;
        }

        public bool SetRepeaterShift(RepeaterShiftMode mode, double offsetHz)
        {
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