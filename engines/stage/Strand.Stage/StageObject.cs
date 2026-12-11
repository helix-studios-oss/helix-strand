using System;
using System.Collections.Generic;
using System.Numerics;

namespace Strand.Stage
{
    /// <summary>
    /// An object of a running scene: a shape or sprite with a transform, a color, text, tags, a
    /// collider and Events. Positions are pixels with y down; the position is the center of the
    /// object, relative to its parent. Rotations are degrees, clockwise on screen.
    /// </summary>
    public sealed class StageObject
    {
        readonly List<StageObject> children = new List<StageObject>();
        readonly List<StageEvent> events = new List<StageEvent>();
        bool active;

        internal StageObject(StageWorld world, SceneObjectData data, StageObject? parent)
        {
            World = world;
            Data = data;
            Parent = parent;
            Name = data.Name;
            Position = data.Position;
            Size = data.Size;
            Rotation = data.Rotation;
            Scale = data.Scale;
            Shape = data.Shape;
            Sprite = data.Sprite;
            Color = data.Color;
            Text = data.Text;
            TextColor = data.TextColor;
            TextSize = data.TextSize;
            Layer = data.Layer;
            active = data.Active;
            Visible = data.Visible;
            Tags = new List<string>(data.Tags);
            Collider = data.Collider;
            Save = data.Save;
        }

        public StageWorld World { get; }

        /// <summary>What the object was made from: the scene file's data, or a copy for spawned objects.</summary>
        public SceneObjectData Data { get; }

        public string Name { get; set; }
        public StageObject? Parent { get; internal set; }
        public IReadOnlyList<StageObject> Children => children;
        public IReadOnlyList<StageEvent> Events => events;

        /// <summary>The center, relative to the parent (in the parent's rotated and scaled space).</summary>
        public Vector2 Position { get; set; }
        /// <summary>Width and height before scaling.</summary>
        public Vector2 Size { get; set; }
        /// <summary>Degrees, clockwise on screen, relative to the parent.</summary>
        public float Rotation { get; set; }
        public Vector2 Scale { get; set; }
        /// <summary><c>rect</c>, <c>ellipse</c>, <c>sprite</c> or <c>none</c>.</summary>
        public string Shape { get; set; }
        /// <summary>The sprite image, relative to the scene file.</summary>
        public string? Sprite { get; set; }
        /// <summary>Fill color, or the tint of a sprite. Its alpha also fades the object's text and children.</summary>
        public StageColor Color { get; set; }
        public string Text { get; set; }
        public StageColor TextColor { get; set; }
        public float TextSize { get; set; }
        /// <summary>Objects on higher layers are drawn in front and get clicks first.</summary>
        public int Layer { get; set; }
        public bool Visible { get; set; }
        public List<string> Tags { get; }
        /// <summary><c>none</c>, <c>area</c> or <c>solid</c>.</summary>
        public string Collider { get; set; }
        public SceneSaveData? Save { get; set; }
        public bool IsDestroyed { get; internal set; }

        /// <summary>The object's own active flag. Inactive objects and their children are not drawn, do not collide and their Events are off.</summary>
        public bool ActiveSelf => active;

        /// <summary>Active, and every parent is active too.</summary>
        public bool ActiveInHierarchy
        {
            get
            {
                for (var o = this; o != null; o = o.Parent)
                    if (!o.active || o.IsDestroyed) return false;
                return true;
            }
        }

        /// <summary>Visible, and every parent is visible too. Hidden objects still run their Events and collide.</summary>
        public bool VisibleInHierarchy => Visible && (Parent == null || Parent.VisibleInHierarchy);

        /// <summary>Turns the object on or off; its Events and those of its children follow.</summary>
        public void SetActive(bool value)
        {
            if (active == value || IsDestroyed) return;
            bool before = ActiveInHierarchy;
            active = value;
            if (ActiveInHierarchy != before) World.ActivityChanged(this);
        }

        /// <summary>Names from the scene root, joined with '/'.</summary>
        public string Path => Parent == null ? Name : Parent.Path + "/" + Name;

        public bool HasTag(string tag)
        {
            foreach (var t in Tags)
                if (string.Equals(t, tag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // ---- transforms

        /// <summary>From this object's space to the scene: scale, then rotate, then move, then the parent's.</summary>
        public Matrix3x2 WorldMatrix
        {
            get
            {
                var local = Matrix3x2.CreateScale(Scale) * Matrix3x2.CreateRotation(Rotation * (float)(Math.PI / 180)) * Matrix3x2.CreateTranslation(Position);
                return Parent == null ? local : local * Parent.WorldMatrix;
            }
        }

        public Vector2 WorldPosition
        {
            get => Parent == null ? Position : Vector2.Transform(Position, Parent.WorldMatrix);
            set
            {
                if (Parent == null) { Position = value; return; }
                Position = Matrix3x2.Invert(Parent.WorldMatrix, out var inverse) ? Vector2.Transform(value, inverse) : value;
            }
        }

        /// <summary>The rotation on screen: the sum of the rotations of the object and its parents.</summary>
        public float WorldRotation
        {
            get => Parent == null ? Rotation : Rotation + Parent.WorldRotation;
            set => Rotation = Parent == null ? value : value - Parent.WorldRotation;
        }

        /// <summary>The scale on screen: the product of the scales of the object and its parents.</summary>
        public Vector2 WorldScale => Parent == null ? Scale : Scale * Parent.WorldScale;

        /// <summary>The size on screen.</summary>
        public Vector2 WorldSize
        {
            get
            {
                var s = WorldScale;
                return new Vector2(Math.Abs(Size.X * s.X), Math.Abs(Size.Y * s.Y));
            }
        }

        /// <summary>The box on screen (rotation is ignored): top left and bottom right corners.</summary>
        public (Vector2 Min, Vector2 Max) Bounds
        {
            get
            {
                var c = WorldPosition;
                var half = WorldSize / 2;
                return (c - half, c + half);
            }
        }

        /// <summary>The opacity on screen: the alpha of the object's color times its parents'.</summary>
        public float WorldAlpha => Parent == null ? Color.A : Color.A * Parent.WorldAlpha;

        /// <summary>True when the point is inside the object's box, or its ellipse.</summary>
        public bool Contains(Vector2 point)
        {
            var (min, max) = Bounds;
            if (point.X < min.X || point.Y < min.Y || point.X > max.X || point.Y > max.Y) return false;
            if (Shape != "ellipse") return true;
            var c = (min + max) / 2;
            var r = (max - min) / 2;
            if (r.X <= 0 || r.Y <= 0) return false;
            float dx = (point.X - c.X) / r.X, dy = (point.Y - c.Y) / r.Y;
            return dx * dx + dy * dy <= 1;
        }

        /// <summary>True when the boxes of two objects overlap (touching edges do not count).</summary>
        public bool Overlaps(StageObject other) => Overlaps(other, 0);

        internal bool Overlaps(StageObject other, float slack)
        {
            var (a0, a1) = Bounds;
            var (b0, b1) = other.Bounds;
            return a0.X < b1.X + slack && b0.X < a1.X + slack && a0.Y < b1.Y + slack && b0.Y < a1.Y + slack;
        }

        // ---- hierarchy

        /// <summary>True when this is the object or one of its parents.</summary>
        public bool IsSelfOrChildOf(StageObject other)
        {
            for (var o = this; o != null; o = o.Parent)
                if (o == other) return true;
            return false;
        }

        /// <summary>A child by relative path, such as "Light" or "Panel/Button"; ".." goes up.</summary>
        public StageObject? Find(string path)
        {
            StageObject? at = this;
            foreach (var part in path.Split('/'))
            {
                if (at == null) return null;
                if (part.Length == 0 || part == ".") continue;
                if (part == "..") { at = at.Parent; continue; }
                at = at.Child(part);
            }
            return at == this ? null : at;
        }

        public StageObject? Child(string name)
        {
            foreach (var c in children)
                if (!c.IsDestroyed && c.Name == name) return c;
            return null;
        }

        internal void AddChild(StageObject child) => children.Add(child);
        internal void RemoveChild(StageObject child) => children.Remove(child);
        internal void AddEvent(StageEvent ev) => events.Add(ev);

        /// <summary>This object and every descendant, parents first.</summary>
        public IEnumerable<StageObject> SelfAndDescendants()
        {
            yield return this;
            foreach (var c in children.ToArray())
                foreach (var d in c.SelfAndDescendants())
                    yield return d;
        }

        public override string ToString() => Path;
    }
}
