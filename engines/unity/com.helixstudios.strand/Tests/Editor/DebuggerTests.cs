#nullable enable
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Strand.Runtime;

namespace Strand.Unity.Tests
{
    /// <summary>The debugger's recording, node marks, error text and breakpoints, on a Host of its own.</summary>
    public class DebuggerTests
    {
        const string Door = @"{""format"":""strand.event/0"",""id"":""door"",""name"":""Door"",
            ""triggers"":[{""type"":""core.event.on-command@1"",""params"":{""command"":""open""}}],
            ""instructions"":[
              {""type"":""core.control.if@1"",""params"":{
                ""conditions"":[{""type"":""core.compare.number@1"",""params"":{""a"":{""signal"":""core.variables.get@1"",""params"":{""name"":""keys""}},""op"":""ge"",""b"":1}}],
                ""then"":[{""type"":""core.debug.log@1"",""params"":{""text"":""open""}}]}},
              {""type"":""core.debug.log@1"",""breakpoint"":true,""params"":{""text"":""after""}}]}";

        Host host = null!;

        [SetUp]
        public void SetUp()
        {
            StrandDebugger.ResetStatics();
            host = new Host();
            host.Variables.Set(VariableScope.Global, "keys", Values.Value.FromNumber(0));
            StrandDebugger.Attach(host);
            StrandDebugger.RecordAll = true;
        }

        [TearDown]
        public void TearDown()
        {
            StrandDebugger.RecordAll = false;
            StrandDebugger.ResetStatics();
        }

        static List<StrandTraceEntry> Entries()
        {
            var list = new List<StrandTraceEntry>();
            StrandDebugger.CopyEntries(list);
            return list;
        }

        [Test]
        public void RecordsRunsResultsAndConditionChecks()
        {
            var ev = host.Load(Door);
            StrandDebugger.OnLoaded(ev);
            ev.SendCommand("open");

            var entries = Entries();
            Assert.That(entries.Select(e => e.Kind), Does.Contain(StrandTraceKind.RunStart));
            var check = entries.Single(e => e.Kind == StrandTraceKind.Check);
            Assert.AreEqual("instructions/0/conditions/0", check.Path);
            Assert.AreEqual(false, check.Ok);
            var record = StrandDebugger.RecordOf(ev)!;
            Assert.AreEqual(StrandMarkKind.CheckFalse, record.Marks["instructions/0/conditions/0"].Kind);
            Assert.AreEqual(StrandMarkKind.False, record.Marks["instructions/0"].Kind);
            Assert.AreEqual(1, record.Started);
            StringAssert.Contains("\"format\":\"strand.trace/0\"", StrandDebugger.ToJson());
        }

        [Test]
        public void HoldsAtDocumentBreakpointsAndContinues()
        {
            var ev = host.Load(Door);
            ev.SendCommand("open");
            Assert.AreEqual(1, StrandDebugger.Held.Count);
            Assert.AreEqual("instructions/1", StrandDebugger.Held[0].Path);
            Assert.IsTrue(Entries().Any(e => e.Kind == StrandTraceKind.Held));

            StrandDebugger.Continue();
            Assert.AreEqual(0, StrandDebugger.Held.Count);
            host.Tick(0.02);
            Assert.AreEqual(0, ev.ActiveRuns.Count);
            Assert.AreEqual(1, StrandDebugger.RecordOf(ev)!.Completed);
        }

        [Test]
        public void LiveBreakpointsAndStepping()
        {
            var ev = host.Load(Door);
            StrandDebugger.MuteDocumentBreakpoint(ev, "instructions/1", true);
            StrandDebugger.SetLiveBreakpoint(ev, "instructions/0", true);
            ev.SendCommand("open");
            Assert.AreEqual("instructions/0", StrandDebugger.Held.Single().Path);

            StrandDebugger.Step();
            host.Tick(0.02);
            // The If ran (its Condition failed) and the run stopped before the next step, which has a muted breakpoint.
            Assert.AreEqual("instructions/1", StrandDebugger.Held.Single().Path);
            StrandDebugger.StopHeld();
            Assert.AreEqual(1, StrandDebugger.RecordOf(ev)!.Canceled);
        }

        [Test]
        public void ErrorsSayWhereAndWhat()
        {
            var ev = host.Load(Door.Replace("\"keys\"", "\"missing\""));
            StrandDebugger.MuteDocumentBreakpoint(ev, "instructions/1", true);
            ev.SendCommand("open");
            var record = StrandDebugger.RecordOf(ev)!;
            Assert.AreEqual(1, record.Errors);
            Assert.AreEqual("instructions/0", record.LastErrorAt);
            StringAssert.StartsWith("Undefined variable", record.LastError);
            Assert.AreEqual(StrandMarkKind.Error, record.Marks["instructions/0"].Kind);
        }
    }
}
