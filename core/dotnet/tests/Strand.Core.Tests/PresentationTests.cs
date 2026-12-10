using System.Collections.Generic;
using Strand.Catalog;
using Strand.Json;
using Xunit;

namespace Strand.Tests
{
    public class PresentationTests
    {
        [Fact]
        public void EveryCoreNodeHasIconAndSummary()
        {
            foreach (var d in NodeCatalog.CreateCore().All)
            {
                Assert.False(string.IsNullOrEmpty(d.Icon), d.Id + " has no icon");
                Assert.False(string.IsNullOrEmpty(d.Summary), d.Id + " has no summary");
                foreach (var name in SummaryTemplate.Params(d.Summary!))
                    Assert.True(d.IndexOf(name) >= 0, $"{d.Id} summary names unknown param '{name}'");
            }
        }

        [Fact]
        public void OptionalSegmentsShowOnlyWhenNotDefault()
        {
            var values = new Dictionary<string, string> { ["seconds"] = "2", ["clock"] = "game" };
            string Render() => SummaryTemplate.ToText("Wait {seconds} seconds[ of {clock} time]", n => values[n], n => n != "clock" || values[n] == "game");
            Assert.Equal("Wait 2 seconds", Render());
            values["clock"] = "real";
            Assert.Equal("Wait 2 seconds of real time", Render());
        }

        [Fact]
        public void PartsMarkValues()
        {
            var parts = SummaryTemplate.Render("{a} {op} {b}", n => n.ToUpperInvariant(), _ => true);
            Assert.Equal(5, parts.Count);
            Assert.True(parts[0].IsValue);
            Assert.Equal("a", parts[0].Param);
            Assert.False(parts[1].IsValue);
            Assert.Equal("OP", parts[2].Text);
        }

        [Fact]
        public void EscapesAndErrors()
        {
            Assert.Equal("{x} [y]", SummaryTemplate.ToText("{{x}} [[y]]", n => n, _ => true));
            Assert.Throws<System.FormatException>(() => SummaryTemplate.Render("a [b [c]]", n => n, _ => true));
            Assert.Throws<System.FormatException>(() => SummaryTemplate.Render("a {b", n => n, _ => true));
            Assert.Throws<System.FormatException>(() => SummaryTemplate.Render("a ]", n => n, _ => true));
        }

        [Fact]
        public void OperatorLabelsAreExported()
        {
            NodeCatalog.CreateCore().TryGet("core.compare.number@1", out var d);
            Assert.Equal("≤", d.Param("op")!.OptionLabel("le"));
            var json = CatalogJson.Export(NodeCatalog.CreateCore()).ToString();
            Assert.Contains("\"optionLabels\"", json);
            Assert.Contains("\"icon\":\"split\"", json.Replace(" ", ""));
        }
    }
}
