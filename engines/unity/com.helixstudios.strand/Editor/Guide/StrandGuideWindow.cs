#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Strand.Catalog;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using S = Strand.Unity.Editing.StrandEditorStyles;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// The Strand Guide: an interactive manual inside the Editor. Every node has a page that says what
    /// it is for, when to use it, when not to, and examples that can be added to the selected object
    /// with one click. Also: concepts, recipes, a glossary, lessons with live checks, modules and demos.
    /// The text comes from the <c>strand-guide*.json</c> files that modules ship (see GuideLibrary).
    /// </summary>
    internal sealed class StrandGuideWindow : EditorWindow
    {
        [SerializeField] string page = "home";
        [SerializeField] List<string> history = new List<string>();
        [SerializeField] List<string> future = new List<string>();

        ToolbarSearchField? search;
        ScrollView? nav;
        ScrollView? view;
        ToolbarButton? backButton;
        ToolbarButton? forwardButton;
        ToolbarMenu? languageMenu;
        IVisualElementScheduledItem? ticker;
        string firstResult = "";
        string? scrollTo;
        readonly Dictionary<string, VisualElement> navItems = new Dictionary<string, VisualElement>();
        readonly Dictionary<string, VisualElement> anchors = new Dictionary<string, VisualElement>();
        readonly List<Action> live = new List<Action>();

        static bool Es => GuideLibrary.Language == "es";
        static string T(string en, string es) => Es ? es : en;

        // ------------------------------------------------------------------ opening

        public static void OpenPage(string target)
        {
            bool existed = HasOpenInstances<StrandGuideWindow>();
            var window = GetWindow<StrandGuideWindow>();
            window.titleContent = new GUIContent(T("Strand Guide", "Guía de Strand"), StrandIcons.Get("strand-mark"));
            window.minSize = new Vector2(540, 380);
            if (!existed) window.position = new Rect(window.position.x, window.position.y, 900, 680);
            window.Navigate(target);
            window.Focus();
        }

        /// <summary>Re-reads the guide in every open Guide window (after a guide file changed).</summary>
        public static void RefreshOpen()
        {
            foreach (var window in Resources.FindObjectsOfTypeAll<StrandGuideWindow>())
                if (window.view != null) window.Rebuild();
        }

        void OnEnable() => ticker?.Resume();

        void OnDisable() => ticker?.Pause();

        void CreateGUI()
        {
            var root = rootVisualElement;
            root.Clear();
            titleContent = new GUIContent(T("Strand Guide", "Guía de Strand"), StrandIcons.Get("strand-mark"));

            var toolbar = new Toolbar();
            toolbar.style.flexShrink = 0;
            backButton = ToolButton("arrow-left", T("Back", "Atrás"), Back);
            forwardButton = ToolButton("arrow-right", T("Forward", "Adelante"), Forward);
            toolbar.Add(backButton);
            toolbar.Add(forwardButton);
            toolbar.Add(ToolButton("graduation-cap", T("Home", "Inicio"), () => Navigate("home")));
            toolbar.Add(ToolButton("book-marked", T("Glossary", "Glosario"), () => Navigate("glossary")));
            var spacer = new VisualElement();
            spacer.style.flexGrow = 1;
            toolbar.Add(spacer);
            search = new ToolbarSearchField { tooltip = T("Search nodes, concepts and the glossary. Enter opens the first result.", "Buscá nodos, conceptos y el glosario. Enter abre el primer resultado.") };
            search.style.width = 230;
            search.RegisterValueChangedCallback(_ => Render());
            search.RegisterCallback<KeyDownEvent>(e =>
            {
                if ((e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && firstResult.Length > 0)
                {
                    Navigate(firstResult);
                    e.StopPropagation();
                }
            }, TrickleDown.TrickleDown);
            toolbar.Add(search);
            languageMenu = new ToolbarMenu { tooltip = T("Language of the guide", "Idioma de la guía") };
            languageMenu.menu.AppendAction("English", _ => SetLanguage("en"), _ => GuideLibrary.Language == "en" ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            languageMenu.menu.AppendAction("Español", _ => SetLanguage("es"), _ => GuideLibrary.Language == "es" ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
            toolbar.Add(languageMenu);
            root.Add(toolbar);

            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexGrow = 1;
            nav = new ScrollView();
            nav.style.width = 214;
            nav.style.flexShrink = 0;
            nav.style.backgroundColor = S.Bar;
            nav.style.borderRightWidth = 1;
            nav.style.borderRightColor = S.Border;
            nav.contentContainer.style.paddingTop = 6;
            nav.contentContainer.style.paddingBottom = 10;
            body.Add(nav);
            view = new ScrollView();
            view.style.flexGrow = 1;
            view.style.flexBasis = 0;
            S.Padding(view.contentContainer.style, 22, 16);
            view.contentContainer.style.maxWidth = 860;
            body.Add(view);
            root.Add(body);

            ticker = root.schedule.Execute(Tick).Every(500);
            Rebuild();
        }

        static ToolbarButton ToolButton(string icon, string tooltip, Action onClick)
        {
            var button = new ToolbarButton(onClick) { tooltip = tooltip };
            button.style.paddingLeft = button.style.paddingRight = 5;
            button.style.justifyContent = Justify.Center;
            button.Add(StrandIcons.Image(icon, S.Text, 14));
            return button;
        }

        void SetLanguage(string language)
        {
            GuideLibrary.Language = language;
            CreateGUI();
        }

        void Rebuild()
        {
            BuildNav();
            Render();
        }

        // ------------------------------------------------------------------ navigation

        void Navigate(string target)
        {
            if (string.IsNullOrEmpty(target)) return;
            if (target != page)
            {
                history.Add(page);
                if (history.Count > 60) history.RemoveAt(0);
                future.Clear();
            }
            page = target;
            search?.SetValueWithoutNotify("");
            Render();
        }

        void Back()
        {
            if (history.Count == 0) return;
            future.Add(page);
            page = history[history.Count - 1];
            history.RemoveAt(history.Count - 1);
            Render();
        }

        void Forward()
        {
            if (future.Count == 0) return;
            history.Add(page);
            page = future[future.Count - 1];
            future.RemoveAt(future.Count - 1);
            Render();
        }

        static void Split(string target, out string kind, out string id)
        {
            int colon = target.IndexOf(':');
            kind = colon < 0 ? target : target.Substring(0, colon);
            id = colon < 0 ? "" : target.Substring(colon + 1);
        }

        void Render(bool keepScroll = false)
        {
            if (view == null) return;
            var offset = view.scrollOffset;
            view.Clear();
            anchors.Clear();
            live.Clear();
            scrollTo = null;
            firstResult = "";
            var book = GuideLibrary.Current;
            string query = search?.value?.Trim() ?? "";
            Split(page, out string kind, out string id);
            if (query.Length > 0) SearchPage(book, query);
            else
                switch (kind)
                {
                    case "home": HomePage(book); break;
                    case "node": NodePage(book, id); break;
                    case "topic": TopicPage(book, id); break;
                    case "glossary": GlossaryPage(book, null); break;
                    case "term": GlossaryPage(book, id); break;
                    case "lesson": LessonPage(book, id); break;
                    case "nodes": KindPage(book, id); break;
                    case "module": ModulePage(book, id); break;
                    case "demos": DemosPage(); break;
                    case "demo": DemoPage(book, id); break;
                    default: NotFound(page); break;
                }
            foreach (var problem in book.Problems)
                view.Add(new HelpBox(problem, HelpBoxMessageType.Warning) { style = { marginTop = 10 } });

            backButton?.SetEnabled(history.Count > 0);
            forwardButton?.SetEnabled(future.Count > 0);
            if (languageMenu != null) languageMenu.text = Es ? "Español" : "English";
            HighlightNav(kind, id);
            if (scrollTo != null && anchors.TryGetValue(scrollTo, out var anchor))
            {
                view.schedule.Execute(() =>
                {
                    view.ScrollTo(anchor);
                    Flash(anchor);
                }).StartingIn(60);
            }
            else view.scrollOffset = keepScroll ? offset : Vector2.zero;
            Tick();
        }

        void Tick()
        {
            foreach (var action in live.ToArray()) action();
        }

        void Open(string target) => Navigate(target);

        // ------------------------------------------------------------------ side bar

        void BuildNav()
        {
            if (nav == null) return;
            nav.Clear();
            navItems.Clear();
            var book = GuideLibrary.Current;

            NavGroup(T("Start", "Empezar"));
            NavItem("home", "graduation-cap", S.BrandLight, T("Home", "Inicio"));
            NavItem("glossary", "book-marked", S.BrandLight, T("Glossary", "Glosario"));
            NavItem("demos", "gamepad-2", S.BrandLight, "Demos");

            var lessons = new List<GuideLesson>(book.Lessons.Values);
            lessons.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Title, b.Title));
            foreach (bool tours in new[] { false, true })
            {
                var group = lessons.FindAll(l => GuideLessons.IsTour(l) == tours);
                if (group.Count == 0) continue;
                NavGroup(tours ? T("Demo tours", "Recorridos por las demos") : T("Lessons", "Lecciones"));
                foreach (var lesson in group) NavItem("lesson:" + lesson.Id, lesson.Icon, S.Running, lesson.Title);
            }

            foreach (var (group, title) in new[] { ("concepts", T("Concepts", "Conceptos")), ("recipes", T("Recipes", "Recetas")) })
            {
                var topics = Topics(book, group);
                if (topics.Count == 0) continue;
                NavGroup(title);
                foreach (var topic in topics) NavItem("topic:" + topic.Id, topic.Icon, S.BrandLight, topic.Title);
            }

            NavGroup(T("Nodes", "Nodos"));
            foreach (NodeKind kind in new[] { NodeKind.Trigger, NodeKind.Instruction, NodeKind.Condition, NodeKind.Signal })
                NavItem("nodes:" + KindKey(kind), S.KindIcon(kind), S.Accent(kind), Plural(kind), Count(kind).ToString(CultureInfo.InvariantCulture));

            NavGroup(T("Modules", "Módulos"));
            foreach (var module in StrandModules.Installed)
                NavItem("module:" + module.Id, module.Icon, S.ForTheme(S.Hex(module.Color)), module.Name);
        }

        void NavGroup(string title)
        {
            var label = new Label(title.ToUpperInvariant());
            label.style.fontSize = 10;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.color = S.Muted;
            label.style.marginTop = 10;
            label.style.marginBottom = 2;
            label.style.marginLeft = 12;
            nav!.Add(label);
        }

        void NavItem(string target, string icon, Color color, string title, string? count = null)
        {
            var row = S.Row();
            S.Padding(row.style, 10, 3);
            row.style.marginLeft = 4;
            row.style.marginRight = 4;
            S.Radius(row.style, 4);
            row.style.minHeight = 22;
            row.Add(StrandIcons.Image(icon, color, 14));
            var label = new Label(title) { pickingMode = PickingMode.Ignore };
            label.style.marginLeft = 7;
            label.style.flexGrow = 1;
            label.style.flexShrink = 1;
            label.style.overflow = Overflow.Hidden;
            label.style.textOverflow = TextOverflow.Ellipsis;
            label.style.color = S.Text;
            row.Add(label);
            if (count != null)
            {
                var chip = S.Chip(count, S.Muted);
                chip.pickingMode = PickingMode.Ignore;
                row.Add(chip);
            }
            row.RegisterCallback<MouseEnterEvent>(_ => { if (row.userData == null) row.style.backgroundColor = S.BarHover; });
            row.RegisterCallback<MouseLeaveEvent>(_ => { if (row.userData == null) row.style.backgroundColor = Color.clear; });
            row.RegisterCallback<MouseDownEvent>(e => { if (e.button == 0) Navigate(target); });
            navItems[target] = row;
            nav!.Add(row);
        }

        void HighlightNav(string kind, string id)
        {
            string key = kind switch
            {
                "term" => "glossary",
                "demo" => "demos",
                "node" => StrandCatalog.Current.TryGet(id, out var d) ? "nodes:" + KindKey(d.Kind) : "",
                _ => page,
            };
            foreach (var pair in navItems)
            {
                bool on = pair.Key == key;
                pair.Value.userData = on ? (object)true : null;
                pair.Value.style.backgroundColor = on ? S.Hover : Color.clear;
            }
            if (nav != null && navItems.TryGetValue(key, out var item))
                nav.schedule.Execute(() => nav.ScrollTo(item)).StartingIn(30);
        }

        // ------------------------------------------------------------------ pages

        void HomePage(GuideBook book)
        {
            var hero = S.Row();
            hero.style.marginBottom = 14;
            var mark = StrandIcons.Image("strand-mark", Color.white, 46);
            mark.style.marginRight = 14;
            hero.Add(mark);
            var titles = new VisualElement();
            titles.style.flexShrink = 1;
            titles.Add(Title(T("Strand Guide", "Guía de Strand"), 22));
            titles.Add(Muted(T("What each piece does, when to use it, and examples you can add to your objects with one click.",
                "Qué hace cada pieza, cuándo usarla y ejemplos que podés agregar a tus objetos con un click."), 13));
            hero.Add(titles);
            view!.Add(hero);

            view.Add(SectionTitle(T("How an Event reads", "Cómo se lee un Event"), "zap", S.Accent(NodeKind.Trigger)));
            var flow = S.Row();
            flow.style.alignItems = Align.Stretch;
            flow.style.flexWrap = Wrap.Wrap;
            flow.Add(ConceptTile(NodeKind.Trigger, T("When this happens…", "Cuando pasa esto…"), "topic:triggers"));
            flow.Add(ConceptTile(NodeKind.Instruction, T("…do these steps, top to bottom…", "…hacé estos pasos, de arriba abajo…"), "topic:instructions"));
            flow.Add(ConceptTile(NodeKind.Condition, T("…only if these are true…", "…solo si esto se cumple…"), "topic:conditions"));
            flow.Add(ConceptTile(NodeKind.Signal, T("…using values read live.", "…usando valores leídos en vivo."), "topic:signals"));
            view.Add(flow);
            view.Add(GuideText.Tip(T(
                "Click the **?** next to any section or card of a Strand Event, or in the node picker, to open its page here.",
                "Hacé click en el **?** al lado de cualquier sección o tarjeta de un Strand Event, o en el buscador de nodos, para abrir su página acá."), Open));

            var lessons = new List<GuideLesson>(book.Lessons.Values);
            int tours = lessons.RemoveAll(GuideLessons.IsTour);
            lessons.Sort((a, b) => a.Order.CompareTo(b.Order));
            if (lessons.Count > 0)
            {
                view.Add(SectionTitle(T("Start here", "Empezá por acá"), "graduation-cap", S.Running));
                foreach (var lesson in lessons)
                {
                    int done = GuideLessons.Progress(lesson);
                    var row = ListRow(lesson.Icon, S.Running, lesson.Title, lesson.Summary, "lesson:" + lesson.Id);
                    var chip = S.Chip($"{done}/{lesson.Steps.Count}", done == lesson.Steps.Count ? S.Running : S.Muted);
                    chip.pickingMode = PickingMode.Ignore;
                    row.Add(chip);
                    view.Add(row);
                }
            }

            view.Add(SectionTitle(T("Explore", "Explorá"), "search", S.BrandLight));
            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.Add(Tile("book-marked", S.BrandLight, T("Glossary", "Glosario"),
                T($"{book.Terms.Count} terms explained, from Args to While.", $"{book.Terms.Count} términos explicados, de Args a While."), "glossary"));
            int demos = StrandDemos.All.Count;
            grid.Add(Tile("gamepad-2", S.Accent(NodeKind.Trigger), "Demos",
                tours > 0
                    ? T($"{demos} scenes made only with Strand, {tours} with a guided tour.", $"{demos} escenas hechas solo con Strand, {tours} con recorrido guiado.")
                    : T($"{demos} scenes made only with Strand.", $"{demos} escenas hechas solo con Strand."), "demos"));
            var recipes = Topics(book, "recipes");
            if (recipes.Count > 0)
                grid.Add(Tile("lightbulb", S.Accent(NodeKind.Condition), T("Recipes", "Recetas"),
                    T($"{recipes.Count} common tasks, step by step.", $"{recipes.Count} tareas comunes, paso a paso."), "topic:" + recipes[0].Id));
            grid.Add(Tile("package", S.Accent(NodeKind.Signal), T("Modules", "Módulos"),
                T($"{StrandModules.Installed.Count} installed. Each adds nodes for one job.", $"{StrandModules.Installed.Count} instalados. Cada uno suma nodos para un trabajo."), "module:core"));
            view.Add(grid);

            view.Add(SectionTitle(T("All nodes", "Todos los nodos"), "blocks", S.Muted));
            var kinds = new VisualElement();
            kinds.style.flexDirection = FlexDirection.Row;
            kinds.style.flexWrap = Wrap.Wrap;
            foreach (NodeKind kind in new[] { NodeKind.Trigger, NodeKind.Instruction, NodeKind.Condition, NodeKind.Signal })
                kinds.Add(Tile(S.KindIcon(kind), S.Accent(kind), $"{Plural(kind)} ({Count(kind)})", KindLine(kind), "nodes:" + KindKey(kind)));
            view.Add(kinds);
        }

        VisualElement ConceptTile(NodeKind kind, string text, string target)
        {
            var tile = new VisualElement();
            tile.style.width = new Length(23, LengthUnit.Percent);
            tile.style.minWidth = 140;
            tile.style.flexGrow = 1;
            tile.style.marginRight = 6;
            tile.style.marginBottom = 6;
            S.Padding(tile.style, 10, 8);
            S.Radius(tile.style, 6);
            tile.style.borderTopWidth = 3;
            tile.style.borderTopColor = S.Accent(kind);
            S.Hoverable(tile, S.Card, S.CardHover);
            var head = S.Row();
            head.pickingMode = PickingMode.Ignore;
            head.Add(StrandIcons.Image(S.KindIcon(kind), S.Accent(kind), 16));
            var name = new Label(Plural(kind)) { pickingMode = PickingMode.Ignore };
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            name.style.marginLeft = 6;
            name.style.color = S.Text;
            head.Add(name);
            tile.Add(head);
            var line = Muted(text, 12);
            line.style.marginTop = 4;
            line.pickingMode = PickingMode.Ignore;
            tile.Add(line);
            tile.RegisterCallback<MouseDownEvent>(e => { if (e.button == 0) Navigate(target); });
            return tile;
        }

        void NodePage(GuideBook book, string id)
        {
            if (!StrandCatalog.Current.TryGet(id, out var d))
            {
                NotFound(id);
                return;
            }
            var g = book.Node(id);
            var module = StrandModules.Find(d.Module);
            var chips = new List<VisualElement> { S.Chip(S.KindName(d.Kind), S.Accent(d.Kind)) };
            if (module != null) chips.Add(S.Chip(module.Name, S.ForTheme(S.Hex(module.Color))));
            if (d.Deprecated != null) chips.Add(S.Chip(T("OLD", "VIEJO"), S.Problem));
            view!.Add(Header(d.Icon ?? S.KindIcon(d.Kind), S.NodeColor(d), d.Title, null, chips));

            var idRow = S.Row();
            idRow.style.marginTop = -6;
            idRow.style.marginBottom = 8;
            idRow.style.marginLeft = 54;
            var idLabel = Muted(d.Id, 11);
            idRow.Add(idLabel);
            idRow.Add(S.IconButton("copy", T("Copy the id", "Copiar el id"), () => EditorGUIUtility.systemCopyBuffer = d.Id, 14));
            view.Add(idRow);

            string summary = g != null && g.Summary.Length > 0 ? g.Summary : d.Description ?? "";
            if (summary.Length > 0) view.Add(GuideText.Paragraph(summary, Open, 13));
            if (d.Deprecated != null)
                view.Add(new HelpBox(T("Old node, kept so existing Events still work. ", "Nodo viejo: se mantiene para que los Events existentes sigan andando. ") + d.Deprecated, HelpBoxMessageType.Warning));

            view.Add(Caption(T("In the Inspector it reads", "En el Inspector se lee así")));
            var sample = new JObject();
            sample.Set("type", d.Id);
            view.Add(SentencePreview(sample, d));

            if (g == null)
                view.Add(GuideText.Tip(T("This node has no guide entry yet. Its module can add one in strand-guide.json.",
                    "Este nodo todavía no tiene entrada en la guía. Su módulo puede agregarla en strand-guide.json."), Open));
            else
            {
                if (g.Use.Count > 0)
                {
                    view.Add(SectionTitle(T("Use it when", "Usalo cuando"), "circle-check-big", S.Running));
                    foreach (var line in g.Use) view.Add(GuideText.Bullet("check", S.Running, line, Open, 12));
                }
                if (g.Avoid.Count > 0)
                {
                    view.Add(SectionTitle(T("Not the right tool when", "No es la herramienta cuando"), "octagon-x", S.Danger));
                    foreach (var line in g.Avoid) view.Add(GuideText.Bullet("x", S.Danger, line, Open, 12));
                }
                if (g.Examples.Count > 0)
                {
                    view.Add(SectionTitle(g.Examples.Count == 1 ? T("Example", "Ejemplo") : T("Examples", "Ejemplos"), "lightbulb", S.Accent(NodeKind.Trigger)));
                    foreach (var example in g.Examples) view.Add(ExampleCard(example));
                }
                foreach (var tip in g.Tips) view.Add(GuideText.Tip(tip, Open));
            }

            if (d.Params.Count > 0 || d.Kind == NodeKind.Signal)
            {
                view.Add(SectionTitle(T("Settings", "Ajustes"), "sliders-horizontal", S.Muted));
                if (d.Kind == NodeKind.Signal)
                    view.Add(GuideText.Paragraph(T("Gives a value of type ", "Da un valor de tipo ") + "**" + TypeName(d.Returns) + "**.", Open));
                foreach (var p in d.Params) view.Add(ParamRow(p));
            }

            var uses = new List<(StrandDemoInfo Demo, string Object, string Event)>(StrandDemos.Uses(d.Id));
            if (uses.Count > 0)
            {
                view.Add(SectionTitle(T("In the demos", "En las demos"), "gamepad-2", S.BrandLight));
                foreach (var use in uses)
                {
                    var u = use;
                    var row = ListRow("gamepad-2", S.BrandLight, $"{u.Demo.Title}: {u.Object}", T($"Event \"{u.Event}\". Opens the demo and selects the object.",
                        $"Event \"{u.Event}\". Abrí la demo y seleccioná el objeto."), "");
                    row.RegisterCallback<MouseDownEvent>(e => { if (e.button == 0) StrandDemos.Open(u.Demo, u.Object); });
                    view.Add(row);
                }
            }

            var related = new List<string>();
            if (g != null) related.AddRange(g.Related);
            string kindTopic = "topic:" + KindKey(d.Kind) + "s";
            if (book.Topic(KindKey(d.Kind) + "s") != null && !related.Contains(kindTopic)) related.Add(kindTopic);
            if (module != null) related.Add("module:" + module.Id);
            view.Add(SectionTitle(T("See also", "Ver también"), "corner-down-right", S.Muted));
            view.Add(GuideText.Chips(related, Open));
        }

        void TopicPage(GuideBook book, string id)
        {
            var topic = book.Topic(id);
            if (topic == null)
            {
                NotFound("topic:" + id);
                return;
            }
            var chips = new List<VisualElement>();
            chips.Add(S.Chip(topic.Group == "recipes" ? T("Recipe", "Receta") : T("Concept", "Concepto"), S.BrandLight));
            view!.Add(Header(topic.Icon, S.BrandLight, topic.Title, null, chips));
            if (topic.Summary.Length > 0)
            {
                var lead = GuideText.Paragraph(topic.Summary, Open, 14);
                lead.style.marginBottom = 10;
                view.Add(lead);
            }
            view.Add(GuideText.Blocks(topic.Body, Open));
            if (topic.Examples.Count > 0)
            {
                view.Add(SectionTitle(topic.Examples.Count == 1 ? T("Example", "Ejemplo") : T("Examples", "Ejemplos"), "lightbulb", S.Accent(NodeKind.Trigger)));
                foreach (var example in topic.Examples) view.Add(ExampleCard(example));
            }
            if (topic.Related.Count > 0)
            {
                view.Add(SectionTitle(T("See also", "Ver también"), "corner-down-right", S.Muted));
                view.Add(GuideText.Chips(topic.Related, Open));
            }

            // Next and previous pages of the same group, to read them in order.
            var siblings = Topics(book, topic.Group);
            int index = siblings.FindIndex(t => t.Id == topic.Id);
            var pager = S.Row();
            pager.style.marginTop = 18;
            if (index > 0) pager.Add(PagerButton("arrow-left", siblings[index - 1].Title, "topic:" + siblings[index - 1].Id));
            var gap = new VisualElement();
            gap.style.flexGrow = 1;
            pager.Add(gap);
            if (index >= 0 && index < siblings.Count - 1) pager.Add(PagerButton("arrow-right", siblings[index + 1].Title, "topic:" + siblings[index + 1].Id));
            view.Add(pager);
        }

        void GlossaryPage(GuideBook book, string? focus)
        {
            view!.Add(Header("book-marked", S.BrandLight, T("Glossary", "Glosario"),
                T("The words Strand uses, in plain language. Click a link to read more.", "Las palabras que usa Strand, en criollo. Hacé click en un link para leer más."), null));
            var filter = new ToolbarSearchField();
            filter.style.width = StyleKeyword.Auto;
            filter.style.marginLeft = 0;
            filter.style.marginRight = 0;
            filter.style.marginBottom = 10;
            filter.style.height = 22;
            filter.style.flexShrink = 0;
            view.Add(filter);

            var terms = new List<GuideTerm>(book.Terms.Values);
            var culture = CultureInfo.GetCultureInfo(Es ? "es-AR" : "en-US");
            terms.Sort((a, b) => string.Compare(a.Term, b.Term, culture, CompareOptions.IgnoreCase));
            var entries = new List<(GuideTerm Term, VisualElement Element)>();
            var letters = new Dictionary<string, VisualElement>();
            string letter = "";
            foreach (var term in terms)
            {
                string first = term.Term.Length > 0 ? term.Term.Substring(0, 1).ToUpper(culture) : "#";
                if (first != letter)
                {
                    letter = first;
                    var heading = new Label(letter);
                    heading.style.fontSize = 16;
                    heading.style.unityFontStyleAndWeight = FontStyle.Bold;
                    heading.style.color = S.Dark ? S.BrandLight : S.Brand;
                    heading.style.marginTop = 8;
                    heading.style.marginBottom = 4;
                    letters[letter] = heading;
                    view.Add(heading);
                }
                var entry = new VisualElement();
                S.Padding(entry.style, 10, 8);
                S.Radius(entry.style, 6);
                entry.style.marginBottom = 6;
                entry.style.backgroundColor = S.Card;
                var top = S.Row();
                top.Add(Title(term.Term, 13));
                if (term.Aliases.Count > 0)
                {
                    var aliases = Muted(T("also: ", "también: ") + string.Join(", ", term.Aliases), 11);
                    aliases.style.marginLeft = 8;
                    top.Add(aliases);
                }
                entry.Add(top);
                var definition = GuideText.Paragraph(term.Definition, Open);
                definition.style.marginTop = 3;
                entry.Add(definition);
                if (term.More.Length > 0)
                {
                    var more = S.Row();
                    more.Add(GuideText.LinkChip(term.More, Open));
                    entry.Add(more);
                }
                anchors[term.Id] = entry;
                entries.Add((term, entry));
                view.Add(entry);
            }
            filter.RegisterValueChangedCallback(e =>
            {
                string q = e.newValue.Trim().ToLowerInvariant();
                var shownLetters = new HashSet<string>();
                foreach (var (term, element) in entries)
                {
                    bool show = q.Length == 0 || (term.Term + " " + string.Join(" ", term.Aliases) + " " + GuideText.Strip(term.Definition)).ToLowerInvariant().Contains(q);
                    element.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                    if (show && term.Term.Length > 0) shownLetters.Add(term.Term.Substring(0, 1).ToUpper(culture));
                }
                foreach (var pair in letters) pair.Value.style.display = shownLetters.Contains(pair.Key) ? DisplayStyle.Flex : DisplayStyle.None;
            });
            if (focus != null) scrollTo = focus;
        }

        void LessonPage(GuideBook book, string id)
        {
            var lesson = book.Lesson(id);
            if (lesson == null)
            {
                NotFound("lesson:" + id);
                return;
            }
            view!.Add(Header(lesson.Icon, S.Running, lesson.Title, lesson.Summary, new List<VisualElement> { S.Chip(GuideLessons.IsTour(lesson) ? T("Demo tour", "Recorrido por una demo") : T("Lesson", "Lección"), S.Running) }));

            int done = GuideLessons.Progress(lesson);
            var progressRow = S.Row();
            progressRow.style.marginBottom = 10;
            var bar = new VisualElement();
            bar.style.flexGrow = 1;
            bar.style.height = 6;
            S.Radius(bar.style, 3);
            bar.style.backgroundColor = S.Card;
            var fill = new VisualElement();
            fill.style.height = 6;
            S.Radius(fill.style, 3);
            fill.style.backgroundColor = S.Running;
            fill.style.width = new Length(lesson.Steps.Count == 0 ? 0 : 100f * done / lesson.Steps.Count, LengthUnit.Percent);
            bar.Add(fill);
            progressRow.Add(bar);
            var count = Muted(T($"{done} of {lesson.Steps.Count} steps", $"{done} de {lesson.Steps.Count} pasos"), 11);
            count.style.marginLeft = 10;
            progressRow.Add(count);
            progressRow.Add(S.IconButton("rotate-ccw", T("Start the lesson again", "Empezar la lección de nuevo"), () => { GuideLessons.Reset(lesson); Render(true); }, 16));
            view.Add(progressRow);

            int current = done < lesson.Steps.Count ? done : -1;

            for (int i = 0; i < lesson.Steps.Count; i++)
            {
                int index = i;
                var step = lesson.Steps[i];
                bool isDone = i < done;
                var card = S.Row();
                card.style.alignItems = Align.FlexStart;
                S.Padding(card.style, 10, 9);
                S.Radius(card.style, 6);
                card.style.marginBottom = 6;
                card.style.backgroundColor = index == current ? S.Hover : S.Card;
                card.style.opacity = isDone || index == current ? 1f : 0.7f;

                var badge = new VisualElement();
                badge.style.width = badge.style.height = 22;
                S.Radius(badge.style, 11);
                badge.style.alignItems = Align.Center;
                badge.style.justifyContent = Justify.Center;
                badge.style.flexShrink = 0;
                badge.style.marginRight = 10;
                badge.style.backgroundColor = isDone ? S.Running : (index == current ? S.Brand : S.Border);
                if (isDone) badge.Add(StrandIcons.Image("check", Color.white, 13));
                else badge.Add(new Label((index + 1).ToString(CultureInfo.InvariantCulture)) { style = { color = Color.white, unityFontStyleAndWeight = FontStyle.Bold, fontSize = 11 } });
                card.Add(badge);

                var column = new VisualElement();
                column.style.flexGrow = 1;
                column.style.flexShrink = 1;
                var text = GuideText.Paragraph(step.Text, Open, 13);
                column.Add(text);
                var buttons = S.Row();
                if (step.Action.Length > 0 && !isDone)
                    buttons.Add(ActionButton("play", step.ActionLabel.Length > 0 ? step.ActionLabel : GuideLessons.DefaultLabel(step.Action),
                        () => { GuideLessons.Run(step.Action, Open); Render(true); }, index == current));
                if ((step.Check.Length == 0 || step.Check == "manual") && !isDone)
                    buttons.Add(ActionButton("check", T("Done", "Listo"), () => { GuideLessons.MarkDone(lesson, index, true); Render(true); }, step.Action.Length == 0 && index == current));
                if (!isDone && step.Check.Length > 0 && step.Check != "manual")
                {
                    var waiting = Muted(T("Checks itself when you do it.", "Se marca solo cuando lo hacés."), 10);
                    waiting.style.marginLeft = 4;
                    waiting.style.unityFontStyleAndWeight = FontStyle.Italic;
                    buttons.Add(waiting);
                }
                column.Add(buttons);
                card.Add(column);
                view.Add(card);
            }

            if (done == lesson.Steps.Count && lesson.Steps.Count > 0)
            {
                var lessons = new List<GuideLesson>(book.Lessons.Values);
                lessons.Sort((a, b) => a.Order.CompareTo(b.Order));
                int at = lessons.FindIndex(l => l.Id == lesson.Id);
                string next = at >= 0 && at < lessons.Count - 1
                    ? T(" Next: [[lesson:", " Siguiente: [[lesson:") + lessons[at + 1].Id + "]]."
                    : T(" Next: try the [[topic:recipes-index|recipes]] or open the demos.", " Seguí con las [[topic:recipes-index|recetas]] o abrí las demos.");
                view.Add(GuideText.Tip(T("**Lesson complete!**", "**¡Lección completa!**") + next, Open));
            }

            // Re-render when a check changes, so the steps tick themselves.
            int last = done;
            live.Add(() =>
            {
                int now = GuideLessons.Progress(lesson);
                if (now != last) { last = now; Render(true); }
            });
        }

        void KindPage(GuideBook book, string key)
        {
            var kind = KindFromKey(key);
            var topic = book.Topic(key + "s");
            view!.Add(Header(S.KindIcon(kind), S.Accent(kind), Plural(kind), KindLine(kind), null));
            if (topic != null)
                view.Add(GuideText.Paragraph(topic.Summary + " [[topic:" + topic.Id + "|" + T("Read more", "Leer más") + "]]", Open, 13));
            foreach (var module in StrandModules.Installed)
            {
                var nodes = new List<NodeDescriptor>();
                foreach (var d in StrandCatalog.Current.All)
                    if (d.Kind == kind && d.Module == module.Id) nodes.Add(d);
                if (nodes.Count == 0) continue;
                nodes.Sort((a, b) => (a.Deprecated != null).CompareTo(b.Deprecated != null));
                view.Add(SectionTitle(module.Name, module.Icon, S.ForTheme(S.Hex(module.Color))));
                foreach (var d in nodes) view.Add(NodeRow(book, d));
            }
        }

        void ModulePage(GuideBook book, string id)
        {
            var module = StrandModules.Find(id);
            if (module == null)
            {
                NotFound("module:" + id);
                return;
            }
            var chips = new List<VisualElement> { S.Chip(module.Version.Length > 0 ? "v" + module.Version : T("module", "módulo"), S.Muted) };
            if (module.BuiltIn) chips.Add(S.Chip(T("Built in", "Incluido"), S.Running));
            view!.Add(Header(module.Icon, S.ForTheme(S.Hex(module.Color)), module.Name, module.Summary, chips));
            if (module.Description.Length > 0) view.Add(GuideText.Paragraph(module.Description, Open, 13));

            var topics = new List<string>();
            foreach (var topic in book.Topics.Values) if (topic.Module == module.Id) topics.Add("topic:" + topic.Id);
            if (topics.Count > 0)
            {
                view.Add(SectionTitle(T("Read", "Para leer"), "book-open", S.BrandLight));
                view.Add(GuideText.Chips(topics, Open));
            }

            // Demos that show this module's nodes, and their tours.
            var shows = new List<string>();
            foreach (var demo in StrandDemos.All)
                foreach (var h in demo.Highlights)
                    if (StrandCatalog.Current.TryGet(h, out var node) && node.Module == module.Id) { shows.Add("demo:" + demo.Id); break; }
            foreach (var lesson in book.Lessons.Values) if (lesson.Module == module.Id) shows.Add("lesson:" + lesson.Id);
            if (shows.Count > 0)
            {
                view.Add(SectionTitle(T("See it working", "Verlo funcionando"), "gamepad-2", S.BrandLight));
                view.Add(GuideText.Chips(shows, Open));
            }
            foreach (NodeKind kind in new[] { NodeKind.Trigger, NodeKind.Instruction, NodeKind.Condition, NodeKind.Signal })
            {
                var nodes = new List<NodeDescriptor>();
                foreach (var d in StrandCatalog.Current.All)
                    if (d.Kind == kind && d.Module == module.Id) nodes.Add(d);
                if (nodes.Count == 0) continue;
                view.Add(SectionTitle(Plural(kind), S.KindIcon(kind), S.Accent(kind)));
                foreach (var d in nodes) view.Add(NodeRow(book, d));
            }
            var buttons = S.Row();
            buttons.style.marginTop = 12;
            buttons.Add(ActionButton("package", T("Modules window", "Ventana Modules"), ModulesWindow.Open, false));
            view.Add(buttons);
        }

        void DemosPage()
        {
            view!.Add(Header("gamepad-2", S.BrandLight, "Demos",
                T("Scenes made only with Strand Events. Open one, press Play, then select objects to read their Events. Installed modules add their own demos here. A demo with a guided tour walks you through it step by step.",
                  "Escenas hechas solo con Strand Events. Abrí una, dale Play y seleccioná objetos para leer sus Events. Los módulos instalados suman sus propias demos acá. Una demo con recorrido guiado te lleva paso a paso."), null));
            var book = GuideLibrary.Current;
            // First the three games that teach Strand, then games that mix modules, then one scene per module.
            int Section(StrandDemoInfo d) => d.Level != "modules" ? 0 : d.ScenePath.StartsWith(DemoLayout.Root + "/Modules/", StringComparison.Ordinal) ? 2 : 1;
            int LevelRank(string level) => level == "basics" ? 0 : level == "intermediate" ? 1 : 2;
            var demos = new List<StrandDemoInfo>(StrandDemos.All);
            demos.Sort((a, b) => Section(a) != Section(b) ? Section(a).CompareTo(Section(b))
                : LevelRank(a.Level) != LevelRank(b.Level) ? LevelRank(a.Level).CompareTo(LevelRank(b.Level))
                : string.CompareOrdinal(a.Title, b.Title));
            int section = -1;
            foreach (var demo in demos)
            {
                var d = demo;
                if (Section(d) != section)
                {
                    section = Section(d);
                    view.Add(section == 0 ? SectionTitle(T("Learn Strand", "Aprender Strand"), "graduation-cap", S.Running)
                        : section == 1 ? SectionTitle(T("Games with modules", "Juegos con módulos"), "gamepad-2", S.BrandLight)
                        : SectionTitle(T("One scene per module", "Una escena por módulo"), "package", S.ForTheme(S.Hex("#A78BFA"))));
                }
                view.Add(DemoCard(book, d, true));
            }
        }

        VisualElement DemoCard(GuideBook book, StrandDemoInfo d, bool linkTitle)
        {
            var card = Card();
            var top = S.Row();
            top.Add(StrandIcons.Badge(d.Icon, LevelColor(d.Level), 34));
            var titles = new VisualElement();
            titles.style.marginLeft = 10;
            titles.style.flexShrink = 1;
            var titleRow = S.Row();
            titleRow.Add(Title(d.Title, 15));
            titleRow.Add(S.Chip(LevelName(d.Level), LevelColor(d.Level)));
            titles.Add(titleRow);
            titles.Add(Muted(d.Summary, 12));
            top.Add(titles);
            card.Add(top);
            if (d.Controls.Length > 0)
            {
                var controls = GuideText.Bullet("keyboard", S.Muted, d.Controls, Open, 13);
                controls.style.marginTop = 8;
                card.Add(controls);
            }
            if (d.Highlights.Count > 0)
            {
                card.Add(Caption(T("What it shows", "Qué muestra")));
                card.Add(GuideText.Chips(d.Highlights, Open));
            }
            var buttons = S.Row();
            buttons.style.marginTop = 6;
            bool exists = AssetDatabase.LoadAssetAtPath<SceneAsset>(d.ScenePath) != null;
            buttons.Add(ActionButton("play", exists ? T("Open the demo", "Abrir la demo") : T("Create and open", "Crear y abrir"), () => StrandDemos.Open(d), true));
            var tour = GuideLessons.TourOf(book, d.Id);
            if (tour != null) buttons.Add(ActionButton("graduation-cap", T("Guided tour", "Recorrido guiado"), () => Open("lesson:" + tour.Id), false));
            if (linkTitle) buttons.Add(ActionButton("zap", T("Its Events", "Sus Events"), () => Open("demo:" + d.Id), false));
            if (exists) buttons.Add(ActionButton("refresh-cw", T("Create again", "Crear de nuevo"), () => StrandDemos.Create(d), false));
            card.Add(buttons);
            return card;
        }

        void DemoPage(GuideBook book, string id)
        {
            var d = StrandDemos.Find(id);
            if (d == null)
            {
                NotFound("demo:" + id);
                return;
            }
            view!.Add(DemoCard(book, d, false));

            // Every object with Events, in the order the demo adds them: a click opens the demo and selects it.
            var objects = new List<(string Object, List<string> Events)>();
            foreach (var (obj, json) in d.Events)
            {
                int at = objects.FindIndex(o => o.Object == obj);
                if (at < 0) { objects.Add((obj, new List<string>())); at = objects.Count - 1; }
                string name = "";
                try { name = Strand.Documents.EventDocument.Parse(json).Name ?? ""; } catch (Exception) { }
                if (name.Length > 0) objects[at].Events.Add(name);
            }
            if (objects.Count > 0)
            {
                view.Add(SectionTitle(T("Its Events", "Sus Events"), "zap", S.Accent(NodeKind.Trigger)));
                view.Add(Muted(T("Click an object to open the demo with it selected, then read its Events in the Inspector.",
                    "Hacé click en un objeto para abrir la demo con él seleccionado, y leé sus Events en el Inspector."), 12));
                foreach (var (obj, events) in objects)
                {
                    string o = obj;
                    var row = ListRow("box", S.BrandLight, o, string.Join(" | ", events), "");
                    row.RegisterCallback<MouseDownEvent>(e => { if (e.button == 0) StrandDemos.Open(d, o); });
                    view.Add(row);
                }
            }
        }

        void SearchPage(GuideBook book, string query)
        {
            string[] tokens = query.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            bool Match(string haystack)
            {
                haystack = haystack.ToLowerInvariant();
                foreach (var t in tokens) if (haystack.IndexOf(t, StringComparison.Ordinal) < 0) return false;
                return true;
            }
            view!.Add(Title(T($"Results for \"{query}\"", $"Resultados para \"{query}\""), 16));
            int total = 0;

            var nodes = new List<NodeDescriptor>();
            foreach (var d in StrandCatalog.Current.All)
            {
                var g = book.Node(d.Id);
                string text = d.Title + " " + d.Id + " " + d.Description + " " + d.Summary + " " + S.KindName(d.Kind);
                if (g != null) text += " " + g.Summary + " " + string.Join(" ", g.Use);
                if (Match(text)) nodes.Add(d);
            }
            nodes.Sort((a, b) => (a.Deprecated != null).CompareTo(b.Deprecated != null));
            if (nodes.Count > 0)
            {
                view.Add(SectionTitle(T("Nodes", "Nodos"), "blocks", S.Muted));
                foreach (var d in nodes)
                {
                    if (firstResult.Length == 0) firstResult = "node:" + d.Id;
                    view.Add(NodeRow(book, d));
                }
                total += nodes.Count;
            }

            var pages = new List<(string Target, string Icon, string Title, string Line)>();
            foreach (var topic in book.Topics.Values)
                if (Match(topic.Title + " " + topic.Summary + " " + string.Join(" ", topic.Body)))
                    pages.Add(("topic:" + topic.Id, topic.Icon, topic.Title, GuideText.Strip(topic.Summary)));
            foreach (var lesson in book.Lessons.Values)
                if (Match(lesson.Title + " " + lesson.Summary))
                    pages.Add(("lesson:" + lesson.Id, lesson.Icon, lesson.Title, GuideText.Strip(lesson.Summary)));
            foreach (var term in book.Terms.Values)
                if (Match(term.Term + " " + string.Join(" ", term.Aliases) + " " + term.Definition))
                    pages.Add(("term:" + term.Id, "book-marked", term.Term, GuideText.Strip(term.Definition)));
            if (pages.Count > 0)
            {
                view.Add(SectionTitle(T("Pages and glossary", "Páginas y glosario"), "book-open", S.Muted));
                foreach (var p in pages)
                {
                    if (firstResult.Length == 0) firstResult = p.Target;
                    view.Add(ListRow(p.Icon, S.BrandLight, p.Title, p.Line, p.Target));
                }
                total += pages.Count;
            }
            if (total == 0) view.Add(Muted(T("Nothing found. Try another word, in English or Spanish.", "No encontré nada. Probá con otra palabra, en español o inglés."), 12));
        }

        void NotFound(string target)
        {
            view!.Add(Title(T("Page not found", "No encontré esa página"), 16));
            view.Add(Muted(target, 12));
            var buttons = S.Row();
            buttons.style.marginTop = 10;
            buttons.Add(ActionButton("graduation-cap", T("Go home", "Ir al inicio"), () => Navigate("home"), true));
            view.Add(buttons);
        }

        // ------------------------------------------------------------------ examples

        VisualElement ExampleCard(GuideExample example)
        {
            var card = Card();
            var top = S.Row();
            top.Add(StrandIcons.Image("lightbulb", S.Accent(NodeKind.Trigger), 15));
            var title = Title(example.Title, 13);
            title.style.marginLeft = 7;
            top.Add(title);
            card.Add(top);
            if (example.Context.Length > 0)
            {
                var context = GuideText.Paragraph(example.Context, Open);
                context.style.marginTop = 4;
                card.Add(context);
            }
            if (example.Event == null) return card;
            card.Add(EventPreview(example.Event));
            var buttons = S.Row();
            buttons.style.marginTop = 8;
            var add = ActionButton("plus", T("Add to the selected object", "Agregar al objeto seleccionado"), () => AddExample(example), true);
            buttons.Add(add);
            buttons.Add(ActionButton("copy", T("Copy JSON", "Copiar JSON"), () =>
            {
                EditorGUIUtility.systemCopyBuffer = JsonModel.Write(Document(example));
                ShowNotification(new GUIContent(T("Copied. Paste it in Document (JSON) > Paste JSON.", "Copiado. Pegalo en Document (JSON) > Paste JSON.")));
            }, false));
            var hint = Muted("", 11);
            hint.style.marginLeft = 6;
            buttons.Add(hint);
            live.Add(() =>
            {
                var go = Selection.activeGameObject;
                add.SetEnabled(go != null);
                hint.text = go != null ? T("Adds a new Strand Event to ", "Agrega un Strand Event nuevo a ") + go.name : T("Select a GameObject first.", "Primero seleccioná un GameObject.");
            });
            card.Add(buttons);
            return card;
        }

        static JObject Document(GuideExample example)
        {
            var doc = new JObject();
            doc.Set("format", "strand.event/0");
            doc.Set("id", Guid.NewGuid().ToString());
            doc.Set("name", example.Event?.Str("name") ?? example.Title);
            if (example.Event != null)
                foreach (var key in example.Event.Keys)
                    if (key != "format" && key != "id" && key != "name") doc.Set(key, JsonModel.Clone(example.Event.Get(key)));
            if (!doc.Has("triggers")) doc.Set("triggers", new List<object?>());
            if (!doc.Has("instructions")) doc.Set("instructions", new List<object?>());
            return doc;
        }

        void AddExample(GuideExample example)
        {
            var go = Selection.activeGameObject;
            if (go == null) return;
            var component = Undo.AddComponent<StrandEvent>(go);
            var so = new SerializedObject(component);
            so.FindProperty("document").stringValue = JsonModel.Write(Document(example));
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorGUIUtility.PingObject(go);
            ShowNotification(new GUIContent(T("Added to ", "Agregado a ") + go.name));
        }

        VisualElement EventPreview(JObject ev)
        {
            var box = new VisualElement();
            box.style.backgroundColor = S.CardBody;
            S.Radius(box.style, 5);
            S.Padding(box.style, 8, 6);
            box.style.marginTop = 6;
            if (ev.Get("triggers") is List<object?> triggers && triggers.Count > 0)
            {
                box.Add(ListCaption(NodeKind.Trigger));
                PreviewRows(box, triggers, NodeKind.Trigger, 0);
            }
            if (ev.Get("instructions") is List<object?> instructions && instructions.Count > 0)
            {
                var caption = ListCaption(NodeKind.Instruction);
                caption.style.marginTop = 4;
                box.Add(caption);
                PreviewRows(box, instructions, NodeKind.Instruction, 0);
            }
            return box;
        }

        static VisualElement ListCaption(NodeKind kind)
        {
            var row = S.Row();
            row.Add(StrandIcons.Image(S.KindIcon(kind), S.Accent(kind), 11));
            var label = new Label(Plural(kind).ToUpperInvariant());
            label.style.fontSize = 9;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.color = S.Muted;
            label.style.marginLeft = 4;
            row.Add(label);
            row.style.marginBottom = 2;
            return row;
        }

        void PreviewRows(VisualElement box, List<object?> list, NodeKind kind, int depth)
        {
            foreach (var item in list)
            {
                if (!(item is JObject node)) continue;
                string type = node.Str("type") ?? "";
                if (!StrandCatalog.Current.TryGet(type, kind, out var d))
                {
                    box.Add(Muted(type, 11));
                    continue;
                }
                var row = SentenceRow(node, d);
                row.style.marginLeft = depth * 16;
                box.Add(row);
                foreach (var p in d.Params)
                {
                    if (p.Type != ParamType.Instructions) continue;
                    if ((node.Get("params") as JObject)?.Get(p.Name) is List<object?> nested && nested.Count > 0)
                    {
                        var block = new VisualElement();
                        block.style.borderLeftWidth = 2;
                        block.style.borderLeftColor = S.Border;
                        block.style.marginLeft = depth * 16 + 7;
                        block.style.paddingLeft = 2;
                        PreviewRows(block, nested, NodeKind.Instruction, 0);
                        box.Add(block);
                    }
                }
            }
        }

        VisualElement SentenceRow(JObject node, NodeDescriptor d)
        {
            var row = S.Row();
            S.Padding(row.style, 4, 2);
            S.Radius(row.style, 4);
            row.style.alignItems = Align.FlexStart;
            S.Hoverable(row, Color.clear, S.CardHover);
            var icon = StrandIcons.Image(d.Icon, S.NodeColor(d), 14);
            icon.style.marginTop = 2;
            icon.style.marginRight = 6;
            row.Add(icon);
            var sentence = new Label(StrandSentences.Node(node, d, _ => null)) { pickingMode = PickingMode.Ignore };
            sentence.style.whiteSpace = WhiteSpace.Normal;
            sentence.style.flexShrink = 1;
            sentence.style.color = S.Text;
            row.Add(sentence);
            if (node.Get("enabled") is bool on && !on) row.style.opacity = 0.5f;
            row.tooltip = d.Title + " · " + T("click to open its page", "click para abrir su página");
            row.RegisterCallback<MouseDownEvent>(e => { if (e.button == 0) Navigate("node:" + d.Id); });
            return row;
        }

        VisualElement SentencePreview(JObject node, NodeDescriptor d)
        {
            var card = S.Row();
            card.style.backgroundColor = S.Card;
            S.Radius(card.style, 5);
            S.Padding(card.style, 8, 6);
            card.style.marginBottom = 6;
            card.style.alignItems = Align.FlexStart;
            var icon = StrandIcons.Image(d.Icon, S.NodeColor(d), 16);
            icon.style.marginRight = 8;
            card.Add(icon);
            var sentence = new Label(StrandSentences.Node(node, d, _ => null));
            sentence.style.whiteSpace = WhiteSpace.Normal;
            sentence.style.flexShrink = 1;
            sentence.style.color = S.Text;
            card.Add(sentence);
            return card;
        }

        // ------------------------------------------------------------------ building blocks

        VisualElement Header(string icon, Color color, string title, string? subtitle, List<VisualElement>? chips)
        {
            var row = S.Row();
            row.style.marginBottom = 10;
            row.style.alignItems = Align.Center;
            row.Add(StrandIcons.Badge(icon, color, 42));
            var column = new VisualElement();
            column.style.marginLeft = 12;
            column.style.flexShrink = 1;
            var titleRow = S.Row();
            titleRow.style.flexWrap = Wrap.Wrap;
            var label = Title(title, 20);
            label.style.marginRight = 4;
            titleRow.Add(label);
            if (chips != null) foreach (var chip in chips) titleRow.Add(chip);
            column.Add(titleRow);
            if (!string.IsNullOrEmpty(subtitle)) column.Add(Muted(subtitle!, 13));
            row.Add(column);
            return row;
        }

        static Label Title(string text, float size)
        {
            var label = new Label(text);
            label.style.fontSize = size;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.color = S.Text;
            label.style.whiteSpace = WhiteSpace.Normal;
            return label;
        }

        static Label Muted(string text, float size)
        {
            var label = new Label(text);
            label.style.fontSize = size;
            label.style.color = S.Muted;
            label.style.whiteSpace = WhiteSpace.Normal;
            return label;
        }

        static Label Caption(string text)
        {
            var label = new Label(text.ToUpperInvariant());
            label.style.fontSize = 10;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.color = S.Muted;
            label.style.marginTop = 8;
            label.style.marginBottom = 4;
            return label;
        }

        static VisualElement SectionTitle(string text, string icon, Color color)
        {
            var row = S.Row();
            row.style.marginTop = 16;
            row.style.marginBottom = 6;
            row.style.paddingBottom = 4;
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = S.Border;
            row.Add(StrandIcons.Image(icon, color, 15));
            var label = Title(text, 14);
            label.style.marginLeft = 7;
            row.Add(label);
            return row;
        }

        static VisualElement Card()
        {
            var card = new VisualElement();
            card.style.backgroundColor = S.Card;
            S.Radius(card.style, 7);
            S.Padding(card.style, 12, 10);
            card.style.marginBottom = 10;
            return card;
        }

        VisualElement Tile(string icon, Color color, string title, string text, string target)
        {
            var tile = new VisualElement();
            tile.style.width = new Length(48, LengthUnit.Percent);
            tile.style.minWidth = 200;
            tile.style.flexGrow = 1;
            tile.style.marginRight = 8;
            tile.style.marginBottom = 8;
            S.Padding(tile.style, 12, 10);
            S.Radius(tile.style, 7);
            S.Hoverable(tile, S.Card, S.CardHover);
            var row = S.Row();
            row.pickingMode = PickingMode.Ignore;
            row.Add(StrandIcons.Badge(icon, color, 28));
            var column = new VisualElement { pickingMode = PickingMode.Ignore };
            column.style.marginLeft = 10;
            column.style.flexShrink = 1;
            var t = Title(title, 13);
            t.pickingMode = PickingMode.Ignore;
            column.Add(t);
            var line = Muted(text, 11);
            line.pickingMode = PickingMode.Ignore;
            column.Add(line);
            row.Add(column);
            tile.Add(row);
            tile.RegisterCallback<MouseDownEvent>(e => { if (e.button == 0) Navigate(target); });
            return tile;
        }

        VisualElement ListRow(string icon, Color color, string title, string line, string target)
        {
            var row = S.Row();
            row.style.alignItems = Align.FlexStart;
            S.Padding(row.style, 8, 6);
            S.Radius(row.style, 5);
            row.style.marginBottom = 2;
            S.Hoverable(row, Color.clear, S.CardHover);
            var image = StrandIcons.Image(icon, color, 16);
            image.style.marginTop = 1;
            row.Add(image);
            var column = new VisualElement { pickingMode = PickingMode.Ignore };
            column.style.marginLeft = 9;
            column.style.flexGrow = 1;
            column.style.flexShrink = 1;
            var t = Title(title, 12);
            t.pickingMode = PickingMode.Ignore;
            column.Add(t);
            if (line.Length > 0)
            {
                var l = Muted(line, 11);
                l.pickingMode = PickingMode.Ignore;
                column.Add(l);
            }
            row.Add(column);
            if (target.Length > 0) row.RegisterCallback<MouseDownEvent>(e => { if (e.button == 0) Navigate(target); });
            return row;
        }

        VisualElement NodeRow(GuideBook book, NodeDescriptor d)
        {
            var g = book.Node(d.Id);
            string line = g != null && g.Summary.Length > 0 ? GuideText.Strip(g.Summary) : d.Description ?? "";
            var row = ListRow(d.Icon ?? S.KindIcon(d.Kind), S.NodeColor(d), d.Title, line, "node:" + d.Id);
            if (d.Deprecated != null)
            {
                row.style.opacity = 0.6f;
                var chip = S.Chip(T("OLD", "VIEJO"), S.Problem);
                chip.pickingMode = PickingMode.Ignore;
                row.Add(chip);
            }
            return row;
        }

        VisualElement ParamRow(ParamDescriptor p)
        {
            var box = new VisualElement();
            S.Padding(box.style, 8, 5);
            box.style.marginBottom = 3;
            S.Radius(box.style, 4);
            box.style.backgroundColor = S.CardBody;
            var top = S.Row();
            top.style.flexWrap = Wrap.Wrap;
            var name = Title(p.Label ?? S.Nicify(p.Name), 12);
            top.Add(name);
            top.Add(S.Chip(TypeName(p.Type), S.Accent(NodeKind.Signal)));
            string? fallback = DefaultText(p);
            if (fallback != null)
            {
                var d = Muted(T("default: ", "por defecto: ") + fallback, 11);
                d.style.marginLeft = 8;
                top.Add(d);
            }
            box.Add(top);
            string description = p.Description ?? "";
            if (p.Type == ParamType.Enum && p.EnumValues.Count > 0)
            {
                var options = new List<string>();
                foreach (var v in p.EnumValues) options.Add(p.OptionLabels.TryGetValue(v, out var l) ? l : v);
                description += (description.Length > 0 ? " " : "") + T("Options: ", "Opciones: ") + string.Join(" · ", options) + ".";
            }
            if (description.Length > 0)
            {
                var text = Muted(description, 11);
                text.style.marginTop = 2;
                box.Add(text);
            }
            return box;
        }

        static string? DefaultText(ParamDescriptor p)
        {
            if (p.Type == ParamType.Object) return T("Self (this object)", "Self (este objeto)");
            if (p.Type == ParamType.Instructions || p.Type == ParamType.Conditions) return null;
            if (p.Default == null) return null;
            string text = p.Default.ToString();
            if (text == "\"\"" || text == "null") return null;
            return text.Trim('"');
        }

        static Button ActionButton(string icon, string text, Action onClick, bool primary)
        {
            var button = new Button(onClick);
            button.style.flexDirection = FlexDirection.Row;
            button.style.alignItems = Align.Center;
            button.style.height = 24;
            S.Padding(button.style, 9, 0);
            S.Radius(button.style, 5);
            button.style.marginLeft = 0;
            button.style.marginRight = 6;
            S.Border4(button.style, primary ? 0 : 1, S.Border);
            button.style.backgroundColor = primary ? S.Brand : S.Card;
            var image = StrandIcons.Image(icon, primary ? Color.white : S.Text, 13);
            image.style.marginRight = 5;
            button.Add(image);
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.style.color = primary ? Color.white : S.Text;
            button.Add(label);
            return button;
        }

        VisualElement PagerButton(string icon, string title, string target)
        {
            var button = ActionButton(icon, title, () => Navigate(target), false);
            if (icon == "arrow-right")
            {
                // Put the arrow after the title.
                var image = button[0];
                button.Remove(image);
                image.style.marginRight = 0;
                image.style.marginLeft = 5;
                button.Add(image);
            }
            return button;
        }

        static void Flash(VisualElement element)
        {
            var normal = element.style.backgroundColor;
            element.style.backgroundColor = S.Hover;
            S.Border4(element.style, 1, S.BrandLight);
            element.schedule.Execute(() =>
            {
                element.style.backgroundColor = normal;
                S.Border4(element.style, 0, Color.clear);
            }).StartingIn(1600);
        }

        // ------------------------------------------------------------------ helpers

        static List<GuideTopic> Topics(GuideBook book, string group)
        {
            var list = new List<GuideTopic>();
            foreach (var topic in book.Topics.Values) if (topic.Group == group) list.Add(topic);
            list.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Title, b.Title));
            return list;
        }

        static string KindKey(NodeKind kind) => kind switch
        {
            NodeKind.Trigger => "trigger",
            NodeKind.Instruction => "instruction",
            NodeKind.Condition => "condition",
            _ => "signal",
        };

        static NodeKind KindFromKey(string key) => key switch
        {
            "trigger" => NodeKind.Trigger,
            "instruction" => NodeKind.Instruction,
            "condition" => NodeKind.Condition,
            _ => NodeKind.Signal,
        };

        static string Plural(NodeKind kind) => S.KindName(kind) + "s";

        static string KindLine(NodeKind kind) => kind switch
        {
            NodeKind.Trigger => T("Start an Event when something happens.", "Arrancan un Event cuando pasa algo."),
            NodeKind.Instruction => T("The steps an Event runs, top to bottom.", "Los pasos que corre un Event, de arriba abajo."),
            NodeKind.Condition => T("Yes or no questions that decide what runs.", "Preguntas de sí o no que deciden qué corre."),
            _ => T("Values read at the moment they are used.", "Valores que se leen en el momento en que se usan."),
        };

        static int Count(NodeKind kind)
        {
            int n = 0;
            foreach (var d in StrandCatalog.Current.All) if (d.Kind == kind && d.Deprecated == null) n++;
            return n;
        }

        static string TypeName(ParamType type) => type switch
        {
            ParamType.Number => T("Number", "Número"),
            ParamType.Integer => T("Whole number", "Número entero"),
            ParamType.String => T("Text", "Texto"),
            ParamType.Bool => T("Yes/No", "Sí/No"),
            ParamType.Enum => T("Option", "Opción"),
            ParamType.Values => T("List of values", "Lista de valores"),
            ParamType.Instructions => "Instructions",
            ParamType.Conditions => "Conditions",
            ParamType.Vector2 => "Vector2",
            ParamType.Vector3 => "Vector3",
            ParamType.Color => "Color",
            ParamType.Object => T("Object", "Objeto"),
            ParamType.Asset => "Asset",
            _ => T("Any value", "Cualquier valor"),
        };

        static string LevelName(string level) => level switch
        {
            "basics" => "Basics",
            "intermediate" => T("Intermediate", "Intermedio"),
            "modules" => T("Modules", "Módulos"),
            _ => T("Advanced", "Avanzado"),
        };

        static Color LevelColor(string level) => level switch
        {
            "basics" => S.ForTheme(S.Hex("#4ADE80")),
            "intermediate" => S.ForTheme(S.Hex("#F5B040")),
            "modules" => S.ForTheme(S.Hex("#A78BFA")),
            _ => S.ForTheme(S.Hex("#F87171")),
        };
    }
}
