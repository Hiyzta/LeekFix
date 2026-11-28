using System.Diagnostics;
using Terraria.ModLoader;

namespace LeekFix.Systems;

/// <summary>
/// Low-overhead per-phase update timing. These hooks are just timestamp reads;
/// they do not change any update logic. The numbers feed the metrics overlay/CSV
/// so we can see whether NPCs, projectiles, dust, world updates, etc. own the frame.
/// </summary>
public sealed class PhaseMetricsSystem : ModSystem
{
    public static double PlayersMs { get; private set; }
    public static double NpcsMs { get; private set; }
    public static double GoresMs { get; private set; }
    public static double ProjectilesMs { get; private set; }
    public static double ItemsMs { get; private set; }
    public static double DustsMs { get; private set; }
    public static double TimeMs { get; private set; }
    public static double WorldMs { get; private set; }

    private static long _playersStart;
    private static long _npcsStart;
    private static long _goresStart;
    private static long _projectilesStart;
    private static long _itemsStart;
    private static long _dustsStart;
    private static long _timeStart;
    private static long _worldStart;

    public override void PreUpdatePlayers() => _playersStart = Stopwatch.GetTimestamp();
    public override void PostUpdatePlayers() => PlayersMs = ElapsedMs(_playersStart);

    public override void PreUpdateNPCs() => _npcsStart = Stopwatch.GetTimestamp();
    public override void PostUpdateNPCs() => NpcsMs = ElapsedMs(_npcsStart);

    public override void PreUpdateGores() => _goresStart = Stopwatch.GetTimestamp();
    public override void PostUpdateGores() => GoresMs = ElapsedMs(_goresStart);

    public override void PreUpdateProjectiles() => _projectilesStart = Stopwatch.GetTimestamp();
    public override void PostUpdateProjectiles() => ProjectilesMs = ElapsedMs(_projectilesStart);

    public override void PreUpdateItems() => _itemsStart = Stopwatch.GetTimestamp();
    public override void PostUpdateItems() => ItemsMs = ElapsedMs(_itemsStart);

    public override void PreUpdateDusts() => _dustsStart = Stopwatch.GetTimestamp();
    public override void PostUpdateDusts() => DustsMs = ElapsedMs(_dustsStart);

    public override void PreUpdateTime() => _timeStart = Stopwatch.GetTimestamp();
    public override void PostUpdateTime() => TimeMs = ElapsedMs(_timeStart);

    public override void PreUpdateWorld() => _worldStart = Stopwatch.GetTimestamp();
    public override void PostUpdateWorld() => WorldMs = ElapsedMs(_worldStart);

    private static double ElapsedMs(long start)
    {
        return start == 0 ? 0 : (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
    }
}
