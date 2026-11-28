using Terraria;
using Terraria.ModLoader;
using LeekFix.Config;

namespace LeekFix.Systems;

/// <summary>
/// At exactly 1.0× zoom tModLoader draws every visible tile directly to the screen
/// every frame. Vanilla already has a four-draw-call cached path (the same one used
/// when zoomed in); this option selects it without changing zoom.
///
/// This is a visual refresh-rate trade-off: tile layers update every four draw calls
/// (about 15 Hz at 60 FPS) while entities/UI stay at full rate. It never changes
/// gameplay; it is off by default because some players notice the tile animation.
/// </summary>
public sealed class VanillaTileCacheSystem : ModSystem
{
    private static bool _applied;
    private static bool _originalLightingEveryFrame;

    public override void PostSetupContent()
    {
        Refresh();
    }

    public override void OnWorldLoad()
    {
        Refresh();
    }

    public override void Unload()
    {
        Restore();
    }

    public static void Refresh()
    {
        if (LeekConfig.Instance?.UseVanillaTileCacheAtMinZoom == true)
        {
            Apply();
        }
        else
        {
            Restore();
        }
    }

    private static void Apply()
    {
        if (_applied)
        {
            return;
        }

        _originalLightingEveryFrame = Main.LightingEveryFrame;
        Main.LightingEveryFrame = false;
        _applied = true;
        Log("Vanilla tile cache enabled at minimum zoom (tile layers update every 4 draws).");
    }

    private static void Restore()
    {
        if (!_applied)
        {
            return;
        }

        Main.LightingEveryFrame = _originalLightingEveryFrame;
        _applied = false;
        Log("Vanilla tile cache disabled; restored LightingEveryFrame.");
    }

    private static void Log(string message)
    {
        LeekFixMod.Instance?.Logger.Info(message);
    }
}
