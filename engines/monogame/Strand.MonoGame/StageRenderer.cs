using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Strand.Stage;
using Num = System.Numerics;

namespace Strand.MonoGame
{
    /// <summary>
    /// Draws a <see cref="StageWorld"/> with a SpriteBatch: rectangles, ellipses, sprites and text of
    /// every active, visible object (by layer, then scene order), then the messages of Show message.
    /// The scene keeps its aspect ratio inside the target rectangle (black bars fill the rest).
    /// </summary>
    public sealed class StageRenderer : IDisposable
    {
        const int CircleSize = 256;
        readonly GraphicsDevice device;
        readonly Texture2D pixel;
        readonly Texture2D circle;
        readonly Dictionary<string, Texture2D?> sprites = new Dictionary<string, Texture2D?>(StringComparer.Ordinal);

        public StageRenderer(GraphicsDevice device)
        {
            this.device = device;
            pixel = new Texture2D(device, 1, 1);
            pixel.SetData(new[] { Color.White });
            circle = MakeCircle(device);
            Font = new BitmapFont(device);
        }

        public BitmapFont Font { get; }

        /// <summary>Called when a sprite file cannot be read (the object is drawn as a rectangle).</summary>
        public Action<string, string>? Logger { get; set; }

        /// <summary>From scene pixels to the target rectangle: uniform scale, centered.</summary>
        public static Matrix ViewTransform(Rectangle target, Num.Vector2 sceneSize)
        {
            float scale = Math.Min(target.Width / Math.Max(1f, sceneSize.X), target.Height / Math.Max(1f, sceneSize.Y));
            float x = target.X + (target.Width - sceneSize.X * scale) / 2;
            float y = target.Y + (target.Height - sceneSize.Y * scale) / 2;
            return Matrix.CreateScale(scale, scale, 1) * Matrix.CreateTranslation(x, y, 0);
        }

        /// <summary>A point of the target rectangle (such as the mouse) in scene pixels.</summary>
        public static Num.Vector2 ToScene(Point screen, Rectangle target, Num.Vector2 sceneSize)
        {
            var inverse = Matrix.Invert(ViewTransform(target, sceneSize));
            var p = Vector2.Transform(new Vector2(screen.X, screen.Y), inverse);
            return new Num.Vector2(p.X, p.Y);
        }

        public void Draw(SpriteBatch batch, StageWorld world, Rectangle target)
        {
            var scene = world.Scene;
            var size = scene?.Size ?? new Num.Vector2(960, 540);
            var view = ViewTransform(target, size);
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, RasterizerState.CullNone, null, view);
            batch.Draw(pixel, new Rectangle(0, 0, (int)size.X, (int)size.Y), Premultiply(scene?.Background ?? StageColor.Black, 1));
            foreach (var obj in world.DrawList()) DrawObject(batch, world, obj);
            DrawMessages(batch, world, size);
            batch.End();

            // Black bars outside the scene, in screen space.
            batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque);
            var corner = Vector2.Transform(Vector2.Zero, view);
            var far = Vector2.Transform(new Vector2(size.X, size.Y), view);
            var inner = new Rectangle((int)Math.Floor(corner.X), (int)Math.Floor(corner.Y), (int)Math.Ceiling(far.X - corner.X), (int)Math.Ceiling(far.Y - corner.Y));
            if (inner.X > target.X) batch.Draw(pixel, new Rectangle(target.X, target.Y, inner.X - target.X, target.Height), Color.Black);
            if (inner.Right < target.Right) batch.Draw(pixel, new Rectangle(inner.Right, target.Y, target.Right - inner.Right, target.Height), Color.Black);
            if (inner.Y > target.Y) batch.Draw(pixel, new Rectangle(target.X, target.Y, target.Width, inner.Y - target.Y), Color.Black);
            if (inner.Bottom < target.Bottom) batch.Draw(pixel, new Rectangle(target.X, inner.Bottom, target.Width, target.Bottom - inner.Bottom), Color.Black);
            batch.End();
        }

        void DrawObject(SpriteBatch batch, StageWorld world, StageObject obj)
        {
            float alpha = obj.WorldAlpha;
            if (alpha <= 0.001f) return;
            var p = obj.WorldPosition;
            var center = new Vector2(p.X, p.Y);
            var s = obj.WorldSize;
            var size = new Vector2(s.X, s.Y);
            float rotation = MathHelper.ToRadians(obj.WorldRotation);
            var fill = Premultiply(obj.Color.WithAlpha(1), alpha);
            switch (obj.Shape)
            {
                case "rect":
                    batch.Draw(pixel, center, null, fill, rotation, new Vector2(0.5f), size, SpriteEffects.None, 0);
                    break;
                case "ellipse":
                    batch.Draw(circle, center, null, fill, rotation, new Vector2(CircleSize / 2f), size / CircleSize, SpriteEffects.None, 0);
                    break;
                case "sprite":
                    var texture = obj.Sprite != null ? Sprite(world.AssetPath(obj.Sprite)) : null;
                    if (texture == null)
                    {
                        batch.Draw(pixel, center, null, fill, rotation, new Vector2(0.5f), size, SpriteEffects.None, 0);
                        break;
                    }
                    var scale = size.X > 0 && size.Y > 0
                        ? size / new Vector2(texture.Width, texture.Height)
                        : new Vector2(Math.Abs(obj.WorldScale.X), Math.Abs(obj.WorldScale.Y));
                    batch.Draw(texture, center, null, fill, rotation, new Vector2(texture.Width / 2f, texture.Height / 2f), scale, SpriteEffects.None, 0);
                    break;
            }
            if (obj.Text.Length > 0)
            {
                float textSize = obj.TextSize * Math.Abs(obj.WorldScale.Y);
                var color = Premultiply(obj.TextColor, alpha);
                DrawText(batch, obj.Text, center, rotation, textSize, size.X, color);
            }
        }

        /// <summary>Draws text centered on a point, wrapped to a width (0: no wrapping), turned by a rotation.</summary>
        public void DrawText(SpriteBatch batch, string text, Vector2 center, float rotation, float textSize, float width, Color color)
        {
            var lines = Font.Wrap(text, textSize, width);
            float lineHeight = Font.LineHeight(textSize);
            float top = -lines.Count * lineHeight / 2;
            var transform = Matrix.CreateRotationZ(rotation) * Matrix.CreateTranslation(center.X, center.Y, 0);
            for (int i = 0; i < lines.Count; i++)
            {
                float w = Font.Measure(lines[i], textSize);
                Font.DrawLine(batch, lines[i], new Vector2(-w / 2, top + i * lineHeight), textSize, color, transform, rotation);
            }
        }

        void DrawMessages(SpriteBatch batch, StageWorld world, Num.Vector2 size)
        {
            const float textSize = 20, pad = 12, gap = 8;
            float maxWidth = size.X * 0.8f;
            float bottom = size.Y - 24;
            var messages = world.Messages;
            for (int i = messages.Count - 1; i >= 0; i--)
            {
                var m = messages[i];
                float fade = (float)Math.Min(1, m.Left / 0.3);
                var lines = Font.Wrap(m.Text, textSize, maxWidth);
                float w = 0;
                foreach (var line in lines) w = Math.Max(w, Font.Measure(line, textSize));
                float h = lines.Count * Font.LineHeight(textSize);
                var box = new Rectangle((int)(size.X / 2 - w / 2 - pad), (int)(bottom - h - pad * 2), (int)(w + pad * 2), (int)(h + pad * 2));
                batch.Draw(pixel, box, Premultiply(new StageColor(0.08f, 0.09f, 0.13f), 0.82f * fade));
                batch.Draw(pixel, new Rectangle(box.X, box.Y, 4, box.Height), Premultiply(new StageColor(0.65f, 0.55f, 0.98f), fade));
                DrawText(batch, m.Text, new Vector2(size.X / 2, bottom - pad - h / 2), 0, textSize, maxWidth, Premultiply(StageColor.White, fade));
                bottom = box.Y - gap;
            }
        }

        Texture2D? Sprite(string path)
        {
            if (sprites.TryGetValue(path, out var texture)) return texture;
            try
            {
                using var stream = File.OpenRead(path);
                texture = Texture2D.FromStream(device, stream, DefaultColorProcessors.PremultiplyAlpha);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException)
            {
                Logger?.Invoke("error", $"Sprite {path}: {e.Message}");
                texture = null;
            }
            sprites[path] = texture;
            return texture;
        }

        /// <summary>A color for SpriteBatch's premultiplied blending, with an extra opacity.</summary>
        public static Color Premultiply(StageColor c, float opacity)
        {
            float a = Math.Max(0, Math.Min(1, c.A * opacity));
            return new Color(c.R * a, c.G * a, c.B * a, a);
        }

        static Texture2D MakeCircle(GraphicsDevice device)
        {
            var data = new Color[CircleSize * CircleSize];
            float r = CircleSize / 2f;
            for (int y = 0; y < CircleSize; y++)
                for (int x = 0; x < CircleSize; x++)
                {
                    float dx = x + 0.5f - r, dy = y + 0.5f - r;
                    float a = MathHelper.Clamp(r - (float)Math.Sqrt(dx * dx + dy * dy), 0, 1);
                    data[y * CircleSize + x] = new Color(a, a, a, a);
                }
            var texture = new Texture2D(device, CircleSize, CircleSize);
            texture.SetData(data);
            return texture;
        }

        public void Dispose()
        {
            pixel.Dispose();
            circle.Dispose();
            Font.Dispose();
            foreach (var t in sprites.Values) t?.Dispose();
        }
    }
}
