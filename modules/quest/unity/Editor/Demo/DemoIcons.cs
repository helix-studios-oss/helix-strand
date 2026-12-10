#nullable enable
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Quests.Demo
{
    /// <summary>Item icons for the demo, drawn in code so the package ships no image files.</summary>
    static class DemoIcons
    {
        const int Size = 64;

        public static Sprite? Mushroom(string folder) => Create(folder + "/Mushroom.png", (x, y) =>
        {
            // cap: upper half of a circle, with three dots; stem: a rounded rectangle
            var cap = Hex("#E5484D");
            float cx = 32, cy = 34;
            float d = Dist(x, y, cx, cy);
            if (y >= cy - 2 && d < 26)
            {
                if (Dist(x, y, 22, 44) < 4 || Dist(x, y, 38, 50) < 4.5f || Dist(x, y, 44, 40) < 3.5f) return Hex("#FFF4E8");
                return d > 23.5f ? Shade(cap, 0.75f) : cap;
            }
            if (x > 24 && x < 40 && y > 8 && y < 34) return x < 27 || x > 37 || y < 11 ? Hex("#D9C9AE") : Hex("#F2E6D0");
            return Color.clear;
        });

        public static Sprite? Potion(string folder) => Create(folder + "/Potion.png", (x, y) =>
        {
            float d = Dist(x, y, 32, 24);
            if (d < 19)
            {
                if (Dist(x, y, 25, 30) < 4) return Hex("#FFE4F2");
                return y < 26 ? (d > 16.5f ? Shade(Hex("#E5487F"), 0.75f) : Hex("#E5487F")) : Hex("#C9B8E8");
            }
            if (x > 26 && x < 38 && y >= 40 && y < 52) return Hex("#C9B8E8");
            if (x > 24 && x < 40 && y >= 52 && y < 60) return Hex("#9C6B3F");
            return Color.clear;
        });

        public static Sprite? Coin(string folder) => Create(folder + "/Coin.png", (x, y) =>
        {
            float d = Dist(x, y, 32, 32);
            if (d >= 26) return Color.clear;
            if (d > 23) return Hex("#B7791F");
            if (d > 17 && d < 19) return Hex("#D69E2E");
            if (Dist(x, y, 26, 38) < 4) return Hex("#FFF3B0");
            return Hex("#F6C343");
        });

        static Sprite? Create(string path, Func<int, int, Color> pixel)
        {
            if (!File.Exists(path))
            {
                var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                        texture.SetPixel(x, y, pixel(x, y));
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path);
            }
            if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static float Dist(float x, float y, float cx, float cy) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
        static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
    }
}
