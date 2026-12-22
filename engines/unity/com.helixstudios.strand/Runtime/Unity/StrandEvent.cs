#nullable enable
using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Documents;
using Strand.Runtime;
using UnityEngine;

namespace Strand.Unity
{
    /// <summary>
    /// A Strand Event on a GameObject: Triggers plus an ordered list of Instructions, edited in the
    /// Inspector and stored as a Strand Event document (JSON). Object fields are stored in
    /// <see cref="References"/> and written in the document as <c>{ "object": "#index" }</c>.
    /// </summary>
    [AddComponentMenu("Strand/Strand Event")]
    [Icon(StrandIconPaths.Folder + "strand-event.png")]
    public sealed class StrandEvent : MonoBehaviour
    {
        public const string EmptyDocument =
            "{\n  \"format\": \"strand.event/0\",\n  \"id\": \"\",\n  \"name\": \"Event\",\n  \"triggers\": [],\n  \"instructions\": []\n}\n";

        [SerializeField, TextArea(4, 30)] string document = EmptyDocument;
        [SerializeField] List<UnityEngine.Object?> references = new List<UnityEngine.Object?>();

        /// <summary>The Event document as JSON. Changing it while playing reloads the Event.</summary>
        public string Document
        {
            get => document;
            set
            {
                document = value;
                if (Instance != null)
                {
                    StrandRunner.Unload(this);
                    Instance = null;
                    if (isActiveAndEnabled) { Load(); Instance?.Enable(); }
                }
            }
        }

        public IReadOnlyList<UnityEngine.Object?> References => references;

        /// <summary>The running Event while playing; null in edit mode or if the document is invalid.</summary>
        public EventInstance? Instance { get; private set; }

        void Awake() => Load();

        void OnEnable()
        {
            if (Instance == null) Load();
            Instance?.Enable();
            Instance?.Fire(UnityMoreNodes.OnEnabled, new RunArgs(this, null, null), _ => true);
#if STRAND_UGUI
            if (Instance != null && TryGetComponent<UnityEngine.UI.Button>(out var button)) button.onClick.AddListener(OnClick);
#endif
        }

        void OnDisable()
        {
#if STRAND_UGUI
            if (TryGetComponent<UnityEngine.UI.Button>(out var button)) button.onClick.RemoveListener(OnClick);
#endif
            Instance?.Disable();
        }

        void OnClick() => Instance?.Fire(UnityNodes.OnClick, new RunArgs(this, null, null), _ => true);

        void OnDestroy()
        {
            if (Instance != null) StrandRunner.Unload(this);
            Instance = null;
        }

        void Load()
        {
            if (Instance != null || !Application.isPlaying) return;
            try
            {
                var doc = EventDocument.Parse(document);
                doc.Enabled = false; // the component's enabled state drives the Event
                Instance = StrandRunner.Load(this, doc);
            }
            catch (ValidationException e)
            {
                Debug.LogError($"[Strand] {name}: the Event is invalid and will not run.\n{e.Message}", this);
            }
            catch (FormatException e)
            {
                Debug.LogError($"[Strand] {name}: the Event document is not valid JSON. {e.Message}", this);
            }
        }

        /// <summary>
        /// Delivers a command to this Event's "On command" Triggers. Handy from UnityEvents, such as a
        /// UI Button's On Click.
        /// </summary>
        public void SendCommand(string command) => Instance?.SendCommand(command);

        /// <summary>Delivers a command with a Target object (the sender, for Send command).</summary>
        public void SendCommand(string command, GameObject? target) => Instance?.SendCommand(command, target);

        /// <summary>Adds an object to the reference table and returns its index (reusing an existing entry).</summary>
        public int AddReference(UnityEngine.Object? obj)
        {
            int index = references.IndexOf(obj);
            if (index >= 0) return index;
            references.Add(obj);
            return references.Count - 1;
        }

        public UnityEngine.Object? GetReference(int index) => index >= 0 && index < references.Count ? references[index] : null;

        void OnTriggerEnter(Collider other) => FireCollision(UnityNodes.OnTriggerEnter, other.gameObject);
        void OnTriggerExit(Collider other) => FireCollision(UnityNodes.OnTriggerExit, other.gameObject);
        void OnTriggerEnter2D(Collider2D other) => FireCollision(UnityNodes.OnTriggerEnter, other.gameObject);
        void OnTriggerExit2D(Collider2D other) => FireCollision(UnityNodes.OnTriggerExit, other.gameObject);
        void OnCollisionEnter(Collision collision) => FireCollision(UnityNodes.OnCollisionEnter, collision.gameObject);
        void OnCollisionEnter2D(Collision2D collision) => FireCollision(UnityNodes.OnCollisionEnter, collision.gameObject);
        void OnCollisionExit(Collision collision) => FireCollision(UnityMoreNodes.OnCollisionExit, collision.gameObject);
        void OnCollisionExit2D(Collision2D collision) => FireCollision(UnityMoreNodes.OnCollisionExit, collision.gameObject);
        void OnBecameVisible() => Instance?.Fire(UnityMoreNodes.OnVisible, new RunArgs(this, null, null), _ => true);
        void OnBecameInvisible() => Instance?.Fire(UnityMoreNodes.OnInvisible, new RunArgs(this, null, null), _ => true);

        void OnApplicationFocus(bool focus) => Instance?.Fire(UnityMoreNodes.OnFocus, new RunArgs(this, null, null),
            t => t.TryGetLiteral("focus", out var v) && v.Kind == Values.ValueKind.Text && v.AsText == (focus ? "gained" : "lost"));

        void FireCollision(string trigger, GameObject other)
        {
            Instance?.Fire(trigger, new RunArgs(this, other, null), t =>
            {
                if (!t.TryGetLiteral("tag", out var tag) || tag.Kind != Values.ValueKind.Text) return false;
                return tag.AsText.Length == 0 || other.tag == tag.AsText;
            });
        }
    }
}
