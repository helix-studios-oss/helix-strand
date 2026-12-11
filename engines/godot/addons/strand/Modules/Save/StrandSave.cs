#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using Strand.GodotEngine;
using Strand.Json;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Modules.Save
{
    /// <summary>
    /// Writes and reads save files (user://strand/saves/slot-N.json): global variables plus every Save
    /// State in the scene. The file format (strand.save/0) is the same as in Unity.
    /// </summary>
    public static class StrandSaveSystem
    {
        public const string Format = "strand.save/0";

        /// <summary>The folder of the save files.</summary>
        public static string Folder => "user://strand/saves";

        public static string PathOf(long slot) => $"{Folder}/slot-{slot}.json";

        // ---- parts that modules add to save files

        sealed class ObjectPart
        {
            public Func<Node, JsonValue?> Write = null!;
            public Action<Node, JsonValue> Read = null!;
        }

        sealed class GlobalPart
        {
            public Func<JsonValue?> Write = null!;
            public Action<JsonValue> Read = null!;
        }

        static readonly Dictionary<string, ObjectPart> objectParts = new Dictionary<string, ObjectPart>();
        static readonly Dictionary<string, GlobalPart> globalParts = new Dictionary<string, GlobalPart>();

        /// <summary>
        /// Adds a part to the entry of every Save State node: <paramref name="write"/> returns its data
        /// (or null when the node has nothing to keep), <paramref name="read"/> applies it on load.
        /// Registering a key again replaces it.
        /// </summary>
        public static void RegisterObjectPart(string key, Func<Node, JsonValue?> write, Action<Node, JsonValue> read) =>
            objectParts[key] = new ObjectPart { Write = write, Read = read };

        /// <summary>Adds a part to the whole save file (under "modules"), such as a quest journal.</summary>
        public static void RegisterGlobalPart(string key, Func<JsonValue?> write, Action<JsonValue> read) =>
            globalParts[key] = new GlobalPart { Write = write, Read = read };

        public static bool Exists(long slot) => FileAccess.FileExists(PathOf(slot));

        public static void Delete(long slot)
        {
            if (Exists(slot)) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(PathOf(slot)));
        }

        public static void Save(long slot, bool includeGlobals = true)
        {
            var host = StrandRunner.EnsureHost();
            var tree = (SceneTree)Godot.Engine.GetMainLoop();
            var root = new List<KeyValuePair<string, JsonValue>>
            {
                P("format", JsonValue.FromString(Format)),
                P("savedAt", JsonValue.FromString(DateTime.UtcNow.ToString("o"))),
                P("scene", JsonValue.FromString(tree.CurrentScene?.SceneFilePath ?? "")),
            };
            if (includeGlobals) root.Add(P("globals", Write(host.Variables.Snapshot(VariableScope.Global))));
            var objects = new List<KeyValuePair<string, JsonValue>>();
            foreach (var state in AllStates())
            {
                var node = state.Subject;
                string key = state.Key;
                if (node == null || key.Length == 0) continue;
                var entry = new List<KeyValuePair<string, JsonValue>>();
                if (state.LocalVariables) entry.Add(P("locals", Write(host.Variables.Snapshot(VariableScope.Local, node))));
                if (state.TransformState)
                {
                    switch (node)
                    {
                        case Node3D n3:
                            entry.Add(P("position", Vector(n3.GlobalPosition.X, n3.GlobalPosition.Y, n3.GlobalPosition.Z)));
                            var r = n3.GlobalRotationDegrees;
                            entry.Add(P("rotation", Vector(r.X, r.Y, r.Z)));
                            entry.Add(P("scale", Vector(n3.Scale.X, n3.Scale.Y, n3.Scale.Z)));
                            break;
                        case Node2D n2:
                            entry.Add(P("position", Vector(n2.GlobalPosition.X, n2.GlobalPosition.Y, 0)));
                            entry.Add(P("rotation", Vector(0, 0, n2.GlobalRotationDegrees)));
                            entry.Add(P("scale", Vector(n2.Scale.X, n2.Scale.Y, 1)));
                            break;
                        case Control ui:
                            entry.Add(P("position", Vector(ui.GlobalPosition.X, ui.GlobalPosition.Y, 0)));
                            entry.Add(P("rotation", Vector(0, 0, ui.RotationDegrees)));
                            entry.Add(P("scale", Vector(ui.Scale.X, ui.Scale.Y, 1)));
                            break;
                    }
                }
                if (state.ActiveState) entry.Add(P("active", JsonValue.FromBool(Activity.IsActive(node))));
                foreach (var part in objectParts)
                {
                    JsonValue? data = null;
                    try { data = part.Value.Write(node); }
                    catch (Exception e) { GD.PushError($"[Strand] Save part {part.Key}: {e}"); }
                    if (data != null) entry.Add(P(part.Key, data));
                }
                objects.Add(P(key, JsonValue.FromObject(entry)));
            }
            root.Add(P("objects", JsonValue.FromObject(objects)));
            var modules = new List<KeyValuePair<string, JsonValue>>();
            foreach (var part in globalParts)
            {
                JsonValue? data = null;
                try { data = part.Value.Write(); }
                catch (Exception e) { GD.PushError($"[Strand] Save part {part.Key}: {e}"); }
                if (data != null) modules.Add(P(part.Key, data));
            }
            if (modules.Count > 0) root.Add(P("modules", JsonValue.FromObject(modules)));

            DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(Folder));
            using var file = FileAccess.Open(PathOf(slot), FileAccess.ModeFlags.Write)
                ?? throw new StrandException(ErrorCodes.InvalidValue, $"Save game: {PathOf(slot)} could not be written ({FileAccess.GetOpenError()})");
            file.StoreString(JsonValue.FromObject(root).ToString());
        }

        /// <summary>Applies a save file to the scene. Returns false when the slot has no save.</summary>
        public static bool Load(long slot)
        {
            if (!Exists(slot)) return false;
            var json = JsonValue.Parse(FileAccess.GetFileAsString(PathOf(slot)));
            if (json.GetString("format") != Format) throw new StrandException(ErrorCodes.InvalidValue, $"Slot {slot} is not a Strand save file");
            var host = StrandRunner.EnsureHost();
            if (json.TryGet("globals", out var globals)) Read(host, globals, VariableScope.Global, null);
            if (json.TryGet("objects", out var objects))
            {
                var states = new Dictionary<string, StrandSaveState>();
                foreach (var state in AllStates())
                {
                    string key = state.Key;
                    if (key.Length > 0) states[key] = state;
                }
                foreach (var entry in objects.Properties)
                {
                    if (!states.TryGetValue(entry.Key, out var state) || !(state.Subject is Node node)) continue;
                    var data = entry.Value;
                    if (data.TryGet("locals", out var locals)) Read(host, locals, VariableScope.Local, node);
                    var position = V3(data, "position");
                    var rotation = V3(data, "rotation");
                    var scale = V3(data, "scale");
                    switch (node)
                    {
                        case Node3D n3:
                            if (position is Vector3 p3) n3.GlobalPosition = p3;
                            if (rotation is Vector3 r3) n3.GlobalRotationDegrees = r3;
                            if (scale is Vector3 s3) n3.Scale = s3;
                            break;
                        case Node2D n2:
                            if (position is Vector3 p2) n2.GlobalPosition = new Vector2(p2.X, p2.Y);
                            if (rotation is Vector3 r2) n2.GlobalRotationDegrees = r2.Z;
                            if (scale is Vector3 s2) n2.Scale = new Vector2(s2.X, s2.Y);
                            break;
                        case Control ui:
                            if (position is Vector3 pu) ui.GlobalPosition = new Vector2(pu.X, pu.Y);
                            if (rotation is Vector3 ru) ui.RotationDegrees = ru.Z;
                            if (scale is Vector3 su) ui.Scale = new Vector2(su.X, su.Y);
                            break;
                    }
                    if (data.TryGet("active", out var a) && a.Kind == JsonKind.Bool) Activity.SetActive(node, a.AsBool);
                    foreach (var part in objectParts)
                    {
                        if (!data.TryGet(part.Key, out var partData)) continue;
                        try { part.Value.Read(node, partData); }
                        catch (Exception e) { GD.PushError($"[Strand] Save part {part.Key}: {e}"); }
                    }
                }
            }
            if (json.TryGet("modules", out var saved))
                foreach (var part in globalParts)
                {
                    if (!saved.TryGet(part.Key, out var partData)) continue;
                    try { part.Value.Read(partData); }
                    catch (Exception e) { GD.PushError($"[Strand] Save part {part.Key}: {e}"); }
                }
            return true;
        }

        /// <summary>Every Save State in the scene tree, active or not.</summary>
        public static List<StrandSaveState> AllStates()
        {
            var list = new List<StrandSaveState>();
            if (Godot.Engine.GetMainLoop() is SceneTree tree)
                foreach (var node in tree.GetNodesInGroup(StrandSaveState.Group))
                    if (node is StrandSaveState state) list.Add(state);
            return list;
        }

        static Vector3? V3(JsonValue data, string key)
        {
            if (!data.TryGet(key, out var v) || v.Items.Count != 3) return null;
            return new Vector3((float)v.Items[0].AsNumber, (float)v.Items[1].AsNumber, (float)v.Items[2].AsNumber);
        }

        static void Read(Host host, JsonValue values, VariableScope scope, object? owner)
        {
            foreach (var pair in values.Properties)
            {
                var value = ToValue(pair.Value);
                if (value.Kind == ValueKind.Null) continue;
                if (host.Variables.TryGet(scope, pair.Key, out var current, owner) && current.TypeName != value.TypeName)
                    host.Variables.Remove(scope, pair.Key, owner);
                host.Variables.Set(scope, pair.Key, value, owner);
            }
        }

        static JsonValue Write(Dictionary<string, Value> values)
        {
            var props = new List<KeyValuePair<string, JsonValue>>();
            foreach (var pair in values)
            {
                var json = ToJson(pair.Value);
                if (json != null) props.Add(P(pair.Key, json));
            }
            return JsonValue.FromObject(props);
        }

        static JsonValue? ToJson(Value v) => v.Kind switch
        {
            ValueKind.Number => JsonValue.FromNumber(v.AsNumber),
            ValueKind.Text => JsonValue.FromString(v.AsText),
            ValueKind.Bool => JsonValue.FromBool(v.AsBool),
            ValueKind.Vector => Vector(v.AsVector),
            _ => null, // references and lists are not saved in v0
        };

        static Value ToValue(JsonValue j)
        {
            switch (j.Kind)
            {
                case JsonKind.Number: return Value.FromNumber(j.AsNumber);
                case JsonKind.String: return Value.FromText(j.AsString);
                case JsonKind.Bool: return Value.FromBool(j.AsBool);
                case JsonKind.Array:
                    var c = new double[j.Items.Count];
                    for (int i = 0; i < c.Length; i++) c[i] = j.Items[i].Kind == JsonKind.Number ? j.Items[i].AsNumber : 0;
                    return Value.FromVector(c);
                default: return Value.Null;
            }
        }

        static JsonValue Vector(params double[] c) => Vector((IReadOnlyList<double>)c);

        static JsonValue Vector(IReadOnlyList<double> c)
        {
            var items = new List<JsonValue>();
            foreach (var d in c) items.Add(JsonValue.FromNumber(Math.Round(d, 5)));
            return JsonValue.FromArray(items);
        }

        static KeyValuePair<string, JsonValue> P(string k, JsonValue v) => new KeyValuePair<string, JsonValue>(k, v);
    }
}
