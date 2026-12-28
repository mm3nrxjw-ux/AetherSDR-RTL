using System.Diagnostics;
using AetherSdr.Core.Dsp;
using AetherSdr.Core.Engine;
using AetherSdr.Core.Native;
using NAudio.Wave;

var devices = RtlSdrNative.GetDevices();
Console.WriteLine($"RTL-SDR devices: {devices.Count}");
foreach (var device in devices)
{
    Console.WriteLine($"  [{device.Index}] {device.Name} | {device.Manufacturer} | {device.Product} | SN {device.Serial}");
}

if (devices.Count == 0)
{
    Console.WriteLine("No RTL-SDR device attached; skipping live test.");
    return 2;
}

var audioDevices = SdrEngine.GetAudioOutputDevices();
Console.WriteLine($"Audio outputs: {audioDevices.Count}");
foreach (var audioDevice in audioDevices)
{
    Console.WriteLine($"  {audioDevice.Name}{(audioDevice.IsDefault ? " [default]" : string.Empty)}");
}

var outputDir = Path.Combine(Path.GetTempPath(), "AetherSdrSmoke");
Directory.CreateDirectory(outputDir);

using var engine = new SdrEngine();
var failures = new List<string>();

RunCase("WFM 99.500 MHz @ 2.048 MS/s", new SdrStartOptions
{
    DeviceIndex = devices[0].Index,
    DeviceName = devices[0].DisplayName,
    SampleRate = 2_048_000,
    CenterFrequency = 99_500_000,
    GainAuto = true,
    Mode = DemodMode.WFM,
    BandwidthHz = 200_000,
    SquelchDb = -100,
    Volume = 0.7,
    AudioDeviceId = null,
}, seconds: 4.0, record: true, expectSignal: true, expectStereo: true);

RunCase("Auto mode 98.870 MHz detects WFM @ 2.048 MS/s", new SdrStartOptions
{
    DeviceIndex = devices[0].Index,
    DeviceName = devices[0].DisplayName,
    SampleRate = 2_048_000,
    CenterFrequency = 98_870_000,
    GainAuto = true,
    AutoModeEnabled = true,
    Mode = DemodMode.NFM,
    BandwidthHz = 12_500,
    SquelchDb = -100,
    Volume = 0.7,
    AudioDeviceId = null,
}, seconds: 2.5, record: false, expectSignal: true, expectStereo: false, expectMode: DemodMode.WFM, expectBandwidth: 200_000);

RunCase("Auto mode 400.000 MHz keeps manual mode @ 2.048 MS/s", new SdrStartOptions
{
    DeviceIndex = devices[0].Index,
    DeviceName = devices[0].DisplayName,
    SampleRate = 2_048_000,
    CenterFrequency = 400_000_000,
    GainAuto = true,
    AutoModeEnabled = true,
    Mode = DemodMode.AM,
    BandwidthHz = 10_000,
    SquelchDb = -100,
    Volume = 0.7,
    AudioDeviceId = null,
}, seconds: 2.5, record: false, expectSignal: false, expectStereo: false, expectMode: DemodMode.AM, expectBandwidth: 10_000);

RunCase("WFM 99.500 MHz forced mono @ 2.048 MS/s", new SdrStartOptions
{
    DeviceIndex = devices[0].Index,
    DeviceName = devices[0].DisplayName,
    SampleRate = 2_048_000,
    CenterFrequency = 99_500_000,
    GainAuto = true,
    FmStereoEnabled = false,
    Mode = DemodMode.WFM,
    BandwidthHz = 200_000,
    SquelchDb = -100,
    Volume = 0.7,
    AudioDeviceId = null,
}, seconds: 2.5, record: false, expectSignal: true, expectStereo: false, expectMono: true);

RunCase("WFM 99.500 MHz Swap I/Q @ 2.048 MS/s", new SdrStartOptions
{
    DeviceIndex = devices[0].Index,
    DeviceName = devices[0].DisplayName,
    SampleRate = 2_048_000,
    CenterFrequency = 99_500_000,
    GainAuto = true,
    SwapIq = true,
    Mode = DemodMode.WFM,
    BandwidthHz = 200_000,
    SquelchDb = -100,
    Volume = 0.7,
    AudioDeviceId = null,
}, seconds: 2.0, record: false, expectSignal: true, expectStereo: false, expectPositivePeak: true);

RunCase("WFM 99.500 MHz @ 2.400 MS/s", new SdrStartOptions
{
    DeviceIndex = devices[0].Index,
    DeviceName = devices[0].DisplayName,
    SampleRate = 2_400_000,
    CenterFrequency = 99_500_000,
    GainAuto = true,
    Mode = DemodMode.WFM,
    BandwidthHz = 200_000,
    SquelchDb = -100,
    Volume = 0.7,
    AudioDeviceId = null,
}, seconds: 2.0, record: false, expectSignal: true, expectStereo: true);

RunCase("WFM 99.500 MHz @ 2.560 MS/s", new SdrStartOptions
{
    DeviceIndex = devices[0].Index,
    DeviceName = devices[0].DisplayName,
    SampleRate = 2_560_000,
    CenterFrequency = 99_500_000,
    GainAuto = true,
    Mode = DemodMode.WFM,
    BandwidthHz = 200_000,
    SquelchDb = -100,
    Volume = 0.7,
    AudioDeviceId = null,
}, seconds: 2.0, record: false, expectSignal: true, expectStereo: true);

RunCase("NFM 162.550 MHz @ 2.048 MS/s", new SdrStartOptions
{
    DeviceIndex = devices[0].Index,
    DeviceName = devices[0].DisplayName,
    SampleRate = 2_048_000,
    CenterFrequency = 162_550_000,
    GainAuto = true,
    Mode = DemodMode.NFM,
    BandwidthHz = 12_500,
    SquelchDb = -100,
    Volume = 0.7,
    AudioDeviceId = null,
}, seconds: 1.5, record: false, expectSignal: false, expectStereo: false);

RunCase("AM 121.500 MHz @ 2.048 MS/s", new SdrStartOptions
{
    DeviceIndex = devices[0].Index,
    DeviceName = devices[0].DisplayName,
    SampleRate = 2_048_000,
    CenterFrequency = 121_500_000,
    GainAuto = true,
    Mode = DemodMode.AM,
    BandwidthHz = 10_000,
    SquelchDb = -100,
    Volume = 0.7,
    AudioDeviceId = null,
}, seconds: 1.5, record: false, expectSignal: false, expectStereo: false);

RunCase("USB 28.400 MHz @ 2.048 MS/s", new SdrStartOptions
{
    DeviceIndex = devices[0].Index,
    DeviceName = devices[0].DisplayName,
    SampleRate = 2_048_000,
    CenterFrequency = 28_400_000,
    GainAuto = true,
    Mode = DemodMode.USB,
    BandwidthHz = 2_400,
    SquelchDb = -100,
    Volume = 0.7,
    AudioDeviceId = null,
}, seconds: 1.5, record: false, expectSignal: false, expectStereo: false);

RunCase("USB 98.870 MHz auto-Tune @ 2.048 MS/s", new SdrStartOptions
{
    DeviceIndex = devices[0].Index,
    DeviceName = devices[0].DisplayName,
    SampleRate = 2_048_000,
    CenterFrequency = 98_870_000,
    GainAuto = true,
    Mode = DemodMode.USB,
    BandwidthHz = 2_400,
    SquelchDb = -100,
    Volume = 0.7,
    AudioDeviceId = null,
}, seconds: 2.0, record: false, expectSignal: true, expectStereo: false, autoTuneSsb: true);

RunCase("USB 28.400 MHz offset 3.0 kHz @ 2.048 MS/s", new SdrStartOptions
{
    DeviceIndex = devices[0].Index,
    DeviceName = devices[0].DisplayName,
    SampleRate = 2_048_000,
    CenterFrequency = 28_400_000,
    GainAuto = true,
    SsbOffsetHz = 3000.0,
    Mode = DemodMode.USB,
    BandwidthHz = 2_400,
    SquelchDb = -100,
    Volume = 0.7,
    AudioDeviceId = null,
}, seconds: 1.5, record: false, expectSignal: false, expectStereo: false);

RunCase("LSB 28.400 MHz @ 2.048 MS/s", new SdrStartOptions
{
    DeviceIndex = devices[0].Index,
    DeviceName = devices[0].DisplayName,
    SampleRate = 2_048_000,
    CenterFrequency = 28_400_000,
    GainAuto = true,
    Mode = DemodMode.LSB,
    BandwidthHz = 2_400,
    SquelchDb = -100,
    Volume = 0.7,
    AudioDeviceId = null,
}, seconds: 1.5, record: false, expectSignal: false, expectStereo: false);

RunCase("LSB 28.400 MHz offset 2.0 kHz @ 2.048 MS/s", new SdrStartOptions
{
    DeviceIndex = devices[0].Index,
    DeviceName = devices[0].DisplayName,
    SampleRate = 2_048_000,
    CenterFrequency = 28_400_000,
    GainAuto = true,
    SsbOffsetHz = 2000.0,
    Mode = DemodMode.LSB,
    BandwidthHz = 2_400,
    SquelchDb = -100,
    Volume = 0.7,
    AudioDeviceId = null,
}, seconds: 1.5, record: false, expectSignal: false, expectStereo: false);

var virtualCable = audioDevices.FirstOrDefault(d => d.Name.Contains("CABLE Input", StringComparison.OrdinalIgnoreCase));
if (virtualCable != null)
{
    RunCase($"WFM 99.500 MHz -> {virtualCable.Name}", new SdrStartOptions
    {
        DeviceIndex = devices[0].Index,
        DeviceName = devices[0].DisplayName,
        SampleRate = 2_048_000,
        CenterFrequency = 99_500_000,
        GainAuto = true,
        Mode = DemodMode.WFM,
        BandwidthHz = 200_000,
        SquelchDb = -100,
        Volume = 0.7,
        AudioDeviceId = virtualCable.DeviceId,
    }, seconds: 1.5, record: false, expectSignal: true, expectStereo: true);
}

Console.WriteLine();
Console.WriteLine(failures.Count == 0 ? "ALL LIVE CHECKS PASSED" : $"FAILURES: {string.Join(" | ", failures)}");
return failures.Count == 0 ? 0 : 1;

void RunCase(string name, SdrStartOptions options, double seconds, bool record, bool expectSignal, bool expectStereo, bool expectPositivePeak = false, bool expectMono = false, bool autoTuneSsb = false, DemodMode? expectMode = null, double? expectBandwidth = null)
{
    Console.WriteLine();
    Console.WriteLine($"=== {name} ===");
    var wavPath = Path.Combine(outputDir, $"live_{options.Mode}_{options.SampleRate}_{options.CenterFrequency}.wav");
    try
    {
        var cpuBefore = Process.GetCurrentProcess().TotalProcessorTime;
        var wall = Stopwatch.StartNew();
        engine.Start(options);
        Thread.Sleep(400);
        if (record) engine.StartRecording(wavPath);

        var spectrum = new float[SdrEngine.FftSize];
        var maxVersion = 0L;
        var maxSignal = -120.0;
        var stereoSeen = false;
        while (wall.Elapsed.TotalSeconds < seconds)
        {
            Thread.Sleep(100);
            var status = engine.GetStatus();
            maxSignal = Math.Max(maxSignal, status.SignalDbfs);
            stereoSeen |= status.StereoLocked;
            if (engine.TryGetSpectrum(spectrum, out var version) && version != maxVersion) maxVersion = version;
        }

        var cpuUsed = Process.GetCurrentProcess().TotalProcessorTime - cpuBefore;
        double? autoTunedOffset = null;
        if (autoTuneSsb && engine.TryAutoTuneSsbOffset(out var tunedOffset))
        {
            autoTunedOffset = tunedOffset;
        }

        var finalStatus = engine.GetStatus();
        var recordedPath = record ? engine.StopRecording() : null;
        engine.Stop();

        Console.WriteLine($"running={finalStatus.IsRunning} tuner={finalStatus.TunerName} rate={finalStatus.ActualSampleRate} center={finalStatus.CenterFrequency / 1e6:F3} MHz");
        Console.WriteLine($"signal={finalStatus.SignalDbfs:F1} dBFS (max {maxSignal:F1}) stereo={stereoSeen} fmStereo={finalStatus.FmStereoEnabled} ssbOffset={finalStatus.SsbOffsetHz:F0} Hz autoTune={(autoTunedOffset.HasValue ? $"{autoTunedOffset.Value:F0} Hz" : "no signal")} mode={finalStatus.Mode} bw={finalStatus.BandwidthHz:F0} autoMode={finalStatus.AutoModeEnabled} model={finalStatus.ReceiverModelId} rtlAgc={finalStatus.RtlAgcSupported} audio={finalStatus.AudioAvailable} peak={finalStatus.AudioPeak:F3}");
        Console.WriteLine($"dropped={finalStatus.DroppedBytes} spectrumFrames={maxVersion} cpu={cpuUsed.TotalMilliseconds / wall.Elapsed.TotalMilliseconds * 100.0:F1}%");

        var peakBin = 0;
        for (var i = 1; i < spectrum.Length; i++)
        {
            if (spectrum[i] > spectrum[peakBin]) peakBin = i;
        }

        var peakOffset = (peakBin - spectrum.Length / 2) * (double)finalStatus.ActualSampleRate / spectrum.Length;
        Console.WriteLine($"spectrum peak={spectrum[peakBin]:F1} dBFS at {peakOffset / 1e3:F1} kHz offset");

        if (expectSignal && maxSignal < -60) failures.Add($"{name}: signal too low ({maxSignal:F1} dBFS)");
        if (expectStereo && !stereoSeen) failures.Add($"{name}: stereo did not lock");
        if (expectMono && stereoSeen) failures.Add($"{name}: stereo locked despite mono setting");
        if (finalStatus.FmStereoEnabled != options.FmStereoEnabled) failures.Add($"{name}: FM stereo setting not applied");
        if (finalStatus.AutoModeEnabled != options.AutoModeEnabled) failures.Add($"{name}: auto mode setting not applied");
        if (finalStatus.ReceiverModelId != options.ReceiverModelId) failures.Add($"{name}: receiver model not applied");
        if (expectMode.HasValue && finalStatus.Mode != expectMode.Value) failures.Add($"{name}: expected mode {expectMode.Value}, got {finalStatus.Mode}");
        if (expectBandwidth.HasValue && Math.Abs(finalStatus.BandwidthHz - expectBandwidth.Value) > 1.0) failures.Add($"{name}: expected bandwidth {expectBandwidth.Value:F0}, got {finalStatus.BandwidthHz:F0}");
        if (autoTuneSsb)
        {
            if (!autoTunedOffset.HasValue) failures.Add($"{name}: auto-tune did not find a signal");
            else if (autoTunedOffset.Value < 500 || autoTunedOffset.Value > 5000) failures.Add($"{name}: auto-tune offset out of range ({autoTunedOffset.Value:F0} Hz)");
            else if (Math.Abs(finalStatus.SsbOffsetHz - autoTunedOffset.Value) > 0.1) failures.Add($"{name}: auto-tune offset not applied");
        }
        else if (Math.Abs(finalStatus.SsbOffsetHz - options.SsbOffsetHz) > 0.1)
        {
            failures.Add($"{name}: SSB offset not applied");
        }
        if (expectPositivePeak && peakOffset <= 0) failures.Add($"{name}: swapped spectrum peak was not mirrored (offset {peakOffset / 1e3:F1} kHz)");
        if (!finalStatus.AudioAvailable) failures.Add($"{name}: audio unavailable ({finalStatus.AudioError})");
        if (maxVersion == 0) failures.Add($"{name}: no spectrum frames");
        if (finalStatus.DroppedBytes > 0) failures.Add($"{name}: dropped {finalStatus.DroppedBytes} bytes");

        if (recordedPath != null && File.Exists(recordedPath))
        {
            var info = new FileInfo(recordedPath);
            using var reader = new WaveFileReader(recordedPath);
            var buffer = new byte[reader.Length];
            var read = reader.Read(buffer, 0, buffer.Length);
            var samples = new short[read / 2];
            Buffer.BlockCopy(buffer, 0, samples, 0, read);
            double sum = 0;
            var peak = 0;
            foreach (var sample in samples)
            {
                sum += (double)sample * sample;
                peak = Math.Max(peak, Math.Abs((int)sample));
            }

            var rms = Math.Sqrt(sum / Math.Max(1, samples.Length)) / 32768.0;
            Console.WriteLine($"recording={info.Length} bytes {reader.TotalTime.TotalSeconds:F2}s RMS={rms:F4} peak={peak / 32768.0:F4}");
            if (rms < 0.01) failures.Add($"{name}: recording is silent");
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"EXCEPTION: {ex.Message}");
        failures.Add($"{name}: {ex.Message}");
        try { engine.Stop(); } catch { }
    }
}
