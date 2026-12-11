using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Strand.Json;

namespace Strand.MonoGame
{
    /// <summary>
    /// The font the renderer draws text with: an atlas of DejaVu Sans glyphs embedded in the library
    /// (tools/monogame/make-font.py), so games need no content pipeline. Sizes are in pixels.
    /// </summary>
    public sealed class BitmapFont : IDisposable
    {
        readonly struct Glyph
        {
            public Glyph(Rectangle source, float offset, float advance) { Source = source; Offset = offset; Advance = advance; }
            public Rectangle Source { get; }
            public float Offset { get; }
            public float Advance { get; }
        }

        readonly Dictionary<char, Glyph> glyphs = new Dictionary<char, Glyph>();
        readonly float size;
        readonly int lineHeight;

        public BitmapFont(GraphicsDevice device)
        {
            var assembly = typeof(BitmapFont).Assembly;
            using (var png = assembly.GetManifestResourceStream("strand-font.png") ?? throw new InvalidOperationException("strand-font.png is missing"))
                Texture = Premultiplied(Texture2D.FromStream(device, png));
            string json;
            using (var meta = assembly.GetManifestResourceStream("strand-font.json") ?? throw new InvalidOperationException("strand-font.json is missing"))
            using (var reader = new StreamReader(meta, Encoding.UTF8))
                json = reader.ReadToEnd();
            var data = JsonValue.Parse(json);
            size = (float)data["size"]!.AsNumber;
            lineHeight = (int)data["lineHeight"]!.AsNumber;
            foreach (var pair in data["glyphs"]!.Properties)
            {
                var g = pair.Value;
                int N(string k) => (int)g[k]!.AsNumber;
                glyphs[pair.Key[0]] = new Glyph(new Rectangle(N("x"), N("y"), N("w"), lineHeight), (float)g["ox"]!.AsNumber, (float)g["advance"]!.AsNumber);
            }
        }

        /// <summary>White glyphs, alpha premultiplied for SpriteBatch.</summary>
        public Texture2D Texture { get; }

        /// <summary>The height of a line at a text size, in pixels.</summary>
        public float LineHeight(float textSize) => lineHeight * textSize / size;

        /// <summary>The width of one line of text at a text size.</summary>
        public float Measure(string text, float textSize)
        {
            float w = 0;
            foreach (char c in text) w += Advance(c);
            return w * textSize / size;
        }

        float Advance(char c) => glyphs.TryGetValue(c, out var g) ? g.Advance : glyphs.TryGetValue('?', out var q) ? q.Advance : 0;

        /// <summary>Splits text into lines: at line breaks, and between words to fit a width (0 means no wrapping).</summary>
        public List<string> Wrap(string text, float textSize, float width)
        {
            var lines = new List<string>();
            foreach (var paragraph in text.Replace("\r", "").Split('\n'))
            {
                if (width <= 0 || Measure(paragraph, textSize) <= width)
                {
                    lines.Add(paragraph);
                    continue;
                }
                var line = new StringBuilder();
                foreach (var word in paragraph.Split(' '))
                {
                    string candidate = line.Length == 0 ? word : line + " " + word;
                    if (line.Length > 0 && Measure(candidate, textSize) > width)
                    {
                        lines.Add(line.ToString());
                        line.Clear().Append(word);
                    }
                    else
                    {
                        line.Clear().Append(candidate);
                    }
                }
                lines.Add(line.ToString());
            }
            return lines;
        }

        /// <summary>
        /// Draws one line with its top left corner at <paramref name="origin"/> in the text's own space,
        /// placed by <paramref name="transform"/> (rotation and position of the object it belongs to).
        /// </summary>
        public void DrawLine(SpriteBatch batch, string text, Vector2 origin, float textSize, Color color, Matrix transform, float rotation)
        {
            float k = textSize / size;
            float x = origin.X;
            foreach (char c in text)
            {
                if (!glyphs.TryGetValue(c, out var g) && !glyphs.TryGetValue('?', out g)) continue;
                if (c != ' ')
                {
                    var at = Vector2.Transform(new Vector2(x + g.Offset * k, origin.Y), transform);
                    batch.Draw(Texture, at, g.Source, color, rotation, Vector2.Zero, k, SpriteEffects.None, 0);
                }
                x += g.Advance * k;
            }
        }

        static Texture2D Premultiplied(Texture2D texture)
        {
            var pixels = new Color[texture.Width * texture.Height];
            texture.GetData(pixels);
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                pixels[i] = new Color(p.R * p.A / 255, p.G * p.A / 255, p.B * p.A / 255, p.A);
            }
            texture.SetData(pixels);
            return texture;
        }

        public void Dispose() => Texture.Dispose();
    }
}
