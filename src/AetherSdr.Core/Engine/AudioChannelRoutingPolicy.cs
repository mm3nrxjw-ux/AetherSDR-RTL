using System.Globalization;

namespace AetherSdr.Core.Engine;

public enum AudioChannelMode
{
    Stereo,
    Left,
    Right,
    MonoMix,
}

public enum AudioChannelMapping
{
    Stereo,
    Swap,
    LeftOnly,
    RightOnly,
}

public static class AudioChannelRoutingPolicy
{
    public static AudioChannelMode NormalizeMode(AudioChannelMode mode) =>
        Enum.IsDefined(typeof(AudioChannelMode), mode) ? mode : AudioChannelMode.Stereo;

    public static AudioChannelMapping NormalizeMapping(AudioChannelMapping mapping) =>
        Enum.IsDefined(typeof(AudioChannelMapping), mapping) ? mapping : AudioChannelMapping.Stereo;

    public static void Apply(short[] pcm, int frames, AudioChannelMode mode, AudioChannelMapping mapping)
    {
        mode = NormalizeMode(mode);
        mapping = NormalizeMapping(mapping);
        if (mode == AudioChannelMode.Stereo && mapping == AudioChannelMapping.Stereo) return;
        for (var i = 0; i < frames; i++)
        {
            var offset = i * 2;
            var left = pcm[offset];
            var right = pcm[offset + 1];
            switch (mode)
            {
                case AudioChannelMode.Left:
                    right = left;
                    break;
                case AudioChannelMode.Right:
                    left = right;
                    break;
                case AudioChannelMode.MonoMix:
                    var mono = (short)(((int)left + right) / 2);
                    left = mono;
                    right = mono;
                    break;
            }

            switch (mapping)
            {
                case AudioChannelMapping.Swap:
                    pcm[offset] = right;
                    pcm[offset + 1] = left;
                    break;
                case AudioChannelMapping.LeftOnly:
                    pcm[offset] = left;
                    pcm[offset + 1] = 0;
                    break;
                case AudioChannelMapping.RightOnly:
                    pcm[offset] = 0;
                    pcm[offset + 1] = right;
                    break;
                default:
                    pcm[offset] = left;
                    pcm[offset + 1] = right;
                    break;
            }
        }
    }

    public static string FormatSummary(AudioChannelMode mode, AudioChannelMapping mapping)
    {
        mode = NormalizeMode(mode);
        mapping = NormalizeMapping(mapping);
        var modeLabel = mode switch
        {
            AudioChannelMode.Left => "Left",
            AudioChannelMode.Right => "Right",
            AudioChannelMode.MonoMix => "Mono mix",
            _ => "Stereo",
        };
        var mappingLabel = mapping switch
        {
            AudioChannelMapping.Swap => "Swap L/R",
            AudioChannelMapping.LeftOnly => "Left channel only",
            AudioChannelMapping.RightOnly => "Right channel only",
            _ => "Stereo (L→L, R→R)",
        };
        return string.Create(CultureInfo.InvariantCulture, $"Channel {modeLabel} · output {mappingLabel}");
    }
}
