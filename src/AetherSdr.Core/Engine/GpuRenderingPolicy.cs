namespace AetherSdr.Core.Engine;

public static class GpuRenderingPolicy
{
    public const bool DefaultEnabled = true;

    public static string RenderTierLabel(int renderTier) => renderTier switch
    {
        >= 2 => $"tier {renderTier} (full hardware acceleration)",
        1 => "tier 1 (partial hardware acceleration)",
        _ => "tier 0 (software fallback)",
    };

    public static bool IsHardwareAccelerated(bool enabled, int renderTier) => enabled && renderTier > 0;

    public static bool IsRestartRequired(bool configuredEnabled, bool appliedEnabled) =>
        configuredEnabled != appliedEnabled;

    public static string FormatPendingHint(bool enabled, bool appliedEnabled) =>
        $"Restart AetherSDR to apply GPU rendering {(enabled ? "on" : "off")} (currently {(appliedEnabled ? "on" : "off")})";

    public static string FormatSummary(bool enabled, int renderTier)
    {
        if (!enabled) return "GPU rendering: off · software rendering";
        return IsHardwareAccelerated(enabled, renderTier)
            ? $"GPU rendering: on · hardware accelerated ({RenderTierLabel(renderTier)})"
            : $"GPU rendering: on · {RenderTierLabel(renderTier)}";
    }

    public static string FormatHint(bool enabled, int renderTier)
    {
        if (!enabled) return "Software rendering · GPU acceleration disabled";
        return IsHardwareAccelerated(enabled, renderTier)
            ? $"Hardware-accelerated spectrum and waterfall · {RenderTierLabel(renderTier)}"
            : $"GPU requested but unavailable · {RenderTierLabel(renderTier)}";
    }
}
