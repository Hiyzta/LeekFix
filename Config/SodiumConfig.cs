using System.ComponentModel;
using Terraria.ModLoader.Config;
using Terraria.ModLoader;
using SodiumTerraria.Systems;

namespace SodiumTerraria.Config;

public sealed class SodiumConfig : ModConfig
{
    public static SodiumConfig? Instance { get; private set; }

    public override ConfigScope Mode => ConfigScope.ClientSide;

    [Header("Performance")]
    [DefaultValue(true)]
    public bool EnableMapBudget { get; set; } = true;

    [Range(1, 5)]
    [DefaultValue(3)]
    public int MapDrawBudgetMs { get; set; } = 3;

    [DefaultValue(false)]
    public bool EnableSaveGuard { get; set; }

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
    }
}
