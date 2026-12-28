namespace AetherSdr.Core.Dsp;

/// <summary>
/// Classifies the waveform around the VFO from a full-span FFT spectrum and selects a demodulation mode.
/// </summary>
public static class ModeDetector
{
    public const double WfmBandwidthHz = 200_000.0;
    public const double NfmBandwidthHz = 12_500.0;
    public const double AmBandwidthHz = 10_000.0;
    public const double SsbBandwidthHz = 2_400.0;
    private const double MinWindowSnr = 2.5;

    public static bool TryDetect(
        ReadOnlySpan<float> spectrum,
        double sampleRate,
        double vfoOffsetHz,
        out DemodMode mode,
        out double bandwidthHz)
    {
        mode = DemodMode.WFM;
        bandwidthHz = WfmBandwidthHz;

        var size = spectrum.Length;
        if (size < 16 || sampleRate <= 0) return false;

        var binHz = sampleRate / size;
        var half = size / 2;

        var referenceStart = Math.Min(250_000.0, 0.4 * sampleRate);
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

        var wideHalf = Math.Min(120_000.0, 0.45 * sampleRate);
        double widePower = 0;
        var wideCount = 0;
        var minOccupied = double.MaxValue;
        var maxOccupied = double.MinValue;
        var occupiedThreshold = noiseMeanPower * 4.0;
        for (var i = 0; i < size; i++)
        {
            var rel = (i - half) * binHz - vfoOffsetHz;
            if (Math.Abs(rel) > wideHalf) continue;
            var power = Math.Pow(10.0, spectrum[i] / 10.0);
            widePower += power;
            wideCount++;
            if (power >= occupiedThreshold)
            {
                if (rel < minOccupied) minOccupied = rel;
                if (rel > maxOccupied) maxOccupied = rel;
            }
        }

        if (wideCount > 0)
        {
            var wideSnr = widePower / (noiseMeanPower * wideCount);
            var occupiedSpan = maxOccupied > minOccupied ? maxOccupied - minOccupied : 0;
            if (wideSnr >= 8.0 && occupiedSpan >= 80_000.0)
            {
                mode = DemodMode.WFM;
                bandwidthHz = WfmBandwidthHz;
                return true;
            }
        }

        const double sidebandLow = 500.0;
        const double sidebandHigh = 6000.0;
        const double centerHalf = 500.0;
        double centerPower = 0;
        double upperPower = 0;
        double lowerPower = 0;
        var centerCount = 0;
        var upperCount = 0;
        var lowerCount = 0;
        for (var i = 0; i < size; i++)
        {
            var rel = (i - half) * binHz - vfoOffsetHz;
            var power = Math.Pow(10.0, spectrum[i] / 10.0);
            if (Math.Abs(rel) <= centerHalf)
            {
                centerPower += power;
                centerCount++;
            }
            else if (rel >= sidebandLow && rel <= sidebandHigh)
            {
                upperPower += power;
                upperCount++;
            }
            else if (rel <= -sidebandLow && rel >= -sidebandHigh)
            {
                lowerPower += power;
                lowerCount++;
            }
        }

        var centerSnr = centerCount > 0 ? centerPower / (noiseMeanPower * centerCount) : 0;
        var upperSnr = upperCount > 0 ? upperPower / (noiseMeanPower * upperCount) : 0;
        var lowerSnr = lowerCount > 0 ? lowerPower / (noiseMeanPower * lowerCount) : 0;
        var sidebandPower = upperPower + lowerPower;
        var maxSnr = Math.Max(centerSnr, Math.Max(upperSnr, lowerSnr));
        if (maxSnr < MinWindowSnr) return false;

        if (upperSnr >= MinWindowSnr && upperPower > 4.0 * lowerPower && upperPower > 2.0 * centerPower)
        {
            mode = DemodMode.USB;
            bandwidthHz = SsbBandwidthHz;
            return true;
        }

        if (lowerSnr >= MinWindowSnr && lowerPower > 4.0 * upperPower && lowerPower > 2.0 * centerPower)
        {
            mode = DemodMode.LSB;
            bandwidthHz = SsbBandwidthHz;
            return true;
        }

        var ratio = lowerPower > 0 ? upperPower / lowerPower : double.PositiveInfinity;
        var symmetric = ratio >= 0.25 && ratio <= 4.0;
        if (symmetric)
        {
            if (centerSnr >= 3.0 && centerPower > sidebandPower)
            {
                mode = DemodMode.AM;
                bandwidthHz = AmBandwidthHz;
                return true;
            }

            if (upperSnr >= MinWindowSnr || lowerSnr >= MinWindowSnr)
            {
                mode = DemodMode.NFM;
                bandwidthHz = NfmBandwidthHz;
                return true;
            }
        }

        if (centerSnr >= 3.0 && centerPower > sidebandPower)
        {
            mode = DemodMode.AM;
            bandwidthHz = AmBandwidthHz;
            return true;
        }

        if (upperSnr >= MinWindowSnr || lowerSnr >= MinWindowSnr)
        {
            mode = upperPower >= lowerPower ? DemodMode.USB : DemodMode.LSB;
            bandwidthHz = SsbBandwidthHz;
            return true;
        }

        return false;
    }
}
