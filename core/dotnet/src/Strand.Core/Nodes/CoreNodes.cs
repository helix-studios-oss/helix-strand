using System;
using System.Linq;
using System.Text;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Nodes
{
    /// <summary>The <c>core</c> catalog of spec v0 (spec/nodes/core-v0.md).</summary>
    public static class CoreNodes
    {
        const double Epsilon = 1e-9;
        static readonly string[] Clocks = { "game", "real" };
        static readonly string[] Scopes = { "global", "local" };

        public static NodeCatalog AddTo(NodeCatalog catalog)
        {
            // Triggers
            catalog.Add(NodeDescriptor.Trigger(CoreIds.OnStart, "On start")
                .WithDescription("Fires once, the first time the Event is enabled."));
            catalog.Add(NodeDescriptor.Trigger(CoreIds.OnTick, "On tick")
                .WithDescription("Fires at the end of every tick."));
            catalog.Add(NodeDescriptor.Trigger(CoreIds.OnCommand, "On command", String("command", null))
                .WithDescription("Fires when the Host delivers a command with this name."));
            catalog.Add(NodeDescriptor.Trigger(CoreIds.OnChange, "On variable change", Enum("scope", "global", Scopes), String("name", null))
                .WithDescription("Fires at the next tick after a variable gets a different value. The run gets the parameters 'value' and 'previous'. A local variable only fires the Events of its own object."));

            // Control flow. Stateless instructions share one instance.
            var ifNode = new If();
            var elseIfNode = new ElseIf();
            var elseNode = new Else();
            var whileNode = new While();
            catalog.Add(NodeDescriptor.Instruction("core.control.if@1", "If", () => ifNode, Conditions("conditions"), Instructions("then"))
                .WithDescription("Runs 'then' when the Conditions pass. Finishes with ok = false otherwise."));
            catalog.Add(NodeDescriptor.Instruction("core.control.else-if@1", "Else if", () => elseIfNode, Conditions("conditions"), Instructions("then"))
                .WithDescription("Skipped when the previous result is ok; otherwise behaves like If."));
            catalog.Add(NodeDescriptor.Instruction("core.control.else@1", "Else", () => elseNode, Instructions("then"))
                .WithDescription("Runs 'then' when the previous result is not ok."));
            catalog.Add(NodeDescriptor.Instruction("core.control.while@1", "While", () => whileNode, Conditions("conditions"), Instructions("body"))
                .WithDescription("Repeats 'body' while the Conditions pass."));
            catalog.Add(NodeDescriptor.Instruction("core.control.repeat@1", "Repeat", () => new Repeat(), Integer("count"), Instructions("body"))
                .WithDescription("Runs 'body' count times."));
            AddJump(catalog, "exit", "Exit", Jump.Exit, "Ends the current list.");
            AddJump(catalog, "restart", "Restart", Jump.Restart, "Goes back to the first Instruction of the current list.");
            AddJump(catalog, "break", "Break", Jump.Break, "Ends the nearest loop.");
            AddJump(catalog, "continue", "Continue", Jump.Continue, "Starts the next iteration of the nearest loop.");
            AddJump(catalog, "stop", "Stop", Jump.Stop, "Ends the whole run.");

            // Waiting
            var waitUntil = new WaitUntil();
            var waitWhile = new WaitWhile();
            catalog.Add(NodeDescriptor.Instruction("core.control.wait-seconds@1", "Wait seconds", () => new WaitSeconds(), Number("seconds"), Enum("clock", "game", Clocks))
                .WithDescription("Waits a number of seconds of game or real time."));
            catalog.Add(NodeDescriptor.Instruction("core.control.wait-frames@1", "Wait frames", () => new WaitFrames(), Integer("frames", 1))
                .WithDescription("Waits a number of ticks."));
            catalog.Add(NodeDescriptor.Instruction("core.control.wait-until@1", "Wait until", () => waitUntil, Conditions("conditions"))
                .WithDescription("Waits until the Conditions pass."));
            catalog.Add(NodeDescriptor.Instruction("core.control.wait-while@1", "Wait while", () => waitWhile, Conditions("conditions"))
                .WithDescription("Waits while the Conditions pass."));

            // Data and debug
            var setVariable = new SetVariable();
            var log = new Log();
            catalog.Add(NodeDescriptor.Instruction("core.variables.set@1", "Set variable", () => setVariable,
                    Enum("scope", "global", Scopes), String("name", null), Any("value", Json.JsonValue.Null))
                .WithDescription("Assigns a variable. The first assignment fixes its type."));
            catalog.Add(NodeDescriptor.Instruction("core.debug.log@1", "Log", () => log,
                    Any("text", Json.JsonValue.FromString("")), Enum("level", "info", "info", "warning", "error"))
                .WithDescription("Writes a message to the trace."));

            // Conditions
            catalog.Add(NodeDescriptor.ForCondition("core.logic.true@1", "True", _ => true));
            catalog.Add(NodeDescriptor.ForCondition("core.logic.false@1", "False", _ => false));
            catalog.Add(NodeDescriptor.ForCondition("core.logic.is-true@1", "Is true", c => c.Bool("value"), Bool("value")));
            catalog.Add(NodeDescriptor.ForCondition("core.logic.all@1", "All", c => c.Check("conditions"), Conditions("conditions"))
                .WithDescription("True when every Condition passes (empty: true)."));
            catalog.Add(NodeDescriptor.ForCondition("core.logic.any@1", "Any", c => c.CheckAny("conditions"), Conditions("conditions"))
                .WithDescription("True when at least one Condition passes (empty: false)."));
            catalog.Add(NodeDescriptor.ForCondition("core.compare.number@1", "Compare numbers", CompareNumbers,
                Number("a"), Enum("op", "eq", "eq", "ne", "lt", "le", "gt", "ge"), Number("b")));
            catalog.Add(NodeDescriptor.ForCondition("core.compare.text@1", "Compare text", CompareText,
                String("a"), Enum("op", "eq", "eq", "ne", "contains"), String("b")));

            // Signals
            catalog.Add(NodeDescriptor.ForSignal("core.variables.get@1", "Variable", ParamType.Any,
                c => c.Host.Variables.Get(Variables.ParseScope(c.Enum("scope")), c.Text("name"), c.Event.LocalScope),
                Enum("scope", "global", Scopes), String("name", null)));
            catalog.Add(NodeDescriptor.ForSignal("core.math.add@1", "Add", ParamType.Number, c => Value.FromNumber(c.Number("a") + c.Number("b")), Number("a"), Number("b")));
            catalog.Add(NodeDescriptor.ForSignal("core.math.subtract@1", "Subtract", ParamType.Number, c => Value.FromNumber(c.Number("a") - c.Number("b")), Number("a"), Number("b")));
            catalog.Add(NodeDescriptor.ForSignal("core.math.multiply@1", "Multiply", ParamType.Number, c => Value.FromNumber(c.Number("a") * c.Number("b")), Number("a"), Number("b")));
            catalog.Add(NodeDescriptor.ForSignal("core.text.concat@1", "Join text", ParamType.String, Concat, ParamDescriptor.Values("parts")));
            catalog.Add(NodeDescriptor.ForSignal("core.args.param@1", "Run parameter", ParamType.Any,
                c => c.Args.Params.TryGetValue(c.Text("name"), out var v) ? v : Value.Null, String("name", null)));
            catalog.Add(NodeDescriptor.ForSignal("core.time.now@1", "Time", ParamType.Number, c => Value.FromNumber(c.Now(c.Enum("clock"))), Enum("clock", "game", Clocks)));
            catalog.Add(NodeDescriptor.ForSignal("core.time.frame@1", "Frame", ParamType.Number, c => Value.FromNumber(c.Host.Frame)));
            Present(catalog);
            DataNodes.AddTo(catalog);
            return catalog;
        }

        // Presentation: icon (Lucide name) and sentence summary for each node.
        // Summary syntax is described in spec/catalog.md: {param} is a value,
        // [ ... ] is shown only when a param inside it is not at its default.
        static readonly string[,] Presentation =
        {
            { CoreIds.OnStart, "play", "On start" },
            { CoreIds.OnTick, "refresh-cw", "On every tick" },
            { CoreIds.OnCommand, "terminal", "On command {command}" },
            { CoreIds.OnChange, "radio", "When {name}[ ({scope})] changes" },
            { "core.control.if@1", "split", "If {conditions}" },
            { "core.control.else-if@1", "git-branch", "Else if {conditions}" },
            { "core.control.else@1", "corner-down-right", "Else" },
            { "core.control.while@1", "repeat", "While {conditions}" },
            { "core.control.repeat@1", "repeat-2", "Repeat {count} times" },
            { "core.control.exit@1", "undo-2", "Exit this list[ if {conditions}]" },
            { "core.control.restart@1", "rotate-ccw", "Restart this list[ if {conditions}]" },
            { "core.control.break@1", "log-out", "Break the loop[ if {conditions}]" },
            { "core.control.continue@1", "skip-forward", "Next iteration[ if {conditions}]" },
            { "core.control.stop@1", "octagon-x", "Stop the run[ if {conditions}]" },
            { "core.control.wait-seconds@1", "timer", "Wait {seconds} seconds[ of {clock} time]" },
            { "core.control.wait-frames@1", "hourglass", "Wait {frames} frames" },
            { "core.control.wait-until@1", "hourglass", "Wait until {conditions}" },
            { "core.control.wait-while@1", "hourglass", "Wait while {conditions}" },
            { "core.variables.set@1", "pencil", "Set {name}[ ({scope})] to {value}" },
            { "core.debug.log@1", "message-square-text", "Log {text}[ as {level}]" },
            { "core.logic.true@1", "check", "Always true" },
            { "core.logic.false@1", "x", "Always false" },
            { "core.logic.is-true@1", "toggle-right", "{value} is true" },
            { "core.logic.all@1", "list-checks", "All of {conditions}" },
            { "core.logic.any@1", "list-checks", "Any of {conditions}" },
            { "core.compare.number@1", "scale", "{a} {op} {b}" },
            { "core.compare.text@1", "text", "{a} {op} {b}" },
            { "core.variables.get@1", "variable", "{name}[ ({scope})]" },
            { "core.math.add@1", "plus", "{a} + {b}" },
            { "core.math.subtract@1", "minus", "{a} − {b}" },
            { "core.math.multiply@1", "x", "{a} × {b}" },
            { "core.text.concat@1", "text", "Join {parts}" },
            { "core.args.param@1", "at-sign", "Run parameter {name}" },
            { "core.time.now@1", "clock", "Time[ ({clock})]" },
            { "core.time.frame@1", "film", "Frame number" },
        };

        static readonly string[,] OperatorLabels =
        {
            { "eq", "=" }, { "ne", "≠" }, { "lt", "<" }, { "le", "≤" }, { "gt", ">" }, { "ge", "≥" }, { "contains", "contains" },
        };

        static void Present(NodeCatalog catalog)
        {
            for (int i = 0; i < Presentation.GetLength(0); i++)
            {
                if (!catalog.TryGet(Presentation[i, 0], out var d)) throw new InvalidOperationException("Unknown node " + Presentation[i, 0]);
                d.WithIcon(Presentation[i, 1]).WithSummary(Presentation[i, 2]);
            }
            foreach (var id in new[] { "core.compare.number@1", "core.compare.text@1" })
            {
                catalog.TryGet(id, out var d);
                var op = d.Param("op")!;
                for (int i = 0; i < OperatorLabels.GetLength(0); i++)
                    if (op.EnumValues.Contains(OperatorLabels[i, 0])) op.WithOptionLabel(OperatorLabels[i, 0], OperatorLabels[i, 1]);
                op.WithLabel("Operator");
                d.Param("a")!.WithLabel("Left");
                d.Param("b")!.WithLabel("Right");
            }
            catalog.TryGet("core.variables.set@1", out var set);
            set.Param("name")!.WithHint("variable-name");
            catalog.TryGet("core.variables.get@1", out var get);
            get.Param("name")!.WithHint("variable-name");
            catalog.TryGet(CoreIds.OnChange, out var change);
            change.Param("name")!.WithHint("variable-name");
            catalog.TryGet(CoreIds.OnCommand, out var command);
            command.Param("command")!.WithHint("command-name");
        }

        static void AddJump(NodeCatalog catalog, string name, string title, Jump jump, string description)
        {
            var node = new ConditionalJump(jump);
            catalog.Add(NodeDescriptor.Instruction($"core.control.{name}@1", title, () => node, Conditions("conditions"))
                .WithDescription(description + " Only when the Conditions pass (empty: always)."));
        }

        static bool CompareNumbers(NodeContext c)
        {
            double a = c.Number("a"), b = c.Number("b");
            return c.Enum("op") switch
            {
                "eq" => a == b,
                "ne" => a != b,
                "lt" => a < b,
                "le" => a <= b,
                "gt" => a > b,
                _ => a >= b,
            };
        }

        static bool CompareText(NodeContext c)
        {
            string a = c.Text("a"), b = c.Text("b");
            return c.Enum("op") switch
            {
                "eq" => string.Equals(a, b, StringComparison.Ordinal),
                "ne" => !string.Equals(a, b, StringComparison.Ordinal),
                _ => a.IndexOf(b, StringComparison.Ordinal) >= 0,
            };
        }

        static Value Concat(NodeContext c)
        {
            var parts = c.Values("parts");
            if (parts.Count == 0) return Value.EmptyText;
            var sb = new StringBuilder();
            foreach (var part in parts) sb.Append(part.ToText());
            return Value.FromText(sb.ToString());
        }

        sealed class If : Instruction
        {
            protected override Step Enter(InstructionContext ctx) => ctx.Check("conditions") ? Step.Push("then") : Step.Fail;
        }

        sealed class ElseIf : Instruction
        {
            protected override Step Enter(InstructionContext ctx)
            {
                if (ctx.Prev.Ok) return Step.Next;
                return ctx.Check("conditions") ? Step.Push("then") : Step.Fail;
            }
        }

        sealed class Else : Instruction
        {
            protected override Step Enter(InstructionContext ctx) => ctx.Prev.Ok ? Step.Next : Step.Push("then");
        }

        sealed class While : Instruction
        {
            protected override Step Enter(InstructionContext ctx) => ctx.Check("conditions") ? Step.Push("body") : Step.Next;

            protected override Step ChildEnded(InstructionContext ctx, ListOutcome outcome)
            {
                if (outcome == ListOutcome.Break) return Step.Next;
                if (outcome == ListOutcome.Stop) return Step.JumpTo(Jump.Stop);
                return Enter(ctx);
            }
        }

        sealed class Repeat : Instruction
        {
            long left;

            protected override Step Enter(InstructionContext ctx)
            {
                left = ctx.Integer("count");
                return Next();
            }

            protected override Step ChildEnded(InstructionContext ctx, ListOutcome outcome)
            {
                if (outcome == ListOutcome.Break) return Step.Next;
                if (outcome == ListOutcome.Stop) return Step.JumpTo(Jump.Stop);
                return Next();
            }

            Step Next()
            {
                if (left <= 0) return Step.Next;
                left--;
                return Step.Push("body");
            }
        }

        sealed class ConditionalJump : Instruction
        {
            readonly Jump jump;
            public ConditionalJump(Jump jump) { this.jump = jump; }
            protected override Step Enter(InstructionContext ctx) => ctx.Check("conditions") ? Step.JumpTo(jump) : Step.Next;
        }

        sealed class WaitSeconds : Instruction
        {
            double seconds;
            double start;
            string clock = "game";

            protected override Step Enter(InstructionContext ctx)
            {
                seconds = ctx.Number("seconds");
                clock = ctx.Enum("clock");
                start = ctx.Now(clock);
                return seconds <= 0 ? Step.Next : Step.Running;
            }

            protected override Step Tick(InstructionContext ctx) =>
                ctx.Now(clock) - start >= seconds - Epsilon ? Step.Next : Step.Running;
        }

        sealed class WaitFrames : Instruction
        {
            long frames;
            long start;

            protected override Step Enter(InstructionContext ctx)
            {
                frames = ctx.Integer("frames");
                start = ctx.Host.Frame;
                return frames <= 0 ? Step.Next : Step.Running;
            }

            protected override Step Tick(InstructionContext ctx) => ctx.Host.Frame - start >= frames ? Step.Next : Step.Running;
        }

        sealed class WaitUntil : Instruction
        {
            protected override Step Enter(InstructionContext ctx) => ctx.Check("conditions") ? Step.Next : Step.Running;
            protected override Step Tick(InstructionContext ctx) => Enter(ctx);
        }

        sealed class WaitWhile : Instruction
        {
            protected override Step Enter(InstructionContext ctx) => ctx.Check("conditions") ? Step.Running : Step.Next;
            protected override Step Tick(InstructionContext ctx) => Enter(ctx);
        }

        sealed class SetVariable : Instruction
        {
            protected override Step Enter(InstructionContext ctx)
            {
                // Object references are pinned, so the variable keeps naming the object it named now.
                var value = ctx.Host.Pin(ctx.Event, ctx.Args, ctx.Any("value"));
                ctx.Host.Variables.Set(Variables.ParseScope(ctx.Enum("scope")), ctx.Text("name"), value, ctx.Event.LocalScope);
                return Step.Next;
            }
        }

        sealed class Log : Instruction
        {
            protected override Step Enter(InstructionContext ctx)
            {
                if (ctx.Host.Tracer != null || ctx.Host.LogHandler != null) ctx.Log(ctx.Any("text").ToText(), ctx.Enum("level"));
                return Step.Next;
            }
        }
    }
}
