using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Strand.Catalog;
using Strand.Json;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Stage.Modules
{
    /// <summary>
    /// The <c>save</c> module for Stage: save and load slots with global variables and the objects
    /// that have <c>save</c> in the scene file. Same node ids, parameters and file format
    /// (strand.save/0) as in Unity and Godot.
    /// </summary>
    public sealed class SaveModule : IStageModule
    {
        public const string OnLoaded = "save.game.on-load@1";

        public void AddNodes(NodeCatalog catalog)
        {
            catalog.Add(NodeDescriptor.Instruction("save.game.save@1", "Save game", () => SaveGame.Shared, Slot(), Bool("globals", true))
                .WithDescription("Writes global variables and every object that has save settings to a slot.")
                .WithIcon("save").WithSummary("Save the game[ to slot {slot}]"));
            catalog.Add(NodeDescriptor.Instruction("save.game.load@1", "Load game", () => LoadGame.Shared, Slot())
                .WithDescription("Restores a slot into the scene. Finishes with ok = false when the slot is empty, so an Else can handle it.")
                .WithIcon("folder-open").WithSummary("Load the game[ from slot {slot}]"));
            catalog.Add(NodeDescriptor.Instruction("save.game.delete@1", "Delete save", () => DeleteGame.Shared, Slot())
                .WithDescription("Deletes the save file of a slot.")
                .WithIcon("trash-2").WithSummary("Delete the save[ in slot {slot}]"));
            catalog.Add(NodeDescriptor.ForCondition("save.game.exists@1", "Save exists", c => SaveFiles.Of(c).Exists(c.Integer("slot")), Slot())
                .WithDescription("True when the slot has a save file. Use it to show or hide a Continue button.")
                .WithIcon("database").WithSummary("A save exists[ in slot {slot}]"));
            catalog.Add(NodeDescriptor.Trigger(OnLoaded, "On game loaded")
                .WithDescription("Fires after a Load game Instruction restores a save, so Events can refresh what they show.")
                .WithIcon("archive-restore").WithSummary("After the game loads"));
        }

        public void SetUp(StageWorld world) => world.Host.Service(_ => new SaveFiles(world));

        static ParamDescriptor Slot() => Integer("slot", 1).WithDescription("Save slot number, for several save files.");

        sealed class SaveGame : Instruction
        {
            public static readonly SaveGame Shared = new SaveGame();

            protected override Step Enter(InstructionContext ctx)
            {
                SaveFiles.Of(ctx).Save(ctx.Integer("slot"), ctx.Bool("globals"));
                return Step.Next;
            }
        }

        sealed class LoadGame : Instruction
        {
            public static readonly LoadGame Shared = new LoadGame();

            protected override Step Enter(InstructionContext ctx)
            {
                if (!SaveFiles.Of(ctx).Load(ctx.Integer("slot"))) return Step.Fail;
                ctx.Event.Host.FireAll(OnLoaded, null, _ => RunArgs.Empty);
                return Step.Next;
            }
        }

        sealed class DeleteGame : Instruction
        {
            public static readonly DeleteGame Shared = new DeleteGame();

            protected override Step Enter(InstructionContext ctx)
            {
                SaveFiles.Of(ctx).Delete(ctx.Integer("slot"));
                return Step.Next;
            }
        }
    }

    /// <summary>
    /// Writes and reads save files (slot-N.json in <see cref="StageWorld.SaveFolder"/>): global
    /// variables plus the objects with save settings, keyed by their save id or path.
    /// </summary>
    public sealed class SaveFiles
    {
        public const string Format = "strand.save/0";

        sealed class ObjectPart
        {
            public Func<StageObject, JsonValue?> Write = null!;
            public Action<StageObject, JsonValue> Read = null!;
        }

        sealed class GlobalPart
        {
            public Func<JsonValue?> Write = null!;
            public Action<JsonValue> Read = null!;
        }

        readonly StageWorld world;
        readonly Dictionary<string, ObjectPart> objectParts = new Dictionary<string, ObjectPart>();
        readonly Dictionary<string, GlobalPart> globalParts = new Dictionary<string, GlobalPart>();

        internal SaveFiles(StageWorld world) { this.world = world; }

        public static SaveFiles Of(NodeContext ctx) => ctx.Event.Host.Service(_ => new SaveFiles(StageWorld.Of(ctx)));

        public static SaveFiles Of(StageWorld world) => world.Host.Service(_ => new SaveFiles(world));

        /// <summary>Adds a part to the entry of every saved object. Registering a key again replaces it.</summary>
        public void RegisterObjectPart(string key, Func<StageObject, JsonValue?> write, Action<StageObject, JsonValue> read) =>
            objectParts[key] = new ObjectPart { Write = write, Read = read };

        /// <summary>Adds a part to the whole save file (under "modules"), such as a quest journal.</summary>
        public void RegisterGlobalPart(string key, Func<JsonValue?> write, Action<JsonValue> read) =>
            globalParts[key] = new GlobalPart { Write = write, Read = read };

        public string PathOf(long slot) => Path.Combine(world.SaveFolder, $"slot-{slot}.json");

        public bool Exists(long slot) => File.Exists(PathOf(slot));

        public void Delete(long slot)
        {
            if (Exists(slot)) File.Delete(PathOf(slot));
        }

        /// <summary>The key of an object in save files, or null when it is not saved.</summary>
        public static string? KeyOf(StageObject obj) =>
            obj.Save == null ? null : obj.Save.Id.Length > 0 ? obj.Save.Id : obj.Path;

        public void Save(long slot, bool includeGlobals = true)
        {
            var host = world.Host;
            var root = new List<KeyValuePair<string, JsonValue>>
            {
                P("format", JsonValue.FromString(Format)),
                P("savedAt", JsonValue.FromString(DateTime.UtcNow.ToString("o"))),
                P("scene", JsonValue.FromString(world.ScenePath != null ? Path.GetFileName(world.ScenePath) : world.Scene?.Name ?? "")),
            };
            if (includeGlobals) root.Add(P("globals", Write(host.Variables.Snapshot(VariableScope.Global))));
            var objects = new List<KeyValuePair<string, JsonValue>>();
            var seen = new HashSet<string>();
            foreach (var obj in world.AllObjects())
            {
                string? key = KeyOf(obj);
                if (key == null || obj.IsDestroyed || !seen.Add(key)) continue;
                var save = obj.Save!;
                var entry = new List<KeyValuePair<string, JsonValue>>();
                if (save.Locals) entry.Add(P("locals", Write(host.Variables.Snapshot(VariableScope.Local, obj))));
                if (save.Transform)
                {
                    var p = obj.WorldPosition;
                    var s = obj.Scale;
                    entry.Add(P("position", Vector(p.X, p.Y, 0)));
                    entry.Add(P("rotation", Vector(0, 0, obj.WorldRotation)));
                    entry.Add(P("scale", Vector(s.X, s.Y, 1)));
                }
                if (save.Active) entry.Add(P("active", JsonValue.FromBool(obj.ActiveSelf)));
                foreach (var part in objectParts)
                {
                    JsonValue? data = null;
                    try { data = part.Value.Write(obj); }
                    catch (Exception e) { world.Log("error", $"Save part {part.Key}: {e.Message}"); }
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
                catch (Exception e) { world.Log("error", $"Save part {part.Key}: {e.Message}"); }
                if (data != null) modules.Add(P(part.Key, data));
            }
            if (modules.Count > 0) root.Add(P("modules", JsonValue.FromObject(modules)));
            try
            {
                Directory.CreateDirectory(world.SaveFolder);
                File.WriteAllText(PathOf(slot), JsonValue.FromObject(root).ToString());
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                throw new StrandException(ErrorCodes.InvalidValue, $"Save game: {PathOf(slot)} could not be written ({e.Message})");
            }
        }

        /// <summary>Applies a save file to the scene. Returns false when the slot has no save.</summary>
        public bool Load(long slot)
        {
            if (!Exists(slot)) return false;
            var json = JsonValue.Parse(File.ReadAllText(PathOf(slot)));
            if (json.GetString("format") != Format) throw new StrandException(ErrorCodes.InvalidValue, $"Slot {slot} is not a Strand save file");
            var host = world.Host;
            if (json.TryGet("globals", out var globals)) Read(globals, VariableScope.Global, null);
            if (json.TryGet("objects", out var objects))
            {
                var byKey = new Dictionary<string, StageObject>();
                foreach (var obj in world.AllObjects())
                {
                    string? key = KeyOf(obj);
                    if (key != null && !obj.IsDestroyed && !byKey.ContainsKey(key)) byKey[key] = obj;
                }
                foreach (var entry in objects.Properties)
                {
                    if (!byKey.TryGetValue(entry.Key, out var obj)) continue;
                    var data = entry.Value;
                    if (data.TryGet("locals", out var locals)) Read(locals, VariableScope.Local, obj);
                    if (V3(data, "position") is Vector3 p) obj.WorldPosition = new Vector2(p.X, p.Y);
                    if (V3(data, "rotation") is Vector3 r) obj.WorldRotation = r.Z;
                    if (V3(data, "scale") is Vector3 s) obj.Scale = new Vector2(s.X, s.Y);
                    if (data.TryGet("active", out var a) && a.Kind == JsonKind.Bool) obj.SetActive(a.AsBool);
                    foreach (var part in objectParts)
                    {
                        if (!data.TryGet(part.Key, out var partData)) continue;
                        try { part.Value.Read(obj, partData); }
                        catch (Exception e) { world.Log("error", $"Save part {part.Key}: {e.Message}"); }
                    }
                }
            }
            if (json.TryGet("modules", out var saved))
                foreach (var part in globalParts)
                {
                    if (!saved.TryGet(part.Key, out var partData)) continue;
                    try { part.Value.Read(partData); }
                    catch (Exception e) { world.Log("error", $"Save part {part.Key}: {e.Message}"); }
                }
            return true;
        }

        static Vector3? V3(JsonValue data, string key)
        {
            if (!data.TryGet(key, out var v) || v.Kind != JsonKind.Array || v.Items.Count != 3) return null;
            foreach (var item in v.Items)
                if (item.Kind != JsonKind.Number) return null;
            return new Vector3((float)v.Items[0].AsNumber, (float)v.Items[1].AsNumber, (float)v.Items[2].AsNumber);
        }

        void Read(JsonValue values, VariableScope scope, object? owner)
        {
            var host = world.Host;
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
