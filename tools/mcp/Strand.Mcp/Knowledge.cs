using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Strand.Catalog;

namespace Strand.Mcp;

/// <summary>Where the server finds catalogs, guides and files. Built from the command line.</summary>
public sealed class ServerOptions
{
    /// <summary>
    /// The folder event_read and event_write may use. Paths outside it are refused. Defaults to the
    /// Unity project when one is given, else the current folder.
    /// </summary>
    public string Root { get; set; } = Directory.GetCurrentDirectory();

    /// <summary>A Unity project: its Library/Strand/catalog.json and the guide files of its packages are used.</summary>
    public string? UnityProject { get; set; }

    /// <summary>Extra catalogs: engine name and path of a strand.catalog/0 file.</summary>
    public List<(string Engine, string Path)> Catalogs { get; } = new();

    public static ServerOptions Parse(string[] args)
    {
        var o = new ServerOptions();
        bool rootGiven = false;
        for (int i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value");
            switch (args[i])
            {
                case "--root": o.Root = Path.GetFullPath(Next()); rootGiven = true; break;
                case "--unity-project": o.UnityProject = Path.GetFullPath(Next()); break;
                case "--catalog":
                {
                    var value = Next();
                    int eq = value.IndexOf('=');
                    if (eq <= 0) throw new ArgumentException("--catalog takes engine=path, for example unity=catalog.json");
                    o.Catalogs.Add((value[..eq], Path.GetFullPath(value[(eq + 1)..])));
                    break;
                }
                default: throw new ArgumentException($"Unknown option {args[i]}. Use --help for the options.");
            }
        }
        if (!rootGiven && o.UnityProject != null) o.Root = o.UnityProject;
        return o;
    }
}

/// <summary>A node catalog of one engine, as JSON (strand.catalog/0).</summary>
public sealed class EngineCatalog
{
    public EngineCatalog(string engine, string source, JsonArray nodes)
    {
        Engine = engine;
        Source = source;
        Nodes = nodes;
        foreach (var n in nodes)
            if (n is JsonObject o && o["id"]?.GetValue<string>() is string id) ById[id] = o;
    }

    public string Engine { get; }
    /// <summary>Where the catalog came from: built in, a snapshot, a project or a file.</summary>
    public string Source { get; }
    public JsonArray Nodes { get; }
    public Dictionary<string, JsonObject> ById { get; } = new(StringComparer.Ordinal);
}

/// <summary>
/// Everything the server knows: the catalog of each engine, the guide (node pages, topics,
/// glossary, lessons) in English and Spanish, the spec and the conformance cases.
/// </summary>
public sealed class Knowledge
{
    static readonly Assembly Self = typeof(Knowledge).Assembly;

    readonly Dictionary<string, EngineCatalog> engines = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Guide> guides = new(StringComparer.OrdinalIgnoreCase);

    public Knowledge(ServerOptions options)
    {
        Options = options;
        // core: the live catalog of the C# core.
        engines["core"] = new EngineCatalog("core", "built in (Strand.Core)", ParseCatalog(CatalogJson.Export(NodeCatalog.CreateCore()).ToString()));

        // unity: the project's own catalog when given (reloaded when Unity rewrites it), else the
        // snapshot shipped with the server.
        // The snapshot also lists the nodes of the official modules (Inventory, Quest, Dialogue, Behavior, Character, Traversal, Stats, Shooter, Melee), so agents
        // can plan with them; a project catalog lists only what the project has installed.
        var unityNodes = ParseCatalog(Resource("catalog/unity.catalog.json")!);
        var moduleNames = new List<string>();
        foreach (var name in Self.GetManifestResourceNames().Where(n => n.StartsWith("catalog/modules/", StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal))
        {
            foreach (var node in ParseCatalog(Resource(name)!)) unityNodes.Add(node!.DeepClone());
            moduleNames.Add(name["catalog/modules/".Length..].Replace(".catalog.json", ""));
        }
        engines["unity"] = new EngineCatalog("unity",
            "snapshot of com.helixstudios.strand" + (moduleNames.Count > 0 ? " and the modules " + string.Join(", ", moduleNames) : ""), unityNodes);
        projectCatalog = options.UnityProject == null ? null : Path.Combine(options.UnityProject, "Library", "Strand", "catalog.json");
        RefreshProjectCatalog();

        foreach (var (engine, path) in options.Catalogs)
            engines[engine] = new EngineCatalog(engine, path, ParseCatalog(File.ReadAllText(path)));

        var guideFiles = new List<string>();
        foreach (var name in Self.GetManifestResourceNames())
            if (name.StartsWith("guide/", StringComparison.Ordinal)) guideFiles.Add(Resource(name)!);
        if (options.UnityProject != null) guideFiles.AddRange(ProjectGuides(options.UnityProject));
        foreach (var language in new[] { "en", "es" }) guides[language] = new Guide(language);
        foreach (var text in guideFiles)
        {
            try
            {
                var doc = JsonNode.Parse(text)!.AsObject();
                if (doc["format"]?.GetValue<string>() != "strand.guide/0") continue;
                var language = doc["language"]?.GetValue<string>() ?? "en";
                if (!guides.TryGetValue(language, out var guide)) guides[language] = guide = new Guide(language);
                guide.Add(doc);
            }
            catch (JsonException e) { warnings.Add("A guide file could not be read: " + e.Message); }
        }
    }

    public ServerOptions Options { get; }

    /// <summary>Problems found while loading, shown by catalog_overview.</summary>
    public List<string> Warnings
    {
        get
        {
            lock (gate)
            {
                RefreshProjectCatalog();
                var list = new List<string>(warnings);
                if (projectCatalog != null && projectCatalogTime == null)
                    list.Add($"{projectCatalog} not found: open the project in Unity once with Strand 0.3.1 or later. Using the built-in Unity snapshot.");
                return list;
            }
        }
    }

    /// <summary>Every engine catalog, core first.</summary>
    public IReadOnlyList<EngineCatalog> Engines
    {
        get { lock (gate) { RefreshProjectCatalog(); return engines.Values.ToList(); } }
    }

    readonly object gate = new();
    readonly List<string> warnings = new();
    readonly string? projectCatalog;
    DateTime? projectCatalogTime;

    /// <summary>
    /// Loads the project's catalog again when Unity has rewritten it (it does after every script
    /// reload), so nodes of a module added while the server runs show up without a restart.
    /// </summary>
    void RefreshProjectCatalog()
    {
        if (projectCatalog == null) return;
        DateTime? time = File.Exists(projectCatalog) ? File.GetLastWriteTimeUtc(projectCatalog) : null;
        if (time == null || time == projectCatalogTime) return;
        try
        {
            var nodes = ParseCatalog(File.ReadAllText(projectCatalog));
            engines["unity"] = new EngineCatalog("unity", $"Unity project {Options.UnityProject} ({time:yyyy-MM-dd HH:mm:ss} UTC)", nodes);
            projectCatalogTime = time;
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            // Unity may be writing the file right now: keep the previous catalog and try next time.
        }
    }

    public EngineCatalog Engine(string? name)
    {
        name = string.IsNullOrWhiteSpace(name) ? "unity" : name.Trim();
        lock (gate)
        {
            RefreshProjectCatalog();
            return engines.TryGetValue(name, out var c) ? c
                : throw new ToolError($"Unknown engine '{name}'. Engines: {string.Join(", ", engines.Keys)}.");
        }
    }

    /// <summary>The engines whose catalog has this node.</summary>
    public List<string> EnginesOf(string id) => Engines.Where(e => e.ById.ContainsKey(id)).Select(e => e.Engine).ToList();

    /// <summary>The guide in a language; Spanish pages fall back to English ones.</summary>
    public Guide Guide(string? language) =>
        guides.TryGetValue(string.IsNullOrWhiteSpace(language) ? "en" : language!, out var g) ? g.WithFallback(guides["en"]) : guides["en"];

    public static string? Resource(string name)
    {
        using var stream = Self.GetManifestResourceStream(name);
        if (stream == null) return null;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static IEnumerable<string> ResourceNames(string prefix) =>
        Self.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal)).OrderBy(n => n, StringComparer.Ordinal);

    static JsonArray ParseCatalog(string json)
    {
        var doc = JsonNode.Parse(json)?.AsObject() ?? throw new FormatException("Empty catalog");
        if (doc["format"]?.GetValue<string>() != "strand.catalog/0") throw new FormatException("Not a strand.catalog/0 file");
        return doc["nodes"]?.AsArray() ?? new JsonArray();
    }

    static IEnumerable<string> ProjectGuides(string project)
    {
        foreach (var dir in new[] { "Assets", "Packages", Path.Combine("Library", "PackageCache") })
        {
            var full = Path.Combine(project, dir);
            if (!Directory.Exists(full)) continue;
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(full, "strand-guide*.json", SearchOption.AllDirectories).ToList(); }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }
            foreach (var f in files) yield return File.ReadAllText(f);
        }
    }
}

/// <summary>Guide pages of one language, merged from every strand.guide/0 file.</summary>
public sealed class Guide
{
    public Guide(string language) { Language = language; }

    public string Language { get; }
    public Dictionary<string, JsonObject> Nodes { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, JsonObject> Topics { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, JsonObject> Terms { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, JsonObject> Lessons { get; } = new(StringComparer.Ordinal);

    public void Add(JsonObject doc)
    {
        if (doc["nodes"] is JsonObject nodes)
            foreach (var (id, page) in nodes) if (page is JsonObject o) Nodes[id] = o;
        AddList(doc["topics"], Topics);
        AddList(doc["glossary"], Terms);
        AddList(doc["lessons"], Lessons);
    }

    static void AddList(JsonNode? list, Dictionary<string, JsonObject> into)
    {
        if (list is not JsonArray a) return;
        foreach (var item in a)
            if (item is JsonObject o && o["id"]?.GetValue<string>() is string id) into[id] = o;
    }

    /// <summary>A view with this guide's pages first and the other's pages where this one has none.</summary>
    public Guide WithFallback(Guide other)
    {
        if (ReferenceEquals(other, this)) return this;
        var g = new Guide(Language);
        foreach (var (k, v) in other.Nodes) g.Nodes[k] = v;
        foreach (var (k, v) in other.Topics) g.Topics[k] = v;
        foreach (var (k, v) in other.Terms) g.Terms[k] = v;
        foreach (var (k, v) in other.Lessons) g.Lessons[k] = v;
        foreach (var (k, v) in Nodes) g.Nodes[k] = v;
        foreach (var (k, v) in Topics) g.Topics[k] = v;
        foreach (var (k, v) in Terms) g.Terms[k] = v;
        foreach (var (k, v) in Lessons) g.Lessons[k] = v;
        return g;
    }
}

/// <summary>An error the agent can fix, returned as the tool's text instead of a stack trace.</summary>
public sealed class ToolError : Exception
{
    public ToolError(string message) : base(message) { }
}
