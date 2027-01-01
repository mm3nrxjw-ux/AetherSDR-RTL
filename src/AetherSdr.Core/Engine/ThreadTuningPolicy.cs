using System.Diagnostics;
using System.Runtime.InteropServices;

namespace AetherSdr.Core.Engine;

public enum DspThreadPriority
{
    Lowest,
    BelowNormal,
    Normal,
    AboveNormal,
    Highest,
}

public readonly record struct DspThreadTuningResult(
    DspThreadPriority RequestedPriority,
    int RequestedAffinityCore,
    DspThreadPriority AppliedPriority,
    int AppliedAffinityCore,
    bool PriorityApplied,
    bool AffinityApplied,
    string Message);

public static class ThreadTuningPolicy
{
    public const DspThreadPriority DefaultPriority = DspThreadPriority.Normal;
    public const int DefaultAffinityCore = -1;
    public const int MaxSupportedCores = 64;

    public static DspThreadPriority NormalizePriority(DspThreadPriority priority) =>
        Enum.IsDefined(priority) ? priority : DefaultPriority;

    public static int NormalizeAffinityCore(int coreIndex, int? processorCount = null)
    {
        var count = Math.Clamp(processorCount ?? Environment.ProcessorCount, 1, MaxSupportedCores);
        return coreIndex >= 0 && coreIndex < count ? coreIndex : DefaultAffinityCore;
    }

    public static string PriorityLabel(DspThreadPriority priority) =>
        NormalizePriority(priority) switch
        {
            DspThreadPriority.Lowest => "Lowest",
            DspThreadPriority.BelowNormal => "Below normal",
            DspThreadPriority.AboveNormal => "Above normal",
            DspThreadPriority.Highest => "Highest",
            _ => "Normal",
        };

    public static string AffinityLabel(int coreIndex, int? processorCount = null)
    {
        var normalized = NormalizeAffinityCore(coreIndex, processorCount);
        return normalized < 0 ? "Auto (any core)" : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Core {normalized}");
    }

    public static string FormatSummary(DspThreadPriority priority, int affinityCore, int? processorCount = null) =>
        $"{PriorityLabel(priority)} · {AffinityLabel(affinityCore, processorCount)}";

    public static ThreadPriority ToThreadPriority(DspThreadPriority priority) =>
        NormalizePriority(priority) switch
        {
            DspThreadPriority.Lowest => ThreadPriority.Lowest,
            DspThreadPriority.BelowNormal => ThreadPriority.BelowNormal,
            DspThreadPriority.AboveNormal => ThreadPriority.AboveNormal,
            DspThreadPriority.Highest => ThreadPriority.Highest,
            _ => ThreadPriority.Normal,
        };

    public static ulong AffinityMask(int coreIndex)
    {
        if (coreIndex < 0 || coreIndex >= MaxSupportedCores) return 0;
        return 1UL << coreIndex;
    }
}

public static class DspThreadTuner
{
    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentThread();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern UIntPtr SetThreadAffinityMask(IntPtr hThread, UIntPtr dwThreadAffinityMask);

    public static DspThreadTuningResult ApplyToCurrentThread(
        DspThreadPriority priority,
        int affinityCore,
        int? processorCount = null)
    {
        var requestedPriority = ThreadTuningPolicy.NormalizePriority(priority);
        var requestedCore = ThreadTuningPolicy.NormalizeAffinityCore(affinityCore, processorCount);
        var priorityApplied = false;
        try
        {
            Thread.CurrentThread.Priority = ThreadTuningPolicy.ToThreadPriority(requestedPriority);
            priorityApplied = true;
        }
        catch
        {
            priorityApplied = false;
        }

        var appliedCore = requestedCore;
        var affinityApplied = requestedCore < 0;
        if (requestedCore >= 0)
        {
            if (OperatingSystem.IsWindows())
            {
                try
                {
                    var mask = ThreadTuningPolicy.AffinityMask(requestedCore);
                    var previous = SetThreadAffinityMask(GetCurrentThread(), new UIntPtr(mask));
                    if (previous != UIntPtr.Zero)
                    {
                        affinityApplied = true;
                    }
                    else
                    {
                        appliedCore = -1;
                        affinityApplied = false;
                    }
                }
                catch
                {
                    appliedCore = -1;
                    affinityApplied = false;
                }
            }
            else
            {
                appliedCore = -1;
                affinityApplied = false;
            }
        }

        var appliedPriority = priorityApplied ? requestedPriority : DspThreadPriority.Normal;
        var message = ThreadTuningPolicy.FormatSummary(appliedPriority, appliedCore, processorCount) +
            (priorityApplied ? string.Empty : " · priority change unavailable") +
            (affinityApplied ? string.Empty : " · affinity change unavailable");
        return new DspThreadTuningResult(
            requestedPriority,
            requestedCore,
            appliedPriority,
            appliedCore,
            priorityApplied,
            affinityApplied,
            message);
    }
}
