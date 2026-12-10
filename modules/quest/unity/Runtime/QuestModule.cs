#nullable enable
using Strand.Catalog;
using Strand.Modules.Save;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Quests
{
    /// <summary>
    /// The <c>quest</c> module in Unity: adds its nodes, loads quest assets from Resources, shows the
    /// tracker and the journal, and saves quest progress with the Save module.
    /// </summary>
    public sealed class QuestModule : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) => QuestNodes.AddTo(catalog);

        public void SetUp(Host host)
        {
            var service = QuestService.Of(host);
            foreach (var asset in Resources.LoadAll<StrandQuest>("")) Register(service, asset);
            service.FindMissing = Find;
            service.View = new JournalProxy(service);
            service.Changed += progress =>
            {
                // The tracker appears with the first tracked quest; a scene can bring its own.
                if (progress.Tracked) StrandQuestTracker.Find(create: true)?.Attach(service);
            };

            StrandSaveSystem.RegisterGlobalPart("quests",
                () =>
                {
                    var h = StrandRunner.Host;
                    return h != null ? QuestService.Of(h).Write() : null;
                },
                data =>
                {
                    var s = QuestService.Of(StrandRunner.EnsureHost());
                    void Read()
                    {
                        foreach (var id in s.Read(data))
                            Debug.LogWarning($"[Strand] The save has a quest '{id}' that no quest asset in a Resources folder has.");
                    }
                    var tracker = StrandQuestTracker.Find(create: false);
                    if (tracker != null) tracker.Quietly(Read);
                    else Read();
                    foreach (var p in s.Started)
                        if (p.Tracked) { StrandQuestTracker.Find(create: true)?.Attach(s); break; }
                });
        }

        /// <summary>Adds a quest asset to the book (once) and returns its definition.</summary>
        public static QuestDefinition Register(QuestService service, StrandQuest asset)
        {
            var definition = asset.ToDefinition();
            if (service.Book.TryGet(definition.Id, out var known))
            {
                if (known.Source is StrandQuest other && other != asset)
                    Debug.LogWarning($"[Strand] Two quests use the id '{definition.Id}': {other.name} and {asset.name}. Give each quest its own id.", asset);
                return known;
            }
            return service.Book.Add(definition);
        }

        static QuestDefinition? Find(string id)
        {
            foreach (var asset in Resources.FindObjectsOfTypeAll<StrandQuest>())
                if (asset.Id == id) return asset.ToDefinition();
            return null;
        }

        sealed class JournalProxy : IQuestView
        {
            readonly QuestService service;

            public JournalProxy(QuestService service) { this.service = service; }

            public void OpenJournal()
            {
                var ui = StrandQuestJournal.Find(create: true);
                if (ui != null) ui.Show(service);
                else Debug.LogWarning("[Strand] The quest journal needs the Unity UI package (com.unity.ugui).");
            }

            public void CloseJournal() => StrandQuestJournal.Find(create: false)?.Hide();
        }
    }
}
