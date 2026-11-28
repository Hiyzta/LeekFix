using System;
using System.Runtime;
using Terraria.ModLoader;
using LeekFix.Config;

namespace LeekFix.Systems;

/// <summary>
/// Optional one-shot cleanup after a world has loaded. Mod loading and world creation
/// leave a large amount of temporary garbage; a single full collection at the loading
/// boundary can return memory before gameplay starts. LOH compaction is separate and
/// off by default because it can be expensive on memory-constrained machines.
/// </summary>
public sealed class MemoryCleanupSystem : ModSystem
{
    public override void OnWorldLoad()
    {
        LeekConfig? cfg = LeekConfig.Instance;
        if (cfg?.TrimGarbageOnWorldLoad != true)
        {
            return;
        }

        try
        {
            long before = GC.GetTotalMemory(forceFullCollection: false);
            if (cfg.CompactLohOnWorldLoad)
            {
                GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            }

            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: cfg.CompactLohOnWorldLoad);
            if (cfg.CompactLohOnWorldLoad)
            {
                GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.Default;
            }

            long after = GC.GetTotalMemory(forceFullCollection: false);
            Log($"World-load GC: {before / 1048576.0:F0} MB -> {after / 1048576.0:F0} MB (LOH compaction: {cfg.CompactLohOnWorldLoad}).");
        }
        catch (Exception e)
        {
            Log($"World-load GC cleanup failed: {e.GetType().Name}: {e.Message}");
        }
    }

    private static void Log(string message)
    {
        LeekFixMod.Instance?.Logger.Info(message);
    }
}
