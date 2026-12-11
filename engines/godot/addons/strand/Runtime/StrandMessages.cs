#nullable enable
using System.Collections.Generic;
using Godot;

namespace Strand.GodotEngine
{
    /// <summary>The on-screen messages of Show message: up to four boxes at the bottom of the screen.</summary>
    public partial class StrandMessages : CanvasLayer
    {
        const int MaxMessages = 4;

        sealed class Message
        {
            public string Text = "";
            public double Left;
            public PanelContainer Box = null!;
        }

        readonly List<Message> shown = new List<Message>();
        readonly List<string> texts = new List<string>();
        VBoxContainer? column;

        public StrandMessages()
        {
            Layer = 100;
            Name = "Messages";
        }

        /// <summary>The texts on screen, oldest first.</summary>
        public IReadOnlyList<string> Texts
        {
            get
            {
                texts.Clear();
                foreach (var m in shown) texts.Add(m.Text);
                return texts;
            }
        }

        VBoxContainer Column()
        {
            if (column != null) return column;
            var margin = new MarginContainer { Name = "Margin", MouseFilter = Control.MouseFilterEnum.Ignore };
            margin.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            margin.AddThemeConstantOverride("margin_bottom", 28);
            margin.AddThemeConstantOverride("margin_left", 20);
            margin.AddThemeConstantOverride("margin_right", 20);
            AddChild(margin);
            column = new VBoxContainer
            {
                Name = "Column",
                Alignment = BoxContainer.AlignmentMode.End,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            };
            column.AddThemeConstantOverride("separation", 8);
            margin.AddChild(column);
            return column;
        }

        /// <summary>Shows a message for a number of seconds. The same text again restarts its timer.</summary>
        public void Show(string text, double seconds)
        {
            for (int i = shown.Count - 1; i >= 0; i--)
                if (shown[i].Text == text) Remove(i);
            var box = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            var style = new StyleBoxFlat
            {
                BgColor = new Color(0.08f, 0.07f, 0.12f, 0.86f),
                BorderColor = new Color(0.65f, 0.55f, 0.98f, 0.9f),
                ContentMarginLeft = 18, ContentMarginRight = 18, ContentMarginTop = 10, ContentMarginBottom = 10,
            };
            style.SetBorderWidthAll(1);
            style.SetCornerRadiusAll(8);
            box.AddThemeStyleboxOverride("panel", style);
            var label = new Label
            {
                Text = text,
                HorizontalAlignment = HorizontalAlignment.Center,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                CustomMinimumSize = new Vector2(Mathf.Min(560, text.Length * 11 + 40), 0),
            };
            label.AddThemeFontSizeOverride("font_size", 20);
            box.AddChild(label);
            Column().AddChild(box);
            shown.Add(new Message { Text = text, Left = Mathf.Max(0.1, seconds), Box = box });
            while (shown.Count > MaxMessages) Remove(0);
        }

        /// <summary>Counts down the messages in real time.</summary>
        public void Step(double realDelta)
        {
            for (int i = shown.Count - 1; i >= 0; i--)
            {
                shown[i].Left -= realDelta;
                if (shown[i].Left <= 0) Remove(i);
            }
        }

        void Remove(int index)
        {
            var box = shown[index].Box;
            shown.RemoveAt(index);
            if (IsInstanceValid(box)) box.QueueFree();
        }
    }
}
