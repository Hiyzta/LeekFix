# Nitrate reverse-engineering notes

**Scope:** this is a behavioural/architecture analysis of Nitrate 0.4.2 for learning. It is not a
code copy. Nitrate is AGPL-3.0; LeekFix is MIT. We must not copy Nitrate source, shaders, or
large structural code into LeekFix. Ideas and algorithms can be reimplemented independently.

Nitrate is a broad tModLoader optimizer. It is impressive, but it is also invasive: it replaces
parts of the renderer, runs some update work on worker threads, and reimplements vanilla methods.
That is why compatibility is difficult.

## What Nitrate actually patches

Verified by decompiling `Nitrate.dll` 0.4.2 (Mono.Cecil/ILSpy) and reading its config:

| Area | Mechanism | Notes |
|---|---|---|
| Tile rendering | `ChunkSystem` + `TileChunkCollection` / `WallChunkCollection` render targets, `ModifiedTileDrawing`, `LightMapRenderer` shader | Replaces `Main.RenderTiles`, `RenderTiles2`, `RenderWalls`, and the `DrawTiles` calls via IL hooks. Screen split into 320×320 px chunks, one chunk offscreen buffer. Cached chunks are redrawn only when tile visibility changes. Animated tiles are tracked separately and redrawn per frame. |
| Tile-change tracking | `TileStateChangedListener` hooks `WorldGen.PlaceTile/KillTile/TileFrame/paint*/PlaceWall/KillWall`, `Framing.WallFrame`, `Player.TileInteractionsUse`, `NetMessage.DecompressTileBlock_Inner` | Invalidates cached chunks when tiles/walls change. This is the key to making a chunk cache correct. |
| Lighting | `LightingParallelismSystem`: replaces `LightMap.Blur` and `TileLightScanner.ExportTo` with custom `FasterParallel` loops; `ChunkSystem` builds a lightmap texture and applies it in the tile shader | Lighting is computed into a screen-sized lightmap texture; cached tile chunks are unlit and receive light in the shader. |
| Scene metrics | `SceneMetricsParallelismSystem` reimplements `SceneMetrics.ScanAndExportToMain` on a separate `Task`/thread, then flushes `TileLoader.NearbyEffects` on the main thread | This is asynchronous, not just parallel. It can use one-frame-stale biome/light data and races with tile edits unless carefully synchronized. |
| Dust | `Dust.UpdateDust` is rewritten to run over 6000 slots in parallel via `FasterParallel`; `InstancedDustRenderer` draws all dust in one instanced draw call, replacing `Main.DrawDust` | Huge draw-call reduction, but changes dust update RNG order and bypasses vanilla dust draw/shader paths. `ThreadUnsafeCallWatchdog` is used to detect unsafe calls. |
| Grass/vines | IL culling of far `_specialPositions` before `DrawGrass`/`DrawVines` | Visual-only culling; low risk, small gain. |
| Rain | `Rain.Update` parallelized with `FasterParallel` | Rain is visual, but parallel update order can affect random/visual state. |
| Netcode | `DecompressTileBlock_Inner` optimized with spans/unsafe copies | Useful on join; not a steady-state render optimization. |
| Worldgen/placement | Hooks `PlaceTile/KillTile/TileFrame/paint*` to invalidate caches; some placement/framing fast paths | Risk of touching world data; must preserve exact behavior. |
| SIMD | `ISimdifier`/`Vector2Simdifier` rewrites selected `Vector2` IL to `System.Numerics.Vector2` | Cheap wins in math-heavy paths; exactness depends on operation order. |

## How the chunk renderer works

1. `ChunkSystem.ChunkSize = 320` pixels (20 tiles). Chunks are keyed by world position.
2. Visible chunks plus a one-chunk offscreen border are kept in `Loaded`.
3. `TileChunkCollection.PopulateChunk` renders the chunk's tiles into a `RenderTarget2D` using a
   modified copy of vanilla tile drawing (`ModifiedTileDrawing.DrawSingleTile`).
4. Animated tiles are not baked into the chunk; they are collected in `AnimatedPoints` and drawn
   every frame.
5. A lightmap render target is built from the current `LightMap`; the chunk shader samples it, so
   cached chunks do not need to be re-rendered when lighting changes.
6. Tile/wall changes invalidate only the affected chunk(s), not the whole screen.

This is the same high-level idea as Sodium's chunk meshing: separate expensive geometry from
per-frame lighting. It is a real architectural optimization, not a micro-optimization.

## Why it is hard to be compatible

- **It replaces vanilla drawing.** Any mod that patches `Main.RenderTiles`, `TileDrawing.Draw`,
  `DrawTiles`, or tile drawing state can conflict. Modded tiles that rely on vanilla
  `TileLoader.PreDraw/PostDraw/DrawEffects/SpecialDraw` ordering are a particular risk.
- **Lightmap shader.** Cached tiles are drawn unlit and lit later in a shader. That is visually
  close, but it is not guaranteed to be identical for every modded tile, paint/coating, or
  shader effect.
- **Tile change detection is a contract.** If a mod changes tiles without going through the
  hooked methods, a chunk can stay stale. Nitrate hooks a lot of paths, but not every possible
  direct `Main.tile[x,y] = ...` write.
- **Async SceneMetrics.** The scan runs on another thread while the world can change. It flushes
  `NearbyEffects` later on the main thread. That can produce one-frame-stale biome/light data
  and race conditions. This is exactly the kind of shortcut LeekFix should avoid.
- **Parallel dust updates.** `Dust.UpdateDust` uses shared RNG/lighting; running it in parallel can
  alter RNG consumption and visual state. Nitrate uses a watchdog, but that is a mitigation, not
  a proof of identical behavior.
- **Daybreak dependency.** The renderer uses `Daybreak.Common.Rendering` types; users need the
  library and its version compatibility.
- **IL fragility.** It edits large vanilla methods by pattern. A tModLoader update can break the
  patterns; the mod may fail to load or silently skip an optimization.
- **Weak-GPU trade-off.** The community has reported that the experimental tile renderer can be
  slower on low-end GPUs; chunk render targets add VRAM and state changes.

## What LeekFix should learn — and do differently

Adopt the *ideas*, not the code:

1. **Chunk/region caching is the right long-term direction** for tile rendering. A LeekFix version
   should:
   - cache only tiles that are provably static (vanilla, non-animated, no mod tile hooks);
   - fall back to vanilla drawing for modded/animated/special tiles;
   - invalidate on every tile/wall mutation path, including direct writes if possible;
   - expose a clear on/off switch and a compatibility warning.
2. **Lighting should remain exact.** Prefer optimizing the existing `LightingEngine`/scanner
   rather than replacing the light model. If a lightmap shader is used, validate it against
   vanilla screenshots before enabling by default.
3. **Never run gameplay-affecting updates on worker threads.** Rain/dust updates that consume
   shared RNG or call `Lighting.AddLight` are off-limits unless proven independent.
4. **Scene metrics must be main-thread and order-preserving.** A parallel implementation can use
   per-thread count arrays and merge them, but `TileLoader.NearbyEffects` and
   `_oreFinderTileLocations` order must match vanilla.
5. **Compatibility is a feature.** A slightly slower optimization that works with Calamity,
   Thorium, HighFPSSupport and modded tiles is better than a faster one that creates visual bugs
   and crashes.

## What LeekFix has implemented so far

- **`FastMapSectionSystem`** replaces Nitrate's asynchronous SceneMetrics shortcut with a
  main-thread-safe parallel map-section colour conversion. Same pixels, no stale gameplay data.
- **`VanillaTileCacheSystem`** is the compatibility-first version of the chunk-cache idea: at
  exactly 1.0× zoom it selects tModLoader's existing cached tile path instead of replacing tile
  drawing with a custom renderer. No modded-tile hook bypass, no custom lightmap shader.
- **`PhaseMetricsSystem`** records per-phase update times so the next optimization is chosen from
  data, not guesswork.
- SaveGuard, map budget and optional low-latency GC are independent experiments.

The full static-tile chunk cache is the long-term target, but it must preserve mod tile hooks and
lighting exactly before it can be enabled by default.

## LeekFix's current answer

LeekFix is deliberately **not** a Nitrate clone. It starts with the unclaimed, low-risk wins:

- map-draw budget (visual-only);
- byte-identical save-buffer reduction;
- frame/GC telemetry;
- compatibility detection.

The next tier is:

- exact allocation/GC cleanup;
- exact, main-thread SceneMetrics optimization;
- adaptive parallelism that picks serial vs parallel based on core count/workload;
- only then, an opt-in static-tile chunk cache with vanilla fallback.

This is slower to build than replacing the renderer, but it is much more likely to survive
Calamity/Thorium/tModLoader updates without becoming another "disable this mod to fix the
visuals" situation.
