using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Strand.Stage;

namespace Strand.MonoGame
{
    /// <summary>How a <see cref="StageGame"/> starts and what it does on its own.</summary>
    public sealed class StageGameOptions
    {
        public int Width { get; set; } = 1280;
        public int Height { get; set; } = 720;
        /// <summary>Frames of exactly 1/60 s, for repeatable runs and captures.</summary>
        public bool FixedStep { get; set; }
        /// <summary>Quits after this many frames.</summary>
        public int? QuitAfter { get; set; }
        /// <summary>Saves a PNG of the window after the last frame (with <see cref="QuitAfter"/>), or at <see cref="CaptureFrame"/>.</summary>
        public string? CapturePath { get; set; }
        public int? CaptureFrame { get; set; }
        /// <summary>Keys pressed by code: a binding key name, the first frame and how many frames it stays down.</summary>
        public List<(string Key, int Frame, int Frames)> Presses { get; } = new List<(string, int, int)>();
        public bool Mute { get; set; }
        /// <summary>Extra modules for the world (gameplay modules, your own nodes).</summary>
        public List<IStageModule> Modules { get; } = new List<IStageModule>();
    }

    /// <summary>
    /// A MonoGame game that plays a scene file: it ticks a <see cref="StageWorld"/>, reads the keyboard,
    /// mouse and gamepad, plays sounds and draws the scene, scaled to the window. Use it as it is (the
    /// strand-play tool does) or copy what it does into your own Game.
    /// </summary>
    public class StageGame : Game
    {
        readonly GraphicsDeviceManager graphics;
        readonly string scenePath;
        readonly StageGameOptions options;
        readonly MonoGameInput input = new MonoGameInput();
        readonly MonoGameAudio audio = new MonoGameAudio();
        SpriteBatch? batch;
        StageRenderer? renderer;
        RenderTarget2D? frame;
        int frames;

        public StageGame(string scenePath, StageGameOptions? options = null)
        {
            this.scenePath = Path.GetFullPath(scenePath);
            this.options = options ?? new StageGameOptions();
            graphics = new GraphicsDeviceManager(this)
            {
                PreferredBackBufferWidth = this.options.Width,
                PreferredBackBufferHeight = this.options.Height,
                SynchronizeWithVerticalRetrace = !this.options.FixedStep,
            };
            IsFixedTimeStep = this.options.FixedStep;
            IsMouseVisible = true;
            Window.AllowUserResizing = true;
            audio.Muted = this.options.Mute;
            World = new StageWorld(this.options.Modules, input, audio);
            var log = World.Logger;
            World.Logger = (level, text) =>
            {
                if (level == "error") Errors++;
                log?.Invoke(level, text);
            };
            audio.Logger = World.Log;
        }

        /// <summary>The running scene.</summary>
        public StageWorld World { get; }

        /// <summary>Errors logged so far (invalid Events, runs that failed, missing files).</summary>
        public int Errors { get; private set; }

        /// <summary>Frames since the game started.</summary>
        public int Frames => frames;

        protected override void LoadContent()
        {
            batch = new SpriteBatch(GraphicsDevice);
            renderer = new StageRenderer(GraphicsDevice) { Logger = World.Log };
            World.SceneLoaded += w => Window.Title = "Strand · " + (w.Scene?.Name ?? "Scene");
            World.LoadSceneFile(scenePath);
        }

        protected override void Update(GameTime gameTime)
        {
            frames++;
            input.HeldByCode.Clear();
            foreach (var (key, start, length) in options.Presses)
                if (frames >= start && frames < start + length) input.HeldByCode.Add(key);
            var size = World.Scene?.Size ?? new System.Numerics.Vector2(960, 540);
            var target = GraphicsDevice.Viewport.Bounds;
            input.Update(p => StageRenderer.ToScene(p, target, size), IsActive);
            double dt = options.FixedStep ? 1.0 / 60 : Math.Min(0.1, gameTime.ElapsedGameTime.TotalSeconds);
            World.Step(dt);
            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime)
        {
            int w = GraphicsDevice.PresentationParameters.BackBufferWidth;
            int h = GraphicsDevice.PresentationParameters.BackBufferHeight;
            if (frame == null || frame.Width != w || frame.Height != h)
            {
                frame?.Dispose();
                frame = new RenderTarget2D(GraphicsDevice, w, h);
            }
            GraphicsDevice.SetRenderTarget(frame);
            GraphicsDevice.Clear(Color.Black);
            renderer!.Draw(batch!, World, new Rectangle(0, 0, w, h));
            GraphicsDevice.SetRenderTarget(null);
            GraphicsDevice.Clear(Color.Black);
            batch!.Begin(SpriteSortMode.Deferred, BlendState.Opaque);
            batch.Draw(frame, Vector2.Zero, Color.White);
            batch.End();

            bool last = options.QuitAfter is int quit && frames >= quit;
            if (options.CapturePath != null && (options.CaptureFrame == frames || (options.CaptureFrame == null && last)))
            {
                using var file = File.Create(options.CapturePath);
                frame.SaveAsPng(file, w, h);
            }
            base.Draw(gameTime);
            if (last) Exit();
        }

        protected override void UnloadContent()
        {
            renderer?.Dispose();
            frame?.Dispose();
            batch?.Dispose();
            audio.Dispose();
            base.UnloadContent();
        }
    }
}
