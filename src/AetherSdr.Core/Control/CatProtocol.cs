using System.Globalization;
using AetherSdr.Core.Dsp;

namespace AetherSdr.Core.Control;

public static class CatProtocol
{
    public static string ModeName(DemodMode mode) => mode switch
    {
        DemodMode.WFM => "WFM",
        DemodMode.NFM => "FM",
        DemodMode.AM => "AM",
        DemodMode.USB => "USB",
        DemodMode.LSB => "LSB",
        DemodMode.CW => "CW",
        _ => "USB",
    };

    public static bool TryParseMode(string? text, out DemodMode mode)
    {
        mode = DemodMode.NFM;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var value = text.Trim().ToUpperInvariant();
        switch (value)
        {
            case "WFM": mode = DemodMode.WFM; return true;
            case "FM":
            case "FMN":
            case "NFM": mode = DemodMode.NFM; return true;
            case "AM": mode = DemodMode.AM; return true;
            case "USB":
            case "PKTUSB": mode = DemodMode.USB; return true;
            case "LSB":
            case "PKTLSB": mode = DemodMode.LSB; return true;
            case "CW":
            case "CWR": mode = DemodMode.CW; return true;
            default: return false;
        }
    }

    public static int PassbandFor(DemodMode mode, double bandwidthHz)
    {
        if (double.IsFinite(bandwidthHz) && bandwidthHz >= 100) return (int)Math.Round(bandwidthHz);
        return mode switch
        {
            DemodMode.WFM => 200_000,
            DemodMode.NFM => 12_500,
            DemodMode.AM => 6_000,
            DemodMode.CW => 500,
            _ => 3_000,
        };
    }

    public static string ProcessLine(string? line, IControlHandler handler, out bool closeConnection)
    {
        closeConnection = false;
        var text = (line ?? string.Empty).Trim();
        if (text.Length == 0) return string.Empty;
        if (text.Equals("q", StringComparison.OrdinalIgnoreCase) || text.Equals("quit", StringComparison.OrdinalIgnoreCase))
        {
            closeConnection = true;
            return string.Empty;
        }

        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var command = parts[0];
        if (command.Length > 1 && command[0] == '\\')
        {
            var longCommand = command[1..].ToLowerInvariant();
            if (longCommand == "dump_state")
            {
                var state = handler.GetState();
                var mode = ControlProtocol.TryParseMode(state.Mode, out var parsed) ? parsed : DemodMode.WFM;
                var passband = PassbandFor(mode, state.BandwidthHz);
                return "1\n0\n0\n0\n0\n0\n0\n0\n" +
                       string.Create(CultureInfo.InvariantCulture, $"{Math.Round(state.FrequencyHz):0}\n") +
                       $"{ModeName(mode)} {passband}\n" +
                       "0\n0\n0\n0\n0\n0\n0\n0\n0\n0\n0\n0\n0\n0\n0\n0\n";
            }

            if (longCommand == "dump_caps")
            {
                return "Caps:\n" +
                       "Model: AetherSDR\n" +
                       "Manufacturer: AetherSDR\n" +
                       $"Version: {typeof(CatProtocol).Assembly.GetName().Version}\n" +
                       "Can get frequency: Y\n" +
                       "Can set frequency: Y\n" +
                       "Can get mode: Y\n" +
                       "Can set mode: Y\n" +
                       "Can get vfo: Y\n" +
                       "Can set vfo: Y\n" +
                       "Can get ptt: Y\n" +
                       "Can set ptt: Y\n" +
                       "Can get rit: Y\n" +
                       "Can set rit: Y\n" +
                       "Can get split: Y\n" +
                       "Can set split: Y\n" +
                       "Can get level: Y\n" +
                       "Can set level: Y\n" +
                       "Can get info: Y\n";
            }

            if (longCommand == "get_info")
            {
                var state = handler.GetState();
                var infoKey = parts.Length >= 2 ? parts[1].Trim().ToLowerInvariant() : string.Empty;
                var mode = ControlProtocol.TryParseMode(state.Mode, out var parsed) ? parsed : DemodMode.WFM;
                var version = typeof(CatProtocol).Assembly.GetName().Version?.ToString() ?? "1.0";
                return infoKey switch
                {
                    "version" => $"AetherSDR {version}",
                    "model" or "mfg" or "manufacturer" => "AetherSDR",
                    "status" => $"RX {Math.Round(state.FrequencyHz):0} {ModeName(mode)} PTT {(state.Ptt ? 1 : 0)} RIT {(state.RitEnabled ? 1 : 0)} {Math.Round(state.RitOffsetHz):0} SPLIT {(state.Split ? 1 : 0)}",
                    _ => $"AetherSDR {version}; RX {Math.Round(state.FrequencyHz):0} Hz {ModeName(mode)}; PTT {(state.Ptt ? 1 : 0)}; RIT {Math.Round(state.RitOffsetHz):0} Hz; Split {(state.Split ? 1 : 0)}",
                };
            }

            if (longCommand == "get_vfo") return "VFOA";
            if (longCommand == "set_vfo")
            {
                return parts.Length >= 2 && parts[1].Equals("VFOA", StringComparison.OrdinalIgnoreCase) ? "RPRT 0" : "RPRT -1";
            }

            if (longCommand == "chk_vfo") return "CHKVFO 1";
            if (longCommand == "get_freq")
            {
                return Math.Round(handler.GetState().FrequencyHz).ToString("0", CultureInfo.InvariantCulture);
            }

            if (longCommand == "set_freq")
            {
                if (parts.Length < 2 || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var hz) || hz <= 0)
                {
                    return "RPRT -1";
                }

                return handler.SetFrequency(hz) ? "RPRT 0" : "RPRT -1";
            }

            if (longCommand == "get_mode")
            {
                var state = handler.GetState();
                var mode = ControlProtocol.TryParseMode(state.Mode, out var parsed) ? parsed : DemodMode.WFM;
                return $"{ModeName(mode)} {PassbandFor(mode, state.BandwidthHz)}";
            }

            if (longCommand == "set_mode")
            {
                if (parts.Length < 2 || !TryParseMode(parts[1], out var mode)) return "RPRT -1";
                double? bandwidth = null;
                if (parts.Length >= 3 && double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var passband) && passband > 0)
                {
                    bandwidth = passband;
                }

                return handler.SetMode(mode, bandwidth) ? "RPRT 0" : "RPRT -1";
            }

            if (longCommand == "get_ptt") return handler.GetState().Ptt ? "1" : "0";
            if (longCommand == "set_ptt")
            {
                if (parts.Length < 2 || !TryParseBinary(parts[1], out var transmit)) return "RPRT -1";
                return handler.SetPtt(transmit) ? "RPRT 0" : "RPRT -1";
            }

            if (longCommand == "get_rit")
            {
                var state = handler.GetState();
                return Math.Round(state.RitOffsetHz).ToString("0", CultureInfo.InvariantCulture);
            }

            if (longCommand == "set_rit")
            {
                if (parts.Length < 2 || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var offset) || !double.IsFinite(offset))
                {
                    return "RPRT -1";
                }

                return handler.SetRit(offset) ? "RPRT 0" : "RPRT -1";
            }

            if (longCommand == "get_split_vfo")
            {
                var state = handler.GetState();
                return $"{(state.Split ? 1 : 0)} VFOA";
            }

            if (longCommand == "set_split_vfo")
            {
                if (parts.Length < 2 || !TryParseBinary(parts[1], out var split)) return "RPRT -1";
                return handler.SetSplit(split) ? "RPRT 0" : "RPRT -1";
            }

            return "RPRT -1";
        }

        switch (command)
        {
            case "f":
                return Math.Round(handler.GetState().FrequencyHz).ToString("0", CultureInfo.InvariantCulture);
            case "F":
            {
                if (parts.Length < 2 || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var hz) || hz <= 0)
                {
                    return "RPRT -1";
                }

                return handler.SetFrequency(hz) ? "RPRT 0" : "RPRT -1";
            }
            case "m":
            {
                var state = handler.GetState();
                var mode = ControlProtocol.TryParseMode(state.Mode, out var parsed) ? parsed : DemodMode.WFM;
                return $"{ModeName(mode)} {PassbandFor(mode, state.BandwidthHz)}";
            }
            case "M":
            {
                if (parts.Length < 2 || !TryParseMode(parts[1], out var mode)) return "RPRT -1";
                double? bandwidth = null;
                if (parts.Length >= 3 && double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var passband) && passband > 0)
                {
                    bandwidth = passband;
                }

                return handler.SetMode(mode, bandwidth) ? "RPRT 0" : "RPRT -1";
            }
            case "v":
                return "VFOA";
            case "V":
                return parts.Length >= 2 && parts[1].Equals("VFOA", StringComparison.OrdinalIgnoreCase) ? "RPRT 0" : "RPRT -1";
            case "t":
                return handler.GetState().Ptt ? "1" : "0";
            case "T":
            {
                if (parts.Length < 2 || !TryParseBinary(parts[1], out var transmit)) return "RPRT -1";
                return handler.SetPtt(transmit) ? "RPRT 0" : "RPRT -1";
            }
            case "j":
            {
                var state = handler.GetState();
                return Math.Round(state.RitOffsetHz).ToString("0", CultureInfo.InvariantCulture);
            }
            case "J":
            {
                if (parts.Length < 2 || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var ritHz) || !double.IsFinite(ritHz))
                {
                    return "RPRT -1";
                }

                return handler.SetRit(ritHz) ? "RPRT 0" : "RPRT -1";
            }
            case "z":
                return handler.GetState().Split ? "1" : "0";
            case "Z":
            {
                if (parts.Length < 2 || !TryParseBinary(parts[1], out var split)) return "RPRT -1";
                return handler.SetSplit(split) ? "RPRT 0" : "RPRT -1";
            }
            case "l":
            {
                if (parts.Length < 2) return "RPRT -1";
                var state = handler.GetState();
                var level = parts[1].ToUpperInvariant();
                return level switch
                {
                    "STRENGTH" => state.SignalDbfs.ToString("0.0", CultureInfo.InvariantCulture),
                    "AF" or "VOL" => (state.Volume * 100.0).ToString("0.0", CultureInfo.InvariantCulture),
                    "SQL" => state.SquelchDb.ToString("0.0", CultureInfo.InvariantCulture),
                    _ => "RPRT -1",
                };
            }
            case "L":
            {
                if (parts.Length < 3) return "RPRT -1";
                if (!double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) return "RPRT -1";
                var level = parts[1].ToUpperInvariant();
                if (level is "AF" or "VOL")
                {
                    if (value > 1.0) value /= 100.0;
                    return handler.SetVolume(Math.Clamp(value, 0.0, 1.0)) ? "RPRT 0" : "RPRT -1";
                }

                if (level == "SQL") return handler.SetSquelch(value) ? "RPRT 0" : "RPRT -1";
                return "RPRT -1";
            }
            case "?":
            case "_":
                return "RPRT 0";
            default:
                return "RPRT -1";
        }
    }

    private static bool TryParseBinary(string? text, out bool value)
    {
        value = false;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var trimmed = text.Trim();
        if (trimmed == "1" || trimmed.Equals("true", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("on", StringComparison.OrdinalIgnoreCase))
        {
            value = true;
            return true;
        }

        if (trimmed == "0" || trimmed.Equals("false", StringComparison.OrdinalIgnoreCase) || trimmed.Equals("off", StringComparison.OrdinalIgnoreCase))
        {
            value = false;
            return true;
        }

        return false;
    }
}
