#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Strand.Values;

namespace Strand.GodotEngine
{
    /// <summary>Converts between Strand Values and Godot Variants.</summary>
    public static class StrandVariants
    {
        /// <summary>
        /// A Godot value as a Strand Value: numbers, text, booleans, vectors (Vector2/3/4 and their
        /// integer forms), colors as "#RRGGBBAA" text, arrays as lists, and nodes as object references
        /// by their absolute path.
        /// </summary>
        public static Value ToValue(Variant v)
        {
            switch (v.VariantType)
            {
                case Variant.Type.Nil: return Value.Null;
                case Variant.Type.Bool: return Value.FromBool(v.AsBool());
                case Variant.Type.Int: return Value.FromNumber(v.AsInt64());
                case Variant.Type.Float: return Value.FromNumber(v.AsDouble());
                case Variant.Type.String:
                case Variant.Type.StringName:
                case Variant.Type.NodePath:
                    return Value.FromText(v.AsString());
                case Variant.Type.Vector2: { var x = v.AsVector2(); return Value.FromVector(x.X, x.Y); }
                case Variant.Type.Vector2I: { var x = v.AsVector2I(); return Value.FromVector(x.X, x.Y); }
                case Variant.Type.Vector3: { var x = v.AsVector3(); return Value.FromVector(x.X, x.Y, x.Z); }
                case Variant.Type.Vector3I: { var x = v.AsVector3I(); return Value.FromVector(x.X, x.Y, x.Z); }
                case Variant.Type.Vector4: { var x = v.AsVector4(); return Value.FromVector(x.X, x.Y, x.Z, x.W); }
                case Variant.Type.Quaternion: { var x = v.AsQuaternion(); return Value.FromVector(x.X, x.Y, x.Z, x.W); }
                case Variant.Type.Color: return Value.FromText(ColorText(v.AsColor()));
                case Variant.Type.Array:
                {
                    var items = new List<Value>();
                    foreach (var item in v.AsGodotArray()) items.Add(ToValue(item));
                    return Value.FromList(items);
                }
                case Variant.Type.Object:
                    return v.AsGodotObject() is Node n && GodotObject.IsInstanceValid(n) && n.IsInsideTree()
                        ? Value.FromReference(new Reference("object", n.GetPath().ToString()))
                        : v.AsGodotObject() is Resource r && GodotObject.IsInstanceValid(r) && r.ResourcePath.Length > 0
                            ? Value.FromReference(new Reference("asset", r.ResourcePath))
                            : Value.Null;
                default:
                    return Value.FromText(v.ToString());
            }
        }

        /// <summary>A Strand Value as a Godot value, without a target type.</summary>
        public static Variant ToVariant(Value v)
        {
            switch (v.Kind)
            {
                case ValueKind.Null: return default;
                case ValueKind.Bool: return v.AsBool;
                case ValueKind.Number: return v.AsNumber;
                case ValueKind.Text: return v.AsText;
                case ValueKind.Vector:
                {
                    var c = v.AsVector;
                    return c.Count switch
                    {
                        2 => new Vector2((float)c[0], (float)c[1]),
                        3 => new Vector3((float)c[0], (float)c[1], (float)c[2]),
                        4 => new Vector4((float)c[0], (float)c[1], (float)c[2], (float)c[3]),
                        _ => default,
                    };
                }
                case ValueKind.List:
                {
                    var array = new Godot.Collections.Array();
                    foreach (var item in v.AsList) array.Add(ToVariant(item));
                    return array;
                }
                case ValueKind.Reference:
                    return v.AsReference.Path;
                default:
                    return default;
            }
        }

        /// <summary>
        /// A Strand Value converted to the type of an existing Godot value, so "Set property" can write
        /// numbers into ints, "#FF0000" into colors and [x, y] into Vector2i.
        /// </summary>
        public static Variant ToVariantLike(Value v, Variant.Type type)
        {
            try
            {
                switch (type)
                {
                    case Variant.Type.Int:
                        if (v.Kind == ValueKind.Number) return (long)Math.Round(v.AsNumber);
                        if (v.Kind == ValueKind.Bool) return v.AsBool ? 1L : 0L;
                        break;
                    case Variant.Type.Float:
                        if (v.Kind == ValueKind.Number) return v.AsNumber;
                        break;
                    case Variant.Type.Bool:
                        if (v.Kind == ValueKind.Bool) return v.AsBool;
                        if (v.Kind == ValueKind.Number) return v.AsNumber != 0;
                        break;
                    case Variant.Type.String:
                        return v.Kind == ValueKind.Text ? v.AsText : v.ToText();
                    case Variant.Type.StringName:
                        return new StringName(v.Kind == ValueKind.Text ? v.AsText : v.ToText());
                    case Variant.Type.NodePath:
                        return new NodePath(v.Kind == ValueKind.Text ? v.AsText : v.ToText());
                    case Variant.Type.Color:
                        if (v.Kind == ValueKind.Text) return ToColor(v.AsText);
                        if (v.Kind == ValueKind.Vector && v.AsVector.Count >= 3)
                        {
                            var c = v.AsVector;
                            return new Color((float)c[0], (float)c[1], (float)c[2], c.Count > 3 ? (float)c[3] : 1f);
                        }
                        break;
                    case Variant.Type.Vector2:
                        if (v.Kind == ValueKind.Vector && v.AsVector.Count >= 2) return new Vector2((float)v.AsVector[0], (float)v.AsVector[1]);
                        break;
                    case Variant.Type.Vector2I:
                        if (v.Kind == ValueKind.Vector && v.AsVector.Count >= 2) return new Vector2I((int)Math.Round(v.AsVector[0]), (int)Math.Round(v.AsVector[1]));
                        break;
                    case Variant.Type.Vector3:
                        if (v.Kind == ValueKind.Vector && v.AsVector.Count >= 2)
                            return new Vector3((float)v.AsVector[0], (float)v.AsVector[1], v.AsVector.Count > 2 ? (float)v.AsVector[2] : 0f);
                        break;
                    case Variant.Type.Vector3I:
                        if (v.Kind == ValueKind.Vector && v.AsVector.Count >= 3)
                            return new Vector3I((int)Math.Round(v.AsVector[0]), (int)Math.Round(v.AsVector[1]), (int)Math.Round(v.AsVector[2]));
                        break;
                }
            }
            catch (Exception) { }
            return ToVariant(v);
        }

        /// <summary>Parses "#RGB", "#RRGGBB" or "#RRGGBBAA" (and Godot color names) into a Color.</summary>
        public static Color ToColor(string text)
        {
            if (Strand.Catalog.ColorText.TryParse(text, out var r, out var g, out var b, out var a))
                return new Color((float)r, (float)g, (float)b, (float)a);
            return Color.FromString(text, Colors.White);
        }

        /// <summary>A Color as "#RRGGBB", or "#RRGGBBAA" when it is not opaque.</summary>
        public static string ColorText(Color c)
        {
            string Hex(float f) => ((int)Math.Round(Mathf.Clamp(f, 0f, 1f) * 255)).ToString("X2", CultureInfo.InvariantCulture);
            return "#" + Hex(c.R) + Hex(c.G) + Hex(c.B) + (c.A < 0.999f ? Hex(c.A) : "");
        }
    }
}
