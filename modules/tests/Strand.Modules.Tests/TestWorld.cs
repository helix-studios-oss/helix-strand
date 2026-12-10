using System.Collections.Generic;
using Strand.Catalog;
using Strand.Runtime;

namespace Strand.Modules.Tests;

/// <summary>A Host whose objects are plain names: <c>{"object": "Chest"}</c> is the object "Chest".</summary>
public sealed class TestWorld
{
    public TestWorld(System.Func<NodeCatalog, NodeCatalog> addNodes)
    {
        Host = new Host(addNodes(NodeCatalog.CreateCore()))
        {
            ObjectResolver = (ev, args, r) => (r?.Path ?? "self") switch
            {
                "self" => ev.Owner,
                "target" => args.Target,
                var name => name,
            },
            LogHandler = (run, text, level) => Log.Add(text),
        };
        Host.RunFailed += run => Errors.Add(run.ErrorMessage ?? run.Reason ?? "?");
    }

    public Host Host { get; }
    public List<string> Log { get; } = new();
    public List<string> Errors { get; } = new();

    /// <summary>Loads an Event on an object. <paramref name="instructions"/> is the JSON of the instruction list's items.</summary>
    public EventInstance OnCommand(string owner, string command, string instructions) =>
        Host.Load("{\"format\":\"strand.event/0\",\"id\":\"" + command + "\",\"name\":\"" + command + "\"," +
                  "\"triggers\":[{\"type\":\"core.event.on-command@1\",\"params\":{\"command\":\"" + command + "\"}}]," +
                  "\"instructions\":[" + instructions + "]}", owner);

    public EventInstance On(string owner, string trigger, string triggerParams, string instructions) =>
        Host.Load("{\"format\":\"strand.event/0\",\"id\":\"t\",\"name\":\"t\"," +
                  "\"triggers\":[{\"type\":\"" + trigger + "\",\"params\":" + triggerParams + "}]," +
                  "\"instructions\":[" + instructions + "]}", owner);

    public void Send(string command) => Host.SendCommand(command);

    public void Tick(int frames = 1, double dt = 0.1)
    {
        for (int i = 0; i < frames; i++) Host.Tick(dt);
    }

    public static string LogNode(string text) => "{\"type\":\"core.debug.log@1\",\"params\":{\"text\":\"" + text + "\"}}";

    /// <summary>A log of a Signal's value: <paramref name="signal"/> is the Signal's JSON.</summary>
    public static string LogSignal(string signal) => "{\"type\":\"core.debug.log@1\",\"params\":{\"text\":" + signal + "}}";
}
