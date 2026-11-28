using Terraria.ModLoader;
using LeekFix.Systems;

namespace LeekFix;

public sealed class LeekFixMod : Mod
{
    public static LeekFixMod Instance { get; private set; } = null!;

    public override void Load()
    {
        Instance = this;
    }

    public override void PostSetupContent()
    {
        ModCompat.Detect(this);
        MapBudgetSystem.Refresh();
        VanillaTileCacheSystem.Refresh();
        TileRefreshSystem.Refresh();
        LightingThrottleSystem.Refresh();
    }
}
