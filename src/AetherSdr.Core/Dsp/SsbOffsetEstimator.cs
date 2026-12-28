namespace AetherSdr.Core.Dsp;

/// <summary>
/// Estimates the passband-centre offset of an SSB signal from a full-span FFT spectrum.
/// </summary>
public static class SsbOffsetEstimator
{
    public const double MinOffsetHz = 500.0;
    public const double MaxOffsetHz = 5000.0;
    private const double MinWindowSnr = 2.5;

    public static bool TryEstimate(
        ReadOnlySpan<float> spectrum,
        double sampleRate,
        double vfoOffsetHz,
        DemodMode mode,
        double bandwidthHz,
        out double offsetHz)
    {
        offsetHz = 0;
        if (mode is not (DemodMode.USB or DemodMode.LSB)) return false;

        var size = spectrum.Length;
        if (size < 16 || sampleRate <= 0) return false;

        var binHz = sampleRate / size;
        var half = size / 2;
        var sign = mode == DemodMode.USB ? 1.0 : -1.0;
        var bandwidth = Math.Max(500.0, bandwidthHz);
        var minOffset = Math.Min(MaxOffsetHz, Math.Max(MinOffsetHz, bandwidth * 0.5));
        var referenceStart = MaxOffsetHz + bandwidth * 0.5 + 1000.0;

        var noiseValues = new List<float>(size);
        for (var i = 0; i < size; i++)
        {
            var rel = (i - half) * binHz - vfoOffsetHz;
            if (Math.Abs(rel) >= referenceStart)
            {
                noiseValues.Add(spectrum[i]);
            }
        }

        double medianDb;
        if (noiseValues.Count > 0)
        {
            noiseValues.Sort();
            medianDb = noiseValues[noiseValues.Count / 2];
        }
        else
        {
            medianDb = -120.0;
        }

        var medianPower = Math.Pow(10.0, medianDb / 10.0);
        var noiseMeanPower = Math.Max(medianPower / Math.Log(2.0), 1e-20);

        var sideFrequencies = new List<double>();
        var powers = new List<double>();
        var maxSide = MaxOffsetHz + bandwidth * 0.5;
        for (var i = 0; i < size; i++)
        {
            var rel = (i - half) * binHz - vfoOffsetHz;
            var side = sign * rel;
            if (side < 0 || side > maxSide) continue;
            sideFrequencies.Add(side);
            powers.Add(Math.Pow(10.0, spectrum[i] / 10.0));
        }

        if (sideFrequencies.Count == 0) return false;

        var bestSum = 0.0;
        var bestOffset = minOffset;
        var bestCount = 0;
        for (var candidate = minOffset; candidate <= MaxOffsetHz + 1e-9; candidate += binHz)
        {
            var low = candidate - bandwidth * 0.5;
            var high = candidate + bandwidth * 0.5;
            double sum = 0;
            var count = 0;
            for (var j = 0; j < sideFrequencies.Count; j++)
            {
                var frequency = sideFrequencies[j];
                if (frequency < low || frequency > high) continue;
                sum += powers[j];
                count++;
            }

            if (count > 0 && sum > bestSum)
            {
                bestSum = sum;
                bestOffset = candidate;
                bestCount = count;
            }
        }

        if (bestCount < 2 || bestSum < noiseMeanPower * bestCount * MinWindowSnr) return false;

        var bestLow = bestOffset - bandwidth * 0.5;
        var bestHigh = bestOffset + bandwidth * 0.5;
        double weightSum = 0;
        double frequencySum = 0;
        for (var j = 0; j < sideFrequencies.Count; j++)
        {
            var frequency = sideFrequencies[j];
            if (frequency < bestLow || frequency > bestHigh) continue;
            var weight = Math.Max(0.0, powers[j] - noiseMeanPower);
            if (weight <= 0) continue;
            weightSum += weight;
            frequencySum += weight * frequency;
        }

        var estimated = weightSum > 0 ? frequencySum / weightSum : bestOffset;
        offsetHz = Math.Clamp(estimated, minOffset, MaxOffsetHz);
        return true;
    }
}
