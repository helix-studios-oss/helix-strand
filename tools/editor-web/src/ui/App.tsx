// The editor shell: toolbar, files, undo, the scene layout and the Event-file layout.
import { useCallback, useEffect, useMemo, useRef, useState } from "preact/hooks";
import engines from "../generated/engines.json";
import sample from "../generated/sample-basics.json";
import info from "../generated/build-info.json";
import { Catalog, EngineBundle, JsonObject } from "../model/catalog";
import { newEventId } from "../model/edit";
import { History, commit, commitFrom, redo, replace, start, undo } from "../model/history";
import { PlayerEvent, PlayerId, PlayerInfo, desktop } from "../model/host";
import { DocKind, FileSystemFileHandleLike, OpenedFile, openFile, openPath, parseDocument, saveFile, serialize } from "../model/io";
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
const PLAYER = "strand-editor:player";
/** The desktop app, or undefined in a browser. */
const host = desktop();
const MAX_OUTPUT = 500;

interface Doc {
  kind: DocKind;
  data: JsonObject;
}

interface FileState {
  name: string;
  handle?: FileSystemFileHandleLike;
  /** The file's path, in the desktop app. */
  path?: string;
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
    return { doc: { kind: d.kind, data: d.data }, file: { name: d.name ?? "scene.json", path: typeof d.path === "string" ? d.path : undefined, saved: d.saved ?? undefined }, engine: d.engine ?? "stage" };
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
  // Play, in the desktop app.
  const [players, setPlayers] = useState<PlayerInfo[]>([]);
  const [player, setPlayer] = useState<PlayerId>(() => (localStorage.getItem(PLAYER) === "love" ? "love" : "monogame"));
  const [playing, setPlaying] = useState<number | undefined>();
  const [output, setOutput] = useState<{ stream: string; line: string }[]>([]);
  const [showOutput, setShowOutput] = useState(false);
  const playingRef = useRef<number | undefined>(undefined);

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
  draftRef.current = JSON.stringify({ kind: doc.kind, data: doc.data, name: file.name, path: file.path, saved: file.saved, engine });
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
    // The desktop app asks before closing a window with unsaved changes.
    if (host) return;
    const warn = (e: BeforeUnloadEvent) => {
      if (dirty) e.preventDefault();
    };
    window.addEventListener("beforeunload", warn);
    return () => window.removeEventListener("beforeunload", warn);
  }, [dirty]);

  useEffect(() => {
    const title = `${dirty ? "• " : ""}${file.name} · Strand Editor`;
    document.title = title;
    void host?.state(title, file.name, dirty).catch(() => undefined);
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

  const opened = (f: OpenedFile) => {
    open(f.kind, f.data, { name: f.name, handle: f.handle, path: f.path, saved: structuredClone(f.data) });
    say(`Opened ${f.name}`);
  };

  const doOpen = async () => {
    try {
      const f = await openFile(file.path);
      if (f) opened(f);
    } catch (e) {
      say((e as Error).message, true);
    }
  };

  /** Saves and returns where, or undefined when cancelled or failed. */
  const doSave = async (saveAs = false): Promise<FileState | undefined> => {
    try {
      const text = serialize(doc.kind, doc.data);
      const result = await saveFile(text, file.name, { handle: file.handle, path: file.path }, saveAs);
      if (!result) return undefined;
      const saved: FileState = { name: result.name, handle: result.handle, path: result.path, saved: structuredClone(doc.data) };
      setFile(saved);
      say(result.handle || result.path ? `Saved ${result.name}` : `Downloaded ${result.name}`);
      return saved;
    } catch (e) {
      say((e as Error).message, true);
      return undefined;
    }
  };

  // Desktop: the file the app was started with, files dropped on the window, the players and their output.
  useEffect(() => {
    if (!host) return;
    let unlisten: (() => void)[] = [];
    let gone = false;
    void (async () => {
      try {
        const first = await host.startup();
        if (first && !gone) opened({ ...parseDocument(first.text, first.name), path: first.path });
      } catch (e) {
        say((e as Error).message, true);
      }
      host.players().then((p) => !gone && setPlayers(p), () => undefined);
      const subs = await Promise.all([
        host.onDrop((paths) => {
          openPath(paths[0]).then(opened, (e) => say((e as Error).message, true));
        }),
        host.onPlayer(onPlayerEvent),
      ]);
      if (gone) subs.forEach((u) => u());
      else unlisten = subs;
    })();
    // Right-click shows the webview's own menu (Reload, Print...) only in text fields.
    const menu = (e: MouseEvent) => {
      if (!(e.target instanceof HTMLElement && e.target.closest("input, textarea"))) e.preventDefault();
    };
    document.addEventListener("contextmenu", menu);
    return () => {
      gone = true;
      unlisten.forEach((u) => u());
      document.removeEventListener("contextmenu", menu);
    };
  }, []);

  const onPlayerEvent = (e: PlayerEvent) => {
    if (e.type === "output") {
      setOutput((o) => (o.length >= MAX_OUTPUT ? [...o.slice(o.length - MAX_OUTPUT + 1), { stream: e.stream, line: e.line }] : [...o, { stream: e.stream, line: e.line }]));
      return;
    }
    if (e.run !== playingRef.current) return;
    playingRef.current = undefined;
    setPlaying(undefined);
    if (!e.stopped && e.code !== 0 && e.code !== null) {
      setShowOutput(true);
      say(`The player stopped with exit code ${e.code}. Its output is in the Output panel.`, true);
    }
  };

  const choosePlayer = (id: PlayerId) => {
    setPlayer(id);
    localStorage.setItem(PLAYER, id);
  };

  /** Saves the scene (Play runs the file, so its relative asset paths work), then plays it. */
  const doPlay = async () => {
    if (!host || doc.kind !== "scene") return;
    if (playingRef.current !== undefined) {
      await host.stop().catch(() => undefined);
      return;
    }
    const info = players.find((p) => p.id === player);
    if (info && !info.available) {
      say(info.detail, true);
      return;
    }
    let target = file;
    if (dirty || !file.path) {
      const saved = await doSave(false);
      if (!saved?.path) return;
      target = saved;
    }
    try {
      setOutput([]);
      const run = await host.play(target.path!, player);
      playingRef.current = run;
      setPlaying(run);
      say(`Playing ${target.name} with ${info?.title ?? player}`);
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
  const live = useRef({ scene, selected, picker, doSave, doOpen, doPlay, change });
  live.current = { scene, selected, picker, doSave, doOpen, doPlay, change };
  useEffect(() => {
    const key = (e: KeyboardEvent) => {
      const { scene, selected, picker, doSave, doOpen, doPlay, change } = live.current;
      const typing = e.target instanceof HTMLElement && (e.target.closest("input, textarea, select") !== null || e.target.isContentEditable);
      const mod = e.ctrlKey || e.metaKey;
      const at = scene && selected && objectAt(scene, selected) ? selected : undefined;
      if (picker) return;
      if (host && e.key === "F5") {
        // Play or stop; also keeps the webview from reloading.
        e.preventDefault();
        if (!e.repeat) void doPlay();
      } else if (mod && e.key.toLowerCase() === "s") {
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
        <span class="file-name" title={file.path ? file.path : file.handle ? "Saving writes to this file" : host ? "Not saved yet: Save asks where" : "Saving downloads the file"}>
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
        {host && doc.kind === "scene" && (
          <span class="group play-group">
            <select
              class="player-select"
              value={player}
              title={players.find((p) => p.id === player)?.detail ?? "Which player runs the scene"}
              onChange={(e) => choosePlayer(e.currentTarget.value as PlayerId)}
            >
              {(players.length ? players : [{ id: "monogame", title: "MonoGame", available: true, detail: "" }, { id: "love", title: "LÖVE", available: true, detail: "" }]).map((p) => (
                <option key={p.id} value={p.id}>
                  {p.title}
                  {p.available ? "" : " (not found)"}
                </option>
              ))}
            </select>
            <button class={"play-button" + (playing !== undefined ? " playing" : "")} title={playing !== undefined ? "Stop the game (F5)" : "Save and play the scene (F5)"} onClick={() => void doPlay()}>
              <Icon name={playing !== undefined ? "square" : "play"} size={15} /> {playing !== undefined ? "Stop" : "Play"}
            </button>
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
        {host && (
          <button class={"output-button" + (showOutput ? " on" : "")} title="What the player printed" onClick={() => setShowOutput(!showOutput)}>
            <Icon name="terminal" size={13} /> Output{output.length ? ` (${output.length})` : ""}
          </button>
        )}
        <span class="muted">Drop a .json file to open it · Ctrl+Z undo · Del deletes · arrows nudge{host ? " · F5 plays" : ""}</span>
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

      {host && showOutput && (
        <div class="problems-panel output-panel">
          <div class="box-head">
            <Icon name="terminal" size={14} /> Output{playing !== undefined ? " (playing)" : ""}
            <span class="spacer" />
            <button class="tool" onClick={() => setOutput([])} title="Clear">
              <Icon name="trash-2" size={14} />
            </button>
            <button class="tool" onClick={() => setShowOutput(false)} title="Close">
              <Icon name="x" size={14} />
            </button>
          </div>
          <div class="problems-list output-list">
            {output.length === 0 && <div class="empty">Nothing yet. Play a scene: what the player prints shows here.</div>}
            {output.map((o, i) => (
              <div key={i} class={"output-line" + (o.stream === "stderr" ? " err" : "")}>
                {o.line}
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
                Godot or Stage. {host ? "Files are opened from and saved to your computer." : "Everything stays in this browser: files are opened from and saved to your computer."}
              </p>
              <p>
                An Event is <b>When</b> (Triggers) and <b>Do</b> (Instructions); <i>If</i>, loops and other nodes hold nested lists with Conditions. Values can be fixed or
                come from a <b>Signal</b> (<b>ƒ</b>), read when the node runs.
              </p>
              {host ? (
                <p>
                  <b>Play</b> (F5) saves the scene and runs it with the player you pick: MonoGame (<code>strand-play</code>) or LÖVE. The game runs from the scene's folder,
                  so relative asset paths work. What it prints shows in <b>Output</b>. Press F5 again or close the game to stop.
                </p>
              ) : (
                <>
                  <p>Play a scene with the MonoGame player, from a clone of the repository (.NET 8 or later):</p>
                  <pre>dotnet run --project engines/monogame/Strand.MonoGame.Player -- path/to/scene.json</pre>
                </>
              )}
              <ul class="small">
                <li>Canvas: click to select, drag to move (Shift snaps to 10 px), drag the background to pan, wheel to zoom.</li>
                <li>Keys: Ctrl+Z / Ctrl+Shift+Z, Ctrl+S, Ctrl+O, Ctrl+D duplicates, Del deletes, arrows nudge (Shift: 10 px).</li>
                <li>{host ? "A draft is kept, so closing the editor does not lose work." : "A draft is kept in this browser, so reloading the page does not lose work."}</li>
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
