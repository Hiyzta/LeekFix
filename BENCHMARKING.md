# Benchmarking LeekFix

The goal is to make every optimization independently measurable. Do not benchmark the main
playthrough; use an isolated tModLoader save directory.

## 1. Create an isolated profile

```bash
TEST="$HOME/LeekFix-Test"
mkdir -p "$TEST/tModLoader/Mods" "$TEST/tModLoader/Worlds" "$TEST/tModLoader/Players"
cp -a "$HOME/.local/share/Terraria/tModLoader/ModConfigs" "$TEST/tModLoader/"
cp "$HOME/.local/share/Terraria/tModLoader/config.json" "$TEST/tModLoader/"
cp "$HOME/.local/share/Terraria/tModLoader/Mods/LeekFix.tmod" "$TEST/tModLoader/Mods/"
```

Create `"$TEST/tModLoader/Mods/enabled.json"` with the mods you want to test. Keep a copy of
the list; tModLoader's command-line build step launches a headless server using the normal
save directory and can rewrite `enabled.json`.

## 2. Generate a disposable world

The server can create a world without touching your normal worlds:

```bash
cd "$HOME/.local/share/Steam/steamapps/common/tModLoader"
dotnet tModLoader.dll -server -nosteam \
  -steamworkshopfolder "$HOME/.local/share/Steam/steamapps/workshop" \
  -savedirectory "$TEST" \
  -world "$TEST/tModLoader/Worlds/LeekBench.wld" \
  -autocreate 1 -worldname LeekBench -port 7778
```

Copy a player file into `"$TEST/tModLoader/Players/"` (a disposable copy, never the original).

## 3. Launch directly into the test world

```bash
steam -applaunch 1281930 \
  -savedirectory "$TEST" \
  -skipselect "LeekTester:LeekBench"
```

`-skipselect "PlayerName:WorldName"` is handled by tModLoader's launch initializer and loads
the selected player/world automatically.

## 3b. Cheat Sheet (optional)

The disposable profile can enable **Cheat Sheet** (Workshop ID `2563784437`) for its item/NPC
browser. Press `K` in-game to open it. Use it to spawn a controlled number of entities/items,
then measure the same scene with and without a LeekFix feature.

## 4. Measure

Enable **Metrics overlay** and **Log metrics to CSV** in the LeekFix config. The CSV is written to:

```
<Saves>/LeekFix/metrics.csv
```

Columns: FPS, average/p95/p99/max frame time, update/draw/lighting time, per-phase update
times (players, NPCs, gore, projectiles, items, dust, time, world), GC gen0/1/2, GC pause,
allocation rate, heap, working set, and `gfxQuality`.

For A/B runs:

1. Warm up 5 minutes.
2. Run the same scene for 5 minutes with the feature off.
3. Restart, enable only that feature, repeat.
4. Compare p95/p99 and 1% lows, not just average FPS.

On a 60 Hz panel, a locked 60 FPS with few frames over 33 ms is the primary success metric.
Use vsync off only for headroom measurements.

## 5. Behavior checks

- Save the same world before/after a save-path change and compare SHA-256 of `.wld` and `.twld`.
- Load both files and compare tiles/chests/entities.
- Run a scripted combat/exploration route before/after and compare world/player state.
- For visual-only features, capture screenshots at a fixed camera/time and document the diff.

## Known benchmarking traps

- tModLoader's `dotnet build` target runs `-server -build`; it uses the normal save directory
  and may rewrite `Mods/enabled.json`. Back it up or restore it after builds.
- Do not launch a test profile with the same world/player as your main playthrough.
- Calamity's own particle/afterimage settings can dominate frame time; record the exact config.
- Averages hide stutter. Always keep p99/max and GC pause data.
