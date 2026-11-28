# Client benchmark — 2026-11-28

**Status:** first real in-game measurement. Disposable test profile, not the main playthrough.

## Environment

- tModLoader `1.4.4.9+2026.09.3.1` (stable), .NET 8, FNA3D/OpenGL
- Intel i7-7500U (2C/4T), Intel HD 620, 7.2 GB RAM + 7.2 GB zram swap, 1366×768 @ 60 Hz
- Test profile: `~/LeekFix-Test`
- Initial pass mods: Calamity 2.2.4, Calamity Music, CalValEX, Thorium 1.7.2.8,
  HighFPSSupport 0.6.6.5, Nitrate 0.4.2, NotQuiteNitrate 1.0.9.1, Lights, BetterZoom,
  MagicStorage, Cheat Sheet 0.7.8.1, LeekFix 0.2.0, and the rest of the normal pack.
- For the second pass, **Nitrate, NotQuiteNitrate, Daybreak, Thorium and OreExcavator were
  disabled** in the test profile so LeekFix could be measured without other optimizers and
  without a mod that crashed on missing keybinds. OreExcavator was removed after a
  `ModKeybind.GetAssignedKeys` crash; this is an OreExcavator/keybind-profile issue, not a
  LeekFix issue.
- World: `LeekBench` (4200×1200, generated with the modpack)
- Player: `LeekTester` (copy of an existing player, separate file)

## Method

- Launched directly with `-skipselect "LeekTester:LeekBench"`.
- LeekFix metrics overlay + CSV enabled (2 s interval).
- `dotnet-counters` attached to the client PID.
- `dotnet-gcdump` captured a heap snapshot.
- `vmstat`, `top -H`, `ps` and `free` recorded system/process pressure.
- Cheat Sheet opened/closed to create UI and entity stress; screenshots via the desktop portal.

## Key results

| Scene / state | FPS | avg ms | p95 ms | p99 ms | draw ms | light ms | update ms | heap MB | gfx quality |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Load / world entry | — | — | — | — | — | — | 8105 (max) | 1722 | — |
| Forest, no menu | 52 | 19.0 | 21.2 | 31.8 | 3.2 | 1.7 | 3.3 | 1740 | 64% |
| Corruption, no menu | 49 | 20.5 | 28.5 | 56.6 | 7.4 | 4.5 | 4.9 | 1760 | 90% |
| Ocean, Cheat Sheet item browser open | 34 | 25.4 | 33.2 | 132.5 | 10.7 | 3.2 | 6.3 | 1580 | 42% |
| Last 60 samples (menu-heavy) | 42 | 23.7 | 34.0 | 68.6 | 10.2 | 3.7 | 5.9 | 1589 | 52% |

Update phases were small in all scenes:

- players: ~0.8–1.7 ms
- NPCs: ~0.2–0.4 ms
- projectiles: ~0.1–0.2 ms
- dust: ~0.1–0.4 ms
- world: ~0.2–0.6 ms

**Entity/AI updates are not the main steady-state cost.** Draw + lighting + memory/GC dominate.

## Process and memory data

- tModLoader client: **1.9–2.0 GB RSS**, 32 threads, main thread ~79% of one core, worker threads ~20%.
- `dotnet-counters` (10 s sample):
  - CPU usage ~30% of all cores (about one full core)
  - working set ~1.96 GB
  - GC heap ~1.56 GB
  - **LOH ~1.21 GB**
  - GC fragmentation ~19%
  - allocation rate ~18 MB/s average, peaks ~34 MB/s
  - total GC pause observed over the session: **10–15 seconds**
  - gen2 collections: ~24
- `dotnet-gcdump` top types:
  - `Terraria.TileWallWireStateData[]` ~161 MB
  - `Terraria.Map.MapTile[,]` ~81 MB
  - `Terraria.WallTypeData[]` ~40 MB
  - `Terraria.LiquidData[]` ~40 MB
  - `Terraria.TileTypeData[]` ~40 MB
  - `Terraria.TileWallBrightnessInvisibilityData[]` ~20 MB
  - `CalamityMod.Systems.TileSpecialDrawData[]` ~20 MB
- System at the same time:
  - **swap 7.1–7.2 GB of 7.2 GB used**
  - free RAM often 100–300 MB
  - iowait 25–35%
  - other major processes: opencode ~660 MB, Steam/webhelper ~700 MB–1 GB, GNOME ~200 MB

## Conclusions

1. **The biggest stutter source on this machine is memory pressure/swap, not AI or world update.**
   The test profile is living in swap; `vmstat` showed sustained swap-in/out and 25–35% iowait.
2. **GC/LOH is the second major pressure source.** 1.2 GB LOH and 19% fragmentation mean
   collection/compaction is expensive, and adding mod content pushes the process over RAM.
3. **Rendering is the main CPU/GPU cost** once memory is ignored:
   draw 3–10 ms and lighting 2–5 ms; update phases are usually <2 ms total.
4. **Cheat Sheet's item browser is itself expensive** (large item grid); it should be closed
   during measurements. It is excellent for spawning test items but not a free overlay.
5. **Automatic graphics quality is masking the true cost.** The game dropped `gfxQuality` to
   20–64% in several scenes; at fixed high quality the frame rate would be lower.
6. Loading is a separate problem: **~100 s mod load**, with multi-second frames and 24 gen2
   collections. This is mostly mod content/memory, not rendering.

## Next experiments

- Repeat at fixed `GraphicsQuality = High` with Cheat Sheet closed.
- A/B with Nitrate disabled, then HighFPSSupport optimizations enabled/disabled.
- A/B with LeekFix map budget/parallel map on/off.
- Reduce background memory (Steam webhelper/opencode) and repeat: this should be the largest
  single stutter improvement on this machine.
- Test a static tile chunk cache only after the memory baseline is controlled.

## Second pass — targeted fixes

After the first pass, the test profile was changed to:

- Nitrate `ExperimentalTileRenderer = false`
- Nitrate `UsesAsyncSceneMetrics = false`
- LeekFix `TileLayerRefreshDivisor = 2` (8-draw tile cycle)
- LeekFix `LightingUpdateDivisor = 2` (8-call lightmap cycle)
- LeekFix `TrimGarbageOnWorldLoad = true`

Measured effects:

- **World-load GC: 2,300 MB → 1,607 MB** in one run (about 450 MB returned before entering
  the world); an earlier run went 1,877 MB → 1,424 MB. This is one of the few things that
  directly reduces the memory pressure causing swap.
- With Nitrate's experimental renderer and async SceneMetrics off, the same spawn/forest
  scene reached **~57–59 FPS at 85–100% gfxQuality**, versus ~49–52 FPS at 64–90% before.
  Draw time was ~5.6–7.8 ms and lighting ~4.2–6.0 ms in these runs.
- The tile/lighting divisor values were not reliably applied in the first run because the
  per-world refresh did not run early enough; `OnWorldLoad` now reapplies them. Expect a
  further reduction in draw/lighting, at the cost of visibly slower tile/light animation.
- Memory still sits around 1.5–1.7 GB managed heap and 1.8–2.4 GB RSS. The **swap
  bottleneck remains system-level**: the process cannot reclaim the world/engine arrays,
  and other processes (Steam webhelper, opencode, desktop) keep the machine over RAM.

### Process-level actions

- Closing/limiting the Steam webhelper and opencode processes frees several hundred MB.
- The biggest immediate fix on this 7.2 GB machine is reducing background memory and/or
  adding RAM. No mod can safely unload Calamity/Thorium world/asset data.

### Code changes from this pass

- `TrimGarbageOnWorldLoad` (default on) — full GC after world load; measured ~450 MB saving.
- `CompactLohOnWorldLoad` (default off) — optional LOH compaction.
- `TileLayerRefreshDivisor` — opt-in visual tile refresh throttle.
- `LightingUpdateDivisor` — opt-in visual lighting throttle.
- `UseVanillaTileCacheAtMinZoom` — opt-in use of the existing cached tile path at 1.0×.
- Nitrate compatibility note: its experimental renderer is **not** targeted; the test A/B
  above suggests disabling it on this iGPU.
