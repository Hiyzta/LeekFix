using System;
using Terraria.ModLoader;

namespace SodiumTerraria.Systems;

public static class ModCompat
{
    public static void Detect(Mod mod)
    {
        Log(mod, "HighFPSSupport");
        Log(mod, "Nitrate");
        Log(mod, "NotQuiteNitrate");
        Log(mod, "CalamityMod");
        Log(mod, "ThoriumMod");
        Log(mod, "Lights");
        Log(mod, "BetterZoom");
        Log(mod, "SharedWorlds");
    }

    private static void Log(Mod mod, string name)
    {
        if (ModLoader.TryGetMod(name, out Mod? other))
        {
            mod.Logger.Info($"Compatibility: detected {name} {other.Version}");
        }
    }
}
