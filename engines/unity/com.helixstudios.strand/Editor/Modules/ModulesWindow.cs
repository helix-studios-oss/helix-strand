#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Strand.Catalog;
using Strand.Json;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UIElements;
using S = Strand.Unity.Editing.StrandEditorStyles;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// Tools > Strand > Modules: the installed modules and their nodes, and the module Registry, an
    /// index of community modules that installs them with the Package Manager (docs/registry.md).
    /// </summary>
    public sealed class ModulesWindow : EditorWindow
    {
        public const string RegistryUrlPref = "Strand.RegistryUrl";
        const string BundledRegistry = "Packages/com.helixstudios.strand/Editor/Registry/registry.json";

        bool registryTab;
        string query = "";
        VisualElement? body;
        Button? installedTab, registryTabButton;
        readonly HashSet<string> expanded = new HashSet<string>();
        List<StrandModuleInfo>? registry;
        string registryName = "";
        string registryStatus = "";
        UnityWebRequest? download;
        Request? install;
        /// <summary>The ids being installed: the module asked for and the dependencies it was missing.</summary>
        readonly List<string> installing = new List<string>();

        [MenuItem("Tools/Strand/Modules", false, 2)]
        public static void Open()
        {
            bool first = !HasOpenInstances<ModulesWindow>();
            var window = GetWindow<ModulesWindow>();
            window.titleContent = new GUIContent("Strand Modules", StrandIcons.Get("blocks"));
            window.minSize = new Vector2(420, 360);
            if (first && !window.docked)
            {
                // Unity opens new windows quite small; give the cards room for two lines of text.
                var at = window.position;
                window.position = new Rect(at.x, at.y, Mathf.Max(at.width, 600), Mathf.Max(at.height, 720));
            }
        }

        public static void OpenRegistry()
        {
            Open();
            var window = GetWindow<ModulesWindow>();
            window.registryTab = true;
            window.Draw();
        }

        void CreateGUI()
        {
            var root = rootVisualElement;
            root.style.backgroundColor = S.Dark ? S.Hex("#1F1F23") : S.Hex("#F2F2F6");

            var top = S.Row();
            S.Padding(top.style, 12, 10);
            top.style.backgroundColor = S.Card;
            top.style.flexShrink = 0; // a long Registry list must not squeeze the header
            top.Add(StrandIcons.Image("strand-mark", Color.white, 30));
            var titles = new VisualElement();
            titles.style.marginLeft = 10;
            titles.style.flexGrow = 1;
            titles.Add(new Label("Modules") { style = { fontSize = 16, unityFontStyleAndWeight = FontStyle.Bold } });
            titles.Add(new Label("Strand · by Helix Studios") { style = { color = S.Muted, fontSize = 11 } });
            top.Add(titles);
            installedTab = Tab("package-check", "Installed", () => { registryTab = false; Draw(); });
            registryTabButton = Tab("store", "Registry", () => { registryTab = true; Draw(); });
            top.Add(installedTab);
            top.Add(registryTabButton);
            root.Add(top);

            var search = new ToolbarSearchField();
            search.style.width = StyleKeyword.Auto;
            search.style.flexShrink = 0;
            S.Margin(search.style, 12, 8);
            search.RegisterValueChangedCallback(e => { query = e.newValue.Trim().ToLowerInvariant(); Draw(); });
            root.Add(search);

            var scroll = new ScrollView();
            scroll.style.flexGrow = 1;
            scroll.style.flexBasis = 0;
            body = new VisualElement();
            S.Padding(body.style, 12, 2);
            scroll.Add(body);
            root.Add(scroll);
            Draw();
        }

        Button Tab(string icon, string text, Action onClick)
        {
            var b = new Button(onClick);
            b.style.flexDirection = FlexDirection.Row;
            b.style.alignItems = Align.Center;
            b.style.height = 26;
            S.Padding(b.style, 10, 2);
            S.Radius(b.style, 13);
            S.Border4(b.style, 0, Color.clear);
            b.Add(StrandIcons.Image(icon, S.Text, 14));
            b.Add(new Label(text) { style = { marginLeft = 5 } });
            return b;
        }

        void Draw()
        {
            if (body == null) return;
            if (installedTab != null && registryTabButton != null)
            {
                installedTab.style.backgroundColor = registryTab ? Color.clear : S.Brand;
                registryTabButton.style.backgroundColor = registryTab ? S.Brand : Color.clear;
                installedTab.style.color = registryTab ? S.Text : Color.white;
                registryTabButton.style.color = registryTab ? Color.white : S.Text;
            }
            body.Clear();
            if (registryTab) DrawRegistry(); else DrawInstalled();
        }

        bool Match(StrandModuleInfo m) =>
            query.Length == 0 || (m.Name + " " + m.Id + " " + m.Summary + " " + m.Category + " " + string.Join(" ", m.Tags)).ToLowerInvariant().Contains(query);

        // ------------------------------------------------------------------ installed

        void DrawInstalled()
        {
            var counts = new Dictionary<string, int>();
            foreach (var d in StrandCatalog.Current.All) counts[d.Module] = (counts.TryGetValue(d.Module, out var n) ? n : 0) + 1;
            int shown = 0;
            foreach (var m in StrandModules.Installed)
            {
                if (!Match(m)) continue;
                shown++;
                var card = Card(m);
                var meta = S.Row();
                meta.style.marginTop = 4;
                meta.Add(new Label($"{m.Id}.*  ·  {(counts.TryGetValue(m.Id, out var c) ? c : 0)} nodes  ·  {m.License}") { style = { color = S.Muted, fontSize = 10 } });
                ((VisualElement)card.userData).Add(meta);
                var buttons = S.Row();
                buttons.style.marginTop = 6;
                bool open = expanded.Contains(m.Id);
                buttons.Add(SmallButton(open ? "chevron-down" : "chevron-right", "Nodes", () => { if (!expanded.Remove(m.Id)) expanded.Add(m.Id); Draw(); }));
                buttons.Add(SmallButton("graduation-cap", "Guide", () => StrandGuide.OpenPage("module:" + m.Id)));
                if (m.Docs.Length > 0) buttons.Add(SmallButton("book-open", "Docs", () => OpenDocs(m)));
                ((VisualElement)card.userData).Add(buttons);
                if (open) ((VisualElement)card.userData).Add(NodeList(m.Id));
                body!.Add(card);
            }
            if (shown == 0) body!.Add(Muted(query.Length > 0 ? "No installed module matches." : "No modules found."));
            var footer = Muted("Modules add Triggers, Instructions, Conditions and Signals. Get more in the Registry tab, or write your own: see Tools > Strand > Help > Writing Modules.");
            footer.style.marginTop = 8;
            body!.Add(footer);
        }

        VisualElement NodeList(string module)
        {
            var list = new VisualElement();
            list.style.marginTop = 6;
            list.style.paddingTop = 4;
            list.style.borderTopWidth = 1;
            list.style.borderTopColor = S.Border;
            foreach (NodeKind kind in Enum.GetValues(typeof(NodeKind)))
            {
                var nodes = new List<NodeDescriptor>();
                foreach (var d in StrandCatalog.Current.All) if (d.Module == module && d.Kind == kind && d.Deprecated == null) nodes.Add(d);
                if (nodes.Count == 0) continue;
                var header = S.Row();
                header.style.marginTop = 4;
                header.Add(StrandIcons.Image(S.KindIcon(kind), S.Accent(kind), 12));
                header.Add(new Label(S.KindName(kind).ToUpperInvariant() + "S") { style = { fontSize = 10, color = S.Muted, marginLeft = 4, unityFontStyleAndWeight = FontStyle.Bold } });
                list.Add(header);
                foreach (var d in nodes)
                {
                    var row = S.Row();
                    row.style.marginLeft = 4;
                    row.style.marginTop = 2;
                    row.style.alignItems = Align.FlexStart;
                    row.tooltip = d.Id;
                    var icon = StrandIcons.Image(d.Icon, S.NodeColor(d), 14);
                    icon.style.marginTop = 1;
                    row.Add(icon);
                    var text = new Label($"<b>{S.Escape(d.Title)}</b>  <color={S.MutedHex}>{S.Escape(d.Description ?? "")}</color>");
                    text.style.whiteSpace = WhiteSpace.Normal;
                    text.style.marginLeft = 6;
                    text.style.flexShrink = 1;
                    text.style.fontSize = 11;
                    row.Add(text);
                    list.Add(row);
                }
            }
            return list;
        }

        static void OpenDocs(StrandModuleInfo m)
        {
            if (m.Docs.StartsWith("http", StringComparison.Ordinal)) { Application.OpenURL(m.Docs); return; }
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(m.Path);
            string root = package != null ? package.resolvedPath : Path.GetDirectoryName(Path.GetFullPath(m.Path)) ?? "";
            string file = Path.Combine(root, m.Docs);
            if (File.Exists(file)) EditorUtility.OpenWithDefaultApp(file);
            else Debug.LogWarning("[Strand] Docs not found: " + file);
        }

        // ------------------------------------------------------------------ registry

        void DrawRegistry()
        {
            if (registry == null && download == null) LoadRegistry();
            var source = S.Row();
            source.style.marginBottom = 6;
            string url = EditorPrefs.GetString(RegistryUrlPref, "");
            var urlField = new TextField { value = url, isDelayed = true, tooltip = "The address of a registry index (strand.registry/0). Empty uses the index bundled with the package." };
            urlField.style.flexGrow = 1;
            urlField.style.marginLeft = 0;
            urlField.RegisterValueChangedCallback(e => { EditorPrefs.SetString(RegistryUrlPref, e.newValue.Trim()); registry = null; Draw(); });
            source.Add(new Label("Index") { style = { color = S.Muted, marginRight = 6, fontSize = 11 } });
            source.Add(urlField);
            source.Add(S.IconButton("refresh-cw", "Reload the index", () => { registry = null; Draw(); }));
            body!.Add(source);
            if (registryStatus.Length > 0)
            {
                var status = Muted(registryStatus);
                status.style.marginBottom = 6;
                body.Add(status);
            }
            if (registry == null) { body.Add(Muted("Loading…")); return; }

            int shown = 0;
            foreach (var m in registry)
            {
                if (!Match(m)) continue;
                shown++;
                var card = Card(m);
                var content = (VisualElement)card.userData;
                var meta = S.Row();
                meta.style.marginTop = 4;
                string authors = m.Authors.Count > 0 ? "by " + string.Join(", ", m.Authors) : "";
                string tags = m.Tags.Count > 0 ? "  ·  " + string.Join(", ", m.Tags) : "";
                meta.Add(new Label(authors + tags) { style = { color = S.Muted, fontSize = 10 } });
                content.Add(meta);
                var buttons = S.Row();
                buttons.style.marginTop = 6;
                var installedModule = StrandModules.Find(m.Id);
                if (installedModule != null)
                    buttons.Add(S.Chip("✓ Installed " + installedModule.Version, S.Running));
                else if (m.Status == "planned")
                    buttons.Add(S.Chip("Coming soon", S.Muted));
                else if (installing.Contains(m.Id))
                    buttons.Add(S.Chip("Installing…", S.BrandLight));
                else if (m.UnityGitUrl.Length > 0 && !SupportsThisStrand(m))
                    buttons.Add(S.Chip("Needs Strand " + m.MinStrand + " or newer", S.Problem));
                else if (m.UnityGitUrl.Length > 0 && MissingDependency(m) is string missing)
                    buttons.Add(S.Chip("Needs " + missing + ", which this index does not have", S.Problem));
                else if (m.UnityGitUrl.Length > 0)
                {
                    var plan = InstallPlan(m);
                    string also = plan.Count > 1 ? " (also " + string.Join(", ", plan.GetRange(0, plan.Count - 1).ConvertAll(d => d.Name)) + ")" : "";
                    buttons.Add(SmallButton("download", "Install" + also, () => Install(m), primary: true));
                }
                else
                    buttons.Add(S.Chip("Not available for Unity yet", S.Muted));
                if (m.Repository.Length > 0) buttons.Add(SmallButton("external-link", "Repository", () => Application.OpenURL(m.Repository)));
                content.Add(buttons);
                body.Add(card);
            }
            if (shown == 0) body.Add(Muted("No module in the index matches."));
        }

        void LoadRegistry()
        {
            string url = EditorPrefs.GetString(RegistryUrlPref, "");
            if (url.Length == 0)
            {
                var text = AssetDatabase.LoadAssetAtPath<TextAsset>(BundledRegistry);
                ParseRegistry(text != null ? text.text : "{}", "Bundled sample index. The public community registry goes live with the open-source repository.");
                return;
            }
            download = UnityWebRequest.Get(url);
            download.SendWebRequest();
            registryStatus = "Loading " + url + "…";
            EditorApplication.update += PollDownload;
        }

        void PollDownload()
        {
            if (download == null || !download.isDone) return;
            EditorApplication.update -= PollDownload;
            if (download.result == UnityWebRequest.Result.Success) ParseRegistry(download.downloadHandler.text, "Index: " + download.url);
            else
            {
                registry = new List<StrandModuleInfo>();
                registryStatus = $"Could not load the index ({download.error}). Clear the address to use the bundled one.";
            }
            download.Dispose();
            download = null;
            Draw();
        }

        void ParseRegistry(string text, string status)
        {
            registry = new List<StrandModuleInfo>();
            try
            {
                var json = JsonValue.Parse(text);
                if (json.GetString("format") != "strand.registry/0") throw new FormatException("not a strand.registry/0 index");
                registryName = json.GetString("name") ?? "";
                if (json.TryGet("modules", out var modules))
                    foreach (var item in modules.Items) registry.Add(StrandModuleInfo.FromJson(item));
                registryStatus = (registryName.Length > 0 ? registryName + ". " : "") + status;
            }
            catch (Exception e) { registryStatus = "The index is not valid: " + e.Message; }
        }

        /// <summary>True when the entry has no <c>minStrand</c> or the installed Strand is at least that version.</summary>
        static bool SupportsThisStrand(StrandModuleInfo m)
        {
            if (m.MinStrand.Length == 0) return true;
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(StrandEvent).Assembly);
            if (info == null) return true;
            return !TryParseVersion(m.MinStrand, out var min) || !TryParseVersion(info.version, out var current) || current >= min;
        }

        static bool TryParseVersion(string text, out Version version)
        {
            int dash = text.IndexOf('-');
            return Version.TryParse(dash >= 0 ? text.Substring(0, dash) : text, out version!);
        }

        /// <summary>The registry entry with this id that Unity can install, or null.</summary>
        StrandModuleInfo? Entry(string id)
        {
            if (registry == null) return null;
            foreach (var e in registry) if (e.Id == id && e.Status != "planned" && e.UnityGitUrl.Length > 0) return e;
            return null;
        }

        /// <summary>A dependency that is neither installed nor in the index, or null when they all are.</summary>
        string? MissingDependency(StrandModuleInfo m)
        {
            InstallPlan(m, out var missing);
            return missing;
        }

        List<StrandModuleInfo> InstallPlan(StrandModuleInfo m) => InstallPlan(m, out _);

        /// <summary>The modules to install for <paramref name="m"/>, dependencies first, without the ones already installed.</summary>
        List<StrandModuleInfo> InstallPlan(StrandModuleInfo m, out string? missing)
        {
            var plan = new List<StrandModuleInfo>();
            string? notFound = null;
            void Visit(StrandModuleInfo module, int depth)
            {
                if (depth > 8 || plan.Contains(module)) return;
                foreach (var d in module.Dependencies)
                {
                    if (StrandModules.Find(d.Key) != null) continue;
                    var entry = Entry(d.Key);
                    if (entry == null) { notFound ??= d.Key; continue; }
                    Visit(entry, depth + 1);
                }
                if (!plan.Contains(module)) plan.Add(module);
            }
            Visit(m, 0);
            missing = notFound;
            return plan;
        }

        /// <summary>Installs a module and the dependencies it is missing in one Package Manager request.</summary>
        void Install(StrandModuleInfo m)
        {
            if (install != null) { Debug.LogWarning("[Strand] Another module is installing."); return; }
            var plan = InstallPlan(m);
            installing.Clear();
#if UNITY_2021_2_OR_NEWER
            installing.AddRange(plan.ConvertAll(p => p.Id));
            install = Client.AddAndRemove(plan.ConvertAll(p => p.UnityGitUrl).ToArray(), null);
#else
            // Older editors add one package per request: the first missing dependency, then the rest on the next click.
            installing.Add(plan[0].Id);
            install = Client.Add(plan[0].UnityGitUrl);
#endif
            EditorApplication.update += PollInstall;
            Draw();
        }

        void PollInstall()
        {
            if (install == null || !install.IsCompleted) return;
            EditorApplication.update -= PollInstall;
            var names = installing.ConvertAll(id => Entry(id)?.Name ?? id);
            if (install.Status == StatusCode.Success) Debug.Log($"[Strand] Installed {string.Join(", ", names)}.");
            else Debug.LogError($"[Strand] Could not install {string.Join(", ", names)}: {install.Error?.message}");
            install = null;
            installing.Clear();
            StrandModules.Refresh();
            StrandCatalog.Reset();
            Draw();
        }

        void OnDisable()
        {
            EditorApplication.update -= PollDownload;
            EditorApplication.update -= PollInstall;
        }

        // ------------------------------------------------------------------ shared

        /// <summary>A module card: badge, name, version, chips and summary. Its content column is in userData.</summary>
        static VisualElement Card(StrandModuleInfo m)
        {
            var card = S.Row();
            card.style.alignItems = Align.FlexStart;
            card.style.backgroundColor = S.Card;
            S.Radius(card.style, 8);
            S.Padding(card.style, 10, 9);
            card.style.marginBottom = 6;
            card.Add(StrandIcons.Badge(m.Icon, S.Hex(m.Color), 40));
            var content = new VisualElement();
            content.style.marginLeft = 10;
            content.style.flexGrow = 1;
            content.style.flexShrink = 1;
            var title = S.Row();
            title.Add(new Label(m.Name) { style = { fontSize = 13, unityFontStyleAndWeight = FontStyle.Bold } });
            if (m.Version.Length > 0) title.Add(new Label("v" + m.Version) { style = { color = S.Muted, fontSize = 11, marginLeft = 6 } });
            if (m.BuiltIn) title.Add(S.Chip("Built in", S.BrandLight));
            if (m.Verified) title.Add(S.Chip("Verified", S.Running));
            if (m.Status == "planned") title.Add(S.Chip("Planned", S.Muted));
            if (m.Status == "deprecated") title.Add(S.Chip("Deprecated", S.Problem));
            if (m.Category.Length > 0) title.Add(S.Chip(m.Category, S.Muted));
            content.Add(title);
            var summary = new Label(m.Summary.Length > 0 ? m.Summary : m.Description);
            summary.style.whiteSpace = WhiteSpace.Normal;
            summary.style.marginTop = 2;
            content.Add(summary);
            card.Add(content);
            card.userData = content;
            return card;
        }

        static Button SmallButton(string icon, string text, Action onClick, bool primary = false)
        {
            var b = new Button(onClick);
            b.style.flexDirection = FlexDirection.Row;
            b.style.alignItems = Align.Center;
            b.style.height = 22;
            b.style.marginLeft = 0;
            b.style.marginRight = 6;
            S.Padding(b.style, 8, 1);
            S.Radius(b.style, 4);
            if (primary)
            {
                b.style.backgroundColor = S.Brand;
                b.style.color = Color.white;
            }
            b.Add(StrandIcons.Image(icon, primary ? Color.white : S.Muted, 12));
            b.Add(new Label(text) { style = { marginLeft = 4, fontSize = 11 } });
            return b;
        }

        static Label Muted(string text) => new Label(text) { style = { color = S.Muted, whiteSpace = WhiteSpace.Normal, fontSize = 11 } };
    }
}
