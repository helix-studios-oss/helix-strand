using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Strand.Catalog;
using Strand.Runtime;
using Strand.Values;
using static Strand.Catalog.ParamDescriptor;

namespace Strand.Nodes
{
    /// <summary>
    /// The data nodes of the <c>core</c> catalog: lists (and For each), more math, text and colors
    /// (spec/nodes/core-v0.md, "Data"). Lists hold any values, objects too: object references are
    /// pinned (<see cref="Host.Pin"/>) when they are stored, so they keep naming the same object.
    /// </summary>
    public static class DataNodes
    {
        static readonly string[] Scopes = { "global", "local" };

        public static void AddTo(NodeCatalog catalog)
        {
            // ---- lists
            catalog.Add(NodeDescriptor.Instruction("core.control.for-each@1", "For each", () => new ForEach(),
                    ParamDescriptor.Values("list"), String("as", "item").WithHint("variable-name")
                        .WithDescription("The local variable that holds the current item in 'body'."),
                    Instructions("body"))
                .WithDescription("Runs 'body' once for every item of a list, with the item in a local variable. Break and Continue work as in other loops.")
                .WithIcon("repeat").WithSummary("For each {as} in {list}"));
            catalog.Add(NodeDescriptor.ForSignal("core.list.count@1", "Count", ParamType.Number,
                    c => Value.FromNumber(c.Values("list").Count), ParamDescriptor.Values("list"))
                .WithDescription("How many items a list has.")
                .WithIcon("hash").WithSummary("Count of {list}"));
            catalog.Add(NodeDescriptor.ForSignal("core.list.item@1", "Item", ParamType.Any, Item,
                    ParamDescriptor.Values("list"), Integer("index", 0).WithDescription("0 is the first item; -1 the last, -2 the one before."))
                .WithDescription("The item at a position of a list, or nothing when the list is shorter.")
                .WithIcon("list-ordered").WithSummary("Item {index} of {list}"));
            catalog.Add(NodeDescriptor.ForSignal("core.list.random@1", "Random item", ParamType.Any,
                    c => { var l = c.Values("list"); return l.Count == 0 ? Value.Null : l[c.Host.Random.Next(l.Count)]; },
                    ParamDescriptor.Values("list"))
                .WithDescription("One item of a list, picked at random (nothing when it is empty).")
                .WithIcon("dices").WithSummary("Random item of {list}"));
            catalog.Add(NodeDescriptor.ForSignal("core.list.index-of@1", "Position in list", ParamType.Number,
                    c => Value.FromNumber(IndexOf(c.Values("list"), Pinned(c, "value"))), ParamDescriptor.Values("list"), Any("value", Json.JsonValue.Null))
                .WithDescription("Where a value first appears in a list (0 is the first), or -1 when it is not there.")
                .WithIcon("search").WithSummary("Position of {value} in {list}"));
            catalog.Add(NodeDescriptor.ForSignal("core.list.shuffled@1", "Shuffled list", ParamType.Values, Shuffled, ParamDescriptor.Values("list"))
                .WithDescription("The same items in a random order.")
                .WithIcon("shuffle").WithSummary("{list} shuffled"));
            catalog.Add(NodeDescriptor.ForSignal("core.list.sorted@1", "Sorted list", ParamType.Values, Sorted,
                    ParamDescriptor.Values("list"), Enum("order", "ascending", "ascending", "descending")
                        .WithOptionLabel("ascending", "lowest first").WithOptionLabel("descending", "highest first"))
                .WithDescription("The items in order: numbers by value, text alphabetically.")
                .WithIcon("arrow-up-down").WithSummary("{list} sorted[ {order}]"));
            catalog.Add(NodeDescriptor.ForSignal("core.list.join@1", "List as text", ParamType.String, Join,
                    ParamDescriptor.Values("list"), String("separator", ", "))
                .WithDescription("The items written one after the other with a separator between them. Objects are written by name.")
                .WithIcon("text").WithSummary("{list} as text"));
            catalog.Add(NodeDescriptor.ForCondition("core.list.contains@1", "List contains",
                    c => IndexOf(c.Values("list"), Pinned(c, "value")) >= 0, ParamDescriptor.Values("list"), Any("value", Json.JsonValue.Null))
                .WithDescription("True when a value is in a list.")
                .WithIcon("list-checks").WithSummary("{list} contains {value}"));
            catalog.Add(NodeDescriptor.ForCondition("core.list.is-empty@1", "List is empty",
                    c => c.Values("list").Count == 0, ParamDescriptor.Values("list"))
                .WithDescription("True when a list has no items.")
                .WithIcon("square").WithSummary("{list} is empty"));
            catalog.Add(NodeDescriptor.Instruction("core.list.add@1", "Add to list", () => AddItem.Shared,
                    Enum("scope", "global", Scopes), String("name", null).WithHint("variable-name"), Any("value", Json.JsonValue.Null),
                    Enum("at", "end", "end", "start").WithOptionLabel("end", "at the end").WithOptionLabel("start", "at the start"),
                    Bool("unique").WithDescription("Do not add it when it is already in the list (ok = false)."))
                .WithDescription("Adds a value to a list variable, making the list when there is none.")
                .WithIcon("plus").WithSummary("Add {value} to {name}[ ({scope})][ {at}][, unique: {unique}]"));
            catalog.Add(NodeDescriptor.Instruction("core.list.remove@1", "Remove from list", () => RemoveItem.Shared,
                    Enum("scope", "global", Scopes), String("name", null).WithHint("variable-name"), Any("value", Json.JsonValue.Null),
                    Bool("all").WithDescription("Remove every copy, not only the first."))
                .WithDescription("Removes a value from a list variable. Finishes with ok = false when it was not there.")
                .WithIcon("minus").WithSummary("Remove {value} from {name}[ ({scope})][, all: {all}]"));
            catalog.Add(NodeDescriptor.Instruction("core.list.remove-at@1", "Remove item at", () => RemoveAt.Shared,
                    Enum("scope", "global", Scopes), String("name", null).WithHint("variable-name"), Integer("index", 0))
                .WithDescription("Removes the item at a position of a list variable (0 is the first, -1 the last). Finishes with ok = false when there is none.")
                .WithIcon("x").WithSummary("Remove item {index} of {name}[ ({scope})]"));
            catalog.Add(NodeDescriptor.Instruction("core.list.clear@1", "Clear list", () => ClearList.Shared,
                    Enum("scope", "global", Scopes), String("name", null).WithHint("variable-name"))
                .WithDescription("Empties a list variable.")
                .WithIcon("trash-2").WithSummary("Clear {name}[ ({scope})]"));
            catalog.Add(NodeDescriptor.Instruction("core.list.keep-where@1", "Keep where", () => KeepWhere.Shared,
                    Enum("scope", "global", Scopes), String("name", null).WithHint("variable-name"),
                    String("as", "item").WithHint("variable-name").WithDescription("The local variable that holds each item while the Conditions are checked."),
                    Conditions("conditions"))
                .WithDescription("Keeps only the items of a list variable for which the Conditions pass, such as the enemies that are still alive.")
                .WithIcon("list-checks").WithSummary("Keep in {name}[ ({scope})] each {as} where {conditions}"));

            // ---- math
            catalog.Add(NodeDescriptor.ForSignal("core.math.divide@1", "Divide", ParamType.Number,
                    c => { double b = c.Number("b"); return Value.FromNumber(b == 0 ? 0 : c.Number("a") / b); }, Number("a"), Number("b", 1))
                .WithDescription("a divided by b (0 when b is 0).").WithIcon("square-function").WithSummary("{a} ÷ {b}"));
            catalog.Add(NodeDescriptor.ForSignal("core.math.remainder@1", "Remainder", ParamType.Number,
                    c => { double a = c.Number("a"), b = c.Number("b"); return Value.FromNumber(b == 0 ? 0 : a - b * Math.Floor(a / b)); }, Number("a"), Number("b", 2))
                .WithDescription("What is left after dividing a by b, never negative for a positive b: wraps a value around, such as an index or an angle.")
                .WithIcon("percent").WithSummary("{a} mod {b}"));
            catalog.Add(NodeDescriptor.ForSignal("core.math.power@1", "Power", ParamType.Number,
                    c => Value.FromNumber(Finite(Math.Pow(c.Number("a"), c.Number("b")))), Number("a", 2), Number("b", 2))
                .WithDescription("a raised to the power b.").WithIcon("square-function").WithSummary("{a} ^ {b}"));
            catalog.Add(NodeDescriptor.ForSignal("core.math.function@1", "Math function", ParamType.Number, Function,
                    Enum("function", "round", Functions), Number("value"))
                .WithDescription("Rounds, takes the absolute value, the square root, the sign, or a sine, cosine or tangent (in degrees) of a number.")
                .WithIcon("square-function").WithSummary("{function} of {value}"));
            catalog.Add(NodeDescriptor.ForSignal("core.math.min@1", "Smaller", ParamType.Number,
                    c => Value.FromNumber(Math.Min(c.Number("a"), c.Number("b"))), Number("a"), Number("b"))
                .WithDescription("The smaller of two numbers.").WithIcon("arrow-down").WithSummary("Smaller of {a} and {b}"));
            catalog.Add(NodeDescriptor.ForSignal("core.math.max@1", "Larger", ParamType.Number,
                    c => Value.FromNumber(Math.Max(c.Number("a"), c.Number("b"))), Number("a"), Number("b"))
                .WithDescription("The larger of two numbers.").WithIcon("arrow-up").WithSummary("Larger of {a} and {b}"));
            catalog.Add(NodeDescriptor.ForSignal("core.math.clamp@1", "Clamp", ParamType.Number,
                    c => { double lo = c.Number("min"), hi = c.Number("max"); return Value.FromNumber(Math.Max(Math.Min(lo, hi), Math.Min(Math.Max(lo, hi), c.Number("value")))); },
                    Number("value"), Number("min", 0), Number("max", 1))
                .WithDescription("A number kept between a minimum and a maximum.").WithIcon("scale").WithSummary("{value} between {min} and {max}"));
            catalog.Add(NodeDescriptor.ForSignal("core.math.blend@1", "Blend numbers", ParamType.Number,
                    c => { double a = c.Number("a"); return Value.FromNumber(a + (c.Number("b") - a) * c.Number("t")); },
                    Number("a"), Number("b", 1), Number("t", 0.5).WithDescription("0 gives a, 1 gives b, 0.5 halfway."))
                .WithDescription("A number between a and b (a lerp).").WithIcon("blend").WithSummary("{a} to {b} at {t}"));
            catalog.Add(NodeDescriptor.ForSignal("core.math.remap@1", "Remap", ParamType.Number, Remap,
                    Number("value"), Number("from-min", 0), Number("from-max", 1), Number("to-min", 0), Number("to-max", 100),
                    Bool("clamp", true).WithDescription("Keep the result between to-min and to-max."))
                .WithDescription("Moves a number from one range to another, such as health 0-200 to a bar of 0-1.")
                .WithIcon("scaling").WithSummary("{value} from {from-min}–{from-max} to {to-min}–{to-max}"));

            // ---- text
            catalog.Add(NodeDescriptor.ForSignal("core.text.length@1", "Text length", ParamType.Number,
                    c => Value.FromNumber(c.Text("text").Length), String("text"))
                .WithDescription("How many characters a text has.").WithIcon("type").WithSummary("Length of {text}"));
            catalog.Add(NodeDescriptor.ForSignal("core.text.case@1", "Change case", ParamType.String, Case,
                    String("text"), Enum("case", "upper", "upper", "lower", "title"))
                .WithDescription("The text in capitals, in small letters, or With Each Word Capitalized.")
                .WithIcon("type").WithSummary("{text} in {case} case"));
            catalog.Add(NodeDescriptor.ForSignal("core.text.replace@1", "Replace text", ParamType.String,
                    c => { string find = c.Text("find"); string t = c.Text("text"); return Value.FromText(find.Length == 0 ? t : t.Replace(find, c.Text("with"))); },
                    String("text"), String("find"), String("with"))
                .WithDescription("The text with every 'find' changed to 'with'.").WithIcon("text-cursor-input").WithSummary("{text} with {find} → {with}"));
            catalog.Add(NodeDescriptor.ForSignal("core.text.part@1", "Part of text", ParamType.String, Part,
                    String("text"), Integer("start", 0), Integer("length", -1).WithDescription("-1 takes the rest of the text."))
                .WithDescription("A piece of a text, from a character position (0 is the first).")
                .WithIcon("text-cursor-input").WithSummary("{length} characters of {text} from {start}"));
            catalog.Add(NodeDescriptor.ForSignal("core.text.number@1", "Number as text", ParamType.String, NumberAsText,
                    Number("value"), Integer("decimals", 0), Integer("digits", 0).WithDescription("At least this many digits before the point, with zeros in front: 3 writes 7 as 007."))
                .WithDescription("A number written with a fixed number of decimals, such as 3.50 or 007.")
                .WithIcon("hash").WithSummary("{value} as text[ with {decimals} decimals][, {digits} digits]"));
            catalog.Add(NodeDescriptor.ForSignal("core.text.time@1", "Time as text", ParamType.String, TimeAsText,
                    Number("seconds"), Enum("format", "m:ss", "m:ss", "h:mm:ss", "m:ss.cc", "s.c"))
                .WithDescription("Seconds written as a clock, for timers and records: 75 is 1:15.")
                .WithIcon("timer").WithSummary("{seconds} s as {format}"));
            catalog.Add(NodeDescriptor.ForSignal("core.text.to-number@1", "Text as number", ParamType.Number,
                    c => Value.FromNumber(double.TryParse(c.Text("text").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : c.Number("otherwise")),
                    String("text"), Number("otherwise", 0).WithDescription("The number when the text is not one."))
                .WithDescription("Reads a number from a text, such as what the player typed.")
                .WithIcon("hash").WithSummary("{text} as a number"));
            catalog.Add(NodeDescriptor.ForSignal("core.text.of@1", "As text", ParamType.String,
                    c => Value.FromText(TextOf(c, c.Any("value"))), Any("value", Json.JsonValue.FromString("")))
                .WithDescription("Any value written as text; an object by its name.")
                .WithIcon("text").WithSummary("{value} as text"));
            catalog.Add(NodeDescriptor.ForSignal("core.text.split@1", "Split text", ParamType.Values, Split,
                    String("text"), String("separator", ","))
                .WithDescription("A text cut into a list of texts at each separator, with the spaces around them trimmed.")
                .WithIcon("split").WithSummary("{text} split at {separator}"));

            // ---- values and colors
            catalog.Add(NodeDescriptor.ForCondition("core.compare.equals@1", "Are equal",
                    c => Pinned(c, "a").Equals(Pinned(c, "b")), Any("a", Json.JsonValue.Null), Any("b", Json.JsonValue.Null))
                .WithDescription("True when two values are the same: numbers, texts, vectors, lists or objects.")
                .WithIcon("scale").WithSummary("{a} = {b}"));
            catalog.Add(NodeDescriptor.ForCondition("core.logic.has-value@1", "Has a value", HasValue, Any("value", Json.JsonValue.Null))
                .WithDescription("True when a value is set: not nothing, and for an object, one that still exists.")
                .WithIcon("circle-check").WithSummary("{value} has a value"));
            catalog.Add(NodeDescriptor.ForSignal("core.color.rgb@1", "Color from RGB", ParamType.Color,
                    c => Value.FromText(ColorText(c.Number("r"), c.Number("g"), c.Number("b"), c.Number("a"))),
                    Number("r", 1), Number("g", 1), Number("b", 1), Number("a", 1))
                .WithDescription("A color from its red, green, blue and alpha, each from 0 to 1.")
                .WithIcon("palette").WithSummary("Color {r}, {g}, {b}[, alpha {a}]"));
            catalog.Add(NodeDescriptor.ForSignal("core.color.hsv@1", "Color from hue", ParamType.Color, Hsv,
                    Number("hue", 0).WithDescription("0 to 360: red, yellow 60, green 120, cyan 180, blue 240, magenta 300."),
                    Number("saturation", 1), Number("value", 1), Number("a", 1))
                .WithDescription("A color from its hue, saturation and brightness: handy for rainbows and heat colors.")
                .WithIcon("palette").WithSummary("Color of hue {hue}[, saturation {saturation}][, value {value}]"));
            catalog.Add(NodeDescriptor.ForSignal("core.color.mix@1", "Mix colors", ParamType.Color, Mix,
                    Color("a", "#FFFFFF"), Color("b", "#000000"), Number("t", 0.5).WithDescription("0 gives a, 1 gives b."))
                .WithDescription("A color between two colors, such as a health bar going from green to red.")
                .WithIcon("blend").WithSummary("Mix {a} and {b} at {t}"));
            catalog.Add(NodeDescriptor.ForSignal("core.color.alpha@1", "Color with alpha", ParamType.Color,
                    c => { var (r, g, b, _) = ParseColor(c.Color("color")); return Value.FromText(ColorText(r, g, b, c.Number("alpha"))); },
                    Color("color", "#FFFFFF"), Number("alpha", 0.5))
                .WithDescription("The same color with another opacity (0 invisible, 1 solid).")
                .WithIcon("palette").WithSummary("{color} with alpha {alpha}"));
        }

        // ---- values

        /// <summary>A parameter's value, with object references pinned to the object they name now.</summary>
        static Value Pinned(NodeContext c, string name) => c.Host.Pin(c.Event, c.Args, c.Any(name));

        static int IndexOf(IReadOnlyList<Value> list, Value value)
        {
            for (int i = 0; i < list.Count; i++) if (list[i].Equals(value)) return i;
            return -1;
        }

        static Value Item(NodeContext c)
        {
            var list = c.Values("list");
            long i = c.Integer("index");
            if (i < 0) i += list.Count;
            return i >= 0 && i < list.Count ? list[(int)i] : Value.Null;
        }

        static Value Shuffled(NodeContext c)
        {
            var items = new List<Value>(c.Values("list"));
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = c.Host.Random.Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
            return Value.FromList(items.ToArray());
        }

        static Value Sorted(NodeContext c)
        {
            var items = new List<Value>(c.Values("list"));
            int sign = c.Enum("order") == "descending" ? -1 : 1;
            // A stable sort: equal items keep their order.
            var keyed = new List<(Value Item, int Index)>();
            for (int i = 0; i < items.Count; i++) keyed.Add((items[i], i));
            keyed.Sort((x, y) => { int k = CompareValues(x.Item, y.Item) * sign; return k != 0 ? k : x.Index.CompareTo(y.Index); });
            var result = new Value[keyed.Count];
            for (int i = 0; i < result.Length; i++) result[i] = keyed[i].Item;
            return Value.FromList(result);
        }

        /// <summary>Numbers by value, then texts alphabetically, then anything else by its text.</summary>
        public static int CompareValues(Value a, Value b)
        {
            if (a.Kind == ValueKind.Number && b.Kind == ValueKind.Number) return a.AsNumber.CompareTo(b.AsNumber);
            if (a.Kind == ValueKind.Number) return -1;
            if (b.Kind == ValueKind.Number) return 1;
            return string.Compare(a.ToText(), b.ToText(), StringComparison.OrdinalIgnoreCase);
        }

        static Value Join(NodeContext c)
        {
            var list = c.Values("list");
            var sb = new StringBuilder();
            string separator = c.Text("separator");
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(separator);
                sb.Append(TextOf(c, list[i]));
            }
            return Value.FromText(sb.ToString());
        }

        /// <summary>A value as text, with objects written by name.</summary>
        public static string TextOf(NodeContext c, Value value)
        {
            if (value.Kind == ValueKind.Reference && value.AsReference.Kind == "object")
                return c.Host.NameOf(c.Host.ResolveObject(c.Event, c.Args, value.AsReference));
            if (value.Kind == ValueKind.List)
            {
                var sb = new StringBuilder("[");
                var list = value.AsList;
                for (int i = 0; i < list.Count; i++) sb.Append(i > 0 ? ", " : "").Append(TextOf(c, list[i]));
                return sb.Append(']').ToString();
            }
            return value.ToText();
        }

        static bool HasValue(NodeContext c)
        {
            var v = c.Any("value");
            if (v.IsNull) return false;
            if (v.Kind == ValueKind.Reference && v.AsReference.Kind == "object")
                return c.Host.ResolveObject(c.Event, c.Args, v.AsReference) != null;
            return true;
        }

        // ---- list variables

        static List<Value> ReadList(InstructionContext ctx, out VariableScope scope, out string name)
        {
            scope = Variables.ParseScope(ctx.Enum("scope"));
            name = ctx.Text("name");
            if (!ctx.Host.Variables.TryGet(scope, name, out var v, ctx.Event.LocalScope) || v.IsNull) return new List<Value>();
            if (v.Kind != ValueKind.List)
                throw new StrandException(ErrorCodes.TypeMismatch, $"{name} is {v.TypeName}, not a list");
            return new List<Value>(v.AsList);
        }

        static void WriteList(InstructionContext ctx, VariableScope scope, string name, List<Value> list)
        {
            var vars = ctx.Host.Variables;
            if (vars.TryGet(scope, name, out var old, ctx.Event.LocalScope) && old.IsNull) vars.Remove(scope, name, ctx.Event.LocalScope);
            vars.Set(scope, name, Value.FromList(list.ToArray()), ctx.Event.LocalScope);
        }

        /// <summary>Sets a local variable to a value of any type (a loop variable changes type freely).</summary>
        static void SetLoopVariable(InstructionContext ctx, string name, Value value)
        {
            var vars = ctx.Host.Variables;
            if (vars.TryGet(VariableScope.Local, name, out var old, ctx.Event.LocalScope) && old.TypeName != value.TypeName)
                vars.Remove(VariableScope.Local, name, ctx.Event.LocalScope);
            vars.Set(VariableScope.Local, name, value, ctx.Event.LocalScope);
        }

        sealed class ForEach : Instruction
        {
            IReadOnlyList<Value> items = Array.Empty<Value>();
            string name = "item";
            int next;

            protected override Step Enter(InstructionContext ctx)
            {
                items = ctx.Values("list");
                name = ctx.Text("as");
                next = 0;
                return Next(ctx);
            }

            protected override Step ChildEnded(InstructionContext ctx, ListOutcome outcome)
            {
                if (outcome == ListOutcome.Break) return Step.Next;
                if (outcome == ListOutcome.Stop) return Step.JumpTo(Jump.Stop);
                return Next(ctx);
            }

            Step Next(InstructionContext ctx)
            {
                if (next >= items.Count) return Step.Next;
                SetLoopVariable(ctx, name, ctx.Host.Pin(ctx.Event, ctx.Args, items[next++]));
                return Step.Push("body");
            }
        }

        sealed class AddItem : Instruction
        {
            public static readonly AddItem Shared = new AddItem();

            protected override Step Enter(InstructionContext ctx)
            {
                var list = ReadList(ctx, out var scope, out var name);
                var value = ctx.Host.Pin(ctx.Event, ctx.Args, ctx.Any("value"));
                if (ctx.Bool("unique") && IndexOf(list, value) >= 0) return Step.Fail;
                if (ctx.Enum("at") == "start") list.Insert(0, value); else list.Add(value);
                WriteList(ctx, scope, name, list);
                return Step.Next;
            }
        }

        sealed class RemoveItem : Instruction
        {
            public static readonly RemoveItem Shared = new RemoveItem();

            protected override Step Enter(InstructionContext ctx)
            {
                var list = ReadList(ctx, out var scope, out var name);
                var value = ctx.Host.Pin(ctx.Event, ctx.Args, ctx.Any("value"));
                int removed = ctx.Bool("all") ? list.RemoveAll(v => v.Equals(value)) : (list.Remove(value) ? 1 : 0);
                if (removed == 0) return Step.Fail;
                WriteList(ctx, scope, name, list);
                return Step.Next;
            }
        }

        sealed class RemoveAt : Instruction
        {
            public static readonly RemoveAt Shared = new RemoveAt();

            protected override Step Enter(InstructionContext ctx)
            {
                var list = ReadList(ctx, out var scope, out var name);
                long i = ctx.Integer("index");
                if (i < 0) i += list.Count;
                if (i < 0 || i >= list.Count) return Step.Fail;
                list.RemoveAt((int)i);
                WriteList(ctx, scope, name, list);
                return Step.Next;
            }
        }

        sealed class ClearList : Instruction
        {
            public static readonly ClearList Shared = new ClearList();

            protected override Step Enter(InstructionContext ctx)
            {
                ReadList(ctx, out var scope, out var name);
                WriteList(ctx, scope, name, new List<Value>());
                return Step.Next;
            }
        }

        sealed class KeepWhere : Instruction
        {
            public static readonly KeepWhere Shared = new KeepWhere();

            protected override Step Enter(InstructionContext ctx)
            {
                var list = ReadList(ctx, out var scope, out var name);
                string item = ctx.Text("as");
                var kept = new List<Value>();
                foreach (var v in list)
                {
                    SetLoopVariable(ctx, item, v);
                    if (ctx.Check("conditions")) kept.Add(v);
                }
                WriteList(ctx, scope, name, kept);
                return Step.Next;
            }
        }

        // ---- math

        static readonly string[] Functions = { "round", "floor", "ceil", "abs", "sqrt", "sign", "sin", "cos", "tan", "atan" };

        static double Finite(double d) => double.IsNaN(d) || double.IsInfinity(d) ? 0 : d;

        static Value Function(NodeContext c)
        {
            double x = c.Number("value");
            const double Rad = Math.PI / 180;
            double r = c.Enum("function") switch
            {
                "round" => Math.Round(x, MidpointRounding.AwayFromZero),
                "floor" => Math.Floor(x),
                "ceil" => Math.Ceiling(x),
                "abs" => Math.Abs(x),
                "sqrt" => x < 0 ? 0 : Math.Sqrt(x),
                "sign" => Math.Sign(x),
                "sin" => Math.Sin(x * Rad),
                "cos" => Math.Cos(x * Rad),
                "tan" => Math.Tan(x * Rad),
                _ => Math.Atan(x) / Rad,
            };
            return Value.FromNumber(Finite(r));
        }

        static Value Remap(NodeContext c)
        {
            double v = c.Number("value"), a = c.Number("from-min"), b = c.Number("from-max"), x = c.Number("to-min"), y = c.Number("to-max");
            double t = b == a ? 0 : (v - a) / (b - a);
            if (c.Bool("clamp")) t = Math.Max(0, Math.Min(1, t));
            return Value.FromNumber(x + (y - x) * t);
        }

        // ---- text

        static Value Case(NodeContext c)
        {
            string t = c.Text("text");
            switch (c.Enum("case"))
            {
                case "upper": return Value.FromText(t.ToUpperInvariant());
                case "lower": return Value.FromText(t.ToLowerInvariant());
                default:
                    var chars = t.ToLowerInvariant().ToCharArray();
                    bool start = true;
                    for (int i = 0; i < chars.Length; i++)
                    {
                        if (start && char.IsLetter(chars[i])) chars[i] = char.ToUpperInvariant(chars[i]);
                        start = char.IsWhiteSpace(chars[i]) || chars[i] == '-';
                    }
                    return Value.FromText(new string(chars));
            }
        }

        static Value Part(NodeContext c)
        {
            string t = c.Text("text");
            long start = Math.Max(0, Math.Min(t.Length, c.Integer("start")));
            long length = c.Integer("length");
            long end = length < 0 ? t.Length : Math.Min(t.Length, start + length);
            return Value.FromText(t.Substring((int)start, (int)Math.Max(0, end - start)));
        }

        static Value NumberAsText(NodeContext c)
        {
            int decimals = (int)Math.Max(0, Math.Min(10, c.Integer("decimals")));
            int digits = (int)Math.Max(0, Math.Min(20, c.Integer("digits")));
            double v = c.Number("value");
            string format = (digits > 0 ? new string('0', digits) : "0") + (decimals > 0 ? "." + new string('0', decimals) : "");
            return Value.FromText(v.ToString(format, CultureInfo.InvariantCulture));
        }

        static Value TimeAsText(NodeContext c)
        {
            double s = Math.Max(0, c.Number("seconds"));
            long whole = (long)Math.Floor(s);
            string text = c.Enum("format") switch
            {
                "h:mm:ss" => $"{whole / 3600}:{whole / 60 % 60:00}:{whole % 60:00}",
                "m:ss.cc" => $"{whole / 60}:{whole % 60:00}.{(long)Math.Floor((s - whole) * 100):00}",
                "s.c" => s.ToString("0.0", CultureInfo.InvariantCulture),
                _ => $"{whole / 60}:{whole % 60:00}",
            };
            return Value.FromText(text);
        }

        static Value Split(NodeContext c)
        {
            string t = c.Text("text"), separator = c.Text("separator");
            if (t.Length == 0) return Value.FromList(Array.Empty<Value>());
            var parts = separator.Length == 0 ? new[] { t } : t.Split(new[] { separator }, StringSplitOptions.None);
            var items = new Value[parts.Length];
            for (int i = 0; i < parts.Length; i++) items[i] = Value.FromText(parts[i].Trim());
            return Value.FromList(items);
        }

        // ---- colors (#RRGGBB or #RRGGBBAA, format §3)

        public static (double R, double G, double B, double A) ParseColor(string text)
        {
            static double Channel(string t, int at) => int.Parse(t.Substring(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            if (!Catalog.ColorText.IsValid(text)) return (1, 1, 1, 1);
            return (Channel(text, 1), Channel(text, 3), Channel(text, 5), text.Length >= 9 ? Channel(text, 7) : 1);
        }

        public static string ColorText(double r, double g, double b, double a)
        {
            static int Byte(double v) => (int)Math.Round(Math.Max(0, Math.Min(1, double.IsNaN(v) ? 0 : v)) * 255);
            string rgb = $"#{Byte(r):X2}{Byte(g):X2}{Byte(b):X2}";
            return Byte(a) == 255 ? rgb : rgb + Byte(a).ToString("X2", CultureInfo.InvariantCulture);
        }

        static Value Hsv(NodeContext c)
        {
            double h = c.Number("hue") % 360;
            if (h < 0) h += 360;
            double s = Math.Max(0, Math.Min(1, c.Number("saturation"))), v = Math.Max(0, Math.Min(1, c.Number("value")));
            double k = h / 60, chroma = v * s, x = chroma * (1 - Math.Abs(k % 2 - 1)), m = v - chroma;
            var (r, g, b) = (int)k switch
            {
                0 => (chroma, x, 0.0),
                1 => (x, chroma, 0.0),
                2 => (0.0, chroma, x),
                3 => (0.0, x, chroma),
                4 => (x, 0.0, chroma),
                _ => (chroma, 0.0, x),
            };
            return Value.FromText(ColorText(r + m, g + m, b + m, c.Number("a")));
        }

        static Value Mix(NodeContext c)
        {
            var a = ParseColor(c.Color("a"));
            var b = ParseColor(c.Color("b"));
            double t = Math.Max(0, Math.Min(1, c.Number("t")));
            return Value.FromText(ColorText(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t));
        }
    }
}
