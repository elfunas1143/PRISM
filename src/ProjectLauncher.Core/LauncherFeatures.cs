namespace ProjectLauncher.Core;

/// <summary>
/// Central switch for features the user has suspended (redesign phase R0, 2026-12-08). A suspended feature keeps its
/// code, its tests and the user's data; only its entry points, screens and automatic processes are turned off.
/// To bring one back, set its default to <c>true</c> here and follow docs/archive/redesign/REDESIGN_DECISIONS.md.
/// </summary>
public static class LauncherFeatures
{
    /// <summary>Default of <see cref="CommunityContent"/>: suspended by the user's decision (R0).</summary>
    public const bool CommunityContentDefault = false;

    /// <summary>Default of <see cref="PerformanceMonitor"/>: suspended by the user's decision (R0).</summary>
    public const bool PerformanceMonitorDefault = false;

    /// <summary>
    /// Community packages (phase 11): the universal menu entry, the package manager, the widget editor, the automatic
    /// installation of the official package and the use of package models, templates, widgets and decorations.
    /// Installed packages and choices stay in the database and in <c>data/packages</c>.
    /// </summary>
    public static bool CommunityContent { get; set; } = CommunityContentDefault;

    /// <summary>
    /// The user-facing performance panel (processor, memory, battery and launcher FPS) of the universal menu. The FPS
    /// limit, VSync, hardware detection, logs and the development benchmark (scripts/Benchmark.ps1) do not depend on it.
    /// </summary>
    public static bool PerformanceMonitor { get; set; } = PerformanceMonitorDefault;
}
