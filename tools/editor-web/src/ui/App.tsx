// The editor shell: toolbar, files, undo, the scene layout and the Event-file layout.
import { useCallback, useEffect, useMemo, useRef, useState } from "preact/hooks";
import engines from "../generated/engines.json";
import sample from "../generated/sample-basics.json";
import info from "../generated/build-info.json";
import { Catalog, EngineBundle, JsonObject } from "../model/catalog";
import { newEventId } from "../model/edit";
import { History, commit, commitFrom, redo, replace, start, undo } from "../model/history";
import { DocKind, FileSystemFileHandleLike, openFile, parseDocument, saveFile, serialize } from "../model/io";
import { SceneProblem, allPaths, duplicateObject, objectAt, objectPath, removeObject, round, updateObject, validateScene, view } from "../model/scene";
import { isObject } from "../model/summary";
import { EVENT_FORMAT, validateEvent } from "../model/validate";
import { PickRequest } from "./context";
import { Hierarchy } from "./Hierarchy";
import { BrandMark, Icon } from "./Icon";
import { EventPanel, ObjectInspector, SceneSettings } from "./Inspector";
import { NodePicker } from "./Picker";
import { SceneView } from "./SceneView";

const bundles = engines as unknown as EngineBundle[];
const SAMPLE = sample as unknown as JsonObject;
const catalogs = new Map(bundles.map((b) => [b.id, Catalog.fromBundle(b)]));
const DRAFT = "strand-editor:draft";

interface Doc {
  kind: DocKind;
  data: JsonObject;
}

interface FileState {
  name: string;
  handle?: FileSystemFileHandleLike;
  /** The document as last saved or opened, to show unsaved changes. */
  saved?: JsonObject;
}

export function newScene(): JsonObject {
  return {
    format: "strand.scene/0",
    name: "New scene",
    size: [960, 540],
    background: "#1F1F24",
    objects: [{ name: "Player", position: [480, 270], size: [64, 64], color: "#A78BFA", tags: ["player"], collider: "area" }],
  };
}

export function newEvent(): JsonObject {
  return { format: EVENT_FORMAT, id: newEventId("new event"), name: "New Event", triggers: [], instructions: [] };
}

function loadDraft(): { doc: Doc; file: FileState; engine: string } | undefined {
  try {
    const raw = localStorage.getItem(DRAFT);
    if (!raw) return undefined;
    const d = JSON.parse(raw);
    if (!isObject(d.data) || (d.kind !== "scene" && d.kind !== "event")) return undefined;
    return { doc: { kind: d.kind, data: d.data }, file: { name: d.name ?? "scene.json", saved: d.saved ?? undefined }, engine: d.engine ?? "stage" };
  } catch {
    return undefined;
  }
}

export function App() {
  const draft = useMemo(loadDraft, []);
  const [hist, setHist] = useState<History<Doc>>(() => start(draft?.doc ?? { kind: "scene", data: structuredClone(SAMPLE) }));
  const [file, setFile] = useState<FileState>(() => draft?.file ?? { name: "basics.scene.json", saved: structuredClone(SAMPLE) });
  const [engine, setEngine] = useState(draft?.engine ?? "stage");
  const [selected, setSelected] = useState<number[] | undefined>();
  const [picker, setPicker] = useState<PickRequest | undefined>();
  const [toast, setToast] = useState<{ text: string; error?: boolean } | undefined>();
  const [showProblems, setShowProblems] = useState(false);
  const [showHelp, setShowHelp] = useState(false);
  const toastTimer = useRef<number | undefined>(undefined);

  const doc = hist.present;
  const scene = doc.kind === "scene" ? doc.data : undefined;
  const catalog = catalogs.get(doc.kind === "scene" ? "stage" : engine) ?? catalogs.get("stage")!;
  const dirty = JSON.stringify(doc.data) !== JSON.stringify(file.saved);

  const say = (text: string, error = false) => {
    setToast({ text, error });
    window.clearTimeout(toastTimer.current);
    toastTimer.current = window.setTimeout(() => setToast(undefined), error ? 7000 : 3000);
  };

  const change = useCallback((data: JsonObject, key?: string) => setHist((h) => commit(h, { kind: h.present.kind, data }, key)), []);
  const pick = useCallback((r: PickRequest) => setPicker(r), []);

  // Keep a draft so a reload does not lose work: shortly after each change, and when the page goes away.
  const draftRef = useRef("");
  draftRef.current = JSON.stringify({ kind: doc.kind, data: doc.data, name: file.name, saved: file.saved, engine });
  useEffect(() => {
    const save = () => {
      try {
        localStorage.setItem(DRAFT, draftRef.current);
      } catch {
        /* storage full or blocked: nothing to do */
      }
    };
    const t = window.setTimeout(save, 400);
    window.addEventListener("pagehide", save);
    return () => {
      window.clearTimeout(t);
      window.removeEventListener("pagehide", save);
    };
  }, [doc, file, engine]);

  useEffect(() => {
    const warn = (e: BeforeUnloadEvent) => {
      if (dirty) e.preventDefault();
    };
    window.addEventListener("beforeunload", warn);
    return () => window.removeEventListener("beforeunload", warn);
  }, [dirty]);

  useEffect(() => {
    document.title = `${dirty ? "• " : ""}${file.name} · Strand Editor`;
  }, [dirty, file.name]);

  const problems: SceneProblem[] = useMemo(
    () => (doc.kind === "scene" ? validateScene(doc.data, catalog) : validateEvent(doc.data, catalog)),
    [doc, catalog],
  );
  const problemObjects = useMemo(() => new Set(problems.filter((p) => p.object).map((p) => p.object!.join("."))), [problems]);
  const objectPaths = useMemo(() => (scene ? allPaths(scene).map((p) => p.path) : []), [scene]);

  const open = (kind: DocKind, data: JsonObject, f: FileState) => {
    setHist(start({ kind, data }));
    setFile(f);
    setSelected(undefined);
  };

  const doOpen = async () => {
    try {
      const opened = await openFile();
      if (!opened) return;
      open(opened.kind, opened.data, { name: opened.name, handle: opened.handle, saved: structuredClone(opened.data) });
      say(`Opened ${opened.name}`);
    } catch (e) {
      say((e as Error).message, true);
    }
  };

  const doSave = async (saveAs = false) => {
    try {
      const text = serialize(doc.kind, doc.data);
      const result = await saveFile(text, file.name, file.handle, saveAs);
      if (!result) return;
      setFile({ name: result.name, handle: result.handle, saved: structuredClone(doc.data) });
      say(result.handle ? `Saved ${result.name}` : `Downloaded ${result.name}`);
    } catch (e) {
      say((e as Error).message, true);
    }
  };

  const drop = async (e: DragEvent) => {
    e.preventDefault();
    const f = e.dataTransfer?.files?.[0];
    if (!f) return;
    try {
      const opened = parseDocument(await f.text(), f.name);
      open(opened.kind, opened.data, { name: opened.name, saved: structuredClone(opened.data) });
      say(`Opened ${opened.name}`);
    } catch (err) {
      say((err as Error).message, true);
    }
  };

  // Keyboard: undo, redo, save, duplicate, delete, nudge. The listener reads the latest state from a ref,
  // so a key pressed right after a click sees that click's selection.
  const live = useRef({ scene, selected, picker, doSave, doOpen, change });
  live.current = { scene, selected, picker, doSave, doOpen, change };
  useEffect(() => {
    const key = (e: KeyboardEvent) => {
      const { scene, selected, picker, doSave, doOpen, change } = live.current;
      const typing = e.target instanceof HTMLElement && (e.target.closest("input, textarea, select") !== null || e.target.isContentEditable);
      const mod = e.ctrlKey || e.metaKey;
      const at = scene && selected && objectAt(scene, selected) ? selected : undefined;
      if (picker) return;
      if (mod && e.key.toLowerCase() === "s") {
        e.preventDefault();
        void doSave(e.shiftKey);
      } else if (mod && e.key.toLowerCase() === "o") {
        e.preventDefault();
        void doOpen();
      } else if (!typing && mod && e.key.toLowerCase() === "z") {
        e.preventDefault();
        setHist((h) => (e.shiftKey ? redo(h) : undo(h)));
      } else if (!typing && mod && e.key.toLowerCase() === "y") {
        e.preventDefault();
        setHist(redo);
      } else if (!typing && scene && at && mod && e.key.toLowerCase() === "d") {
        e.preventDefault();
        const r = duplicateObject(scene, at);
        change(r.scene);
        setSelected(r.at);
      } else if (!typing && scene && at && (e.key === "Delete" || e.key === "Backspace")) {
        e.preventDefault();
        change(removeObject(scene, at));
        setSelected(undefined);
      } else if (!typing && scene && at && e.key.startsWith("Arrow")) {
        e.preventDefault();
        const step = e.shiftKey ? 10 : 1;
        const [dx, dy] = e.key === "ArrowLeft" ? [-step, 0] : e.key === "ArrowRight" ? [step, 0] : e.key === "ArrowUp" ? [0, -step] : [0, step];
        change(
          updateObject(scene, at, (o) => {
            const p = view(o).position;
            o.position = [round(p[0] + dx), round(p[1] + dy)];
          }),
          "nudge/" + at.join("."),
        );
      } else if (!typing && e.key === "Escape") setSelected(undefined);
    };
    window.addEventListener("keydown", key);
    return () => window.removeEventListener("keydown", key);
  }, []);

  const selectedValid = scene && selected && objectAt(scene, selected) ? selected : undefined;

  return (
    <div class="app" onDragOver={(e) => e.preventDefault()} onDrop={(e) => void drop(e as unknown as DragEvent)}>
      <header class="toolbar">
        <span class="brand">
          <BrandMark size={24} />
          <b>Strand</b> Editor
        </span>
        <span class="group">
          <button title="New scene file" onClick={() => open("scene", newScene(), { name: "scene.json" })}>
            <Icon name="file-plus" size={15} /> Scene
          </button>
          <button title="New Event document" onClick={() => open("event", newEvent(), { name: "event.json" })}>
            <Icon name="zap" size={15} /> Event
          </button>
          <button title="Open a scene file or an Event document (Ctrl+O). You can also drop a file here." onClick={() => void doOpen()}>
            <Icon name="folder-open" size={15} /> Open
          </button>
          <button title="Save (Ctrl+S)" onClick={() => void doSave()}>
            <Icon name="save" size={15} /> Save
          </button>
          <button title="Save as (Ctrl+Shift+S)" onClick={() => void doSave(true)}>
            <Icon name="download" size={15} /> Save as
          </button>
        </span>
        <span class="group">
          <button class="tool" title="Undo (Ctrl+Z)" disabled={hist.past.length === 0} onClick={() => setHist(undo)}>
            <Icon name="undo-2" size={16} />
          </button>
          <button class="tool" title="Redo (Ctrl+Shift+Z)" disabled={hist.future.length === 0} onClick={() => setHist(redo)}>
            <Icon name="redo-2" size={16} />
          </button>
        </span>
        <span class="file-name" title={file.handle ? "Saving writes to this file" : "Saving downloads the file"}>
          {dirty && <span class="dirty">●</span>} {file.name}
        </span>
        <span class="spacer" />
        {doc.kind === "event" ? (
          <label class="engine" title="Which engine's nodes the document uses">
            Engine
            <select value={engine} onChange={(e) => setEngine(e.currentTarget.value)}>
              {bundles.map((b) => (
                <option key={b.id} value={b.id}>
                  {b.title}
                </option>
              ))}
            </select>
          </label>
        ) : (
          <span class="engine muted" title="Scene files run on Strand Stage">
            <Icon name="clapperboard" size={14} /> Strand Stage
          </span>
        )}
        <button class={"problems-button" + (problems.length ? " bad" : " good")} onClick={() => setShowProblems(!showProblems)} title="Problems">
          <Icon name={problems.length ? "triangle-alert" : "check"} size={15} /> {problems.length ? `${problems.length} problem${problems.length === 1 ? "" : "s"}` : "Valid"}
        </button>
        <button class="tool" title="Help" onClick={() => setShowHelp(true)}>
          <Icon name="circle-help" size={17} />
        </button>
      </header>

      {doc.kind === "scene" && scene ? (
        <main class="scene-layout">
          <aside class="left">
            <Hierarchy
              scene={scene}
              selected={selectedValid}
              problemObjects={problemObjects}
              onSelect={setSelected}
              onChange={(s, at) => {
                change(s);
                setSelected(at);
              }}
            />
          </aside>
          <section class="center">
            <SceneView
              scene={scene}
              selected={selectedValid}
              onSelect={setSelected}
              onPreview={(s) => setHist((h) => replace(h, { kind: "scene", data: s }))}
              onCommit={(before, after) => setHist((h) => commitFrom(h, { kind: "scene", data: before }, { kind: "scene", data: after }))}
            />
          </section>
          <aside class="right">
            {selectedValid ? (
              <ObjectInspector key={selectedValid.join(".")} scene={scene} at={selectedValid} catalog={catalog} objectPaths={objectPaths} onChange={change} pick={pick} />
            ) : (
              <SceneSettings scene={scene} onChange={change} />
            )}
          </aside>
        </main>
      ) : (
        <main class="event-layout">
          <div class="event-column">
            <EventPanel
              standalone
              entry={{ document: doc.data }}
              catalog={catalog}
              objectPaths={[]}
              variables={[]}
              pick={pick}
              onChange={(entry, key) => isObject(entry.document) && change(entry.document, key)}
            />
            <p class="muted small pad">
              {bundles.find((b) => b.id === engine)?.note}. {catalog.nodes.length} nodes. Object params here are Self, Target, a path or a reference number (#0) that the engine's
              component resolves.
            </p>
          </div>
        </main>
      )}

      <footer class="status">
        <span>Strand Editor {info.version}</span>
        <span>
          {catalog.title}: {catalog.nodes.length} nodes
        </span>
        {scene && <span>{objectPaths.length} objects</span>}
        {scene && selectedValid && <span>{objectPath(scene, selectedValid)}</span>}
        <span class="spacer" />
        <span class="muted">Drop a .json file to open it · Ctrl+Z undo · Del deletes · arrows nudge</span>
      </footer>

      {showProblems && (
        <div class="problems-panel">
          <div class="box-head">
            <Icon name="triangle-alert" size={14} /> Problems ({problems.length})
            <span class="spacer" />
            <button class="tool" onClick={() => setShowProblems(false)} title="Close">
              <Icon name="x" size={14} />
            </button>
          </div>
          <div class="problems-list">
            {problems.length === 0 && <div class="empty">No problems: the runtime will load it.</div>}
            {problems.map((p, i) => (
              <div
                key={i}
                class={"problem-row" + (p.object ? " link" : "")}
                onClick={() => {
                  if (p.object) setSelected(p.object);
                }}
              >
                <code>{p.path || "(document)"}</code>
                <span>{p.message}</span>
              </div>
            ))}
          </div>
        </div>
      )}

      {picker && <NodePicker catalog={catalog} request={picker} onClose={() => setPicker(undefined)} />}

      {showHelp && (
        <div class="modal-back" onMouseDown={(e) => e.target === e.currentTarget && setShowHelp(false)}>
          <div class="modal help">
            <div class="box-head">
              <Icon name="book-open" size={15} /> Strand Editor
              <span class="spacer" />
              <button class="tool" onClick={() => setShowHelp(false)} title="Close">
                <Icon name="x" size={14} />
              </button>
            </div>
            <div class="help-body">
              <p>
                Edits <b>scene files</b> (<code>strand.scene/0</code>), which Strand Stage runs, and single <b>Event documents</b> (<code>strand.event/0</code>) for Unity,
                Godot or Stage. Everything stays in this browser: files are opened from and saved to your computer.
              </p>
              <p>
                An Event is <b>When</b> (Triggers) and <b>Do</b> (Instructions); <i>If</i>, loops and other nodes hold nested lists with Conditions. Values can be fixed or
                come from a <b>Signal</b> (<b>ƒ</b>), read when the node runs.
              </p>
              <p>Play a scene with the MonoGame player, from a clone of the repository (.NET 8 or later):</p>
              <pre>dotnet run --project engines/monogame/Strand.MonoGame.Player -- path/to/scene.json</pre>
              <ul class="small">
                <li>Canvas: click to select, drag to move (Shift snaps to 10 px), drag the background to pan, wheel to zoom.</li>
                <li>Keys: Ctrl+Z / Ctrl+Shift+Z, Ctrl+S, Ctrl+O, Ctrl+D duplicates, Del deletes, arrows nudge (Shift: 10 px).</li>
                <li>A draft is kept in this browser, so reloading the page does not lose work.</li>
              </ul>
              <p class="muted small">Icons: Lucide (ISC license). Strand is dual licensed MIT or Apache-2.0, by Helix Studios.</p>
            </div>
          </div>
        </div>
      )}

      {toast && <div class={"toast" + (toast.error ? " error" : "")}>{toast.text}</div>}
    </div>
  );
}
