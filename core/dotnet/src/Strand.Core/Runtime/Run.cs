using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Diagnostics;
using Strand.Values;

namespace Strand.Runtime
{
    /// <summary>
    /// One execution of an Event's instruction list: a stack of lists, each with a program counter
    /// and the previous result (execution §5). Driven by the Host; never uses threads or engine async.
    /// </summary>
    public sealed class Run
    {
        /// <summary>Node steps allowed in one synchronous stretch (execution §10).</summary>
        public const int Budget = 10000;

        enum Flow { Continue, Yield }

        sealed class Frame
        {
            public CompiledNode[] List = null!;
            public int Pc;
            public int Start;
            public int End;
            public Result Prev;
            public Instruction? Current;
            public CompiledNode? CurrentNode;
            public Frame? Parent;
            public string? ParamName;
            public string? RootPath;
            string? path;
            public readonly InstructionContext Ctx = new InstructionContext();

            public void Reset(CompiledNode[] list, Frame? parent, string? paramName, int start, int end)
            {
                List = list;
                Pc = start;
                Start = start;
                End = end;
                Prev = Result.Success;
                Current = null;
                CurrentNode = null;
                Parent = parent;
                ParamName = paramName;
                RootPath = null;
                path = null;
            }

            public string Path => path ??= Parent == null ? RootPath ?? "instructions" : Parent.CurrentPath + "/" + ParamName;
            public string CurrentPath => Path + "/" + Pc.ToString(System.Globalization.CultureInfo.InvariantCulture);

            public InstructionContext Bind(Run run)
            {
                Ctx.Bind(run, CurrentNode!);
                Ctx.Prev = Prev;
                Ctx.ChildOk = true;
                return Ctx;
            }
        }

        readonly List<Frame> stack = new List<Frame>();
        bool passBreak;
        readonly List<Frame> framePool = new List<Frame>();
        readonly List<NodeContext> evalPool = new List<NodeContext>();
        int evalDepth;
        int budget;
        List<Run>? branches;

        internal Run(EventInstance ev, int id, RunArgs args, long seq)
        {
            Event = ev;
            Host = ev.Host;
            Id = id;
            Args = args;
            Seq = seq;
            PushFrame(ev.Compiled.InstructionArray, null, null, 0, ev.Compiled.InstructionArray.Length);
        }

        /// <summary>A branch: a nested list, or one node of it, run on its own beside the run that started it.</summary>
        internal Run(EventInstance ev, int id, Run parent, CompiledNode[] list, int start, int end, string listPath, long seq)
        {
            Event = ev;
            Host = ev.Host;
            Id = id;
            Args = parent.Args;
            Seq = seq;
            Parent = parent;
            PushFrame(list, null, null, start, end);
            Top.RootPath = listPath;
            (parent.branches ??= new List<Run>()).Add(this);
        }

        /// <summary>For a branch: the run that started it. Null for a run a Trigger started.</summary>
        public Run? Parent { get; }

        /// <summary>
        /// The ok of the last node that finished in the outermost list (true for an empty list): how a
        /// finished branch tells the node that started it whether it worked.
        /// </summary>
        public bool Ok { get; private set; } = true;

        public EventInstance Event { get; }
        public Host Host { get; }
        /// <summary>The run number within its Event: 1, 2, 3…</summary>
        public int Id { get; }
        public RunArgs Args { get; }
        public bool IsActive { get; private set; } = true;
        public RunStatus? Status { get; private set; }
        public string? Reason { get; private set; }

        /// <summary>
        /// The path of the Instruction this run is held before, by <see cref="Host.BreakHandler"/>, or
        /// null. A held run waits, with that node not yet started, until <see cref="Resume"/>.
        /// </summary>
        public string? HeldAt { get; private set; }

        /// <summary>For a run that ended with an error: the path of the node that failed.</summary>
        public string? ErrorAt { get; private set; }

        /// <summary>For a run that ended with an error: what went wrong, in words.</summary>
        public string? ErrorMessage { get; private set; }

        /// <summary>
        /// Lets a held run go on: the node it is held before starts on the next tick, without asking
        /// the break handler again.
        /// </summary>
        public void Resume()
        {
            if (!IsActive || HeldAt == null) return;
            HeldAt = null;
            passBreak = true;
            SuspendedFrame = Host.Frame;
        }

        internal long Seq { get; }
        internal long SuspendedFrame = long.MaxValue;

        Frame Top => stack[stack.Count - 1];

        void PushFrame(CompiledNode[] list, Frame? parent, string? paramName, int start, int end)
        {
            Frame frame;
            if (framePool.Count > 0)
            {
                frame = framePool[framePool.Count - 1];
                framePool.RemoveAt(framePool.Count - 1);
            }
            else frame = new Frame();
            frame.Reset(list, parent, paramName, start, end);
            stack.Add(frame);
        }

        void StepBudget()
        {
            if (--budget < 0) throw new StrandException(ErrorCodes.BudgetExceeded);
        }

        internal void Drive(bool resume)
        {
            budget = Budget;
            try
            {
                if (resume)
                {
                    var frame = Top;
                    SuspendedFrame = long.MaxValue;
                    if (frame.Current != null) // else it was held before a node: start that node now
                    {
                        var step = frame.Current.RunTick(frame.Bind(this));
                        if (Handle(frame, step) == Flow.Yield) return;
                    }
                }
                while (IsActive)
                {
                    var frame = Top;
                    if (frame.Current != null) return; // suspended
                    if (frame.Pc < frame.Start || frame.Pc >= frame.End)
                    {
                        PopFrame(ListOutcome.Done);
                        continue;
                    }
                    var node = frame.List[frame.Pc];
                    if (!node.Enabled)
                    {
                        if (Event.Tracing) Emit(TraceKind.Skip, frame.CurrentPath);
                        frame.Prev = new Result(frame.Prev.Ok, Jump.Next);
                        frame.Pc++;
                        continue;
                    }
                    var breakHandler = Host.BreakHandler;
                    if (breakHandler != null && !passBreak && breakHandler(this, frame.CurrentPath, node))
                    {
                        HeldAt = frame.CurrentPath;
                        return;
                    }
                    passBreak = false;
                    StepBudget();
                    frame.CurrentNode = node;
                    frame.Current = node.Descriptor.CreateInstruction!();
                    if (Event.Tracing) Host.Emit(new TraceEvent(TraceKind.Enter, Event) { Run = Id, Path = frame.CurrentPath, Type = node.Descriptor.Id });
                    var step = frame.Current.RunEnter(frame.Bind(this));
                    if (Handle(frame, step) == Flow.Yield) return;
                }
            }
            catch (StrandException e)
            {
                NoteError(e.Message);
                End(RunStatus.Error, e.Code);
            }
            catch (Exception e)
            {
                NoteError(e.GetType().Name + ": " + e.Message);
                Host.ReportException(this, e);
                End(RunStatus.Error, ErrorCodes.Exception);
            }
            finally
            {
                evalDepth = 0;
            }
        }

        Flow Handle(Frame frame, Step step)
        {
            if (!IsActive) return Flow.Yield;
            if (step.IsRunning)
            {
                SuspendedFrame = Host.Frame;
                return Flow.Yield;
            }
            if (step.IsPush)
            {
                var owner = frame.CurrentNode!;
                int index = owner.Descriptor.IndexOf(step.List!);
                if (index < 0 || owner.Descriptor.Params[index].Type != ParamType.Instructions)
                    throw new InvalidOperationException($"{owner.Descriptor.Id} pushed '{step.List}', which is not an instructions parameter");
                var nodes = owner.Param(index).Nodes;
                if (step.Index < 0) PushFrame(nodes, frame, step.List, 0, nodes.Length);
                else if (step.Index < nodes.Length) PushFrame(nodes, frame, step.List, step.Index, step.Index + 1);
                else throw new InvalidOperationException($"{owner.Descriptor.Id} pushed node {step.Index} of '{step.List}', which has {nodes.Length}");
                return Flow.Continue;
            }

            var result = step.Result;
            if (Event.Tracing)
                Host.Emit(new TraceEvent(TraceKind.Exit, Event) { Run = Id, Path = frame.CurrentPath, Ok = result.Ok, Jump = Names.Of(result.Jump) });
            frame.Current = null;
            frame.CurrentNode = null;
            frame.Prev = result;
            switch (result.Jump)
            {
                case Jump.Next: frame.Pc++; return Flow.Continue;
                case Jump.Restart: frame.Pc = frame.Start; frame.Prev = Result.Success; return Flow.Continue;
                case Jump.Exit: return PopFrame(ListOutcome.Done);
                case Jump.Break: return PopFrame(ListOutcome.Break);
                case Jump.Continue: return PopFrame(ListOutcome.Continue);
                default: return PopFrame(ListOutcome.Stop);
            }
        }

        Flow PopFrame(ListOutcome outcome)
        {
            var frame = Top;
            stack.RemoveAt(stack.Count - 1);
            framePool.Add(frame);
            if (stack.Count == 0)
            {
                Ok = frame.Prev.Ok;
                End(outcome == ListOutcome.Stop ? RunStatus.Stopped : RunStatus.Completed, null);
                return Flow.Yield;
            }
            bool childOk = frame.Prev.Ok;
            var parent = Top;
            StepBudget();
            var ctx = parent.Bind(this);
            ctx.ChildOk = childOk;
            var step = parent.Current!.RunChildEnded(ctx, outcome);
            return Handle(parent, step);
        }

        void NoteError(string message)
        {
            // The innermost node that started and has not finished is the one that failed.
            for (int i = stack.Count - 1; i >= 0 && ErrorAt == null; i--)
                if (stack[i].Current != null) ErrorAt = stack[i].CurrentPath;
            ErrorMessage = message;
        }

        /// <summary>Adds the paths of the run's active nodes, outermost first (for debuggers and editors).</summary>
        public void GetActivePaths(List<string> into)
        {
            foreach (var frame in stack) if (frame.Current != null) into.Add(frame.CurrentPath);
        }

        /// <summary>Cancels the run (execution §9): active nodes from the innermost outward.</summary>
        public void Cancel(string reason)
        {
            if (!IsActive) return;
            for (int i = stack.Count - 1; i >= 0; i--)
            {
                var frame = stack[i];
                if (frame.Current == null) continue;
                try { frame.Current.RunCancel(frame.Bind(this)); }
                catch (Exception e) { Host.ReportException(this, e); }
                if (Event.Tracing) Emit(TraceKind.Cancel, frame.CurrentPath);
            }
            End(RunStatus.Canceled, reason);
        }

        void End(RunStatus status, string? reason)
        {
            if (!IsActive) return;
            IsActive = false;
            Status = status;
            Reason = reason;
            HeldAt = null;
            if (Event.Tracing) Host.Emit(new TraceEvent(TraceKind.RunEnd, Event) { Run = Id, Status = StatusName(status), Reason = reason });
            stack.Clear();
            // Branches end with the run that started them.
            if (branches != null)
            {
                foreach (var branch in branches.ToArray()) branch.Cancel(CancelReasons.Parent);
                branches.Clear();
            }
            Parent?.branches?.Remove(this);
            if (status == RunStatus.Error) Host.ReportFailure(this);
            Event.OnRunEnded(this);
            Host.ReportEnded(this);
        }

        void Emit(TraceKind kind, string path) => Host.Emit(new TraceEvent(kind, Event) { Run = Id, Path = path });

        // ---- evaluation of Signals and Conditions

        internal Value Evaluate(ParamValue pv)
        {
            switch (pv.Kind)
            {
                case ParamValue.ParamKind.Literal: return pv.Literal;
                case ParamValue.ParamKind.Signal:
                {
                    var ctx = Rent(pv.Signal!);
                    try { return pv.Signal!.Descriptor.Signal!.RunGet(ctx); }
                    finally { evalDepth--; }
                }
                case ParamValue.ParamKind.List:
                {
                    var items = new Value[pv.Items.Length];
                    for (int i = 0; i < items.Length; i++) items[i] = Evaluate(pv.Items[i]);
                    return Value.FromList(items);
                }
                default: throw new InvalidOperationException("A node list is not a value");
            }
        }

        internal bool CheckAll(CompiledNode[] conditions)
        {
            foreach (var c in conditions) if (!CheckOne(c)) return false;
            return true;
        }

        internal bool CheckOne(CompiledNode condition)
        {
            if (!condition.Enabled) return true;
            var ctx = Rent(condition);
            bool result;
            try { result = condition.Descriptor.Condition!.RunCheck(ctx); }
            finally { evalDepth--; }
            if (condition.Data.Negate) result = !result;
            if (Host.TraceConditions && Event.Tracing)
                Host.Emit(new TraceEvent(TraceKind.Check, Event) { Run = Id, Path = Event.Compiled.PathOf(condition), Type = condition.Descriptor.Id, Ok = result });
            return result;
        }

        NodeContext Rent(CompiledNode node)
        {
            if (evalDepth == evalPool.Count) evalPool.Add(new NodeContext());
            var ctx = evalPool[evalDepth++];
            ctx.Bind(this, node);
            return ctx;
        }

        public static string StatusName(RunStatus status) => status switch
        {
            RunStatus.Completed => "completed",
            RunStatus.Stopped => "stopped",
            RunStatus.Canceled => "canceled",
            _ => "error",
        };
    }
}
