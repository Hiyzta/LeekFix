using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;
using LeekFix.Config;

namespace LeekFix.Systems;

/// <summary>
/// Lightweight frame-time/GC/memory telemetry. It is intentionally independent
/// of any optimization: enable it to establish a baseline, then A/B features.
/// </summary>
public sealed class MetricsSystem : ModSystem
{
    private const int SampleCapacity = 600; // ~10 s at 60 FPS

    private static readonly double[] Samples = new double[SampleCapacity];
    private static readonly double[] SortBuffer = new double[SampleCapacity];
    private static readonly StringBuilder TextBuilder = new(512);
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static readonly Stopwatch DisplayClock = Stopwatch.StartNew();
    private static readonly Stopwatch LogClock = Stopwatch.StartNew();

    private static MetricsSystem? _instance;
    private static long _lastTimestamp;
    private static int _sampleIndex;
    private static int _sampleCount;
    private static double _sampleSum;
    private static double _sampleMax;
    private static double _p95;
    private static double _p99;
    private static string _displayText = "";
    private static long _lastAllocatedBytes;
    private static string? _logPath;
    private static bool _logHeaderWritten;

    public override void Load()
    {
        _instance = this;
        if (Main.dedServ)
        {
            return;
        }

        Main.OnPostDraw += OnPostDraw;
    }

    public override void Unload()
    {
        if (!Main.dedServ)
        {
            Main.OnPostDraw -= OnPostDraw;
        }

        _instance = null;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        LeekConfig? cfg = LeekConfig.Instance;
        if (cfg is null || !cfg.MetricsOverlay || Main.dedServ || Main.gameMenu)
        {
            return;
        }

        layers.Add(new LegacyGameInterfaceLayer(
            "LeekFix: Metrics",
            DrawOverlay,
            InterfaceScaleType.UI));
    }

    private static void OnPostDraw(GameTime gameTime)
    {
        long now = Stopwatch.GetTimestamp();
        if (_lastTimestamp != 0)
        {
            double frameMs = (now - _lastTimestamp) * 1000.0 / Stopwatch.Frequency;
            AddSample(frameMs);
        }

        _lastTimestamp = now;

        if (DisplayClock.ElapsedMilliseconds >= 250)
        {
            DisplayClock.Restart();
            UpdateDisplay();
        }

        LeekConfig? cfg = LeekConfig.Instance;
        if (cfg is not null && cfg.LogMetrics)
        {
            int interval = Math.Clamp(cfg.MetricsLogIntervalSeconds, 1, 60) * 1000;
            if (LogClock.ElapsedMilliseconds >= interval)
            {
                WriteLogLine();
                LogClock.Restart();
            }
        }
    }

    private static void AddSample(double frameMs)
    {
        if (frameMs <= 0 || double.IsNaN(frameMs) || double.IsInfinity(frameMs))
        {
            return;
        }

        if (_sampleCount == SampleCapacity)
        {
            _sampleSum -= Samples[_sampleIndex];
        }
        else
        {
            _sampleCount++;
        }

        Samples[_sampleIndex] = frameMs;
        _sampleSum += frameMs;
        if (frameMs > _sampleMax)
        {
            _sampleMax = frameMs;
        }

        _sampleIndex = (_sampleIndex + 1) % SampleCapacity;
    }

    private static void UpdateDisplay()
    {
        if (_sampleCount == 0)
        {
            return;
        }

        Array.Copy(Samples, SortBuffer, _sampleCount);
        Array.Sort(SortBuffer, 0, _sampleCount);

        double average = _sampleSum / _sampleCount;
        _p95 = Percentile(0.95);
        _p99 = Percentile(0.99);

        float updateMs = Main.upTimer;
        float drawMs = TimeLogger.GetDrawTotal();
        float lightingMs = TimeLogger.GetLightingTotal();

        int gen0 = GC.CollectionCount(0);
        int gen1 = GC.CollectionCount(1);
        int gen2 = GC.CollectionCount(2);
        long allocated = GC.GetTotalAllocatedBytes(precise: true);
        long heap = GC.GetGCMemoryInfo().HeapSizeBytes;
        long workingSet = Process.GetCurrentProcess().WorkingSet64;
        double gcPauseMs = GC.GetTotalPauseDuration().TotalMilliseconds;

        TextBuilder.Clear();
        TextBuilder.Append("LeekFix  ");
        TextBuilder.Append("FPS ").Append((1000.0 / average).ToString("F0"));
        TextBuilder.Append("  avg ").Append(average.ToString("F2")).Append("ms");
        TextBuilder.Append("  p95 ").Append(_p95.ToString("F2")).Append("ms");
        TextBuilder.Append("  p99 ").Append(_p99.ToString("F2")).Append("ms");
        TextBuilder.Append("  max ").Append(_sampleMax.ToString("F1")).Append("ms\n");
        TextBuilder.Append("update ").Append(updateMs.ToString("F2")).Append("ms");
        TextBuilder.Append("  draw ").Append(drawMs.ToString("F2")).Append("ms");
        TextBuilder.Append("  light ").Append(lightingMs.ToString("F2")).Append("ms");
        TextBuilder.Append("  gfx ").Append((Main.gfxQuality * 100f).ToString("F0")).Append("%\n");
        TextBuilder.Append("phases: players ").Append(PhaseMetricsSystem.PlayersMs.ToString("F2"));
        TextBuilder.Append("  npc ").Append(PhaseMetricsSystem.NpcsMs.ToString("F2"));
        TextBuilder.Append("  gore ").Append(PhaseMetricsSystem.GoresMs.ToString("F2"));
        TextBuilder.Append("  proj ").Append(PhaseMetricsSystem.ProjectilesMs.ToString("F2"));
        TextBuilder.Append("  item ").Append(PhaseMetricsSystem.ItemsMs.ToString("F2"));
        TextBuilder.Append("  dust ").Append(PhaseMetricsSystem.DustsMs.ToString("F2"));
        TextBuilder.Append("  time ").Append(PhaseMetricsSystem.TimeMs.ToString("F2"));
        TextBuilder.Append("  world ").Append(PhaseMetricsSystem.WorldMs.ToString("F2")).Append("ms\n");
        TextBuilder.Append("GC ").Append(gen0).Append('/').Append(gen1).Append('/').Append(gen2);
        TextBuilder.Append("  pause ").Append(gcPauseMs.ToString("F1")).Append("ms");
        TextBuilder.Append("  alloc ").Append((allocated / 1048576.0).ToString("F0")).Append("MB");
        TextBuilder.Append("  heap ").Append((heap / 1048576.0).ToString("F0")).Append("MB");
        TextBuilder.Append("  WS ").Append((workingSet / 1048576.0).ToString("F0")).Append("MB");

        _displayText = TextBuilder.ToString();
    }

    private static double Percentile(double percentile)
    {
        if (_sampleCount == 0)
        {
            return 0;
        }

        int index = (int)Math.Ceiling(percentile * _sampleCount) - 1;
        return SortBuffer[Math.Clamp(index, 0, _sampleCount - 1)];
    }

    private bool DrawOverlay()
    {
        if (string.IsNullOrEmpty(_displayText))
        {
            return true;
        }

        var font = FontAssets.MouseText.Value;
        DynamicSpriteFontExtensionMethods.DrawString(Main.spriteBatch, font, _displayText, new Vector2(11f, 11f), Color.Black);
        DynamicSpriteFontExtensionMethods.DrawString(Main.spriteBatch, font, _displayText, new Vector2(10f, 10f), Color.White);
        return true;
    }

    private static void WriteLogLine()
    {
        if (Main.dedServ || _sampleCount == 0)
        {
            return;
        }

        try
        {
            _logPath ??= Path.Combine(Main.SavePath, "LeekFix", "metrics.csv");
            string? directory = Path.GetDirectoryName(_logPath);
            if (directory is not null)
            {
                Directory.CreateDirectory(directory);
            }

            if (!_logHeaderWritten)
            {
                _logHeaderWritten = true;
                if (!File.Exists(_logPath))
                {
                    File.AppendAllText(_logPath,
                        "time,fps,avg_ms,p95_ms,p99_ms,max_ms,update_ms,draw_ms,light_ms,players_ms,npc_ms,gore_ms,proj_ms,item_ms,dust_ms,time_ms,world_ms,gen0,gen1,gen2,gc_pause_ms,alloc_mb_per_s,heap_mb,ws_mb,gfx_quality\n");
                }
            }

            double average = _sampleSum / _sampleCount;
            double allocMbPerSecond = 0;
            long allocated = GC.GetTotalAllocatedBytes(precise: true);
            if (LogClock.Elapsed.TotalSeconds > 0)
            {
                allocMbPerSecond = (allocated - _lastAllocatedBytes) / 1048576.0 / LogClock.Elapsed.TotalSeconds;
            }
            _lastAllocatedBytes = allocated;

            long heap = GC.GetGCMemoryInfo().HeapSizeBytes;
            long workingSet = Process.GetCurrentProcess().WorkingSet64;
            double gcPauseMs = GC.GetTotalPauseDuration().TotalMilliseconds;

            string line =
                $"{DateTime.Now:O},{1000.0 / average:F1},{average:F3},{_p95:F3},{_p99:F3},{_sampleMax:F3}," +
                $"{Main.upTimer:F3},{TimeLogger.GetDrawTotal():F3},{TimeLogger.GetLightingTotal():F3}," +
                $"{PhaseMetricsSystem.PlayersMs:F3},{PhaseMetricsSystem.NpcsMs:F3},{PhaseMetricsSystem.GoresMs:F3}," +
                $"{PhaseMetricsSystem.ProjectilesMs:F3},{PhaseMetricsSystem.ItemsMs:F3},{PhaseMetricsSystem.DustsMs:F3}," +
                $"{PhaseMetricsSystem.TimeMs:F3},{PhaseMetricsSystem.WorldMs:F3}," +
                $"{GC.CollectionCount(0)},{GC.CollectionCount(1)},{GC.CollectionCount(2)}," +
                $"{gcPauseMs:F1},{allocMbPerSecond:F3},{heap / 1048576.0:F1},{workingSet / 1048576.0:F1},{Main.gfxQuality:F3}\n";

            File.AppendAllText(_logPath, line);
        }
        catch (Exception e)
        {
            LeekFixMod.Instance?.Logger.Warn($"Metrics log failed: {e.GetType().Name}: {e.Message}");
        }
    }
}
