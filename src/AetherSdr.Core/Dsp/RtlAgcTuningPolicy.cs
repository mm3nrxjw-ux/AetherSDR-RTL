namespace AetherSdr.Core.Dsp;

/// <summary>
/// RTL2832U analog AGC (AAGC) register policy. Maps the user threshold, attack, and decay
/// controls onto the take-over point (vtop1) and loop gain registers (loop_gain2, loop_gain1).
/// </summary>
public static class RtlAgcTuningPolicy
{
    public const int MinThreshold = 0;
    public const int MaxThreshold = 63;
    public const int DefaultThreshold = 16;

    public const int MinAttack = 0;
    public const int MaxAttack = 26;
    public const int DefaultAttack = 20;

    public const int MinDecay = 0;
    public const int MaxDecay = 31;
    public const int DefaultDecay = 12;

    public static int NormalizeThreshold(int value) =>
        value < MinThreshold ? MinThreshold : value > MaxThreshold ? MaxThreshold : value;

    public static int NormalizeAttack(int value) =>
        value < MinAttack ? MinAttack : value > MaxAttack ? MaxAttack : value;

    public static int NormalizeDecay(int value) =>
        value < MinDecay ? MinDecay : value > MaxDecay ? MaxDecay : value;

    public static byte EncodeAgcControl(int attack, bool enabled)
    {
        var normalized = NormalizeAttack(attack);
        if (!enabled) return 0;
        return (byte)(0xC0 | ((normalized & 0x0F) << 1));
    }

    public static byte EncodeAgcControlHighBit(int attack) =>
        (byte)(((NormalizeAttack(attack) >> 4) & 0x01) << 7);

    public static byte EncodeLoopGain1(int decay) =>
        (byte)((NormalizeDecay(decay) & 0x1F) << 1);

    public static byte EncodeVtop1(int threshold) =>
        (byte)(NormalizeThreshold(threshold) & 0x3F);

    public static byte MergeHighBit(byte current, int attack) =>
        (byte)((current & 0x7F) | EncodeAgcControlHighBit(attack));

    public static byte MergeLoopGain1(byte current, int decay) =>
        (byte)((current & 0xC1) | EncodeLoopGain1(decay));

    public static byte MergeVtop1(byte current, int threshold) =>
        (byte)((current & 0xC0) | EncodeVtop1(threshold));
}
