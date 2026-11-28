using System;
using System.Runtime;
using Terraria.ModLoader;
using LeekFix.Config;

namespace LeekFix.Systems;

/// <summary>
/// Optional GC latency mode for stutter testing. SustainedLowLatency can reduce
/// full-collection pauses, but it also lets the heap grow, so it is off by default
/// on memory-constrained machines.
/// </summary>
public sealed class LowLatencyGcSystem : ModSystem
{
    private static GCLatencyMode _original;
    private static bool _applied;

    public override void OnWorldLoad()
    {
        if (LeekConfig.Instance?.UseLowLatencyGc != true)
        {
            return;
        }

        try
        {
            if (GCSettings.IsServerGC)
            {
                Log("Low-latency GC skipped: server GC is active.");
                return;
            }

            _original = GCSettings.LatencyMode;
            GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency;
            _applied = true;
            Log("Low-latency GC enabled for this world (SustainedLowLatency).");
        }
        catch (Exception e)
        {
            Log($"Low-latency GC could not be enabled: {e.GetType().Name}: {e.Message}");
        }
    }

    public override void OnWorldUnload()
    {
        Restore();
    }

    public override void Unload()
    {
        Restore();
    }

    private static void Restore()
    {
        if (!_applied)
        {
            return;
        }

        try
        {
            GCSettings.LatencyMode = _original;
        }
        catch
        {
            // Don't let GC cleanup break mod unload.
        }

        _applied = false;
        Log("Low-latency GC restored.");
    }

    private static void Log(string message)
    {
        LeekFixMod.Instance?.Logger.Info(message);
    }
}
