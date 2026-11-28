using System;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.ModLoader;
using SodiumTerraria.Config;

namespace SodiumTerraria.Systems;

/// <summary>
/// Narrows the hard-coded 5 ms/frame map-drawing budget in Main.DoDraw.
/// This only affects how quickly the minimap/fullscreen map catches up while
/// exploring; it does not touch world data, RNG, or gameplay simulation.
/// </summary>
public sealed class MapBudgetSystem : ModSystem
{
    private static bool _applied;
    private static int _budgetMs = 3;
    private static int _appliedBudget = -1;

    public static void Refresh()
    {
        SodiumConfig? cfg = SodiumConfig.Instance;
        int desired = cfg is null || !cfg.EnableMapBudget || cfg.MapDrawBudgetMs >= 5
            ? -1
            : Math.Clamp(cfg.MapDrawBudgetMs, 1, 4);

        if (_applied && _appliedBudget == desired)
        {
            return;
        }

        Remove();
        if (desired < 0)
        {
            return;
        }

        _budgetMs = desired;
        IL_Main.DoDraw += Patch;
        _applied = true;
        _appliedBudget = desired;
    }

    private static void Remove()
    {
        if (!_applied)
        {
            return;
        }

        IL_Main.DoDraw -= Patch;
        _applied = false;
        _appliedBudget = -1;
    }

    public override void Unload()
    {
        Remove();
    }

    private static void Patch(ILContext il)
    {
        try
        {
            ILCursor cursor = new(il);

            // Match:
            //   stopwatch.ElapsedMilliseconds < 5
            // The original IL is:
            //   callvirt Stopwatch::get_ElapsedMilliseconds
            //   ldc.i4.5
            //   conv.i8
            if (!cursor.TryGotoNext(
                    MoveType.After,
                    i => i.OpCode == OpCodes.Callvirt
                         && i.Operand is MethodReference method
                         && method.Name == "get_ElapsedMilliseconds"
                         && method.DeclaringType.FullName == "System.Diagnostics.Stopwatch",
                    i => i.OpCode == OpCodes.Ldc_I4_5))
            {
                Log("Could not find the map-draw budget comparison; feature disabled.");
                return;
            }

            if (cursor.Next is null || cursor.Next.OpCode != OpCodes.Conv_I8)
            {
                Log("Map-draw budget pattern had an unexpected shape; feature disabled.");
                return;
            }

            Instruction constant = cursor.Previous;
            constant.OpCode = OpCodes.Ldc_I4_S;
            constant.Operand = (sbyte)_budgetMs;

            Log($"Map-draw budget set to {_budgetMs} ms (vanilla: 5 ms).");
        }
        catch (Exception e)
        {
            Log($"Map-draw budget patch failed: {e.GetType().Name}: {e.Message}");
        }
    }

    private static void Log(string message)
    {
        SodiumTerraria.Instance?.Logger.Info(message);
    }
}
