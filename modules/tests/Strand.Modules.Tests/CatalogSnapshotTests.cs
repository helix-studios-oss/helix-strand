using System;
using System.Collections.Generic;
using System.IO;
using Strand.Catalog;
using Strand.Json;
using Strand.Modules.Behavior;
using Strand.Modules.Dialogue;
using Strand.Modules.Inventory;
using Strand.Modules.Quests;
using Xunit;

namespace Strand.Modules.Tests;

/// <summary>
/// Each module keeps a catalog snapshot (modules/&lt;id&gt;/&lt;id&gt;.catalog.json) for docs, the MCP
/// server and engines that read catalogs. Run with STRAND_UPDATE_SNAPSHOTS=1 to rewrite them.
/// </summary>
public class CatalogSnapshotTests
{
    public static IEnumerable<object[]> Modules() => new[]
    {
        new object[] { "inventory" },
        new object[] { "quest" },
        new object[] { "dialogue" },
        new object[] { "behavior" },
        new object[] { "character" },
        new object[] { "traversal" },
        new object[] { "stats" },
        new object[] { "shooter" },
        new object[] { "melee" },
        new object[] { "camera" },
        new object[] { "locomotion" },
        new object[] { "interaction" },
        new object[] { "ragdoll" },
        new object[] { "freeflow" },
        new object[] { "mounts" },
        new object[] { "destruction" },
        new object[] { "perception" },
    };

    internal static NodeCatalog AddModule(string id, NodeCatalog catalog) => id switch
    {
        "inventory" => InventoryNodes.AddTo(catalog),
        "quest" => QuestNodes.AddTo(catalog),
        "dialogue" => DialogueNodes.AddTo(catalog),
        "behavior" => BehaviorNodes.AddTo(catalog),
        "character" => Strand.Modules.Character.CharacterNodes.AddTo(catalog),
        "traversal" => Strand.Modules.Traversal.TraversalNodes.AddTo(catalog),
        "stats" => Strand.Modules.Stats.StatsNodes.AddTo(catalog),
        "shooter" => Strand.Modules.Shooter.ShooterNodes.AddTo(catalog),
        "melee" => Strand.Modules.Melee.MeleeNodes.AddTo(catalog),
        "camera" => Strand.Modules.Camera.CameraNodes.AddTo(catalog),
        "locomotion" => Strand.Modules.Locomotion.LocomotionNodes.AddTo(catalog),
        "interaction" => Strand.Modules.Interaction.InteractionNodes.AddTo(catalog),
        "ragdoll" => Strand.Modules.Ragdoll.RagdollNodes.AddTo(catalog),
        "freeflow" => Strand.Modules.Freeflow.FreeflowNodes.AddTo(catalog),
        "mounts" => Strand.Modules.Mounts.MountsNodes.AddTo(catalog),
        "destruction" => Strand.Modules.Destruction.DestructionNodes.AddTo(catalog),
        "perception" => Strand.Modules.Perception.PerceptionNodes.AddTo(catalog),
        _ => throw new ArgumentException(id),
    };

    [Theory]
    [MemberData(nameof(Modules))]
    public void Snapshot_matches_the_nodes(string id)
    {
        string root = RepoRoot();
        string version = JsonValue.Parse(File.ReadAllText(Path.Combine(root, "modules", id, "unity", "package.json"))).GetString("version") ?? "?";
        var nodes = CatalogJson.Export(AddModule(id, new NodeCatalog()));
        var snapshot = JsonValue.FromObject(new[]
        {
            new KeyValuePair<string, JsonValue>("format", JsonValue.FromString("strand.catalog/0")),
            new KeyValuePair<string, JsonValue>("package", JsonValue.FromString("com.helixstudios.strand." + id)),
            new KeyValuePair<string, JsonValue>("version", JsonValue.FromString(version)),
            new KeyValuePair<string, JsonValue>("nodes", nodes["nodes"]!),
        });
        var options = new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
        string text = System.Text.Json.Nodes.JsonNode.Parse(snapshot.ToString())!.ToJsonString(options).Replace("\r\n", "\n") + "\n";
        string path = Path.Combine(root, "modules", id, id + ".catalog.json");
        if (Environment.GetEnvironmentVariable("STRAND_UPDATE_SNAPSHOTS") == "1") File.WriteAllText(path, text);
        Assert.True(File.Exists(path), $"{path} is missing. Run the tests with STRAND_UPDATE_SNAPSHOTS=1.");
        Assert.True(File.ReadAllText(path).Replace("\r\n", "\n") == text,
            $"{id}.catalog.json is out of date. Run the tests with STRAND_UPDATE_SNAPSHOTS=1 and commit the result.");
    }

    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "modules", "Strand.Modules.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Run the tests inside the Strand repository.");
    }
}
