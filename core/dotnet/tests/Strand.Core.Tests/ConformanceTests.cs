using System.Collections.Generic;
using System.IO;
using System.Linq;
using Strand.Conformance;
using Xunit;

namespace Strand.Tests
{
    public class ConformanceTests
    {
        public static IEnumerable<object[]> Cases()
        {
            var root = CasesDir();
            return ConformanceRunner.FindCases(root).Select(f => new object[] { Path.GetRelativePath(root, f) });
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public void Case(string file)
        {
            var result = ConformanceRunner.RunFile(Path.Combine(CasesDir(), file));
            Assert.True(result.Passed, string.Join("\n", result.Failures));
        }

        static string CasesDir()
        {
            var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "conformance", "cases"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return Path.Combine(dir!.FullName, "conformance", "cases");
        }
    }
}
