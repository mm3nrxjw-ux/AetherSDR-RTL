using System.Globalization;
using AetherSdr.Core.Dsp;
using AetherSdr.Core.Settings;

namespace AetherSdr.Core.Startup;

public sealed class CommandLineOptions
{
    public const double MinFrequencyHz = 500_000.0;
    public const double MaxFrequencyHz = 1_766_000_000.0;
    public const int MinExitAfterSeconds = 1;
    public const int MaxExitAfterSeconds = 86_400;

    public double? StartFrequencyHz { get; init; }
    public DemodMode? Mode { get; init; }
    public string? ProfilePath { get; init; }
    public string? ProfileName { get; init; }
    public bool Headless { get; init; }
    public int? ExitAfterSeconds { get; init; }
    public bool Help { get; init; }
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();

    public const string Usage = @"AetherSDR command-line options:

  --frequency, --freq, -f <MHz>     Start at a frequency in MHz (for example 27.555)
  --mode, -m <mode>                 Start mode: WFM, NFM, AM, USB, LSB, or CW
  --profile, -p <name|path>         Load and save a named JSON profile or a profile path
  --headless                        Start the receiver without showing the main window
  --exit-after <seconds>            Exit automatically after the specified number of seconds
  --help, -h                        Show this help text

Options may use --name=value syntax. Unknown or invalid options are logged as warnings and ignored.";

    public static CommandLineOptions Parse(IEnumerable<string>? args)
    {
        var tokens = (args ?? Array.Empty<string>()).Where(a => a != null).ToList();
        double? frequencyHz = null;
        DemodMode? mode = null;
        string? profilePath = null;
        var headless = false;
        int? exitAfter = null;
        var help = false;
        var warnings = new List<string>();

        for (var i = 0; i < tokens.Count; i++)
        {
            var raw = tokens[i].Trim();
            if (raw.Length == 0) continue;
            if (raw is "/?" or "/help")
            {
                help = true;
                continue;
            }

            if (!raw.StartsWith('-'))
            {
                warnings.Add($"Unexpected argument: {raw}");
                continue;
            }

            var option = raw;
            string? inlineValue = null;
            var equals = raw.IndexOf('=');
            if (equals > 0)
            {
                option = raw[..equals];
                inlineValue = raw[(equals + 1)..];
            }

            var name = option.ToLowerInvariant();
            string? TakeValue()
            {
                if (inlineValue != null) return inlineValue;
                if (i + 1 >= tokens.Count) return null;
                var next = tokens[i + 1];
                if (next.StartsWith("--", StringComparison.Ordinal)) return null;
                i++;
                return next;
            }

            switch (name)
            {
                case "--frequency":
                case "--freq":
                case "-f":
                {
                    var value = TakeValue();
                    if (string.IsNullOrWhiteSpace(value))
                    {
                        warnings.Add($"Missing value for {option}");
                        break;
                    }

                    if (TryParseFrequencyHz(value, out var parsed))
                    {
                        frequencyHz = Math.Clamp(parsed, MinFrequencyHz, MaxFrequencyHz);
                    }
                    else
                    {
                        warnings.Add($"Invalid frequency '{value}'; expected MHz such as 27.555");
                    }
                    break;
                }
                case "--mode":
                case "-m":
                {
                    var value = TakeValue();
                    if (string.IsNullOrWhiteSpace(value))
                    {
                        warnings.Add($"Missing value for {option}");
                        break;
                    }

                    if (Enum.TryParse<DemodMode>(value.Trim(), ignoreCase: true, out var parsedMode) &&
                        Enum.IsDefined(typeof(DemodMode), parsedMode))
                    {
                        mode = parsedMode;
                    }
                    else
                    {
                        warnings.Add($"Invalid mode '{value}'; expected WFM, NFM, AM, USB, LSB, or CW");
                    }
                    break;
                }
                case "--profile":
                case "-p":
                {
                    var value = TakeValue();
                    if (string.IsNullOrWhiteSpace(value))
                    {
                        warnings.Add($"Missing value for {option}");
                        break;
                    }

                    var path = ProfileStore.ResolvePath(value);
                    if (path.Length == 0)
                    {
                        warnings.Add($"Invalid profile '{value}'");
                    }
                    else
                    {
                        profilePath = path;
                    }
                    break;
                }
                case "--headless":
                case "--no-ui":
                    headless = inlineValue == null || !string.Equals(inlineValue, "false", StringComparison.OrdinalIgnoreCase);
                    break;
                case "--exit-after":
                case "--duration":
                {
                    var value = TakeValue();
                    if (string.IsNullOrWhiteSpace(value) ||
                        !int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) ||
                        seconds < MinExitAfterSeconds || seconds > MaxExitAfterSeconds)
                    {
                        warnings.Add($"Invalid exit-after value '{value}'; expected {MinExitAfterSeconds}-{MaxExitAfterSeconds} seconds");
                    }
                    else
                    {
                        exitAfter = seconds;
                    }
                    break;
                }
                case "--help":
                case "-h":
                    help = true;
                    break;
                default:
                    warnings.Add($"Unknown option: {option}");
                    break;
            }
        }

        return new CommandLineOptions
        {
            StartFrequencyHz = frequencyHz,
            Mode = mode,
            ProfilePath = profilePath,
            ProfileName = profilePath == null ? null : ProfileStore.DisplayName(profilePath),
            Headless = headless,
            ExitAfterSeconds = exitAfter,
            Help = help,
            Warnings = warnings,
        };
    }

    public static bool TryParseFrequencyHz(string text, out double frequencyHz)
    {
        frequencyHz = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var value = text.Trim().ToLowerInvariant().Replace(" ", string.Empty).Replace(",", string.Empty).Replace("_", string.Empty);
        var multiplier = 1_000_000.0;
        if (value.EndsWith("mhz", StringComparison.Ordinal))
        {
            value = value[..^3];
            multiplier = 1_000_000.0;
        }
        else if (value.EndsWith("khz", StringComparison.Ordinal))
        {
            value = value[..^3];
            multiplier = 1_000.0;
        }
        else if (value.EndsWith("hz", StringComparison.Ordinal))
        {
            value = value[..^2];
            multiplier = 1.0;
        }

        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ||
            !double.IsFinite(number) || number < 0)
        {
            return false;
        }

        frequencyHz = number * multiplier;
        return frequencyHz >= MinFrequencyHz && frequencyHz <= MaxFrequencyHz;
    }
}

public static class CommandLineRuntime
{
    public static CommandLineOptions Options { get; set; } = CommandLineOptions.Parse(Array.Empty<string>());
}
