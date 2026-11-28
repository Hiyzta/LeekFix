using System;
using System.Reflection;
using Terraria;
using Terraria.ModLoader;
using LeekFix.Config;

namespace LeekFix.Systems;

/// <summary>
/// Optional lighting refresh throttle. Vanilla's LightingEngine runs one of four stages per
/// LightTiles call, so a divisor of 2 refreshes the lightmap every 8 draw calls (≈7.5 Hz at
/// 60 FPS) instead of every 4 (≈15 Hz). This is visual-only: light on moving objects updates
/// less often, but no gameplay/world data changes.
/// </summary>
public sealed class LightingThrottleSystem : ModSystem
{
    private delegate void LightTilesOrig(int firstX, int lastX, int firstY, int lastY);

    private delegate void LightTilesHook(LightTilesOrig orig, int firstX, int lastX, int firstY, int lastY);

    private static bool _installed;
    private static int _divisor = 1;
    private static int _counter;

    public override void PostSetupContent()
    {
        Refresh();
    }

    public override void OnWorldLoad()
    {
        Refresh();
    }

    public static void Refresh()
    {
        _divisor = Math.Clamp(LeekConfig.Instance?.LightingUpdateDivisor ?? 1, 1, 4);
        _counter = 0;

        if (_installed)
        {
            return;
        }

        try
        {
            MethodInfo? method = typeof(Lighting).GetMethod(
                "LightTiles",
                BindingFlags.Static | BindingFlags.Public);

            if (method is null)
            {
                Log("Lighting.LightTiles was not found; lighting throttle disabled.");
                return;
            }

            MonoModHooks.Add(method, new LightTilesHook(OnLightTiles));
            _installed = true;
            Log("Lighting refresh hook installed.");
        }
        catch (Exception e)
        {
            Log($"Lighting throttle failed: {e.GetType().Name}: {e.Message}");
        }
    }

    private static void OnLightTiles(LightTilesOrig orig, int firstX, int lastX, int firstY, int lastY)
    {
        if (_divisor <= 1)
        {
            orig(firstX, lastX, firstY, lastY);
            return;
        }

        _counter++;
        if (_counter >= _divisor)
        {
            _counter = 0;
            orig(firstX, lastX, firstY, lastY);
        }
    }

    private static void Log(string message)
    {
        LeekFixMod.Instance?.Logger.Info(message);
    }
}
