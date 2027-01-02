using System.Globalization;
using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Control;

public sealed record TciResult(IReadOnlyList<string> Responses, bool StateChanged);

public static class TciProtocol
{
    public static string MapMode(DemodMode mode) => mode switch
    {
        DemodMode.WFM => "WFM",
        DemodMode.NFM => "NFM",
        DemodMode.AM => "AM",
        DemodMode.USB => "USB",
        DemodMode.LSB => "LSB",
        DemodMode.CW => "CW",
        _ => "USB",
    };

    public static bool TryParseMode(string? text, out DemodMode mode)
    {
        mode = DemodMode.WFM;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var value = text.Trim().ToUpperInvariant();
        switch (value)
        {
            case "WFM": mode = DemodMode.WFM; return true;
            case "NFM":
            case "FM":
            case "FMN": mode = DemodMode.NFM; return true;
            case "AM": mode = DemodMode.AM; return true;
            case "USB":
            case "DIGU": mode = DemodMode.USB; return true;
            case "LSB":
            case "DIGL": mode = DemodMode.LSB; return true;
            case "CW":
            case "CWR": mode = DemodMode.CW; return true;
            default: return false;
        }
    }

    public static string BuildInitialState(ControlState state)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("ready;");
        sb.Append("protocol:1.0;");
        sb.Append("device:AetherSDR;");
        sb.Append(FormatVfo(state.FrequencyHz));
        sb.Append(FormatModulation(state.Mode));
        sb.Append(FormatTrx(state.Running));
        sb.Append("audio_stream_sample_type:float32;");
        sb.Append(string.Create(CultureInfo.InvariantCulture, $"audio_stream_samples_per_second:{(state.AudioSampleRateHz > 0 ? state.AudioSampleRateHz : 48000)};"));
        sb.Append("audio_stream_channels:2;");
        sb.Append("iq_sample_type:float32;");
        sb.Append(string.Create(CultureInfo.InvariantCulture, $"iq_samples_per_second:{(state.SampleRateHz > 0 ? state.SampleRateHz : 48000)};"));
        sb.Append("iq_stream_channels:2;");
        return sb.ToString();
    }

    public static string BuildStateUpdate(ControlState state) =>
        FormatVfo(state.FrequencyHz) + FormatModulation(state.Mode) + FormatTrx(state.Running);

    public static string FormatVfo(double frequencyHz) =>
        string.Create(CultureInfo.InvariantCulture, $"vfo:0,0,{Math.Round(frequencyHz):0};");

    public static string FormatModulation(string mode) =>
        $"modulation:0,{NormalizeModeText(mode)};";

    public static string FormatTrx(bool running) => $"trx:0,{(running ? "true" : "false")};";

    private static string NormalizeModeText(string? mode)
    {
        if (string.IsNullOrWhiteSpace(mode)) return "WFM";
        return TryParseMode(mode, out var parsed) ? MapMode(parsed) : mode.Trim().ToUpperInvariant();
    }

    public static TciResult Process(string? text, IControlHandler handler)
    {
        var responses = new List<string>();
        var changed = false;
        if (string.IsNullOrWhiteSpace(text)) return new TciResult(responses, false);
        foreach (var raw in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = raw.Split(',', StringSplitOptions.TrimEntries);
            if (parts.Length == 0) continue;
            var commandToken = parts[0].Trim();
            var colon = commandToken.IndexOf(':');
            var command = (colon >= 0 ? commandToken[..colon] : commandToken).Trim().ToLowerInvariant();
            if (command == "vfo" || command == "tune")
            {
                var freqText = parts[^1];
                if (!double.TryParse(freqText, NumberStyles.Float, CultureInfo.InvariantCulture, out var hz) || hz <= 0) continue;
                if (handler.SetFrequency(hz))
                {
                    changed = true;
                    responses.Add(FormatVfo(handler.GetState().FrequencyHz));
                }

                continue;
            }

            if (command == "modulation")
            {
                var modeText = parts[^1];
                if (!TryParseMode(modeText, out var mode)) continue;
                if (handler.SetMode(mode, null))
                {
                    changed = true;
                    responses.Add(FormatModulation(MapMode(mode)));
                }

                continue;
            }

            if (command == "volume")
            {
                if (!double.TryParse(parts[^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) continue;
                double volume;
                if (value <= -1.0 && value >= -100.0) volume = Math.Pow(10.0, value / 20.0);
                else if (value > 1.0) volume = value / 100.0;
                else volume = value;
                volume = Math.Clamp(volume, 0.0, 1.0);
                if (handler.SetVolume(volume))
                {
                    changed = true;
                    responses.Add(string.Create(CultureInfo.InvariantCulture, $"volume:0,{volume * 100.0:0};"));
                }

                continue;
            }

            if (command == "squelch")
            {
                if (!double.TryParse(parts[^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var db)) continue;
                if (handler.SetSquelch(db))
                {
                    changed = true;
                    responses.Add(string.Create(CultureInfo.InvariantCulture, $"squelch:0,{SquelchPolicy.NormalizeThreshold(db):0};"));
                }

                continue;
            }

            if (command == "start")
            {
                if (handler.StartReceiver())
                {
                    changed = true;
                    responses.Add(FormatTrx(true));
                }

                continue;
            }

            if (command == "stop")
            {
                if (handler.StopReceiver())
                {
                    changed = true;
                    responses.Add(FormatTrx(false));
                }

                continue;
            }

            if (command == "trx")
            {
                var arg = parts[^1];
                if (!bool.TryParse(arg, out var enable)) continue;
                var success = enable ? handler.StartReceiver() : handler.StopReceiver();
                if (success)
                {
                    changed = true;
                    responses.Add(FormatTrx(enable));
                }

                continue;
            }

            if (command == "ready")
            {
                var state = handler.GetState();
                responses.Add("ready;");
                responses.Add(FormatVfo(state.FrequencyHz));
                responses.Add(FormatModulation(state.Mode));
                responses.Add(FormatTrx(state.Running));
                continue;
            }

            if (command == "rx_filter_band")
            {
                if (parts.Length < 3) continue;
                if (!double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var low) ||
                    !double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var high))
                {
                    continue;
                }

                var bandwidth = Math.Abs(high - low);
                if (bandwidth <= 0) continue;
                var state = handler.GetState();
                if (ControlProtocol.TryParseMode(state.Mode, out var currentMode) && handler.SetMode(currentMode, bandwidth))
                {
                    changed = true;
                    responses.Add(string.Create(CultureInfo.InvariantCulture, $"rx_filter_band:0,{low:0},{high:0};"));
                }

                continue;
            }

            if (command == "protocol")
            {
                responses.Add("protocol:1.0;");
                continue;
            }

            if (command == "device")
            {
                responses.Add("device:AetherSDR;");
                continue;
            }

            if (command == "audio_start" || command == "audio_stop" || command == "iq_start" || command == "iq_stop")
            {
                responses.Add(command + ";");
                continue;
            }

            if (command == "audio_stream_sample_type")
            {
                responses.Add("audio_stream_sample_type:float32;");
                continue;
            }

            if (command == "audio_stream_samples_per_second")
            {
                var state = handler.GetState();
                var rate = state.AudioSampleRateHz > 0 ? state.AudioSampleRateHz : 48000;
                responses.Add(string.Create(CultureInfo.InvariantCulture, $"audio_stream_samples_per_second:{rate};"));
                continue;
            }

            if (command == "audio_stream_channels")
            {
                responses.Add("audio_stream_channels:2;");
                continue;
            }

            if (command == "iq_sample_type")
            {
                responses.Add("iq_sample_type:float32;");
                continue;
            }

            if (command == "iq_samples_per_second")
            {
                var state = handler.GetState();
                var rate = state.SampleRateHz > 0 ? state.SampleRateHz : 48000;
                responses.Add(string.Create(CultureInfo.InvariantCulture, $"iq_samples_per_second:{rate};"));
                continue;
            }

            if (command == "iq_stream_channels")
            {
                responses.Add("iq_stream_channels:2;");
                continue;
            }

            if (command == "keepalive")
            {
                responses.Add("keepalive;");
                continue;
            }

            if (command == "spots")
            {
                responses.Add("spots;");
                continue;
            }

            if (command is "spot" or "spot_delete" or "spot_clear")
            {
                continue;
            }
        }

        return new TciResult(responses, changed);
    }
}
