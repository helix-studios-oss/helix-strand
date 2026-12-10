using System;

namespace Strand.Runtime
{
    /// <summary>Where a list goes after a node finishes (execution §6).</summary>
    public enum Jump { Next, Restart, Exit, Break, Continue, Stop }

    /// <summary>How a list ended, as told to the node that pushed it (execution §7).</summary>
    public enum ListOutcome { Done, Break, Continue, Stop }

    /// <summary>The result of a finished node: success and the jump to apply.</summary>
    public readonly struct Result : IEquatable<Result>
    {
        public Result(bool ok, Jump jump) { Ok = ok; Jump = jump; }

        public bool Ok { get; }
        public Jump Jump { get; }

        public static readonly Result Success = new Result(true, Jump.Next);
        public static readonly Result Failure = new Result(false, Jump.Next);
        public static Result JumpTo(Jump jump) => new Result(true, jump);

        public bool Equals(Result other) => Ok == other.Ok && Jump == other.Jump;
        public override bool Equals(object? obj) => obj is Result r && Equals(r);
        public override int GetHashCode() => (Ok ? 16 : 0) | (int)Jump;
        public override string ToString() => $"{{ ok: {(Ok ? "true" : "false")}, jump: {Names.Of(Jump)} }}";
    }

    /// <summary>What a node does after Enter, Tick or ChildEnded: finish, suspend or push a child list.</summary>
    public readonly struct Step
    {
        internal enum StepKind : byte { Done, Running, Push }

        Step(StepKind kind, Result result, string? list, int index = -1) { Kind = kind; Result = result; List = list; Index = index; }

        internal StepKind Kind { get; }
        public Result Result { get; }
        /// <summary>The parameter whose node list is pushed, for <see cref="Push"/>.</summary>
        public string? List { get; }
        /// <summary>For <see cref="PushOne"/>: the index of the single node to run; -1 runs the whole list.</summary>
        public int Index { get; }

        public static Step Done(Result result) => new Step(StepKind.Done, result, null);
        public static readonly Step Next = Done(Result.Success);
        public static readonly Step Fail = Done(Result.Failure);
        /// <summary>Suspend until a later tick, when Tick is called.</summary>
        public static readonly Step Running = new Step(StepKind.Running, default, null);
        /// <summary>Run the node list held by the given parameter; ChildEnded is called when it ends.</summary>
        public static Step Push(string listParam) => new Step(StepKind.Push, default, listParam ?? throw new ArgumentNullException(nameof(listParam)));
        /// <summary>
        /// Run only the node at <paramref name="index"/> of a nested list, as a list of one (execution §5.1);
        /// ChildEnded is called when it ends. Menus use it to run the option the player chose.
        /// </summary>
        public static Step PushOne(string listParam, int index)
        {
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
            return new Step(StepKind.Push, default, listParam ?? throw new ArgumentNullException(nameof(listParam)), index);
        }

        public static Step JumpTo(Jump jump) => Done(Result.JumpTo(jump));

        public bool IsDone => Kind == StepKind.Done;
        public bool IsRunning => Kind == StepKind.Running;
        public bool IsPush => Kind == StepKind.Push;
    }

    public static class Names
    {
        public static string Of(Jump jump) => jump switch
        {
            Jump.Next => "next",
            Jump.Restart => "restart",
            Jump.Exit => "exit",
            Jump.Break => "break",
            Jump.Continue => "continue",
            _ => "stop",
        };
    }
}
