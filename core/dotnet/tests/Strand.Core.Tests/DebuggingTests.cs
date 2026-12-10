using System.Collections.Generic;
using System.Linq;
using Strand.Diagnostics;
using Strand.Runtime;
using Strand.Values;
using Xunit;

namespace Strand.Tests
{
    /// <summary>Breakpoints, per-Event tracing, Condition checks and error locations (for debuggers).</summary>
    public class DebuggingTests
    {
        const string Counter = """
            {"format":"strand.event/0","id":"counter","name":"Counter",
             "triggers":[{"type":"core.event.on-command@1","params":{"command":"go"}}],
             "instructions":[
               {"type":"core.variables.set@1","params":{"name":"n","value":1}},
               {"type":"core.control.if@1","params":{
                 "conditions":[{"type":"core.compare.number@1","params":{"a":{"signal":"core.variables.get@1","params":{"name":"n"}},"op":"ge","b":5}},
                               {"type":"core.logic.is-true@1","negate":true,"params":{"value":false}}],
                 "then":[{"type":"core.debug.log@1","params":{"text":"big"}}]}},
               {"type":"core.variables.set@1","params":{"name":"n","value":2}},
               {"type":"core.debug.log@1","params":{"text":"done"}}]}
            """;

        static (Host Host, EventInstance Event) Load(string json)
        {
            var host = new Host();
            return (host, host.Load(json));
        }

        [Fact]
        public void BreakpointHoldsTheRunBeforeTheNodeUntilResumed()
        {
            var (host, ev) = Load(Counter);
            var held = new List<string>();
            host.BreakHandler = (run, path, node) => { held.Add(path); return path == "instructions/2"; };
            ev.SendCommand("go");

            var run = Assert.Single(ev.ActiveRuns);
            Assert.Equal("instructions/2", run.HeldAt);
            Assert.Equal(1, host.Variables.Get(VariableScope.Global, "n").AsNumber); // node 2 did not start
            host.Tick(0.1);
            host.Tick(0.1);
            Assert.Equal("instructions/2", run.HeldAt); // stays held while ticking

            run.Resume();
            Assert.Null(run.HeldAt);
            host.Tick(0.1);
            Assert.False(run.IsActive);
            Assert.Equal(RunStatus.Completed, run.Status);
            Assert.Equal(2, host.Variables.Get(VariableScope.Global, "n").AsNumber);
            // The held node was not asked about twice; the nodes after it were.
            Assert.Equal(new[] { "instructions/0", "instructions/1", "instructions/2", "instructions/3" }, held);
        }

        [Fact]
        public void StepByStepWithABreakHandler()
        {
            var (host, ev) = Load(Counter);
            host.BreakHandler = (run, path, node) => true; // stop before every Instruction
            ev.SendCommand("go");
            var run = ev.ActiveRuns[0];
            var visited = new List<string>();
            while (run.IsActive)
            {
                visited.Add(run.HeldAt!);
                run.Resume();
                host.Tick(0.1);
            }
            Assert.Equal(new[] { "instructions/0", "instructions/1", "instructions/2", "instructions/3" }, visited);
        }

        [Fact]
        public void CancelingAHeldRunEndsIt()
        {
            var (host, ev) = Load(Counter);
            host.BreakHandler = (run, path, node) => path == "instructions/1";
            ev.SendCommand("go");
            var run = ev.ActiveRuns[0];
            ev.Stop();
            Assert.False(run.IsActive);
            Assert.Equal(RunStatus.Canceled, run.Status);
            Assert.Null(run.HeldAt);
        }

        [Fact]
        public void OnlyWatchedEventsAreTracedWhenTraceAllIsOff()
        {
            var host = new Host { TraceAllEvents = false };
            var trace = new List<TraceEvent>();
            host.Tracer = trace.Add;
            var watched = host.Load(Counter.Replace("\"counter\"", "\"a\""));
            var other = host.Load(Counter.Replace("\"counter\"", "\"b\""));
            watched.Traced = true;
            host.SendCommand("go");
            Assert.NotEmpty(trace);
            Assert.All(trace, e => Assert.Same(watched, e.Event));
        }

        [Fact]
        public void ConditionChecksAreTracedWithTheirPaths()
        {
            var (host, ev) = Load(Counter);
            var trace = new List<TraceEvent>();
            host.Tracer = trace.Add;
            host.SendCommand("go");
            Assert.DoesNotContain(trace, e => e.Kind == TraceKind.Check); // off by default

            trace.Clear();
            host.TraceConditions = true;
            host.SendCommand("go");
            var checks = trace.Where(e => e.Kind == TraceKind.Check).ToList();
            // All stops at the first false Condition.
            var check = Assert.Single(checks);
            Assert.Equal("instructions/1/conditions/0", check.Path);
            Assert.Equal("core.compare.number@1", check.Type);
            Assert.False(check.Ok);
            Assert.Equal("check", check.Name);

            trace.Clear();
            host.Variables.Set(VariableScope.Global, "n", Value.FromNumber(9));
            var big = host.Load(Counter.Replace("\"value\":1}", "\"value\":7}"));
            big.SendCommand("go");
            checks = trace.Where(e => e.Kind == TraceKind.Check && e.Event == big).ToList();
            Assert.Equal(new[] { "instructions/1/conditions/0", "instructions/1/conditions/1" }, checks.Select(c => c.Path));
            Assert.All(checks, c => Assert.True(c.Ok)); // the second one is negated
        }

        [Fact]
        public void ErrorsKnowWhereTheyHappened()
        {
            var (host, ev) = Load("""
                {"format":"strand.event/0","id":"e","name":"E","triggers":[{"type":"core.lifecycle.on-start@1"}],
                 "instructions":[{"type":"core.debug.log@1","params":{"text":"before"}},
                   {"type":"core.control.if@1","params":{"conditions":[],"then":[
                     {"type":"core.variables.set@1","params":{"name":"x","value":{"signal":"core.variables.get@1","params":{"name":"missing"}}}}]}}]}
                """);
            Run? ended = null, failed = null;
            host.Tracer = e => { if (e.Kind == TraceKind.RunEnd) ended = e.Event.ActiveRuns.FirstOrDefault(r => r.Id == e.Run); };
            host.RunFailed += run => failed = run;
            host.Unload(ev);
            ev = host.Load(ev.Document);
            Assert.NotNull(ended);
            Assert.Same(ended, failed);
            Assert.Equal("undefined-variable", failed!.Reason);
            Assert.Equal(RunStatus.Error, ended!.Status);
            Assert.Equal("instructions/1/then/0", ended.ErrorAt);
            Assert.Contains("missing", ended.ErrorMessage);
        }

        [Fact]
        public void PathsOfNestedNodes()
        {
            var (_, ev) = Load(Counter);
            var compiled = ev.Compiled;
            var ifNode = compiled.Instructions[1];
            Assert.Equal("instructions/1", compiled.PathOf(ifNode));
            Assert.Equal("triggers/0", compiled.PathOf(compiled.Triggers[0]));
        }
    }
}
