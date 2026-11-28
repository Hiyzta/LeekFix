using System;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.Graphics.Light;
using Terraria.ModLoader;
using LeekFix.Config;

namespace LeekFix.Systems;

/// <summary>
/// Vanilla advances the tile render-target cycle once per draw call with a modulo of 4:
/// solid, non-solid, background, walls and water each refresh every 4 draws (≈15 Hz at
/// 60 FPS). Stretching that cycle to 8/12/16 draws reduces tile CPU/GPU work at the cost
/// of a slower tile animation/refresh rate. Entities and UI stay at full frame rate.
///
/// This is visual-only. It does not touch update logic, RNG or world data.
/// </summary>
public sealed class TileRefreshSystem : ModSystem
{
    private static bool _applied;
    private static int _appliedDivisor = 1;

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
        Remove();
    }

    public static void Refresh()
    {
        int divisor = Math.Clamp(LeekConfig.Instance?.TileLayerRefreshDivisor ?? 1, 1, 4);

        if (_applied && _appliedDivisor == divisor)
        {
            return;
        }

        Remove();

        if (divisor <= 1)
        {
            return;
        }

        try
        {
            IL_LightingEngine.ProcessArea += Patch;
            _applied = true;
            _appliedDivisor = divisor;
            Log($"Tile layer refresh divisor set to {divisor} (cycle {divisor * 4} draws).");
        }
        catch (Exception e)
        {
            Log($"Tile refresh patch failed: {e.GetType().Name}: {e.Message}");
        }
    }

    private static void Remove()
    {
        if (!_applied)
        {
            return;
        }

        IL_LightingEngine.ProcessArea -= Patch;
        _applied = false;
        _appliedDivisor = 1;
    }

    private static void Patch(ILContext il)
    {
        try
        {
            ILCursor cursor = new(il);

            // Main.renderCount = (Main.renderCount + 1) % 4;
            if (!cursor.TryGotoNext(
                    MoveType.After,
                    i => i.OpCode == OpCodes.Ldsfld
                         && i.Operand is FieldReference field
                         && field.Name == "renderCount",
                    i => i.OpCode == OpCodes.Ldc_I4_1,
                    i => i.OpCode == OpCodes.Add,
                    i => i.OpCode == OpCodes.Ldc_I4_4,
                    i => i.OpCode == OpCodes.Rem))
            {
                Log("Tile refresh: renderCount cycle pattern not found.");
                return;
            }

            Instruction constant = cursor.Previous.Previous;
            constant.OpCode = OpCodes.Ldc_I4_S;
            constant.Operand = (sbyte)(_appliedDivisor * 4);
        }
        catch (Exception e)
        {
            Log($"Tile refresh IL patch failed: {e.GetType().Name}: {e.Message}");
        }
    }

    private static void Log(string message)
    {
        LeekFixMod.Instance?.Logger.Info(message);
    }
}
