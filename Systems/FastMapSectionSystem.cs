using System;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Map;
using Terraria.ModLoader;
using LeekFix.Config;

namespace LeekFix.Systems;

/// <summary>
/// The vanilla map section builder computes 30,000 map-tile colours serially on the
/// main thread inside the 5 ms/frame map budget. The colour lookup is pure and each
/// output index is independent, so the conversion can run on worker threads while
/// the render-target upload/draw stays on the main thread.
///
/// This does not change map pixels or gameplay; it only shortens the main-thread
/// portion of a map section update.
/// </summary>
public sealed class FastMapSectionSystem : ModSystem
{
    private static readonly FieldInfo MapColorCacheField =
        typeof(Main).GetField("_mapColorCacheArray", BindingFlags.Static | BindingFlags.NonPublic)!;

    private static readonly MethodInfo CheckMapMethod =
        typeof(Main).GetMethod("checkMap", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private delegate void DrawToMapSectionOrig(Main self, int secX, int secY);

    private delegate void DrawToMapSectionHook(DrawToMapSectionOrig orig, Main self, int secX, int secY);

    public override void PostSetupContent()
    {
        if (LeekConfig.Instance?.EnableParallelMapSections != true)
        {
            return;
        }

        MethodInfo? method = typeof(Main).GetMethod(
            "DrawToMap_Section",
            BindingFlags.Instance | BindingFlags.NonPublic);

        if (method is null)
        {
            Log("Main.DrawToMap_Section was not found; parallel map sections disabled.");
            return;
        }

        MonoModHooks.Add(method, new DrawToMapSectionHook(OnDrawToMapSection));
        Log("Parallel map section colours enabled.");
    }

    private static void OnDrawToMapSection(DrawToMapSectionOrig orig, Main self, int secX, int secY)
    {
        if (LeekConfig.Instance?.EnableParallelMapSections != true)
        {
            orig(self, secX, secY);
            return;
        }

        try
        {
            DrawSection(self, secX, secY);
        }
        catch (Exception e)
        {
            Log($"Parallel map section failed; falling back to vanilla: {e.GetType().Name}: {e.Message}");
            orig(self, secX, secY);
        }
    }

    private static void DrawSection(Main self, int secX, int secY)
    {
        Color[]? colors = MapColorCacheField.GetValue(null) as Color[];
        if (colors is null)
        {
            throw new InvalidOperationException("map colour cache was not found");
        }

        int x0 = secX * 200;
        int x1 = x0 + 200;
        int y0 = secY * 150;
        int y1 = y0 + 150;

        int targetX = x0 / Main.textureMaxWidth;
        int targetY = y0 / Main.textureMaxHeight;
        int drawX = x0 % Main.textureMaxWidth;
        int drawY = y0 % Main.textureMaxHeight;

        if (!(bool)CheckMapMethod.Invoke(self, new object[] { targetX, targetY })!)
        {
            return;
        }

        // 150 rows x 200 columns, each output index is independent.
        Parallel.For(0, 150, row =>
        {
            int y = y0 + row;
            int index = row * 200;
            for (int x = x0; x < x1; x++)
            {
                MapTile tile = Main.Map[x, y];
                colors[index++] = MapHelper.GetMapTileXnaColor(ref tile);
            }
        });

        try
        {
            self.GraphicsDevice.SetRenderTarget(self.mapTarget[targetX, targetY]);
        }
        catch (ObjectDisposedException)
        {
            Main.initMap[targetX, targetY] = false;
            return;
        }

        Main.spriteBatch.Begin(SpriteSortMode.Texture, BlendState.AlphaBlend);
        self.mapSectionTexture.SetData(colors, 0, colors.Length);
        Main.spriteBatch.Draw(self.mapSectionTexture, new Vector2(drawX, drawY), Color.White);
        Main.spriteBatch.End();
        self.GraphicsDevice.SetRenderTarget(null);
    }

    private static void Log(string message)
    {
        LeekFixMod.Instance?.Logger.Info(message);
    }
}
