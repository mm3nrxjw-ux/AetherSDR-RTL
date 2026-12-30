namespace AetherSdr.Core.Dsp;

public enum DcOffsetMode
{
    Off,
    Auto,
    Manual,
}

public readonly record struct DcOffsetCorrection(double IOffset, double QOffset)
{
    public static DcOffsetCorrection None => default;
}

public static class DcOffsetPolicy
{
    public const double MinManualOffset = -50.0;
    public const double MaxManualOffset = 50.0;
    public const double AutoSmoothing = 0.2;

    public static double NormalizeManualOffset(double offset) =>
        double.IsFinite(offset) ? Math.Clamp(offset, MinManualOffset, MaxManualOffset) : 0.0;
}

public sealed class DcOffsetCorrector
{
    private double _autoI;
    private double _autoQ;
    private bool _hasEstimate;

    public DcOffsetCorrection Current { get; private set; } = DcOffsetCorrection.None;

    public bool HasEstimate => _hasEstimate;

    public void Reset()
    {
        _autoI = 0.0;
        _autoQ = 0.0;
        _hasEstimate = false;
        Current = DcOffsetCorrection.None;
    }

    public DcOffsetCorrection Update(ReadOnlySpan<byte> rawIq, DcOffsetMode mode, double manualI, double manualQ)
    {
        if (mode == DcOffsetMode.Off)
        {
            Current = DcOffsetCorrection.None;
            return Current;
        }

        if (mode == DcOffsetMode.Manual)
        {
            Current = new DcOffsetCorrection(
                DcOffsetPolicy.NormalizeManualOffset(manualI),
                DcOffsetPolicy.NormalizeManualOffset(manualQ));
            return Current;
        }

        var samples = rawIq.Length / 2;
        if (samples <= 0)
        {
            Current = new DcOffsetCorrection(_autoI, _autoQ);
            return Current;
        }

        double sumI = 0.0;
        double sumQ = 0.0;
        for (var n = 0; n < samples; n++)
        {
            sumI += rawIq[n * 2] - 127.5;
            sumQ += rawIq[n * 2 + 1] - 127.5;
        }

        var meanI = sumI / samples;
        var meanQ = sumQ / samples;
        if (!_hasEstimate)
        {
            _autoI = meanI;
            _autoQ = meanQ;
            _hasEstimate = true;
        }
        else
        {
            _autoI += (meanI - _autoI) * DcOffsetPolicy.AutoSmoothing;
            _autoQ += (meanQ - _autoQ) * DcOffsetPolicy.AutoSmoothing;
        }

        Current = new DcOffsetCorrection(_autoI, _autoQ);
        return Current;
    }
}
