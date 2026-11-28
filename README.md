# LeekFix

A client-side performance mod for **tModLoader 1.4.4**, inspired by Sodium/Lithium for Minecraft.
The goal is identical game mechanics with fewer frame-time spikes, less GC pressure, and less
avoidable per-frame work.

> **Status: early Phase 2 development.** The mod is usable for testing, but not yet a finished
> a finished LeekFix. Features are individually toggleable and measured.

[Website](https://hiyzta.github.io/LeekFix/) · [Report an issue](https://github.com/Hiyzta/LeekFix/issues) · [Nitrate analysis](NITRATE_ANALYSIS.md)

## Current features

- **Map draw budget** — narrows vanilla's hard-coded 5 ms/frame minimap update budget.
  This is visual-only: the map reveals slightly more slowly while exploring, with fewer
  frame-time spikes.
- **Parallel map sections** — converts each 200×150 map section's 30k colours on worker
  threads, then uploads/draws on the main thread. Map pixels are unchanged.
- **Vanilla tile cache at 1.0× zoom (opt-in)** — at exactly 1.0× zoom, use tModLoader's
  existing cached tile path instead of redrawing every tile every frame. Tile layers update
  every 4 draws (≈15 Hz at 60 FPS); entities/UI stay at full rate. Visual refresh-rate
  trade-off, no gameplay change.
- **Low-latency GC (experimental, off by default)** — optional `SustainedLowLatency` GC while in a world. May reduce full-collection pauses, but can increase memory use; test with the metrics overlay.
- **SaveGuard (experimental, off by default)** — removes one redundant full-size
  `MemoryStream.ToArray()` copy in the world-save path. The saved bytes are unchanged.
  Enable it after reading the config warning; it requires a reload to toggle.
- **Metrics overlay / CSV logger** — frame-time percentiles, update/draw/lighting time,
  per-phase update timing (players, NPCs, gore, projectiles, items, dust, time, world),
  GC counts/GC pause and memory usage. Intended for reproducible A/B benchmarks.
- **Compatibility logging** — detects HighFPSSupport, Calamity, Thorium, Nitrate,
  NotQuiteNitrate, Lights and BetterZoom at startup.

## Design rules

- Client-side only.
- No changes to world generation, RNG, AI, combat, drops, physics, netcode or save format.
- Prefer public tModLoader hooks over detours/IL edits; every patch must fail closed.
- Every optimization is config-toggleable and independently measurable.
- Visual changes are allowed only when they do not affect mechanics and are not distracting;
  they must be documented.

## Compatibility

- Designed to coexist with **HighFPSSupport**.
- Nitrate is **not** a compatibility target (it occupies much of the same rendering/lighting
  space); do not expect it to be conflict-free.
- Calamity and Thorium are part of the test matrix.
- No SharedWorlds dependency; SharedWorlds is not required.

## Build

Requires tModLoader's `ModSources/tModLoader.targets` and the tModLoader install.

```bash
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$HOME/.dotnet:$PATH"
dotnet build -c Release
```

The packaged `.tmod` is written to the tModLoader `Mods` folder.

## Install

1. Install tModLoader 1.4.4 stable.
2. Download the latest `.tmod` from Releases (or build from source).
3. Drop it into `Mods/` and enable **LeekFix** in the Mods menu.
4. Open the mod config and enable the metrics overlay/logger if you want to benchmark.

## Roadmap

- [x] Project scaffold, config, compatibility detection
- [x] Map-draw budget
- [x] Parallel map-section colour conversion
- [x] Per-phase update / GC / memory telemetry
- [ ] Client validation of parallel map sections
- [ ] Opt-in vanilla tile cache verification at 1.0×
- [ ] Validate/finish SaveGuard on large Calamity/Thorium worlds
- [ ] Allocation/GC cleanup beyond save buffers
- [ ] Adaptive parallelism for low-core systems
- [ ] Optional tile/lighting work only after benchmarks and compatibility review

## License

MIT. See [LICENSE](LICENSE).

Terraria is a trademark of Re-Logic. tModLoader is a community project. This mod is not
affiliated with either, or with the Minecraft Sodium project.
