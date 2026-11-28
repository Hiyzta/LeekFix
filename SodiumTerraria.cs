using Terraria.ModLoader;
using SodiumTerraria.Systems;

namespace SodiumTerraria;

public sealed class SodiumTerraria : Mod
{
    public static SodiumTerraria Instance { get; private set; } = null!;

    public override void Load()
    {
        Instance = this;
    }

    public override void PostSetupContent()
    {
        ModCompat.Detect(this);
        MapBudgetSystem.Refresh();
    }
}
