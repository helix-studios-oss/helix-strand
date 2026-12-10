using System.Collections.Generic;
using Strand.Catalog;
using Strand.Json;
using Strand.Runtime;
using Strand.Values;
using Xunit;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Tests
{
    public class NumberTextTests
    {
        [Theory]
        [InlineData(0.0, "0")]
        [InlineData(1.0, "1")]
        [InlineData(-2.5, "-2.5")]
        [InlineData(0.1, "0.1")]
        [InlineData(123456789.0, "123456789")]
        [InlineData(1e21, "1e+21")]
        [InlineData(1e20, "100000000000000000000")]
        [InlineData(1.5e-7, "1.5e-7")]
        [InlineData(0.000001, "0.000001")]
        [InlineData(5e-324, "5e-324")]
        [InlineData(1.7976931348623157e308, "1.7976931348623157e+308")]
        [InlineData(0.30000000000000004, "0.30000000000000004")]
        [InlineData(double.NaN, "NaN")]
        [InlineData(double.NegativeInfinity, "-Infinity")]
        public void FormatsLikeEcmaScript(double value, string expected) => Assert.Equal(expected, NumberText.Format(value));
    }

    public class JsonTests
    {
        [Fact]
        public void ParsesAndWrites()
        {
            var json = JsonValue.Parse("{ \"a\": [1, 2.5, true, null], \"b\": \"x\\n\\u00e9\" }");
            Assert.Equal("{\"a\":[1,2.5,true,null],\"b\":\"x\\né\"}", json.ToString());
        }

        [Theory]
        [InlineData("{")]
        [InlineData("[1,]")]
        [InlineData("01")]
        [InlineData("{\"a\" 1}")]
        [InlineData("\"unterminated")]
        public void RejectsInvalidJson(string text) => Assert.Throws<JsonParseException>(() => JsonValue.Parse(text));
    }

    public class ExtensibilityTests
    {
        sealed class Countdown : Instruction
        {
            long left;

            protected internal override Step Enter(InstructionContext ctx)
            {
                left = ctx.Integer("from");
                return Tick(ctx);
            }

            protected internal override Step Tick(InstructionContext ctx)
            {
                ctx.Log(left.ToString());
                return left-- > 0 ? Step.Running : Step.Next;
            }
        }

        [Fact]
        public void CustomNodesPlugIntoTheCatalog()
        {
            var catalog = NodeCatalog.CreateCore()
                .Add(NodeDescriptor.Instruction("game.test.countdown@1", "Countdown", () => new Countdown(), Integer("from", 3)))
                .Add(NodeDescriptor.ForSignal("game.test.double@1", "Double", ParamType.Number, c => Value.FromNumber(c.Number("x") * 2), Number("x")));
            var logs = new List<string>();
            var host = new Host(catalog) { LogHandler = (_, text, _) => logs.Add(text) };
            host.Load(@"{ ""format"": ""strand.event/0"", ""id"": ""t"",
                ""triggers"": [ { ""type"": ""core.lifecycle.on-start@1"" } ],
                ""instructions"": [
                  { ""type"": ""game.test.countdown@1"", ""params"": { ""from"": 2 } },
                  { ""type"": ""core.debug.log@1"", ""params"": { ""text"": { ""signal"": ""game.test.double@1"", ""params"": { ""x"": 21 } } } }
                ] }");
            for (int i = 0; i < 3; i++) host.Tick(0.1);
            Assert.Equal(new[] { "2", "1", "0", "42" }, logs);
        }

        [Fact]
        public void InvalidDocumentsAreNotLoaded()
        {
            var host = new Host();
            var e = Assert.Throws<ValidationException>(() => host.Load(@"{ ""format"": ""strand.event/0"", ""id"": ""t"", ""triggers"": [],
                ""instructions"": [ { ""type"": ""core.control.wait-seconds@1"", ""params"": { ""seconds"": ""2"" } } ] }"));
            Assert.Equal("instructions/0/seconds", Assert.Single(e.Problems).Path);
            Assert.Empty(host.Events);
        }

        [Fact]
        public void NodeExceptionsEndOnlyTheirRun()
        {
            var catalog = NodeCatalog.CreateCore()
                .Add(NodeDescriptor.Instruction("game.test.throw@1", "Throw", () => throw new System.InvalidOperationException("boom")));
            var host = new Host(catalog);
            System.Exception? reported = null;
            host.NodeException += (_, ex) => reported = ex;
            var ev = host.Load(@"{ ""format"": ""strand.event/0"", ""id"": ""t"", ""triggers"": [ { ""type"": ""core.event.on-command@1"", ""params"": { ""command"": ""go"" } } ],
                ""instructions"": [ { ""type"": ""game.test.throw@1"" } ] }");
            ev.SendCommand("go");
            Assert.NotNull(reported);
            Assert.Empty(ev.ActiveRuns);
        }
    }
}
