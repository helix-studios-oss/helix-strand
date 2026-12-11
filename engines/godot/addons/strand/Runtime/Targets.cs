#nullable enable
using System;
using Godot;
using Strand.Runtime;
using Strand.Values;

namespace Strand.GodotEngine
{
    /// <summary>
    /// Resolves object and asset parameters: empty or "self" (the Event's node), "target" (the run's
    /// Target), "#index" (the Event's References) or a node path: relative to the Event's node
    /// ("../Door", "%Door"), absolute ("/root/Main/Door") or a node name searched in the current scene.
    /// </summary>
    public static class Targets
    {
        public const string Self = "self";
        public const string Target = "target";

        /// <summary>The Host's <see cref="Host.ObjectResolver"/> in Godot.</summary>
        public static object? Resolve(EventInstance ev, RunArgs args, Reference? reference)
        {
            var owner = ev.Owner as StrandEvent;
            string path = reference?.Path ?? Self;
            if (path.Length == 0 || path == Self) return owner != null && GodotObject.IsInstanceValid(owner) ? owner.Subject : null;
            if (path == Target) return AsNode(args.Target);
            if (path.StartsWith("#", StringComparison.Ordinal) && int.TryParse(path.Substring(1), out int index))
                return owner != null && GodotObject.IsInstanceValid(owner) ? owner.GetReference(index) : null;
            return FindNode(owner, path);
        }

        /// <summary>A node by path or name, looked up from an Event's node, or null.</summary>
        public static Node? FindNode(StrandEvent? owner, string path)
        {
            if (owner != null && GodotObject.IsInstanceValid(owner) && owner.IsInsideTree())
            {
                var from = owner.Subject ?? owner;
                var found = from.GetNodeOrNull(path);
                if (found != null) return found;
                var tree = owner.GetTree();
                if (path.StartsWith("/", StringComparison.Ordinal)) return tree.Root.GetNodeOrNull(path);
                var scene = tree.CurrentScene ?? tree.Root;
                return scene.Name == path ? scene : scene.FindChild(path, true, false);
            }
            if (Godot.Engine.GetMainLoop() is SceneTree main)
            {
                var scene = main.CurrentScene ?? main.Root;
                return path.StartsWith("/", StringComparison.Ordinal) ? main.Root.GetNodeOrNull(path) : scene.FindChild(path, true, false);
            }
            return null;
        }

        /// <summary>The node an object parameter names, or an error that ends the run.</summary>
        public static Node Node(NodeContext ctx, string param)
        {
            var reference = ctx.Reference(param);
            var result = AsNode(Resolve(ctx.Event, ctx.Args, reference));
            if (result == null)
            {
                string path = reference?.Path ?? Self;
                string what = path == Target ? "this run has no Target object" : $"object '{path}' was not found";
                throw new StrandException(ErrorCodes.InvalidValue, $"{ctx.Node.Descriptor.Title}: {what}");
            }
            return result;
        }

        /// <summary>The node an object parameter names, as a T, or an error that ends the run.</summary>
        public static T Node<T>(NodeContext ctx, string param, string what) where T : class
        {
            var node = Node(ctx, param);
            return node as T ?? throw new StrandException(ErrorCodes.InvalidValue, $"{ctx.Node.Descriptor.Title}: {node.Name} is not {what}");
        }

        /// <summary>
        /// Resolves an asset parameter to a resource of type T, or null when empty: <c>"#index"</c>
        /// (the Event's References) or a resource path such as <c>"res://sounds/door.wav"</c>.
        /// </summary>
        public static T? Asset<T>(NodeContext ctx, string param) where T : class
        {
            var reference = ctx.Reference(param);
            if (reference == null || reference.Path.Length == 0) return null;
            GodotObject? asset = null;
            string path = reference.Path;
            if (path.StartsWith("#", StringComparison.Ordinal) && int.TryParse(path.Substring(1), out int index))
            {
                var owner = ctx.Event.Owner as StrandEvent;
                asset = owner != null && GodotObject.IsInstanceValid(owner) ? owner.GetReference(index) : null;
            }
            else if (ResourceLoader.Exists(path))
                asset = GD.Load(path);
            else
                throw new StrandException(ErrorCodes.InvalidValue, $"{ctx.Node.Descriptor.Title}: there is no resource at '{path}'");
            if (asset == null) return null;
            return asset as T ?? throw new StrandException(ErrorCodes.InvalidValue,
                $"{ctx.Node.Descriptor.Title}: {NameOf(asset)} is not a {typeof(T).Name}");
        }

        public static Node? AsNode(object? value) => value is Node node && GodotObject.IsInstanceValid(node) ? node : null;

        /// <summary>The Host's <see cref="Host.ObjectNamer"/>: node names and resource paths.</summary>
        public static string NameOf(object? obj) => obj switch
        {
            null => "nothing",
            Node n when !GodotObject.IsInstanceValid(n) => "(freed)",
            Node n => n.Name,
            Resource r when GodotObject.IsInstanceValid(r) => r.ResourcePath.Length > 0 ? r.ResourcePath.GetFile() : r.GetClass(),
            _ => obj.ToString() ?? "?",
        };
    }
}
