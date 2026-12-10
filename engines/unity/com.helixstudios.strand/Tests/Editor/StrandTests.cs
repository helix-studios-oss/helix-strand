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
            foreach (var json in new[] { StrandDemoDocuments.Welcome, StrandDemoDocuments.Spin, StrandDemoDocuments.PickUp, StrandDemoDocuments.OpenDoor })
            {
                var problems = Validator.Validate(EventDocument.Parse(json), StrandCatalog.Current);
                Assert.IsEmpty(problems, string.Join("\n", problems));
            }
        }

        [Test]
        public void UnityNodesAreInTheCatalog()
        {
            Assert.IsTrue(StrandCatalog.Current.TryGet(UnityNodes.OnKeyDown, NodeKind.Trigger, out _));
            Assert.IsTrue(StrandCatalog.Current.TryGet("unity.transform.move-by@1", NodeKind.Instruction, out _));
        }

        [Test]
        public void EmptyDocumentIsValid()
        {
            Assert.IsEmpty(Validator.Validate(EventDocument.Parse(StrandEvent.EmptyDocument), StrandCatalog.Current));
        }
    }
}
