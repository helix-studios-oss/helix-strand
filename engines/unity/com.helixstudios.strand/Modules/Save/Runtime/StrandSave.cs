#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Strand.Json;
using Strand.Runtime;
using Strand.Unity;
using Strand.Values;
using UnityEngine;

namespace Strand.Modules.Save
{
    /// <summary>Writes and reads save files: global variables plus every Save State in the open scenes.</summary>
    public static class StrandSaveSystem
    {
        public const string Format = "strand.save/0";

        /// <summary>The folder of the save files.</summary>
        public static string Folder => Path.Combine(Application.persistentDataPath, "Strand", "Saves");

        public static string PathOf(long slot) => Path.Combine(Folder, $"slot-{slot}.json");

        // ---- parts that modules add to save files

        sealed class ObjectPart
        {
            public Func<GameObject, JsonValue?> Write = null!;
            public Action<GameObject, JsonValue> Read = null!;
        }

        sealed class GlobalPart
        {
            public Func<JsonValue?> Write = null!;
            public Action<JsonValue> Read = null!;
        }

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, ObjectPart> objectParts = new Dictionary<string, ObjectPart>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, GlobalPart> globalParts = new Dictionary<string, GlobalPart>();

        /// <summary>
        /// Adds a part to the entry of every Save State object: <paramref name="write"/> returns its data
        /// (or null when the object has nothing to keep), <paramref name="read"/> applies it on load. The
        /// Inventory module saves bags this way. Registering a key again replaces it.
        /// </summary>
        public static void RegisterObjectPart(string key, Func<GameObject, JsonValue?> write, Action<GameObject, JsonValue> read) =>
            objectParts[key] = new ObjectPart { Write = write, Read = read };

        /// <summary>Adds a part to the whole save file (under "modules"), such as the quest journal.</summary>
        public static void RegisterGlobalPart(string key, Func<JsonValue?> write, Action<JsonValue> read) =>
            globalParts[key] = new GlobalPart { Write = write, Read = read };

        public static bool Exists(long slot) => File.Exists(PathOf(slot));

        public static void Delete(long slot)
        {
            if (Exists(slot)) File.Delete(PathOf(slot));
        }

        public static void Save(long slot, bool includeGlobals = true)
        {
            var host = StrandRunner.EnsureHost();
            var root = new List<KeyValuePair<string, JsonValue>>
            {
                P("format", JsonValue.FromString(Format)),
                P("savedAt", JsonValue.FromString(DateTime.UtcNow.ToString("o"))),
                P("scene", JsonValue.FromString(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name)),
            };
            if (includeGlobals) root.Add(P("globals", Write(host.Variables.Snapshot(VariableScope.Global))));
            var objects = new List<KeyValuePair<string, JsonValue>>();
            foreach (var state in AllStates())
            {
                if (string.IsNullOrEmpty(state.Id)) continue;
                var entry = new List<KeyValuePair<string, JsonValue>>();
                if (state.LocalVariables) entry.Add(P("locals", Write(host.Variables.Snapshot(VariableScope.Local, state.gameObject))));
                if (state.TransformState)
                {
                    var t = state.transform;
                    entry.Add(P("position", Vector(t.position.x, t.position.y, t.position.z)));
                    entry.Add(P("rotation", Vector(t.eulerAngles.x, t.eulerAngles.y, t.eulerAngles.z)));
                    entry.Add(P("scale", Vector(t.localScale.x, t.localScale.y, t.localScale.z)));
                }
                if (state.ActiveState) entry.Add(P("active", JsonValue.FromBool(state.gameObject.activeSelf)));
                foreach (var part in objectParts)
                {
                    JsonValue? data = null;
                    try { data = part.Value.Write(state.gameObject); }
                    catch (Exception e) { Debug.LogException(e, state); }
                    if (data != null) entry.Add(P(part.Key, data));
                }
                objects.Add(P(state.Id, JsonValue.FromObject(entry)));
            }
            root.Add(P("objects", JsonValue.FromObject(objects)));
            var modules = new List<KeyValuePair<string, JsonValue>>();
            foreach (var part in globalParts)
            {
                JsonValue? data = null;
                try { data = part.Value.Write(); }
                catch (Exception e) { Debug.LogException(e); }
                if (data != null) modules.Add(P(part.Key, data));
            }
            if (modules.Count > 0) root.Add(P("modules", JsonValue.FromObject(modules)));
            Directory.CreateDirectory(Folder);
            File.WriteAllText(PathOf(slot), JsonValue.FromObject(root).ToString());
        }

        /// <summary>Applies a save file to the open scenes. Returns false when the slot has no save.</summary>
        public static bool Load(long slot)
        {
            if (!Exists(slot)) return false;
            var json = JsonValue.Parse(File.ReadAllText(PathOf(slot)));
            if (json.GetString("format") != Format) throw new StrandException(ErrorCodes.InvalidValue, $"Slot {slot} is not a Strand save file");
            var host = StrandRunner.EnsureHost();
            if (json.TryGet("globals", out var globals)) Read(host, globals, VariableScope.Global, null);
            if (json.TryGet("objects", out var objects))
            {
                var states = new Dictionary<string, StrandSaveState>();
                foreach (var state in AllStates())
                    if (!string.IsNullOrEmpty(state.Id)) states[state.Id] = state;
                foreach (var entry in objects.Properties)
                {
                    if (!states.TryGetValue(entry.Key, out var state)) continue;
                    var data = entry.Value;
                    if (data.TryGet("locals", out var locals)) Read(host, locals, VariableScope.Local, state.gameObject);
                    if (data.TryGet("position", out var p) && p.Items.Count == 3)
                        state.transform.position = new Vector3((float)p.Items[0].AsNumber, (float)p.Items[1].AsNumber, (float)p.Items[2].AsNumber);
                    if (data.TryGet("rotation", out var r) && r.Items.Count == 3)
                        state.transform.eulerAngles = new Vector3((float)r.Items[0].AsNumber, (float)r.Items[1].AsNumber, (float)r.Items[2].AsNumber);
                    if (data.TryGet("scale", out var sc) && sc.Items.Count == 3)
                        state.transform.localScale = new Vector3((float)sc.Items[0].AsNumber, (float)sc.Items[1].AsNumber, (float)sc.Items[2].AsNumber);
                    if (data.TryGet("active", out var a) && a.Kind == JsonKind.Bool) state.gameObject.SetActive(a.AsBool);
                    foreach (var part in objectParts)
                    {
                        if (!data.TryGet(part.Key, out var partData)) continue;
                        try { part.Value.Read(state.gameObject, partData); }
                        catch (Exception e) { Debug.LogException(e, state); }
                    }
                }
            }
            if (json.TryGet("modules", out var saved))
                foreach (var part in globalParts)
                {
                    if (!saved.TryGet(part.Key, out var partData)) continue;
                    try { part.Value.Read(partData); }
                    catch (Exception e) { Debug.LogException(e); }
                }
            // Moved objects reach physics now, so a Character Controller does not undo the move.
            Physics.SyncTransforms();
            return true;
        }

        /// <summary>Every Save State in the loaded scenes, active or not.</summary>
        public static List<StrandSaveState> AllStates()
        {
            var list = new List<StrandSaveState>();
            foreach (var state in Resources.FindObjectsOfTypeAll<StrandSaveState>())
                if (state.gameObject.scene.IsValid() && state.gameObject.scene.isLoaded) list.Add(state);
            return list;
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
