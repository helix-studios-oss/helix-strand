#nullable enable
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Strand.Modules.Vfx
{
    /// <summary>
    /// Runs one death effect on an object of its own, so the effect plays on when the body is deactivated or
    /// destroyed. The Strand Death Effect makes it; it removes itself when the effect ends.
    /// </summary>
    [AddComponentMenu("")]
    [ExecuteAlways]
    [DefaultExecutionOrder(1100)]
    public sealed class DeathEffectPlayer : MonoBehaviour
    {
        /// <summary>The longest step of a preview: an Editor left in the background ticks slowly.</summary>
        const float PreviewStep = 0.25f;

        DeathEffectRun? run;
        StrandDeathEffect? owner;
        bool preview;
        int layer;
        int drawnFrame = -1;
        float lastRealTime;

        /// <summary>True for a preview in the Editor (not Play mode).</summary>
        public bool IsPreview => preview;

        /// <summary>The effect it plays; null once it has ended.</summary>
        public DeathEffectRun? Run => run;

        internal static DeathEffectPlayer Spawn(StrandDeathEffect owner, DeathEffectRun run, bool preview)
        {
            var go = new GameObject("Death Effect (" + owner.name + ")");
            if (preview) go.hideFlags = HideFlags.HideAndDontSave;
            else
            {
                // In the body's scene, so it goes away with it when the scene unloads.
                var scene = owner.gameObject.scene;
                if (scene.IsValid() && scene.isLoaded && go.scene != scene) SceneManager.MoveGameObjectToScene(go, scene);
            }
            var player = go.AddComponent<DeathEffectPlayer>();
            player.run = run;
            player.owner = owner;
            player.preview = preview;
            player.layer = owner.gameObject.layer;
            player.lastRealTime = Time.realtimeSinceStartup;
            if (preview) player.StartPreview();
            // The body is hidden from this very frame, so the effect shows from it too.
            else player.DrawFrame();
            return player;
        }

        void Update()
        {
            if (run == null || (preview && Application.isPlaying))
            {
                // Left over from a script reload, or a preview caught by Play mode.
                Stop();
                return;
            }
            // A preview runs on the Editor's own clock (see StartPreview): the game's stands still out of Play mode.
            if (!preview) Step(Time.deltaTime);
        }

        void LateUpdate()
        {
            if (!preview) DrawFrame();
        }

        /// <summary>Moves the effect on; at its end, tells the Strand Death Effect and removes itself.</summary>
        void Step(float seconds)
        {
            if (run == null) return;
            run.Advance(seconds);
            if (!run.Finished) return;
            var ended = owner;
            run.Dispose();
            run = null;
            EndPreview();
            if (ended != null) ended.Ended(this, preview);
            Remove();
        }

        /// <summary>Draws for every camera, once a frame.</summary>
        void DrawFrame()
        {
            if (run == null || drawnFrame == Time.frameCount) return;
            drawnFrame = Time.frameCount;
            run.Draw(null, layer);
        }

        /// <summary>Ends the effect now, without telling the Strand Death Effect.</summary>
        internal void Stop()
        {
            EndPreview();
            run?.Dispose();
            run = null;
            Remove();
        }

        void Remove()
        {
            if (this == null) return;
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        void OnDestroy()
        {
            EndPreview();
            run?.Dispose();
            run = null;
        }

#if UNITY_EDITOR
        bool hooked;

        /// <summary>
        /// Out of Play mode nothing updates or redraws by itself, so a preview takes its clock from the Editor and
        /// draws for each Scene and Game view as it renders. It ends before a script reload and before Play mode.
        /// </summary>
        void StartPreview()
        {
            if (hooked) return;
            hooked = true;
            UnityEditor.EditorApplication.update += PreviewTick;
            UnityEditor.EditorApplication.playModeStateChanged += PreviewPlayMode;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += PreviewAbort;
            RenderPipelineManager.beginCameraRendering += PreviewDraw;
            Camera.onPreCull += PreviewDrawBuiltIn;
        }

        void EndPreview()
        {
            if (!hooked) return;
            hooked = false;
            UnityEditor.EditorApplication.update -= PreviewTick;
            UnityEditor.EditorApplication.playModeStateChanged -= PreviewPlayMode;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= PreviewAbort;
            RenderPipelineManager.beginCameraRendering -= PreviewDraw;
            Camera.onPreCull -= PreviewDrawBuiltIn;
        }

        void PreviewTick()
        {
            if (this == null || run == null)
            {
                EndPreview();
                return;
            }
            float now = Time.realtimeSinceStartup;
            float seconds = Mathf.Clamp(now - lastRealTime, 0f, PreviewStep);
            lastRealTime = now;
            Step(seconds);
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        void PreviewPlayMode(UnityEditor.PlayModeStateChange change) => PreviewAbort();

        /// <summary>Shows the body again and removes the preview.</summary>
        void PreviewAbort()
        {
            if (owner != null) owner.Restore();
            else Stop();
        }

        void PreviewDraw(ScriptableRenderContext context, Camera camera) => PreviewDrawFor(camera);

        void PreviewDrawBuiltIn(Camera camera)
        {
            // With a render pipeline, the callback above does it.
            if (GraphicsSettings.currentRenderPipeline == null) PreviewDrawFor(camera);
        }

        void PreviewDrawFor(Camera camera)
        {
            if (run == null || camera == null) return;
            if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) return;
            run.Draw(camera, layer);
        }
#else
        void StartPreview() { }
        void EndPreview() { }
#endif
    }
}
