#nullable enable
// Without Unity UI (com.unity.ugui) the window settings are unused.
#pragma warning disable CS0414
using System.Collections.Generic;
using System.Text;
using Strand.Modules.Input;
using UnityEngine;
#if STRAND_UGUI
using Strand.Unity;
using UnityEngine.UI;
#endif

namespace Strand.Modules.Dialogue
{
    /// <summary>
    /// The dialogue box: the speaker's name and portrait, the line typed letter by letter (with its
    /// voice or babble, and its gesture), the options of a Choice with their timer, the history of the
    /// conversation and speech bubbles. The continue input finishes the typing, then goes on; number
    /// keys, the arrows or a click pick an option. Its look follows the dialogue style: classic, chat,
    /// pixel or neon. Strand adds one to the scene with the first line; add it yourself to change its settings.
    /// </summary>
    [AddComponentMenu("Strand/Dialogue UI")]
    [DisallowMultipleComponent]
    public sealed class StrandDialogueUI : MonoBehaviour
    {
        [Tooltip("Letters typed per second. 0 shows the whole line at once.")]
        [Min(0)]
        [SerializeField] float lettersPerSecond = 50f;
        [Tooltip("Input that finishes typing and goes on (input bindings, separated by |).")]
        [SerializeField] string continueInput = "<Keyboard>/space|<Keyboard>/enter|<Mouse>/leftButton|<Gamepad>/buttonSouth";
        [Tooltip("Input that moves the highlighted option.")]
        [SerializeField] string upInput = "<Keyboard>/upArrow|<Keyboard>/w|<Gamepad>/dpad/up";
        [SerializeField] string downInput = "<Keyboard>/downArrow|<Keyboard>/s|<Gamepad>/dpad/down";
        [Tooltip("Input that shows and hides what was said so far in the conversation.")]
        [SerializeField] string historyInput = "<Keyboard>/h|<Gamepad>/buttonNorth";
        [Tooltip("Volume of voices and babble.")]
        [Range(0, 1)]
        [SerializeField] float volume = 0.8f;
        [SerializeField] int sortingOrder = 60;

        DialogueService? service;
        DialogueLine? line;
        StrandDialogueActor? actor;
        string rich = "";
        int letters, shownFrame = -1, highlighted, babbled;
        float typed, choiceStart;
        double choiceSeconds;
        bool clearing, historyOpen;
        readonly List<DialogueOption> options = new List<DialogueOption>();
        readonly Dictionary<string, bool> held = new Dictionary<string, bool>();

        AudioSource? voice, blip;
        bool hadVoice, hadGesture, gestureStarted, gestureDone = true;
        Animator? gestureAnimator;
        int gestureLayer, gestureHash, resumeHash;

        /// <summary>True while the box is on screen.</summary>
        public bool IsShowing => line != null || options.Count > 0;

        /// <summary>True while the history of the conversation is open.</summary>
        public bool HistoryOpen => historyOpen;

        /// <summary>The box in the open scenes, or a new one when <paramref name="create"/> is true.</summary>
        public static StrandDialogueUI? Find(bool create)
        {
#if STRAND_UGUI
            var ui = FindAnyObjectByType<StrandDialogueUI>(FindObjectsInactive.Include);
            if (ui != null) return ui;
            return create ? new GameObject("Strand Dialogue UI").AddComponent<StrandDialogueUI>() : null;
#else
            return null;
#endif
        }

        public void ShowLine(DialogueService dialogue, DialogueLine newLine)
        {
            service = dialogue;
            FinishLine();
            clearing = false;
            line = newLine;
            rich = DialogueMarkup.ToRich(newLine.Text);
            letters = DialogueMarkup.VisibleLength(rich);
            options.Clear();
            typed = lettersPerSecond > 0 ? 0 : float.MaxValue;
            babbled = -1000;
            shownFrame = Time.frameCount;
            var speaker = StrandSpeaker.Of(newLine.Speaker);
            actor = speaker != null ? speaker.Actor : null;
            PlayVoice(newLine.Voice as AudioClip);
            StartGesture(newLine, speaker);
#if STRAND_UGUI
            Build();
            frame!.gameObject.SetActive(true);
            DrawLine();
            DrawChoices();
#endif
        }

        /// <summary>Shows a Choice's options below the last line; <paramref name="seconds"/> &gt; 0 shows a timer.</summary>
        public void ShowChoices(DialogueService dialogue, IReadOnlyList<DialogueOption> choices, double seconds)
        {
            service = dialogue;
            clearing = false;
            options.Clear();
            options.AddRange(choices);
            highlighted = Mathf.Max(0, options.FindIndex(o => o.Enabled));
            choiceSeconds = seconds;
            choiceStart = Time.unscaledTime;
            typed = float.MaxValue; // the line above the options shows whole
            shownFrame = Time.frameCount;
#if STRAND_UGUI
            Build();
            frame!.gameObject.SetActive(true);
            DrawLine();
            DrawChoices();
#endif
        }

        /// <summary>
        /// Between lines. The box stays until the end of the frame, so a Choice right after a line keeps
        /// the line above its options; anything else in between hides it.
        /// </summary>
        public void ClearLine()
        {
            FinishLine();
            clearing = true;
        }

        public void Hide()
        {
            FinishLine();
            clearing = false;
            line = null;
            options.Clear();
            SetHistory(false);
#if STRAND_UGUI
            people.Clear();
            if (frame != null) frame.gameObject.SetActive(false);
            if (chat != null) StrandUI.Clear(chat);
            if (choiceList != null) StrandUI.Clear(choiceList);
#endif
        }

        bool Pressed(string binding)
        {
            bool now = !string.IsNullOrEmpty(binding) && InputBinding.IsHeld(binding);
            held.TryGetValue(binding, out bool before);
            held[binding] = now;
            return now && !before;
        }

        void Update()
        {
            bool next = Pressed(continueInput), up = Pressed(upInput), down = Pressed(downInput), toggleHistory = Pressed(historyInput);
            int number = -1;
            for (int i = 0; i < 9; i++)
                if (Pressed("<Keyboard>/" + (i + 1))) number = i;
            TrackGesture();
            if (service == null || !IsShowing || clearing || Time.frameCount == shownFrame) { Animate(); return; }

            if (toggleHistory) SetHistory(!historyOpen);
            else if (historyOpen) { if (next) SetHistory(false); }
            else if (options.Count > 0)
            {
                if (number >= 0 && number < options.Count) Pick(number);
                else if (up) Move(-1);
                else if (down) Move(1);
                else if (next && !PointerOverOption()) Pick(highlighted);
            }
            else if (line != null)
            {
                bool typing = typed < letters;
                if (next)
                {
                    if (typing) typed = float.MaxValue;
                    else service.Continue();
                }
                else if (!typing && line.Seconds <= 0 && EndedByItself()) service.Continue();
            }
            Animate();
        }

        void LateUpdate()
        {
            if (clearing)
            {
                clearing = false;
                line = null;
                options.Clear();
#if STRAND_UGUI
                if (box != null) box.gameObject.SetActive(false);
                if (choiceList != null) StrandUI.Clear(choiceList);
#endif
            }
#if STRAND_UGUI
            PlaceBubbles();
#endif
        }

        /// <summary>A line set to end with its voice or gesture: true once that ended (without one, it waits for the player).</summary>
        bool EndedByItself() => line!.Until switch
        {
            "voice" => hadVoice && voice != null && !voice.isPlaying,
            "gesture" => hadGesture && gestureDone,
            _ => false,
        };

        void Move(int direction)
        {
            for (int step = 1; step <= options.Count; step++)
            {
                int i = ((highlighted + direction * step) % options.Count + options.Count) % options.Count;
                if (!options[i].Enabled) continue;
                highlighted = i;
                break;
            }
            Highlight();
        }

        void Pick(int index)
        {
            if (service == null || index < 0 || index >= options.Count || !options[index].Enabled) return;
            service.Choose(index);
        }

        void Animate()
        {
            if (line != null && typed < letters)
            {
                typed += lettersPerSecond * Time.unscaledDeltaTime;
                Babble();
            }
            Paint();
        }

        // ---- voice, babble and gesture

        AudioSource Source()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            return source;
        }

        void PlayVoice(AudioClip? clip)
        {
            hadVoice = clip != null;
            if (clip == null) return;
            voice ??= Source();
            voice.clip = clip;
            voice.volume = volume;
            voice.Play();
        }

        void Babble()
        {
            if (hadVoice || actor == null || !actor.Babble) return;
            int now = Mathf.Min(letters, Mathf.FloorToInt(typed));
            if (now - babbled < actor.BabbleEvery) return;
            babbled = now;
            blip ??= Source();
            var clips = actor.BabbleClips;
            var clip = clips.Length > 0 ? clips[Random.Range(0, clips.Length)] : null;
            float spread = actor.BabbleVariation;
            blip.pitch = actor.BabblePitch * (1f + Random.Range(-spread, spread));
            blip.PlayOneShot(clip != null ? clip : Tone, volume * 0.6f);
        }

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static AudioClip? tone;

        /// <summary>A short blip, for actors that babble without their own sounds.</summary>
        static AudioClip Tone
        {
            get
            {
                if (tone != null) return tone;
                const int rate = 44100, count = rate / 22;
                var data = new float[count];
                for (int i = 0; i < count; i++)
                {
                    float t = (float)i / rate, envelope = Mathf.Sin(Mathf.PI * i / count);
                    data[i] = 0.3f * envelope * (Mathf.Sin(2 * Mathf.PI * 520 * t) + 0.3f * Mathf.Sin(2 * Mathf.PI * 1040 * t));
                }
                tone = AudioClip.Create("Strand Babble", count, 1, rate, false);
                tone.SetData(data, 0);
                return tone;
            }
        }

        /// <summary>Plays the line's gesture: an Animator trigger of that name, else a state on the speaker's gesture layer (or the first layer that has it).</summary>
        void StartGesture(DialogueLine newLine, StrandSpeaker? speaker)
        {
            hadGesture = false;
            gestureDone = true;
            gestureAnimator = null;
            var go = StrandSpeaker.GameObjectOf(newLine.Speaker);
            if (string.IsNullOrEmpty(newLine.Gesture) || go == null) return;
            var a = go.GetComponentInChildren<Animator>();
            if (a == null || a.runtimeAnimatorController == null || !a.isActiveAndEnabled) return;
            int hash = Animator.StringToHash(newLine.Gesture);
            foreach (var p in a.parameters)
                if (p.nameHash == hash && p.type == AnimatorControllerParameterType.Trigger) { a.SetTrigger(hash); return; }
            int layer = -1;
            if (speaker != null && speaker.GestureLayer.Length > 0)
            {
                int named = a.GetLayerIndex(speaker.GestureLayer);
                if (named >= 0 && a.HasState(named, hash)) layer = named;
            }
            for (int i = 0; layer < 0 && i < a.layerCount; i++)
                if (a.HasState(i, hash)) layer = i;
            if (layer < 0)
            {
                Debug.LogWarning($"[Strand] {go.name} has no Animator state or trigger named '{newLine.Gesture}' for its gesture.", go);
                return;
            }
            resumeHash = a.GetCurrentAnimatorStateInfo(layer).fullPathHash;
            a.CrossFadeInFixedTime(hash, 0.15f, layer);
            gestureAnimator = a;
            gestureLayer = layer;
            gestureHash = hash;
            gestureStarted = false;
            gestureDone = false;
            hadGesture = true;
        }

        void TrackGesture()
        {
            if (gestureAnimator == null || gestureDone) return;
            var state = gestureAnimator.GetCurrentAnimatorStateInfo(gestureLayer);
            if (state.shortNameHash == gestureHash)
            {
                gestureStarted = true;
                if (!state.loop && state.normalizedTime >= 1f) gestureDone = true;
            }
            else if (gestureStarted && !gestureAnimator.IsInTransition(gestureLayer)) gestureDone = true;
        }

        /// <summary>The line is over: its voice stops, and a gesture that loops (or hangs on its last frame) goes back to what played before.</summary>
        void FinishLine()
        {
            if (voice != null) voice.Stop();
            if (gestureAnimator != null)
            {
                var state = gestureAnimator.GetCurrentAnimatorStateInfo(gestureLayer);
                if (state.shortNameHash == gestureHash && (state.loop || state.normalizedTime >= 1f))
                    gestureAnimator.CrossFadeInFixedTime(resumeHash, 0.2f, gestureLayer);
            }
            gestureAnimator = null;
        }

        // ---- speech bubbles

        /// <summary>A bubble over a speaker's head for some seconds; a new one from the same speaker replaces it.</summary>
        public void ShowBubble(object speaker, string text, double seconds)
        {
#if STRAND_UGUI
            var go = StrandSpeaker.GameObjectOf(speaker);
            if (go == null) return;
            Build();
            if (bubbles.TryGetValue(go, out var old)) { if (old.Rect != null) Destroy(old.Rect.gameObject); bubbles.Remove(go); }
            string content = DialogueMarkup.ToRich(text);
            var who = StrandSpeaker.Of(go);
            var rect = StrandUI.Rect("Bubble " + go.name, bubbleLayer!, Vector2.zero, Vector2.zero, Vector2.zero);
            rect.pivot = new Vector2(0.5f, 0);
            var tail = StrandUI.Rect("Tail", rect, new Vector2(0.5f, 0), new Vector2(0, -6), new Vector2(14, 14));
            tail.localRotation = Quaternion.Euler(0, 0, 45);
            StrandUI.Panel(tail, StrandUI.Surface, roundedCorners: false);
            var panel = StrandUI.Panel(rect, StrandUI.Surface);
            if (who != null)
            {
                var edge = panel.gameObject.AddComponent<Outline>();
                edge.effectColor = new Color(who.Color.r, who.Color.g, who.Color.b, 0.8f);
                edge.effectDistance = new Vector2(2, -2);
            }
            var label = StrandUI.Text(StrandUI.Fill("Text", rect, 10), content, 17, StrandUI.TextColor, TextAnchor.MiddleCenter);
            rect.sizeDelta = Measure(label, content, 300) + new Vector2(22, 20);
            bubbles[go] = new Bubble
            {
                Target = go.transform,
                Rect = rect,
                Group = rect.gameObject.AddComponent<CanvasGroup>(),
                Until = Time.unscaledTime + (float)System.Math.Max(0.1, seconds),
                Height = HeadHeight(go, who),
            };
            PlaceBubbles();
#endif
        }

        static float HeadHeight(GameObject go, StrandSpeaker? speaker)
        {
            if (speaker != null && speaker.BubbleHeight > 0) return speaker.BubbleHeight;
            float top = float.MinValue;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
                if (r.enabled && !(r is ParticleSystemRenderer) && !(r is TrailRenderer) && !(r is LineRenderer)) top = Mathf.Max(top, r.bounds.max.y);
            return top == float.MinValue ? 2f : top - go.transform.position.y + 0.3f;
        }

        // ---- history

        void SetHistory(bool open)
        {
            historyOpen = open && service != null;
#if STRAND_UGUI
            if (history == null) return;
            history.gameObject.SetActive(historyOpen);
            if (!historyOpen || service == null) return;
            // The newest entries that fit, oldest first.
            string text = "";
            var entries = service.History;
            float room = ((RectTransform)historyText!.transform).rect.height;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                string candidate = Entry(entries[i]) + (text.Length > 0 ? "\n" + text : "");
                if (text.Length > 0 && Measure(historyText, candidate, ((RectTransform)historyText.transform).rect.width).y > room) break;
                text = candidate;
            }
            historyText.text = text;
#endif
        }

        static string Entry(DialogueEntry e)
        {
            string text = DialogueMarkup.ToRich(e.Text);
            if (e.Choice) return "<color=#A78BFA>▸ " + text + "</color>";
            if (e.Name.Length == 0) return "<i>" + text + "</i>";
            return new StringBuilder().Append("<b>").Append(e.Name).Append(":</b>  ").Append(text).ToString();
        }

#if STRAND_UGUI
        sealed class Look
        {
            public string Id = "classic";
            public Color Panel, Option, OptionHigh, Text, Muted, Glow;
            public bool Rounded = true, NameTag = true, Upper, Neon;
            public int Border;
        }

        static Look LookOf(string style) => style switch
        {
            "pixel" => new Look
            {
                Id = style, Panel = StrandUI.Hex("#101018"), Option = StrandUI.Hex("#101018"), OptionHigh = StrandUI.Hex("#34347A"),
                Text = Color.white, Muted = StrandUI.Hex("#8A8AA6"), Rounded = false, Border = 4, Upper = true,
            },
            "neon" => new Look
            {
                Id = style, Panel = new Color(0.02f, 0.02f, 0.07f, 0.9f), Option = new Color(0.03f, 0.03f, 0.1f, 0.92f), OptionHigh = new Color(0.13f, 0.83f, 0.93f, 0.3f),
                Text = StrandUI.Hex("#E8FBFF"), Muted = StrandUI.Hex("#6E8A99"), NameTag = false, Neon = true, Glow = StrandUI.Hex("#22D3EE"),
            },
            "chat" => new Look { Id = style, Panel = StrandUI.Raised, Option = StrandUI.Raised, OptionHigh = StrandUI.AccentDark, Text = StrandUI.TextColor, Muted = StrandUI.Muted },
            _ => new Look { Panel = StrandUI.Surface, Option = StrandUI.Raised, OptionHigh = StrandUI.AccentDark, Text = StrandUI.TextColor, Muted = StrandUI.Muted },
        };

        sealed class Bubble
        {
            public Transform Target = null!;
            public RectTransform Rect = null!;
            public CanvasGroup Group = null!;
            public float Until, Height;
        }

        const int ChatLines = 5;

        Canvas? canvas;
        RectTransform? frame, box, choiceList, portraitFrame, chat, bubbleLayer, history;
        Image? portrait, nameTagPanel, timerFill;
        Text? nameTag, body, more, historyText;
        Look look = new Look();
        string built = "";
        readonly List<Outline> glows = new List<Outline>();
        readonly List<(Image Back, Text Label)> choiceViews = new List<(Image, Text)>();
        readonly Dictionary<string, (Color Color, Sprite? Portrait)> people = new Dictionary<string, (Color, Sprite?)>();
        readonly Dictionary<GameObject, Bubble> bubbles = new Dictionary<GameObject, Bubble>();

        /// <summary>The style the box was last built in.</summary>
        public string Style => built;

        void Build()
        {
            string style = service?.Style ?? "classic";
            if (canvas == null)
            {
                canvas = StrandUI.Canvas("Dialogue", sortingOrder, transform);
                bubbleLayer = StrandUI.Fill("Bubbles", canvas.transform);
                BuildHistory();
            }
            if (frame != null && built == style) return;
            bool wasOpen = frame != null && frame.gameObject.activeSelf;
            if (frame != null) { frame.gameObject.SetActive(false); Destroy(frame.gameObject); }
            built = style;
            look = LookOf(style);
            glows.Clear();
            choiceViews.Clear();
            box = chat = portraitFrame = null;
            body = more = nameTag = null;
            frame = StrandUI.Fill("Frame " + style, canvas.transform);
            frame.SetSiblingIndex(1); // above bubbles, below the history
            if (look.Id == "chat") chat = StrandUI.Rect("Chat", frame, Vector2.zero, new Vector2(40, 24), new Vector2(700, 520));
            else BuildBox();
            choiceList = StrandUI.Rect("Choices", frame, new Vector2(1, 0), new Vector2(look.Id == "chat" ? -40 : -120, look.Id == "chat" ? 24 : 214), new Vector2(460, 0));
            StrandUI.Column(choiceList, 8);
            choiceList.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.LowerRight;
            choiceList.pivot = new Vector2(1, 0);
            frame.gameObject.SetActive(wasOpen);
        }

        void BuildBox()
        {
            box = StrandUI.Rect("Box", frame!, new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(1040, 176));
            Decorate(StrandUI.Panel(box, look.Panel, look.Rounded));

            portraitFrame = StrandUI.Rect("Portrait", box, new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(140, 140));
            Decorate(StrandUI.Panel(portraitFrame, look.Neon ? look.Option : StrandUI.Raised, look.Rounded));
            portrait = StrandUI.Fill("Image", portraitFrame, 6).gameObject.AddComponent<Image>();
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;

            var tag = StrandUI.Rect("Name", box, new Vector2(0, 1), new Vector2(18, look.NameTag ? 20 : -4), new Vector2(240, 36));
            nameTagPanel = StrandUI.Panel(tag, StrandUI.AccentDark, look.Rounded);
            if (look.Border > 0) Decorate(nameTagPanel);
            nameTag = StrandUI.Text(StrandUI.Fill("Text", tag, 6), "", look.NameTag ? 18 : 20, look.Text, look.NameTag ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft, bold: true);
            if (look.Neon) Glow(nameTag, 0.45f, 1.5f);

            body = StrandUI.Text(StrandUI.Rect("Text", box, new Vector2(0, 1), new Vector2(28, -30), new Vector2(980, 120)), "", 22, look.Text);
            if (look.Neon) Glow(body, 0.25f, 1f);
            more = StrandUI.Text(StrandUI.Rect("More", box, new Vector2(1, 0), new Vector2(-18, 10), new Vector2(30, 30)), "▼", 18, look.Neon ? look.Glow : StrandUI.Accent, TextAnchor.MiddleCenter);
        }

        /// <summary>Pixel: a hard white border. Neon: a glow in the speaker's color.</summary>
        void Decorate(Image image)
        {
            if (look.Border > 0)
            {
                var border = image.gameObject.AddComponent<Outline>();
                border.effectColor = Color.white;
                border.effectDistance = new Vector2(look.Border, -look.Border);
            }
            if (look.Neon)
            {
                Glow(image, 0.9f, 2f);
                Glow(image, 0.25f, 6f);
            }
        }

        void Glow(Graphic graphic, float alpha, float distance)
        {
            var glow = graphic.gameObject.AddComponent<Outline>();
            glow.effectColor = new Color(look.Glow.r, look.Glow.g, look.Glow.b, alpha);
            glow.effectDistance = new Vector2(distance, -distance);
            glow.useGraphicAlpha = true;
            glows.Add(glow);
        }

        void BuildHistory()
        {
            history = StrandUI.Rect("History", canvas!.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820, 560));
            StrandUI.Panel(history, StrandUI.Hex("#0B0912F7")); // near opaque: the box and the answers sit behind it
            StrandUI.Text(StrandUI.Rect("Title", history, new Vector2(0, 1), new Vector2(28, -18), new Vector2(400, 32)), "History", 22, StrandUI.Accent, bold: true);
            StrandUI.Text(StrandUI.Rect("Hint", history, new Vector2(1, 1), new Vector2(-28, -22), new Vector2(360, 24)), "continue or history to close", 14, StrandUI.Muted, TextAnchor.UpperRight);
            var lines = StrandUI.Fill("Lines", history, 28);
            lines.offsetMax = new Vector2(-28, -64);
            historyText = StrandUI.Text(lines, "", 18, StrandUI.TextColor, TextAnchor.LowerLeft);
            historyText.lineSpacing = 1.15f;
            history.gameObject.SetActive(false);
        }

        Color SpeakerColor(DialogueLine l)
        {
            var speaker = StrandSpeaker.Of(l.Speaker);
            return speaker != null ? speaker.Color : look.Neon ? look.Glow : StrandUI.Accent;
        }

        void DrawLine()
        {
            if (line == null) return;
            var speaker = StrandSpeaker.Of(line.Speaker);
            var picture = speaker != null ? speaker.PortraitFor(line.Expression) : null;
            var color = SpeakerColor(line);
            if (line.Name.Length > 0) people[line.Name] = (color, picture);
            foreach (var glow in glows) glow.effectColor = new Color(color.r, color.g, color.b, glow.effectColor.a);
            if (chat != null) { DrawChat(); return; }

            box!.gameObject.SetActive(true);
            bool narration = line.Name.Length == 0;
            nameTagPanel!.gameObject.SetActive(!narration);
            nameTag!.text = look.Upper ? line.Name.ToUpperInvariant() : line.Name;
            nameTagPanel.color = look.NameTag ? (look.Rounded ? Darker(color) : Color.Lerp(look.Panel, color, 0.55f)) : Color.clear;
            nameTag.color = look.NameTag ? look.Text : color;
            var tagRect = (RectTransform)nameTagPanel.transform;
            tagRect.sizeDelta = new Vector2(Mathf.Clamp(nameTag.preferredWidth + 36, 120, 420), 36);

            portraitFrame!.gameObject.SetActive(picture != null);
            portrait!.sprite = picture;
            float left = picture != null ? 176 : 28, top = look.NameTag ? -30 : -40;
            tagRect.anchoredPosition = new Vector2(picture != null ? 176 : 18, look.NameTag ? 20 : -4);
            var bodyRect = (RectTransform)body!.transform;
            bodyRect.anchoredPosition = new Vector2(left, top);
            bodyRect.sizeDelta = new Vector2(box.sizeDelta.x - left - 40, 176 + top - 16);
            body.fontStyle = narration ? FontStyle.Italic : FontStyle.Normal;
            body.color = narration ? look.Muted : look.Text;
            Paint();
        }

        /// <summary>Chat: the last lines and answers as message bubbles, the newest at the bottom.</summary>
        void DrawChat()
        {
            StrandUI.Clear(chat!);
            body = null;
            var entries = service!.History;
            float y = 0;
            for (int k = entries.Count - 1; k >= Mathf.Max(0, entries.Count - ChatLines); k--)
            {
                bool current = k == entries.Count - 1 && !entries[k].Choice;
                y += ChatBubble(entries[k], current, y) + 12;
            }
            Paint();
        }

        float ChatBubble(DialogueEntry e, bool current, float y)
        {
            string content = DialogueMarkup.ToRich(e.Text);
            bool narration = !e.Choice && e.Name.Length == 0;
            people.TryGetValue(e.Name, out var who);
            Color color = who.Color.a > 0 ? who.Color : StrandUI.Accent;
            bool avatar = !e.Choice && !narration && who.Portrait != null;
            var anchor = e.Choice ? new Vector2(1, 0) : narration ? new Vector2(0.5f, 0) : Vector2.zero;
            var rect = StrandUI.Rect(e.Choice ? "Answer" : narration ? "Narration" : e.Name, chat!, anchor, new Vector2(avatar ? 64 : 0, y), Vector2.zero);
            float nameHeight = e.Choice || narration ? 0 : 22;
            if (!narration) StrandUI.Panel(rect, e.Choice ? StrandUI.AccentDark : look.Panel);
            var textRect = StrandUI.Fill("Text", rect, 12);
            textRect.offsetMax = new Vector2(-12, -12 - nameHeight);
            var label = StrandUI.Text(textRect, current ? "" : content, 19, narration ? look.Muted : look.Text, narration ? TextAnchor.UpperCenter : TextAnchor.UpperLeft);
            if (narration) label.fontStyle = FontStyle.Italic;
            var size = Measure(label, content, 520);
            if (nameHeight > 0)
            {
                var name = StrandUI.Text(StrandUI.Rect("Name", rect, new Vector2(0, 1), new Vector2(12, -8), new Vector2(400, 18)), e.Name, 14, color, bold: true);
                size.x = Mathf.Max(size.x, name.preferredWidth);
            }
            rect.sizeDelta = new Vector2(size.x + 24, size.y + 24 + nameHeight);
            if (avatar)
            {
                var face = StrandUI.Rect("Avatar", chat!, Vector2.zero, new Vector2(4, y), new Vector2(52, 52));
                StrandUI.Panel(face, StrandUI.Raised);
                var image = StrandUI.Fill("Image", face, 3).gameObject.AddComponent<Image>();
                image.sprite = who.Portrait;
                image.preserveAspect = true;
                image.raycastTarget = false;
            }
            if (current) body = label;
            return rect.sizeDelta.y;
        }

        static Vector2 Measure(Text text, string content, float maxWidth)
        {
            var generator = text.cachedTextGeneratorForLayout;
            float width = generator.GetPreferredWidth(content, text.GetGenerationSettings(Vector2.zero)) / text.pixelsPerUnit;
            width = Mathf.Min(Mathf.Ceil(width) + 2, maxWidth);
            float height = generator.GetPreferredHeight(content, text.GetGenerationSettings(new Vector2(width, 0))) / text.pixelsPerUnit;
            return new Vector2(width, Mathf.Ceil(height));
        }

        void DrawChoices()
        {
            StrandUI.Clear(choiceList!);
            choiceViews.Clear();
            timerFill = null;
            if (options.Count == 0) return;
            if (choiceSeconds > 0)
            {
                var bar = new GameObject("Timer", typeof(RectTransform)).GetComponent<RectTransform>();
                bar.SetParent(choiceList, false);
                bar.gameObject.AddComponent<LayoutElement>().preferredHeight = 6;
                StrandUI.Panel(bar, look.Option, look.Rounded);
                timerFill = StrandUI.Panel(StrandUI.Fill("Left", bar), look.Neon ? look.Glow : StrandUI.Accent, look.Rounded);
            }
            for (int i = 0; i < options.Count; i++)
            {
                int index = i;
                var option = options[i];
                var rect = new GameObject("Option " + (i + 1), typeof(RectTransform)).GetComponent<RectTransform>();
                rect.SetParent(choiceList, false);
                rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 44;
                var button = StrandUI.Button(rect, $"{i + 1}.  {DialogueMarkup.ToRich(option.Text)}", 18, look.Option, () => Pick(index), TextAnchor.MiddleLeft);
                button.interactable = option.Enabled;
                var back = (Image)button.targetGraphic;
                if (!look.Rounded) { back.sprite = null; back.type = Image.Type.Simple; }
                Decorate(back);
                var label = rect.GetComponentInChildren<Text>();
                label.color = option.Enabled && !option.Seen ? look.Text : look.Muted;
                choiceViews.Add((back, label));
            }
            Highlight();
        }

        void Highlight()
        {
            Color high = look.Neon && line != null ? Alpha(SpeakerColor(line), 0.3f) : look.OptionHigh;
            for (int i = 0; i < choiceViews.Count; i++)
                choiceViews[i].Back.color = i == highlighted ? high : look.Option;
        }

        bool PointerOverOption()
        {
            var events = UnityEngine.EventSystems.EventSystem.current;
            if (events == null || !events.IsPointerOverGameObject()) return false;
            return InputBinding.IsHeld("<Mouse>/leftButton");
        }

        /// <summary>Draws the typed part of the line, the "more" mark and the choice timer.</summary>
        void Paint()
        {
            if (body != null && line != null)
            {
                // Compare as float first: typed is float.MaxValue once skipped, which overflows FloorToInt.
                int shown = typed >= letters ? letters : Mathf.FloorToInt(typed);
                body.text = shown >= letters ? rich : DialogueMarkup.Visible(rich, shown);
            }
            if (more != null)
            {
                bool waiting = line != null && typed >= letters && options.Count == 0 && line.Seconds <= 0 && !(line.Until != "input" && (hadVoice || hadGesture));
                more.gameObject.SetActive(waiting);
                if (waiting) more.color = Alpha(more.color, 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 5f));
            }
            if (timerFill != null)
            {
                float left = 1f - Mathf.Clamp01((Time.unscaledTime - choiceStart) / (float)choiceSeconds);
                timerFill.rectTransform.anchorMax = new Vector2(left, 1);
            }
        }

        void PlaceBubbles()
        {
            if (bubbles.Count == 0) return;
            var cam = UnityEngine.Camera.main;
            List<GameObject>? gone = null;
            foreach (var pair in bubbles)
            {
                var b = pair.Value;
                float left = b.Until - Time.unscaledTime;
                if (pair.Key == null || b.Rect == null || left <= 0) { (gone ??= new List<GameObject>()).Add(pair.Key!); continue; }
                b.Group.alpha = Mathf.Clamp01(left / 0.25f);
                var screen = cam != null ? cam.WorldToScreenPoint(b.Target.position + Vector3.up * b.Height) : Vector3.back;
                bool visible = screen.z > 0;
                if (b.Rect.gameObject.activeSelf != visible) b.Rect.gameObject.SetActive(visible);
                if (visible) b.Rect.position = new Vector3(screen.x, screen.y, 0);
            }
            if (gone == null) return;
            foreach (var key in gone)
            {
                if (bubbles[key].Rect != null) Destroy(bubbles[key].Rect.gameObject);
                bubbles.Remove(key);
            }
        }

        /// <summary>The bubbles on screen (for tests and tools).</summary>
        public int BubbleCount => bubbles.Count;

        static Color Darker(Color c) => new Color(c.r * 0.6f, c.g * 0.6f, c.b * 0.6f, 1f);
        static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
#else
        public string Style => "";
        public int BubbleCount => 0;
        void Highlight() { }
        void Paint() { }
        bool PointerOverOption() => false;
#endif
    }
}
