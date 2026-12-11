using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using Strand.Mcp;

if (args.Contains("--help") || args.Contains("-h"))
{
    Console.WriteLine("""
        strand-mcp: MCP server (stdio) for Strand.

          --root <dir>            Folder that event_read and event_write may use
                                  (default: the Unity, Godot or Unreal project if given, else the current folder)
          --unity-project <dir>   Use the project's catalog (Library/Strand/catalog.json) and module guides
          --godot-project <dir>   Use the Godot project's catalog (.godot/strand/catalog.json)
          --unreal-project <dir>  Use the Unreal project's catalog (Saved/Strand/catalog.json)
          --catalog <engine=file> Add or replace an engine catalog (strand.catalog/0)
        """);
    return 0;
}

ServerOptions options;
try { options = ServerOptions.Parse(args); }
catch (ArgumentException e)
{
    Console.Error.WriteLine(e.Message);
    return 2;
}

var builder = Host.CreateApplicationBuilder(Array.Empty<string>());
// stdout carries the protocol: every log goes to stderr.
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.Services.AddSingleton(options);
builder.Services.AddSingleton<Knowledge>();
builder.Services
    .AddMcpServer(o =>
    {
        o.ServerInfo = new Implementation { Name = "strand", Title = "Strand", Version = typeof(Knowledge).Assembly.GetName().Version?.ToString(3) ?? "0.1.0" };
        o.ServerInstructions = StrandTools.Instructions;
    })
    .WithStdioServerTransport()
    .WithTools<StrandTools>();
await builder.Build().RunAsync();
return 0;
