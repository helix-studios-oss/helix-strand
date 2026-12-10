#nullable enable
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Strand.Catalog;
using Strand.Conformance;
using Strand.Documents;
using Strand.Unity.Editing;

namespace Strand.Unity.Tests
{
    /// <summary>Runs the Strand conformance suite inside Unity (Window > General > Test Runner > EditMode).</summary>
    public class ConformanceSuite
    {
        static string CasesDir()
        {
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(ConformanceSuite).Assembly);
            return Path.Combine(info != null ? info.resolvedPath : "Packages/com.helixstudios.strand", "Tests", "Conformance~", "cases");
        }

        static IEnumerable<string> Cases()
        {
            var dir = CasesDir();
            if (!Directory.Exists(dir)) yield break;
            foreach (var file in ConformanceRunner.FindCases(dir)) yield return file.Substring(dir.Length + 1).Replace('\\', '/');
        }

        [TestCaseSource(nameof(Cases))]
        public void Case(string file)
        {
            var result = ConformanceRunner.RunFile(Path.Combine(CasesDir(), file), NodeCatalog.CreateCore());
            Assert.IsTrue(result.Passed, string.Join("\n", result.Failures));
        }
    }

    public class UnityCatalogTests
    {
        [Test]
        public void DemoDocumentsAreValid()
        {
            foreach (var demo in StrandDemos.All)
                foreach (var (obj, json) in demo.Events)
                {
                    var problems = Validator.Validate(EventDocument.Parse(json), StrandCatalog.Current);
                    Assert.IsEmpty(problems, demo.Id + " / " + obj + ":\n" + string.Join("\n", problems));
                }
        }

        [Test]
        public void EveryNodeHasAGuidePage()
        {
            foreach (var language in new[] { "en", "es" })
            {
                var book = GuideLibrary.Get(language);
                Assert.IsEmpty(book.Problems, string.Join("\n", book.Problems));
                foreach (var node in StrandCatalog.Current.All)
                {
                    var page = book.Node(node.Id);
                    Assert.IsNotNull(page, $"{node.Id} has no guide entry ({language})");
                    Assert.IsNotEmpty(page!.Use, $"{node.Id} says nowhere when to use it ({language})");
                }
            }
        }

        [Test]
        public void GuideExamplesAreValid()
        {
            foreach (var language in new[] { "en", "es" })
            {
                var book = GuideLibrary.Get(language);
                var examples = new List<(string Where, GuideExample Example)>();
                foreach (var node in book.Nodes.Values) foreach (var e in node.Examples) examples.Add((node.Id, e));
                foreach (var topic in book.Topics.Values) foreach (var e in topic.Examples) examples.Add(("topic:" + topic.Id, e));
                foreach (var (where, example) in examples)
                {
                    if (example.Event == null) continue;
                    var doc = new JObject();
                    doc.Set("format", "strand.event/0");
                    doc.Set("id", "guide-example");
                    foreach (var key in example.Event.Keys) doc.Set(key, example.Event.Get(key));
                    var problems = Validator.Validate(EventDocument.Parse(JsonModel.Write(doc)), StrandCatalog.Current);
                    Assert.IsEmpty(problems, $"{where} \"{example.Title}\" ({language}):\n" + string.Join("\n", problems));
                }
            }
        }

        [Test]
        public void UnityNodesAreInTheCatalog()
        {
            Assert.IsTrue(StrandCatalog.Current.TryGet(UnityNodes.OnKeyDown, NodeKind.Trigger, out _));
            Assert.IsTrue(StrandCatalog.Current.TryGet("unity.transform.move-by@1", NodeKind.Instruction, out _));
        }

        [Test]
        public void ModuleNodesAreInTheCatalog()
        {
            Assert.IsTrue(StrandCatalog.Current.TryGet("tween.transform.move-to@1", NodeKind.Instruction, out _));
            Assert.IsTrue(StrandCatalog.Current.TryGet("audio.sound.play@1", NodeKind.Instruction, out _));
            Assert.IsTrue(StrandCatalog.Current.TryGet("input.button.on-press@1", NodeKind.Trigger, out _));
            Assert.IsTrue(StrandCatalog.Current.TryGet("save.game.save@1", NodeKind.Instruction, out _));
        }

        [Test]
        public void EveryNodeHasAnIconAndSummary()
        {
            foreach (var node in StrandCatalog.Current.All)
            {
                Assert.IsFalse(string.IsNullOrEmpty(node.Icon), node.Id + " has no icon");
                Assert.IsFalse(string.IsNullOrEmpty(node.Summary), node.Id + " has no summary");
            }
        }

        [Test]
        public void ComponentsAndAssetsHaveTheirOwnScriptFile()
        {
            // Unity can only serialize a MonoBehaviour or ScriptableObject whose file has the class's name.
            var scripts = new System.Collections.Generic.HashSet<System.Type>();
            foreach (var script in UnityEditor.MonoImporter.GetAllRuntimeMonoScripts())
            {
                var type = script.GetClass();
                if (type != null) scripts.Add(type);
            }
            foreach (var type in UnityEditor.TypeCache.GetTypesDerivedFrom<UnityEngine.Object>())
            {
                if (type.Namespace == null || !type.Namespace.StartsWith("Strand", System.StringComparison.Ordinal) || type.IsAbstract) continue;
                if (!typeof(UnityEngine.MonoBehaviour).IsAssignableFrom(type) && !typeof(UnityEngine.ScriptableObject).IsAssignableFrom(type)) continue;
                if (typeof(UnityEditor.Editor).IsAssignableFrom(type) || typeof(UnityEditor.EditorWindow).IsAssignableFrom(type)) continue;
                Assert.IsTrue(scripts.Contains(type), type.FullName + " must be in a file named " + type.Name + ".cs");
            }
        }

        [Test]
        public void EmptyDocumentIsValid()
        {
            Assert.IsEmpty(Validator.Validate(EventDocument.Parse(StrandEvent.EmptyDocument), StrandCatalog.Current));
        }
    }
}
