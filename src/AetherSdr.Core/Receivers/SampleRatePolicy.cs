namespace AetherSdr.Core.Receivers;

public static class SampleRatePolicy
{
    public const uint MinCustomRate = 900_000;
    public const uint MaxCustomRate = 3_200_000;

    public static readonly uint[] Presets =
    {
        1_024_000,
        1_536_000,
        2_048_000,
        2_400_000,
        2_560_000,
    };

    public static bool IsValidCustomRate(uint rate) => rate >= MinCustomRate && rate <= MaxCustomRate;

    public static uint NearestPreset(uint requested)
    {
        var best = Presets[0];
        var bestDistance = Math.Abs((long)requested - best);
        for (var i = 1; i < Presets.Length; i++)
        {
            var distance = Math.Abs((long)requested - Presets[i]);
            if (distance < bestDistance)
            {
                best = Presets[i];
                bestDistance = distance;
            }
        }

        return best;
    }
}
