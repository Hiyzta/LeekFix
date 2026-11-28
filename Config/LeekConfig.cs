using System.ComponentModel;
using Terraria.ModLoader.Config;
using Terraria.ModLoader;
using LeekFix.Systems;

namespace LeekFix.Config;

public sealed class LeekConfig : ModConfig
{
    public static LeekConfig? Instance { get; private set; }

    public override ConfigScope Mode => ConfigScope.ClientSide;

    [Header("Performance")]
    [DefaultValue(true)]
    public bool EnableMapBudget { get; set; } = true;

    [Range(1, 5)]
    [DefaultValue(3)]
    public int MapDrawBudgetMs { get; set; } = 3;

    [DefaultValue(true)]
    public bool EnableParallelMapSections { get; set; } = true;

    [DefaultValue(false)]
    public bool UseVanillaTileCacheAtMinZoom { get; set; }

    [Range(1, 4)]
    [DefaultValue(1)]
    public int TileLayerRefreshDivisor { get; set; } = 1;

    [Range(1, 4)]
    [DefaultValue(1)]
    public int LightingUpdateDivisor { get; set; } = 1;

    [DefaultValue(false)]
    public bool EnableSaveGuard { get; set; }

    [DefaultValue(false)]
    public bool UseLowLatencyGc { get; set; }

    [DefaultValue(true)]
    public bool TrimGarbageOnWorldLoad { get; set; } = true;

    [DefaultValue(false)]
    public bool CompactLohOnWorldLoad { get; set; }

    [Header("Diagnostics")]
    [DefaultValue(false)]
    public bool MetricsOverlay { get; set; }

    [DefaultValue(false)]
    public bool LogMetrics { get; set; }

    [Range(1, 60)]
    [DefaultValue(5)]
    public int MetricsLogIntervalSeconds { get; set; } = 5;

    public override void OnLoaded()
    {
        Instance = this;
    }

    public override void OnChanged()
    {
        MapBudgetSystem.Refresh();
        VanillaTileCacheSystem.Refresh();
        TileRefreshSystem.Refresh();
        LightingThrottleSystem.Refresh();
    }
}
