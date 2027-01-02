using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Control;

public sealed record ControlState
{
    public double FrequencyHz { get; init; }
    public double CenterFrequencyHz { get; init; }
    public string Mode { get; init; } = "WFM";
    public double BandwidthHz { get; init; }
    public double Volume { get; init; }
    public bool Muted { get; init; }
    public double SquelchDb { get; init; } = -100;
    public string SquelchMode { get; init; } = "Level";
    public double CtcssHz { get; init; } = 100.0;
    public string DcsCode { get; init; } = "023";
    public DcsPolarity DcsPolarity { get; init; } = DcsPolarity.Normal;
    public double DetectedCtcssHz { get; init; }
    public string DetectedDcsCode { get; init; } = string.Empty;
    public bool DetectedDcsInverted { get; init; }
    public bool Ptt { get; init; }
    public bool RitEnabled { get; init; }
    public double RitOffsetHz { get; init; }
    public bool Split { get; init; }
    public int SampleRateHz { get; init; }
    public int AudioSampleRateHz { get; init; } = 48000;
    public string RepeaterShift { get; init; } = "Simplex";
    public double RepeaterOffsetHz { get; init; } = 600000;
    public double RepeaterTxFrequencyHz { get; init; }
    public bool Running { get; init; }
    public bool Recording { get; init; }
    public double SignalDbfs { get; init; } = -120;
    public string Error { get; init; } = string.Empty;
}

public interface IControlHandler
{
    ControlState GetState();
    bool SetFrequency(double frequencyHz);
    bool SetMode(DemodMode mode, double? bandwidthHz);
    bool SetVolume(double volume);
    bool SetMuted(bool muted);
    bool SetSquelch(double dbfs);
    bool SetSquelchMode(SquelchMode mode, double ctcssHz, string? dcsCode);
    bool SetRepeaterShift(RepeaterShiftMode mode, double offsetHz);
    bool StartReceiver();
    bool StopReceiver();
    bool SetPtt(bool transmit) => false;
    bool SetRit(double offsetHz) => false;
    bool SetSplit(bool enabled) => false;
}

public static class ControlProtocol
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string SerializeState(ControlState state) => JsonSerializer.Serialize(state, JsonOptions);

    public static string BuildStateEvent(ControlState state) =>
        JsonSerializer.Serialize(new { @event = "state", state }, JsonOptions);

    public static string SerializeResponse(bool ok, string command, ControlState? state, string? error = null, string? result = null)
    {
        var payload = new Dictionary<string, object?>
        {
            ["ok"] = ok,
            ["command"] = command,
        };
        if (!string.IsNullOrEmpty(error)) payload["error"] = error;
        if (!string.IsNullOrEmpty(result)) payload["result"] = result;
        if (state != null) payload["state"] = state;
        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    public static bool TryParseMode(string? text, out DemodMode mode)
    {
        mode = DemodMode.WFM;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var value = text.Trim();
        if (string.Equals(value, "FM", StringComparison.OrdinalIgnoreCase)) { mode = DemodMode.NFM; return true; }
        if (string.Equals(value, "FMN", StringComparison.OrdinalIgnoreCase)) { mode = DemodMode.NFM; return true; }
        if (Enum.TryParse<DemodMode>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(typeof(DemodMode), parsed))
        {
            mode = parsed;
            return true;
        }

        return false;
    }

    public static string Execute(string? json, IControlHandler handler, out bool ok)
    {
        ok = false;
        if (string.IsNullOrWhiteSpace(json))
        {
            return SerializeResponse(false, string.Empty, handler.GetState(), "Empty request.");
        }

        string command = string.Empty;
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return SerializeResponse(false, command, handler.GetState(), "Request must be a JSON object.");
            }

            command = (GetString(root, "command", "cmd", "action") ?? string.Empty).Trim().ToLowerInvariant();
            if (command.Length == 0)
            {
                return SerializeResponse(false, command, handler.GetState(), "Missing command.");
            }

            if (command is "ping")
            {
                ok = true;
                return SerializeResponse(true, command, null, result: "pong");
            }

            if (command is "get_state" or "state" or "status")
            {
                ok = true;
                return SerializeResponse(true, command, handler.GetState());
            }

            if (command is "set_frequency" or "set_freq" or "tune")
            {
                if (!TryGetNumber(root, out var hz, "frequencyHz", "freqHz", "frequency"))
                {
                    if (TryGetNumber(root, out var mhz, "frequencyMHz", "freqMHz")) hz = mhz * 1e6;
                    else return SerializeResponse(false, command, handler.GetState(), "frequencyHz is required.");
                }

                if (!double.IsFinite(hz) || hz <= 0) return SerializeResponse(false, command, handler.GetState(), "Frequency must be positive.");
                if (!handler.SetFrequency(hz)) return SerializeResponse(false, command, handler.GetState(), "Receiver rejected frequency.");
                ok = true;
                return SerializeResponse(true, command, handler.GetState());
            }

            if (command is "set_mode" or "mode")
            {
                var modeText = GetString(root, "mode");
                if (!TryParseMode(modeText, out var mode)) return SerializeResponse(false, command, handler.GetState(), "Unknown mode.");
                double? bandwidth = null;
                if (TryGetNumber(root, out var bw, "bandwidthHz", "bandwidth")) bandwidth = bw;
                if (!handler.SetMode(mode, bandwidth)) return SerializeResponse(false, command, handler.GetState(), "Receiver rejected mode.");
                ok = true;
                return SerializeResponse(true, command, handler.GetState());
            }

            if (command is "set_volume" or "volume")
            {
                if (!TryGetNumber(root, out var volume, "volume", "volumePercent"))
                {
                    return SerializeResponse(false, command, handler.GetState(), "volume is required.");
                }

                if (volume > 1.0) volume /= 100.0;
                volume = Math.Clamp(volume, 0.0, 1.0);
                if (!handler.SetVolume(volume)) return SerializeResponse(false, command, handler.GetState(), "Receiver rejected volume.");
                ok = true;
                return SerializeResponse(true, command, handler.GetState());
            }

            if (command is "set_mute" or "mute")
            {
                if (!TryGetBool(root, out var muted, "muted", "mute")) return SerializeResponse(false, command, handler.GetState(), "muted is required.");
                if (!handler.SetMuted(muted)) return SerializeResponse(false, command, handler.GetState(), "Receiver rejected mute.");
                ok = true;
                return SerializeResponse(true, command, handler.GetState());
            }

            if (command is "set_squelch" or "squelch")
            {
                if (!TryGetNumber(root, out var db, "squelchDb", "squelch", "db")) return SerializeResponse(false, command, handler.GetState(), "squelchDb is required.");
                if (!handler.SetSquelch(db)) return SerializeResponse(false, command, handler.GetState(), "Receiver rejected squelch.");
                ok = true;
                return SerializeResponse(true, command, handler.GetState());
            }

            if (command is "set_squelch_mode" or "squelch_mode")
            {
                if (!SquelchPolicy.TryParseMode(GetString(root, "mode"), out var squelchMode))
                {
                    return SerializeResponse(false, command, handler.GetState(), "Unknown squelch mode.");
                }

                var ctcss = 100.0;
                if (TryGetNumber(root, out var tone, "ctcssHz", "toneHz")) ctcss = ToneSquelchPolicy.NormalizeCtcss(tone);
                var dcs = ToneSquelchPolicy.NormalizeDcs(GetString(root, "dcsCode", "code"));
                if (!handler.SetSquelchMode(squelchMode, ctcss, dcs)) return SerializeResponse(false, command, handler.GetState(), "Receiver rejected squelch mode.");
                ok = true;
                return SerializeResponse(true, command, handler.GetState());
            }

            if (command is "set_repeater" or "repeater")
            {
                var shiftText = GetString(root, "shift", "mode") ?? "Simplex";
                if (!RepeaterShiftPolicy.TryParseMode(shiftText, out var shift)) return SerializeResponse(false, command, handler.GetState(), "Unknown repeater shift.");
                var offset = RepeaterShiftPolicy.DefaultOffsetHz;
                if (TryGetNumber(root, out var offsetHz, "offsetHz")) offset = offsetHz;
                else if (TryGetNumber(root, out var offsetKhz, "offsetKhz")) offset = offsetKhz * 1000.0;
                offset = RepeaterShiftPolicy.NormalizeOffsetHz(offset);
                if (!handler.SetRepeaterShift(shift, offset)) return SerializeResponse(false, command, handler.GetState(), "Receiver rejected repeater shift.");
                ok = true;
                return SerializeResponse(true, command, handler.GetState());
            }

            if (command is "set_ptt" or "ptt")
            {
                if (!TryGetBool(root, out var transmit, "transmit", "ptt", "enabled")) return SerializeResponse(false, command, handler.GetState(), "transmit is required.");
                if (!handler.SetPtt(transmit)) return SerializeResponse(false, command, handler.GetState(), "PTT is not supported by this handler.");
                ok = true;
                return SerializeResponse(true, command, handler.GetState());
            }

            if (command is "set_rit" or "rit")
            {
                if (!TryGetNumber(root, out var ritHz, "offsetHz", "ritHz", "offset")) return SerializeResponse(false, command, handler.GetState(), "offsetHz is required.");
                if (!handler.SetRit(ritHz)) return SerializeResponse(false, command, handler.GetState(), "RIT is not supported by this handler.");
                ok = true;
                return SerializeResponse(true, command, handler.GetState());
            }

            if (command is "set_split" or "split")
            {
                if (!TryGetBool(root, out var split, "split", "enabled")) return SerializeResponse(false, command, handler.GetState(), "split is required.");
                if (!handler.SetSplit(split)) return SerializeResponse(false, command, handler.GetState(), "Split is not supported by this handler.");
                ok = true;
                return SerializeResponse(true, command, handler.GetState());
            }

            if (command is "start" or "start_receiver")
            {
                if (!handler.StartReceiver()) return SerializeResponse(false, command, handler.GetState(), "Receiver could not start.");
                ok = true;
                return SerializeResponse(true, command, handler.GetState());
            }

            if (command is "stop" or "stop_receiver")
            {
                if (!handler.StopReceiver()) return SerializeResponse(false, command, handler.GetState(), "Receiver is not running.");
                ok = true;
                return SerializeResponse(true, command, handler.GetState());
            }

            return SerializeResponse(false, command, handler.GetState(), "Unknown command.");
        }
        catch (JsonException ex)
        {
            return SerializeResponse(false, command, handler.GetState(), "Invalid JSON: " + ex.Message);
        }
        catch (Exception ex)
        {
            return SerializeResponse(false, command, handler.GetState(), ex.Message);
        }
    }

    public static string? GetRequestToken(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var document = JsonDocument.Parse(json);
            return GetString(document.RootElement, "token", "auth", "authToken");
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool TryGetProperty(JsonElement root, out JsonElement value, params string[] names)
    {
        value = default;
        if (root.ValueKind != JsonValueKind.Object) return false;
        foreach (var property in root.EnumerateObject())
        {
            foreach (var name in names)
            {
                if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        return false;
    }

    private static string? GetString(JsonElement root, params string[] names)
    {
        if (!TryGetProperty(root, out var value, names)) return null;
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        };
    }

    private static bool TryGetNumber(JsonElement root, out double number, params string[] names)
    {
        number = 0;
        if (!TryGetProperty(root, out var value, names)) return false;
        if (value.ValueKind == JsonValueKind.Number) return value.TryGetDouble(out number) && double.IsFinite(number);
        if (value.ValueKind == JsonValueKind.String &&
            double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out number) &&
            double.IsFinite(number))
        {
            return true;
        }

        return false;
    }

    private static bool TryGetBool(JsonElement root, out bool boolean, params string[] names)
    {
        boolean = false;
        if (!TryGetProperty(root, out var value, names)) return false;
        if (value.ValueKind == JsonValueKind.True) { boolean = true; return true; }
        if (value.ValueKind == JsonValueKind.False) { boolean = false; return true; }
        if (value.ValueKind == JsonValueKind.String && bool.TryParse(value.GetString(), out boolean)) return true;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)) { boolean = number != 0; return true; }
        return false;
    }
}
