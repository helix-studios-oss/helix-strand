using System;
using System.Collections.Generic;
using System.Numerics;
using Strand.Json;

namespace Strand.Stage
{
    /// <summary>A scene file (strand.scene/0): objects with shapes, colliders, variables and Events. See spec/scene-v0.md.</summary>
    public sealed class SceneDocument
    {
        public const string CurrentFormat = "strand.scene/0";

        public string Name { get; set; } = "Scene";
        /// <summary>The logical size of the view, in pixels.</summary>
        public Vector2 Size { get; set; } = new Vector2(960, 540);
        public StageColor Background { get; set; } = new StageColor(0.12f, 0.12f, 0.14f);
        /// <summary>Global variables the scene defines when they are not defined yet.</summary>
        public IReadOnlyList<KeyValuePair<string, JsonValue>> Variables { get; set; } = Array.Empty<KeyValuePair<string, JsonValue>>();
        public List<SceneObjectData> Objects { get; } = new List<SceneObjectData>();

        public static SceneDocument Parse(string json) => FromJson(JsonValue.Parse(json));

        public static SceneDocument FromJson(JsonValue json)
        {
            if (json.Kind != JsonKind.Object) throw new FormatException("A scene must be a JSON object");
            if (json.GetString("format") != CurrentFormat) throw new FormatException($"format: expected {CurrentFormat}");
            var scene = new SceneDocument { Name = json.GetString("name") ?? "Scene" };
            if (json.TryGet("size", out var size)) scene.Size = Read.Vec2(size, "size");
            if (json.TryGet("background", out var bg)) scene.Background = Read.Color(bg, "background");
            if (json.TryGet("variables", out var vars))
            {
                if (vars.Kind != JsonKind.Object) throw new FormatException("variables: expected an object");
                scene.Variables = vars.Properties;
            }
            if (json.TryGet("objects", out var objects)) Read.Objects(objects, "objects", scene.Objects);
            return scene;
        }
    }

    /// <summary>One object of a scene file, as written.</summary>
    public sealed class SceneObjectData
    {
        public string Name { get; set; } = "";
        public Vector2 Position { get; set; }
        public Vector2 Size { get; set; }
        public float Rotation { get; set; }
        public Vector2 Scale { get; set; } = Vector2.One;
        /// <summary><c>rect</c>, <c>ellipse</c>, <c>sprite</c> or <c>none</c>.</summary>
        public string Shape { get; set; } = "rect";
        public string? Sprite { get; set; }
        public StageColor Color { get; set; } = StageColor.White;
        public string Text { get; set; } = "";
        public StageColor TextColor { get; set; } = StageColor.Black;
        public float TextSize { get; set; } = 20;
        public int Layer { get; set; }
        public bool Active { get; set; } = true;
        public bool Visible { get; set; } = true;
        public List<string> Tags { get; } = new List<string>();
        /// <summary><c>none</c>, <c>area</c> (overlaps fire Triggers) or <c>solid</c> (also blocks movement).</summary>
        public string Collider { get; set; } = "none";
        public IReadOnlyList<KeyValuePair<string, JsonValue>> Locals { get; set; } = Array.Empty<KeyValuePair<string, JsonValue>>();
        public SceneSaveData? Save { get; set; }
        public List<SceneEventData> Events { get; } = new List<SceneEventData>();
        public List<SceneObjectData> Children { get; } = new List<SceneObjectData>();
    }

    /// <summary>What Save game stores for an object.</summary>
    public sealed class SceneSaveData
    {
        /// <summary>The key in save files; empty means the object's path.</summary>
        public string Id { get; set; } = "";
        public bool Locals { get; set; } = true;
        public bool Transform { get; set; }
        public bool Active { get; set; }
    }

    /// <summary>An Event of an object: a document written inline or in a file, and its References.</summary>
    public sealed class SceneEventData
    {
        public JsonValue? Document { get; set; }
        /// <summary>A file with the document, relative to the scene file.</summary>
        public string? File { get; set; }
        /// <summary>What <c>"#index"</c> means in the document: object paths or asset paths.</summary>
        public List<string> References { get; } = new List<string>();
    }

    static class Read
    {
        static readonly string[] Shapes = { "rect", "ellipse", "sprite", "none" };
        static readonly string[] Colliders = { "none", "area", "solid" };

        public static void Objects(JsonValue list, string path, List<SceneObjectData> into)
        {
            if (list.Kind != JsonKind.Array) throw new FormatException(path + ": expected a list of objects");
            for (int i = 0; i < list.Items.Count; i++) into.Add(Object(list.Items[i], $"{path}/{i}"));
        }

        static SceneObjectData Object(JsonValue o, string path)
        {
            if (o.Kind != JsonKind.Object) throw new FormatException(path + ": expected an object");
            var data = new SceneObjectData { Name = o.GetString("name") ?? "" };
            if (data.Name.Length == 0 || data.Name.IndexOf('/') >= 0) throw new FormatException(path + "/name: expected a name without '/'");
            foreach (var p in o.Properties)
            {
                string at = path + "/" + p.Key;
                var v = p.Value;
                switch (p.Key)
                {
                    case "name": break;
                    case "position": data.Position = Vec2(v, at); break;
                    case "size": data.Size = Vec2(v, at); break;
                    case "rotation": data.Rotation = (float)Number(v, at); break;
                    case "scale": data.Scale = Vec2(v, at); break;
                    case "shape": data.Shape = OneOf(v, at, Shapes); break;
                    case "sprite": data.Sprite = Text(v, at); break;
                    case "color": data.Color = Color(v, at); break;
                    case "text": data.Text = Text(v, at); break;
                    case "textColor": data.TextColor = Color(v, at); break;
                    case "textSize": data.TextSize = (float)Number(v, at); break;
                    case "layer": data.Layer = (int)Number(v, at); break;
                    case "active": data.Active = Bool(v, at); break;
                    case "visible": data.Visible = Bool(v, at); break;
                    case "tags":
                        if (v.Kind != JsonKind.Array) throw new FormatException(at + ": expected a list of tags");
                        foreach (var t in v.Items) data.Tags.Add(Text(t, at));
                        break;
                    case "collider": data.Collider = OneOf(v, at, Colliders); break;
                    case "locals":
                        if (v.Kind != JsonKind.Object) throw new FormatException(at + ": expected an object");
                        data.Locals = v.Properties;
                        break;
                    case "save":
                        if (v.Kind != JsonKind.Object) throw new FormatException(at + ": expected an object");
                        data.Save = new SceneSaveData
                        {
                            Id = v.GetString("id") ?? "",
                            Locals = v.GetBool("locals", true),
                            Transform = v.GetBool("transform", false),
                            Active = v.GetBool("active", false),
                        };
                        break;
                    case "events":
                        if (v.Kind != JsonKind.Array) throw new FormatException(at + ": expected a list of Events");
                        for (int i = 0; i < v.Items.Count; i++) data.Events.Add(Event(v.Items[i], $"{at}/{i}"));
                        break;
                    case "children": Objects(v, at, data.Children); break;
                    default:
                        if (!p.Key.StartsWith("x-", StringComparison.Ordinal)) throw new FormatException(at + ": unknown field");
                        break;
                }
            }
            return data;
        }

        static SceneEventData Event(JsonValue e, string path)
        {
            if (e.Kind != JsonKind.Object) throw new FormatException(path + ": expected an object");
            var data = new SceneEventData();
            if (e.TryGet("document", out var doc))
            {
                if (doc.Kind != JsonKind.Object) throw new FormatException(path + "/document: expected an Event document");
                data.Document = doc;
            }
            if (e.TryGet("file", out var file)) data.File = Text(file, path + "/file");
            if ((data.Document == null) == (data.File == null)) throw new FormatException(path + ": give either document or file");
            if (e.TryGet("references", out var refs))
            {
                if (refs.Kind != JsonKind.Array) throw new FormatException(path + "/references: expected a list");
                foreach (var r in refs.Items) data.References.Add(Text(r, path + "/references"));
            }
            return data;
        }

        public static Vector2 Vec2(JsonValue v, string path)
        {
            if (v.Kind != JsonKind.Array || v.Items.Count != 2 || v.Items[0].Kind != JsonKind.Number || v.Items[1].Kind != JsonKind.Number)
                throw new FormatException(path + ": expected [x, y]");
            return new Vector2((float)v.Items[0].AsNumber, (float)v.Items[1].AsNumber);
        }

        public static StageColor Color(JsonValue v, string path) =>
            v.Kind == JsonKind.String && StageColor.TryParse(v.AsString, out var c) ? c : throw new FormatException(path + ": expected a color like \"#FF8800\"");

        static double Number(JsonValue v, string path) => v.Kind == JsonKind.Number ? v.AsNumber : throw new FormatException(path + ": expected a number");
        static bool Bool(JsonValue v, string path) => v.Kind == JsonKind.Bool ? v.AsBool : throw new FormatException(path + ": expected true or false");
        static string Text(JsonValue v, string path) => v.Kind == JsonKind.String ? v.AsString : throw new FormatException(path + ": expected text");

        static string OneOf(JsonValue v, string path, string[] values)
        {
            string s = Text(v, path);
            return Array.IndexOf(values, s) >= 0 ? s : throw new FormatException($"{path}: expected one of {string.Join(", ", values)}");
        }
    }
}
