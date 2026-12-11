using System.Collections.Generic;
using System.Linq;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using Xunit;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Tests
{
    /// <summary>What modules build on: object resolution, services, firing Triggers, nested nodes and PushOne.</summary>
    public class ModuleSupportTests
    {
        const string PickId = "test.menu.pick@1";
        const string OptionId = "test.menu.option@1";
        const string OnPingId = "test.ping.on-ping@1";

        /// <summary>Runs the first enabled option whose Conditions pass (a menu with a scripted player).</summary>
        sealed class Pick : Instruction
        {
            public static readonly List<string> Seen = new List<string>();

            protected internal override Step Enter(InstructionContext ctx)
            {
                Seen.Clear();
                int chosen = -1;
                for (int i = 0; i < ctx.ChildCount("options"); i++)
                {
                    var option = ctx.Child("options", i);
                    if (!option.Node.Enabled || option.Node.Descriptor.Id != OptionId || !option.Check("when")) continue;
                    Seen.Add(option.Text("text"));
                    if (chosen < 0 && option.Text("text") == ctx.Text("choose")) chosen = i;
                }
                return chosen < 0 ? Step.Fail : Step.PushOne("options", chosen);
            }
        }

        sealed class Option : Instruction
        {
            public static readonly Option Shared = new Option();
            protected internal override Step Enter(InstructionContext ctx) => Step.Push("then");
        }

        static NodeCatalog Catalog()
        {
            var catalog = NodeCatalog.CreateCore();
            catalog.Add(NodeDescriptor.Instruction(PickId, "Pick", () => new Pick(), Instructions("options"), String("choose", "")));
            catalog.Add(NodeDescriptor.Instruction(OptionId, "Option", () => Option.Shared, String("text", null), Conditions("when"), Instructions("then")));
            catalog.Add(NodeDescriptor.Trigger(OnPingId, "On ping", String("channel", ""), Object("from")));
            return catalog;
        }

        static string Log(string text) => $$$$"""{"type":"core.debug.log@1","params":{"text":"{{{{text}}}}"}}""";

        static string Menu(string choose) => $$$$"""
            {"format":"strand.event/0","id":"menu","name":"Menu",
             "triggers":[{"type":"core.event.on-command@1","params":{"command":"go"}}],
             "instructions":[
               {"type":"{{{{PickId}}}}","params":{"choose":"{{{{choose}}}}","options":[
                 {"type":"{{{{OptionId}}}}","params":{"text":"Buy","then":[{{{{Log("buy")}}}}]}},
                 {"type":"{{{{OptionId}}}}","params":{"text":"Secret","when":[{"type":"core.logic.false@1"}],"then":[{{{{Log("secret")}}}}]}},
                 {"type":"{{{{OptionId}}}}","enabled":false,"params":{"text":"Off","then":[{{{{Log("off")}}}}]}},
                 {"type":"{{{{OptionId}}}}","params":{"text":"Leave","then":[{{{{Log("leave")}}}},{"type":"core.control.exit@1"},{{{{Log("never")}}}}]}}
               ]}},
               {{{{Log("after")}}}}]}
            """;

        static List<string> RunMenu(string choose, List<string>? paths = null)
        {
            var host = new Host(Catalog());
            var logs = new List<string>();
            host.LogHandler = (run, text, level) => logs.Add(text);
            if (paths != null) host.Tracer = e => { if (e.Kind == Diagnostics.TraceKind.Enter) paths.Add(e.Path!); };
            host.Load(Menu(choose)).SendCommand("go");
            return logs;
        }

        [Fact]
        public void PushOneRunsOnlyTheChosenNode()
        {
            var paths = new List<string>();
            Assert.Equal(new[] { "buy", "after" }, RunMenu("Buy", paths));
            Assert.Equal(new[] { "Buy", "Leave" }, Pick.Seen); // hidden and disabled options are not offered
            Assert.Equal(new[] { "instructions/0", "instructions/0/options/0", "instructions/0/options/0/then/0", "instructions/1" }, paths);
        }

        [Fact]
        public void ExitInsideTheChosenNodeEndsOnlyItsList()
        {
            var paths = new List<string>();
            Assert.Equal(new[] { "leave", "after" }, RunMenu("Leave", paths));
            Assert.Contains("instructions/0/options/3", paths);
            Assert.DoesNotContain("instructions/0/options/0", paths);
        }

        [Fact]
        public void AFailedMenuGoesOn()
        {
            Assert.Equal(new[] { "after" }, RunMenu("Nobody"));
        }

        sealed class Nth : Instruction
        {
            protected internal override Step Enter(InstructionContext ctx) => Step.PushOne("items", (int)ctx.Integer("n"));
        }

        sealed class RestartOnce : Instruction
        {
            public static int Calls;
            protected internal override Step Enter(InstructionContext ctx)
            {
                ctx.Log("again " + ++Calls);
                return Calls == 1 ? Step.JumpTo(Jump.Restart) : Step.Next;
            }
        }

        [Fact]
        public void RestartInsideAOneNodeListRestartsThatNode()
        {
            var catalog = NodeCatalog.CreateCore();
            catalog.Add(NodeDescriptor.Instruction("test.list.nth@1", "Nth", () => new Nth(), Instructions("items"), Integer("n", 0)));
            catalog.Add(NodeDescriptor.Instruction("test.list.restart-once@1", "Restart once", () => new RestartOnce()));
            var host = new Host(catalog);
            var logs = new List<string>();
            host.LogHandler = (run, text, level) => logs.Add(text);
            RestartOnce.Calls = 0;
            host.Load($$$$"""
                {"format":"strand.event/0","id":"r","name":"R",
                 "triggers":[{"type":"core.event.on-command@1","params":{"command":"go"}}],
                 "instructions":[
                   {"type":"test.list.nth@1","params":{"n":1,"items":[
                     {{{{Log("first")}}}},
                     {"type":"test.list.restart-once@1"},
                     {{{{Log("third")}}}}]}},
                   {{{{Log("after")}}}}]}
                """).SendCommand("go");
            Assert.Equal(new[] { "again 1", "again 2", "after" }, logs);
        }

        [Fact]
        public void ServicesArePerHost()
        {
            var a = new Host();
            var b = new Host();
            var sa = a.Service(h => new List<string> { "a" });
            Assert.Same(sa, a.Service(h => new List<string> { "other" }));
            Assert.NotSame(sa, b.Service(h => new List<string> { "b" }));
            Assert.True(a.TryGetService<List<string>>(out var found));
            Assert.Same(sa, found);
            Assert.False(new Host().TryGetService<List<string>>(out _));
        }

        [Fact]
        public void ObjectsResolveToTheOwnerAndTargetWithoutAnEngine()
        {
            var host = new Host();
            var ev = host.Load("""{"format":"strand.event/0","id":"e","name":"E","triggers":[],"instructions":[]}""", owner: "Chest");
            Assert.Equal("Chest", host.ResolveObject(ev, RunArgs.Empty, null));
            Assert.Equal("Chest", host.ResolveObject(ev, RunArgs.Empty, new Reference("object", "self")));
            Assert.Equal("Hero", host.ResolveObject(ev, new RunArgs(null, "Hero", null), new Reference("object", "target")));
            Assert.Null(host.ResolveObject(ev, RunArgs.Empty, new Reference("object", "#0")));
            host.ObjectResolver = (e, args, r) => r?.Path == "#0" ? "Door" : null;
            Assert.Equal("Door", host.ResolveObject(ev, RunArgs.Empty, new Reference("object", "#0")));
        }

        [Fact]
        public void FireAllMatchesTriggersAndBuildsArgsPerEvent()
        {
            var host = new Host(Catalog());
            var logs = new List<string>();
            host.LogHandler = (run, text, level) => logs.Add(run.Event.Owner + ":" + text + ":" + run.Args.Target);
            string Listener(string channel) => $$$$"""
                {"format":"strand.event/0","id":"l","name":"L",
                 "triggers":[{"type":"{{{{OnPingId}}}}","params":{"channel":"{{{{channel}}}}"}}],
                 "instructions":[{"type":"core.debug.log@1","params":{"text":{"signal":"core.args.param@1","params":{"name":"word"} } }}]}
                """;
            host.Load(Listener("red"), owner: "A");
            host.Load(Listener("blue"), owner: "B");
            host.Load(Listener(""), owner: "C");
            var other = host.Load("""{"format":"strand.event/0","id":"x","name":"X","triggers":[],"instructions":[]}""", owner: "D");
            Assert.False(other.Listens(OnPingId));

            int fired = host.FireAll(OnPingId,
                (ev, trigger) => trigger.TryGetLiteral("channel", out var c) && (c.AsText == "" || c.AsText == "red"),
                ev => new RunArgs(null, "to-" + ev.Owner, new Dictionary<string, Value> { ["word"] = Value.FromText("hi") }));

            Assert.Equal(2, fired);
            Assert.Equal(new[] { "A:hi:to-A", "C:hi:to-C" }, logs);
        }

        [Fact]
        public void RunEndedIsRaisedForEveryRun()
        {
            var host = new Host();
            var ended = new List<RunStatus?>();
            host.RunEnded += run => ended.Add(run.Status);
            var ev = host.Load("""
                {"format":"strand.event/0","id":"w","name":"W",
                 "triggers":[{"type":"core.event.on-command@1","params":{"command":"go"}}],
                 "instructions":[{"type":"core.control.wait-seconds@1","params":{"seconds":1}}]}
                """);
            ev.SendCommand("go");
            Assert.Empty(ended);
            host.Tick(2);
            ev.SendCommand("go");
            ev.Stop();
            Assert.Equal(new RunStatus?[] { RunStatus.Completed, RunStatus.Canceled }, ended);
        }

        [Fact]
        public void TickedIsRaisedAfterTheOnTickTriggers()
        {
            var host = new Host();
            var order = new List<string>();
            host.LogHandler = (run, text, level) => order.Add(text);
            host.Ticked += dt => order.Add("ticked " + dt);
            host.Load("""
                {"format":"strand.event/0","id":"t","name":"T",
                 "triggers":[{"type":"core.lifecycle.on-tick@1"}],
                 "instructions":[{"type":"core.debug.log@1","params":{"text":"on-tick"}}]}
                """);
            host.Tick(0.5);
            Assert.Equal(new[] { "on-tick", "ticked 0.5" }, order);
        }

        [Fact]
        public void ChildOkIsTheOkOfTheListsLastNode()
        {
            var catalog = NodeCatalog.CreateCore();
            var seen = new List<bool>();
            catalog.Add(NodeDescriptor.Instruction("test.list.report@1", "Report", () => new Report(seen), Instructions("body")));
            var host = new Host(catalog);
            var ev = host.Load("""
                {"format":"strand.event/0","id":"c","name":"C",
                 "triggers":[{"type":"core.event.on-command@1","params":{"command":"go"}}],
                 "instructions":[
                   {"type":"test.list.report@1","params":{"body":[{"type":"core.control.if@1","params":{"conditions":[{"type":"core.logic.false@1"}]}}]}},
                   {"type":"test.list.report@1","params":{"body":[{"type":"core.control.if@1","params":{"conditions":[{"type":"core.logic.true@1"}]}}]}},
                   {"type":"test.list.report@1","params":{"body":[]}}]}
                """);
            ev.SendCommand("go");
            Assert.Equal(new[] { false, true, true }, seen);
        }

        sealed class Report : Instruction
        {
            readonly List<bool> seen;
            public Report(List<bool> seen) { this.seen = seen; }
            protected internal override Step Enter(InstructionContext ctx) => Step.Push("body");
            protected internal override Step ChildEnded(InstructionContext ctx, ListOutcome outcome)
            {
                seen.Add(ctx.ChildOk);
                return Propagate(outcome);
            }
        }

        [Fact]
        public void RequireObjectExplainsWhatIsMissing()
        {
            var catalog = NodeCatalog.CreateCore();
            catalog.Add(NodeDescriptor.Instruction("test.obj.need@1", "Need", () => new Need(), Object("who")));
            var host = new Host(catalog);
            var ev = host.Load("""
                {"format":"strand.event/0","id":"n","name":"N",
                 "triggers":[{"type":"core.event.on-command@1","params":{"command":"go"}}],
                 "instructions":[{"type":"test.obj.need@1","params":{"who":{"object":"target"}}}]}
                """);
            Run? last = null;
            host.RunEnded += r => last = r;
            ev.SendCommand("go");
            Assert.Equal(RunStatus.Error, last!.Status);
            Assert.Contains("this run has no Target object", last.ErrorMessage);
        }

        sealed class Need : Instruction
        {
            protected internal override Step Enter(InstructionContext ctx) { ctx.RequireObject("who"); return Step.Next; }
        }
    }
}
