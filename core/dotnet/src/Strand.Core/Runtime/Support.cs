using System;
using System.Collections.Generic;
using Strand.Json;
using Strand.Values;

namespace Strand.Runtime
{
    public static class ErrorCodes
    {
        public const string InvalidValue = "invalid-value";
        public const string UndefinedVariable = "undefined-variable";
        public const string TypeMismatch = "type-mismatch";
        public const string BudgetExceeded = "budget-exceeded";
        public const string Exception = "exception";
    }

    /// <summary>A failure inside a run. Ends the run with status error and <see cref="Code"/>.</summary>
    public sealed class StrandException : Exception
    {
        public StrandException(string code, string? message = null) : base(message ?? code) { Code = code; }
        public string Code { get; }
    }

    public enum RunStatus { Completed, Stopped, Canceled, Error }

    public static class CancelReasons
    {
        public const string Disabled = "disabled";
        public const string Stopped = "stopped";
        public const string Destroyed = "destroyed";
        public const string Restart = "restart";
        /// <summary>A branch whose parent run ended (or stopped it).</summary>
        public const string Parent = "parent";
    }

    /// <summary>The context of a run (execution §4): Source, Target and named parameters.</summary>
    public sealed class RunArgs
    {
        static readonly IReadOnlyDictionary<string, Value> NoParams = new Dictionary<string, Value>();
        public static readonly RunArgs Empty = new RunArgs(null, null, null);

        public RunArgs(object? source, object? target, IReadOnlyDictionary<string, Value>? parameters)
        {
            Source = source;
            Target = target;
            Params = parameters ?? NoParams;
        }

        /// <summary>The Event's owner.</summary>
        public object? Source { get; }
        /// <summary>The other object involved, if any.</summary>
        public object? Target { get; }
        public IReadOnlyDictionary<string, Value> Params { get; }
    }

    public enum VariableScope { Global, Local }

    /// <summary>One variable assignment that changed a value.</summary>
    public readonly struct VariableChange
    {
        public VariableChange(VariableScope scope, string name, object? owner, Value previous, Value value)
        {
            Scope = scope;
            Name = name;
            Owner = owner;
            Previous = previous;
            Value = value;
        }

        public VariableScope Scope { get; }
        public string Name { get; }
        /// <summary>The owner of a local variable; null for global variables.</summary>
        public object? Owner { get; }
        /// <summary>The value before the change; null on the first assignment.</summary>
        public Value Previous { get; }
        public Value Value { get; }
    }

    /// <summary>
    /// Strict variables (execution §13): created by their first assignment, which fixes their type.
    /// Local variables belong to an owner (the object that owns the Event).
    /// </summary>
    public sealed class Variables
    {
        readonly Dictionary<string, Value> global = new Dictionary<string, Value>(StringComparer.Ordinal);
        readonly Dictionary<object, Dictionary<string, Value>> locals = new Dictionary<object, Dictionary<string, Value>>();
        readonly Dictionary<string, Value> ownerless = new Dictionary<string, Value>(StringComparer.Ordinal);

        public static VariableScope ParseScope(string scope) => scope switch
        {
            "global" => VariableScope.Global,
            "local" => VariableScope.Local,
            _ => throw new StrandException(ErrorCodes.InvalidValue, "unknown scope " + scope),
        };

        /// <summary>Raised after an assignment gives a variable a different value, including its first one.</summary>
        public event Action<VariableChange>? Changed;

        public void Set(VariableScope scope, string name, Value value, object? owner = null)
        {
            var store = Store(scope, owner, create: true)!;
            bool existed = store.TryGetValue(name, out var current);
            // Nothing (null) fits any type: an empty object variable can take an object, and any can be cleared.
            if (existed && !current.IsNull && !value.IsNull && current.TypeName != value.TypeName)
                throw new StrandException(ErrorCodes.TypeMismatch, $"{ScopeName(scope)}.{name} is {current.TypeName}, not {value.TypeName}");
            store[name] = value;
            if (!existed || current != value) Changed?.Invoke(new VariableChange(scope, name, owner, existed ? current : Value.Null, value));
        }

        /// <summary>Removes a variable, so that its next assignment may give it another type.</summary>
        public bool Remove(VariableScope scope, string name, object? owner = null) =>
            Store(scope, owner, create: false)?.Remove(name) ?? false;

        /// <summary>A copy of the variables of one scope (and owner, for local variables).</summary>
        public Dictionary<string, Value> Snapshot(VariableScope scope, object? owner = null)
        {
            var store = Store(scope, owner, create: false);
            return store == null ? new Dictionary<string, Value>(StringComparer.Ordinal) : new Dictionary<string, Value>(store, StringComparer.Ordinal);
        }

        /// <summary>Owners that have local variables.</summary>
        public IEnumerable<object> Owners => locals.Keys;

        /// <summary>Forgets the local variables of an owner, for example when it is destroyed.</summary>
        public void ForgetOwner(object owner) => locals.Remove(owner);

        public Value Get(VariableScope scope, string name, object? owner = null)
        {
            if (TryGet(scope, name, out var value, owner)) return value;
            throw new StrandException(ErrorCodes.UndefinedVariable, $"{ScopeName(scope)}.{name}");
        }

        public bool TryGet(VariableScope scope, string name, out Value value, object? owner = null)
        {
            var store = Store(scope, owner, create: false);
            if (store != null && store.TryGetValue(name, out value)) return true;
            value = Value.Null;
            return false;
        }

        Dictionary<string, Value>? Store(VariableScope scope, object? owner, bool create)
        {
            if (scope == VariableScope.Global) return global;
            if (owner == null) return ownerless;
            if (!locals.TryGetValue(owner, out var store) && create)
            {
                store = new Dictionary<string, Value>(StringComparer.Ordinal);
                locals.Add(owner, store);
            }
            return store;
        }

        static string ScopeName(VariableScope scope) => scope == VariableScope.Global ? "global" : "local";
    }
}
