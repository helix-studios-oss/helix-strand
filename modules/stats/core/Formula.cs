using System;
using System.Collections.Generic;
using System.Globalization;

namespace Strand.Modules.Stats
{
    /// <summary>Where a formula reads its names from: the stats and attributes of "self" and "target".</summary>
    public interface IFormulaScope
    {
        /// <summary>
        /// The value of <paramref name="name"/> on <paramref name="who"/> ("self" or "target"; "self" for a bare name),
        /// or false when there is no such value. "base" is the stat's own base inside a stat's formula.
        /// </summary>
        bool TryGet(string who, string name, out double value);

        /// <summary>A random number from 0 (included) to 1 (excluded).</summary>
        double Random();
    }

    /// <summary>
    /// A formula written as text, such as <c>self.attack * 2 - target.defense</c> or <c>roll(1, 20) + strength / 2</c>.
    /// Numbers, + - * / % ^, parentheses, one comparison (&lt; &lt;= &gt; &gt;= == !=, 1 when true, 0 when false), dice (2d6, d20), names of stats and attributes (bare or as self.name and
    /// target.name; write max_health for max-health), and the functions min, max, round, floor, ceil, abs, sqrt,
    /// clamp(x, low, high), random(low, high) and roll(dice, sides). Parsed once, evaluated many times.
    /// </summary>
    public sealed class Formula
    {
        readonly Node root;

        Formula(string text, Node root)
        {
            Text = text;
            this.root = root;
        }

        public string Text { get; }

        /// <summary>The names the formula reads, as "self.attack" or "target.defense".</summary>
        public IEnumerable<string> Names
        {
            get
            {
                var names = new List<string>();
                root.Collect(names);
                return names;
            }
        }

        public double Evaluate(IFormulaScope scope)
        {
            double v = root.Eval(scope, this);
            return double.IsNaN(v) || double.IsInfinity(v) ? 0 : v;
        }

        public static Formula Parse(string text)
        {
            if (TryParse(text, out var formula, out var error)) return formula;
            throw new FormatException(error);
        }

        public static bool TryParse(string text, out Formula formula, out string error)
        {
            formula = null!;
            try
            {
                var parser = new Parser(text ?? "");
                var root = parser.Comparison();
                parser.End();
                formula = new Formula(text ?? "", root);
                error = "";
                return true;
            }
            catch (FormatException e)
            {
                error = $"The formula '{text}' {e.Message}";
                return false;
            }
        }

        public override string ToString() => Text;

        // ---- parsing

        sealed class Parser
        {
            readonly string s;
            int i;

            public Parser(string s) { this.s = s; }

            public Node Comparison()
            {
                var left = Expression();
                Skip();
                if (i >= s.Length) return left;
                string op = s[i] == '<' || s[i] == '>' ? (i + 1 < s.Length && s[i + 1] == '=' ? s.Substring(i, 2) : s.Substring(i, 1))
                    : (s[i] == '=' || s[i] == '!') && i + 1 < s.Length && s[i + 1] == '=' ? s.Substring(i, 2) : "";
                if (op.Length == 0) return left;
                i += op.Length;
                return new Compare(op, left, Expression());
            }

            public Node Expression()
            {
                var left = Term();
                while (true)
                {
                    if (Eat('+')) left = new Binary('+', left, Term());
                    else if (Eat('-')) left = new Binary('-', left, Term());
                    else return left;
                }
            }

            Node Term()
            {
                var left = Power();
                while (true)
                {
                    if (Eat('*')) left = new Binary('*', left, Power());
                    else if (Eat('/')) left = new Binary('/', left, Power());
                    else if (Eat('%')) left = new Binary('%', left, Power());
                    else return left;
                }
            }

            Node Power()
            {
                var left = Unary();
                return Eat('^') ? new Binary('^', left, Power()) : left;
            }

            Node Unary()
            {
                if (Eat('-')) return new Binary('-', new Number(0), Unary());
                if (Eat('+')) return Unary();
                return Primary();
            }

            Node Primary()
            {
                Skip();
                if (i >= s.Length) throw new FormatException("ends too soon.");
                char c = s[i];
                if (Eat('('))
                {
                    var inner = Comparison();
                    Expect(')');
                    return inner;
                }
                if (char.IsDigit(c) || c == '.')
                {
                    double count = ReadNumber();
                    if (i < s.Length && (s[i] == 'd' || s[i] == 'D') && i + 1 < s.Length && char.IsDigit(s[i + 1]))
                    {
                        i++;
                        return new Dice(count, ReadNumber());
                    }
                    return new Number(count);
                }
                if (char.IsLetter(c) || c == '_')
                {
                    string name = ReadName();
                    // d20, d6: one die.
                    if ((name[0] == 'd' || name[0] == 'D') && name.Length > 1 && IsDigits(name, 1))
                        return new Dice(1, double.Parse(name.Substring(1), CultureInfo.InvariantCulture));
                    if (Eat('('))
                    {
                        var args = new List<Node>();
                        if (!Eat(')'))
                        {
                            do args.Add(Expression()); while (Eat(','));
                            Expect(')');
                        }
                        return Call.Make(name, args);
                    }
                    string lower = name.ToLowerInvariant();
                    if ((lower == "self" || lower == "target") && Eat('.')) return new Name(lower, ReadName());
                    return new Name("self", name);
                }
                throw new FormatException($"has '{c}' where a number or a name should be (at {i + 1}).");
            }

            public void End()
            {
                Skip();
                if (i < s.Length) throw new FormatException($"has '{s[i]}' left over (at {i + 1}).");
            }

            bool Eat(char c)
            {
                Skip();
                if (i < s.Length && s[i] == c) { i++; return true; }
                return false;
            }

            void Expect(char c)
            {
                if (!Eat(c)) throw new FormatException($"misses a '{c}'" + (i < s.Length ? $" (at {i + 1})." : " at its end."));
            }

            void Skip() { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

            double ReadNumber()
            {
                int start = i;
                while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
                if (!double.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
                    throw new FormatException($"has a bad number '{s.Substring(start, i - start)}'.");
                return v;
            }

            string ReadName()
            {
                Skip();
                int start = i;
                while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_')) i++;
                if (i == start) throw new FormatException($"misses a name (at {i + 1}).");
                return s.Substring(start, i - start);
            }

            static bool IsDigits(string t, int from)
            {
                for (int k = from; k < t.Length; k++) if (!char.IsDigit(t[k])) return false;
                return true;
            }
        }

        // ---- the tree

        abstract class Node
        {
            public abstract double Eval(IFormulaScope scope, Formula f);
            public virtual void Collect(List<string> names) { }
        }

        sealed class Number : Node
        {
            readonly double v;
            public Number(double v) { this.v = v; }
            public override double Eval(IFormulaScope scope, Formula f) => v;
        }

        sealed class Name : Node
        {
            readonly string who, name;
            public Name(string who, string name) { this.who = who; this.name = name; }

            public override double Eval(IFormulaScope scope, Formula f)
            {
                if (scope.TryGet(who, name, out var v)) return v;
                // max_health finds max-health.
                if (name.IndexOf('_') >= 0 && scope.TryGet(who, name.Replace('_', '-'), out v)) return v;
                throw new FormulaException($"The formula '{f.Text}' reads {(who == "self" ? "" : who + ".")}{name}, but {who} has no stat or attribute with that name.");
            }

            public override void Collect(List<string> names) => names.Add(who + "." + name);
        }

        sealed class Dice : Node
        {
            readonly double count, sides;
            public Dice(double count, double sides) { this.count = count; this.sides = sides; }
            public override double Eval(IFormulaScope scope, Formula f) => Roll(scope, count, sides);
        }

        sealed class Binary : Node
        {
            readonly char op;
            readonly Node a, b;
            public Binary(char op, Node a, Node b) { this.op = op; this.a = a; this.b = b; }

            public override double Eval(IFormulaScope scope, Formula f)
            {
                double x = a.Eval(scope, f), y = b.Eval(scope, f);
                switch (op)
                {
                    case '+': return x + y;
                    case '-': return x - y;
                    case '*': return x * y;
                    case '/': return y == 0 ? 0 : x / y;
                    case '%': return y == 0 ? 0 : x - y * Math.Floor(x / y);
                    default: return Math.Pow(x, y);
                }
            }

            public override void Collect(List<string> names) { a.Collect(names); b.Collect(names); }
        }

        sealed class Compare : Node
        {
            readonly string op;
            readonly Node a, b;
            public Compare(string op, Node a, Node b) { this.op = op; this.a = a; this.b = b; }

            public override double Eval(IFormulaScope scope, Formula f)
            {
                double x = a.Eval(scope, f), y = b.Eval(scope, f);
                bool r = op switch
                {
                    "<" => x < y,
                    "<=" => x <= y + 1e-9,
                    ">" => x > y,
                    ">=" => x >= y - 1e-9,
                    "==" => Math.Abs(x - y) < 1e-9,
                    _ => Math.Abs(x - y) >= 1e-9,
                };
                return r ? 1 : 0;
            }

            public override void Collect(List<string> names) { a.Collect(names); b.Collect(names); }
        }

        sealed class Call : Node
        {
            readonly Node[] args;
            readonly Func<IFormulaScope, double[], double> fn;

            Call(Node[] args, Func<IFormulaScope, double[], double> fn) { this.args = args; this.fn = fn; }

            public static Call Make(string name, List<Node> args)
            {
                string n = name.ToLowerInvariant();
                int count = args.Count;
                void Need(int min, int max)
                {
                    if (count < min || count > max)
                        throw new FormatException($"calls {name} with {count} value{(count == 1 ? "" : "s")}; it takes {(min == max ? min.ToString() : max == int.MaxValue ? $"{min} or more" : $"{min} to {max}")}.");
                }
                Func<IFormulaScope, double[], double> fn;
                switch (n)
                {
                    case "min": Need(1, int.MaxValue); fn = (_, v) => { double m = v[0]; foreach (var x in v) m = Math.Min(m, x); return m; }; break;
                    case "max": Need(1, int.MaxValue); fn = (_, v) => { double m = v[0]; foreach (var x in v) m = Math.Max(m, x); return m; }; break;
                    case "round": Need(1, 2); fn = (_, v) => v.Length > 1 ? Math.Round(v[0], (int)Math.Max(0, Math.Min(15, v[1])), MidpointRounding.AwayFromZero) : Math.Round(v[0], MidpointRounding.AwayFromZero); break;
                    case "floor": Need(1, 1); fn = (_, v) => Math.Floor(v[0]); break;
                    case "ceil": Need(1, 1); fn = (_, v) => Math.Ceiling(v[0]); break;
                    case "abs": Need(1, 1); fn = (_, v) => Math.Abs(v[0]); break;
                    case "sqrt": Need(1, 1); fn = (_, v) => v[0] <= 0 ? 0 : Math.Sqrt(v[0]); break;
                    case "clamp": Need(3, 3); fn = (_, v) => Math.Max(v[1], Math.Min(v[2], v[0])); break;
                    case "random": Need(0, 2); fn = (s, v) => v.Length == 0 ? s.Random() : v.Length == 1 ? s.Random() * v[0] : v[0] + s.Random() * (v[1] - v[0]); break;
                    case "roll": Need(1, 2); fn = (s, v) => v.Length == 1 ? Roll(s, 1, v[0]) : Roll(s, v[0], v[1]); break;
                    case "chance": Need(1, 1); fn = (s, v) => s.Random() * 100 < v[0] ? 1 : 0; break;
                    default: throw new FormatException($"calls '{name}', which is not a function. Functions: min, max, round, floor, ceil, abs, sqrt, clamp, random, roll, chance.");
                }
                return new Call(args.ToArray(), fn);
            }

            public override double Eval(IFormulaScope scope, Formula f)
            {
                var v = new double[args.Length];
                for (int k = 0; k < args.Length; k++) v[k] = args[k].Eval(scope, f);
                return fn(scope, v);
            }

            public override void Collect(List<string> names) { foreach (var a in args) a.Collect(names); }
        }

        static double Roll(IFormulaScope scope, double count, double sides)
        {
            int n = (int)Math.Max(0, Math.Min(1000, Math.Round(count)));
            int d = (int)Math.Max(0, Math.Round(sides));
            if (d == 0) return 0;
            double total = 0;
            for (int k = 0; k < n; k++) total += 1 + Math.Min(d - 1, (int)(scope.Random() * d));
            return total;
        }
    }

    /// <summary>A formula that cannot be worked out: it reads a name the object does not have, or a stat's formula reads itself.</summary>
    public sealed class FormulaException : Exception
    {
        public FormulaException(string message) : base(message) { }
    }
}
