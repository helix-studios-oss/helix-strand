#if TOOLS
#nullable enable
using System;
using Godot;
using Strand.Catalog;
using Strand.GodotEngine.Editing;

namespace Strand.GodotEngine
{
    /// <summary>
    /// The Strand editor plugin: the Strand Event Inspector, and the node catalog written to
    /// <c>.godot/strand/catalog.json</c> so the Strand MCP server (<c>strand-mcp --godot-project</c>)
    /// knows this project's nodes, including nodes from your own <see cref="IStrandNodeProvider"/>s.
    /// </summary>
    [Tool]
    public partial class StrandPlugin : EditorPlugin
    {
        public const string CatalogPath = "res://.godot/strand/catalog.json";
        const string ExportMenu = "Strand: Export Node Catalog";

        internal static EditorUndoRedoManager? Undo { get; private set; }

        StrandInspectorPlugin? inspector;

        public override string _GetPluginName() => "Strand";

        public override void _EnterTree()
        {
            Undo = GetUndoRedo();
            inspector = new StrandInspectorPlugin();
            AddInspectorPlugin(inspector);
            AddToolMenuItem(ExportMenu, Callable.From(() =>
            {
                string path = WriteCatalog();
                GD.Print($"Strand: wrote the node catalog ({StrandCatalog.Current.All.Count} nodes) to {path}");
            }));
            Callable.From(() => WriteCatalog()).CallDeferred();
            StartCaptureIfAsked();
        }

        public override void _ExitTree()
        {
            if (inspector != null) RemoveInspectorPlugin(inspector);
            inspector = null;
            RemoveToolMenuItem(ExportMenu);
            Undo = null;
        }

        /// <summary>Writes the catalog JSON for the MCP server and returns its absolute path.</summary>
        public static string WriteCatalog()
        {
            string path = ProjectSettings.GlobalizePath(CatalogPath);
            try
            {
                StrandCatalog.Reset();
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
                System.IO.File.WriteAllText(path, StrandCatalog.ExportJson());
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
            {
                GD.PushWarning("Strand: could not write the node catalog: " + e.Message);
            }
            return path;
        }

        // ------------------------------------------------------------------ screenshots for docs and CI

        /// <summary>
        /// With STRAND_EDITOR_CAPTURE=file.png set, opens a scene (STRAND_EDITOR_CAPTURE_SCENE, default the
        /// Basics demo), selects a Strand Event (STRAND_EDITOR_CAPTURE_NODE, default Door/Open) with every card
        /// open, saves a screenshot of the editor and quits. STRAND_EDITOR_CAPTURE_PICKER=1 also opens the node picker.
        /// </summary>
        void StartCaptureIfAsked()
        {
            string? file = System.Environment.GetEnvironmentVariable("STRAND_EDITOR_CAPTURE");
            if (string.IsNullOrEmpty(file)) return;
            string scene = System.Environment.GetEnvironmentVariable("STRAND_EDITOR_CAPTURE_SCENE") ?? "res://demo/basics.tscn";
            string nodePath = System.Environment.GetEnvironmentVariable("STRAND_EDITOR_CAPTURE_NODE") ?? "Door/Open";
            bool picker = System.Environment.GetEnvironmentVariable("STRAND_EDITOR_CAPTURE_PICKER") == "1";
            var tree = (SceneTree)Godot.Engine.GetMainLoop();
            void After(double seconds, Action then) => tree.CreateTimer(seconds).Timeout += then;
            After(3, () =>
            {
                EditorInterface.Singleton.OpenSceneFromPath(scene);
                After(3, () =>
                {
                    var root = EditorInterface.Singleton.GetEditedSceneRoot();
                    var node = root?.GetNodeOrNull(nodePath);
                    if (node == null) GD.PushError("Strand capture: no node " + nodePath + " in " + scene);
                    else
                    {
                        StrandEventEditor.ExpandAll = true;
                        EditorInterface.Singleton.EditNode(node);
                    }
                    After(2, () =>
                    {
                        Window? dialog = picker ? StrandNodePicker.Show(Strand.Catalog.NodeKind.Instruction, null, _ => { }) : null;
                        After(1.5, () =>
                        {
                            var image = (dialog ?? (Window)tree.Root).GetTexture().GetImage();
                            image.SavePng(file);
                            GD.Print("Strand capture: saved " + file);
                            tree.Quit();
                        });
                    });
                });
            });
        }
    }
}
#endif
