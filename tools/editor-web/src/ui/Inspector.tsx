// The inspector: scene settings, object fields, variables and the object's Events.
import { useMemo, useState } from "preact/hooks";
import { Catalog, Json, JsonObject } from "../model/catalog";
import { Path, newEventId, setIn } from "../model/edit";
import { COLLIDERS, SHAPES, objectAt, objectPath, round, view } from "../model/scene";
import { isObject } from "../model/summary";
import { EVENT_FORMAT, Problem, validateEvent } from "../model/validate";
import { EventContext, EventEnv, PickRequest } from "./context";
import { EventBody, JsonTab } from "./EventEditor";
import { Check, ColorField, NumberField, TextField, VectorField } from "./fields";
import { Icon } from "./Icon";

const DEFAULTS: Record<string, Json> = {
  position: [0, 0], size: [0, 0], rotation: 0, scale: [1, 1], shape: "rect", color: "#FFFFFF", text: "",
  textColor: "#000000", textSize: 20, layer: 0, active: true, visible: true, tags: [], collider: "none",
};

/** Writes a field, leaving it out when it is at its default. */
function setField(o: JsonObject, key: string, value: Json | undefined) {
  if (value === undefined || (key in DEFAULTS && JSON.stringify(DEFAULTS[key]) === JSON.stringify(value))) delete o[key];
  else o[key] = value;
}

/** Sections the person folded or unfolded stay that way when another object is selected. */
const folds = new Map<string, boolean>();

function Section({ title, icon, children, open: startOpen = true, extra }: { title: string; icon: string; children: preact.ComponentChildren; open?: boolean; extra?: preact.ComponentChildren }) {
  const [open, setOpenState] = useState(folds.get(title) ?? startOpen);
  const setOpen = (value: boolean) => {
    folds.set(title, value);
    setOpenState(value);
  };
  return (
    <div class="section-box">
      <div class="box-head" onClick={() => setOpen(!open)}>
        <Icon name={open ? "chevron-down" : "chevron-right"} size={13} />
        <Icon name={icon} size={14} />
        <span>{title}</span>
        <span class="spacer" />
        {extra}
      </div>
      {open && <div class="box-body">{children}</div>}
    </div>
  );
}

function Row({ label, title, children }: { label: string; title?: string; children: preact.ComponentChildren }) {
  return (
    <div class="row">
      <span class="label" title={title}>
        {label}
      </span>
      <div class="field">{children}</div>
    </div>
  );
}

type VarType = "number" | "text" | "bool" | "vector" | "none";
const varType = (v: Json): VarType =>
  typeof v === "number" ? "number" : typeof v === "string" ? "text" : typeof v === "boolean" ? "bool" : Array.isArray(v) ? "vector" : "none";

/** Name → value table for global and local variables. */
export function VariablesEditor({ vars, onChange }: { vars: JsonObject; onChange: (vars: JsonObject | undefined, key?: string) => void }) {
  const entries = Object.entries(vars);
  const rename = (from: string, to: string) => {
    if (to === from || to.length === 0 || to in vars) return;
    const next: JsonObject = {};
    for (const [k, v] of entries) next[k === from ? to : k] = v;
    onChange(next, "rename/" + from);
  };
  const write = (name: string, value: Json, key?: string) => onChange({ ...vars, [name]: value }, key);
  return (
    <div class="vars">
      {entries.length === 0 && <div class="empty">No variables.</div>}
      {entries.map(([name, value]) => (
        <div class="var-row" key={name}>
          <input class="var-name mono" value={name} spellcheck={false} onChange={(e) => rename(name, e.currentTarget.value.trim())} />
          <select
            class="narrow"
            value={varType(value)}
            onChange={(e) => {
              const t = e.currentTarget.value as VarType;
              write(name, t === "number" ? 0 : t === "text" ? "" : t === "bool" ? false : t === "vector" ? [0, 0] : null);
            }}
          >
            <option value="number">Number</option>
            <option value="text">Text</option>
            <option value="bool">Bool</option>
            <option value="vector">Vector</option>
            <option value="none">None</option>
          </select>
          <span class="var-value">
            {typeof value === "number" && <NumberField value={value} onChange={(n) => write(name, n, "var/" + name)} />}
            {typeof value === "string" && <TextField value={value} onChange={(s) => write(name, s, "var/" + name)} />}
            {typeof value === "boolean" && <Check value={value} onChange={(b) => write(name, b)} />}
            {Array.isArray(value) && (
              <VectorField size={Math.min(4, Math.max(2, value.length))} value={value as number[]} onChange={(v) => write(name, v, "var/" + name)} />
            )}
          </span>
          <button
            class="tool danger"
            title="Remove"
            onClick={() => {
              const { [name]: _drop, ...rest } = vars;
              onChange(Object.keys(rest).length ? rest : undefined);
            }}
          >
            <Icon name="x" size={13} />
          </button>
        </div>
      ))}
      <button
        class="ghost small"
        onClick={() => {
          let n = 1;
          while (`variable${n}` in vars) n++;
          write(`variable${n}`, 0);
        }}
      >
        <Icon name="plus" size={13} /> Variable
      </button>
    </div>
  );
}

export function SceneSettings({ scene, onChange }: { scene: JsonObject; onChange: (scene: JsonObject, key?: string) => void }) {
  const set = (key: string, value: Json | undefined, merge?: string) => {
    const next = { ...scene };
    if (value === undefined) delete next[key];
    else next[key] = value;
    onChange(next, merge);
  };
  const size = Array.isArray(scene.size) ? (scene.size as number[]) : [960, 540];
  return (
    <div class="inspector">
      <div class="inspector-title">
        <Icon name="clapperboard" size={16} /> Scene
      </div>
      <Section title="Scene" icon="settings">
        <Row label="Name">
          <TextField value={typeof scene.name === "string" ? scene.name : ""} placeholder="Scene" onChange={(s) => set("name", s.length ? s : undefined, "scene/name")} />
        </Row>
        <Row label="Size" title="Logical size of the view in pixels; players scale it to their window.">
          <VectorField size={2} value={size} onChange={(v) => set("size", v.map((x) => Math.max(1, Math.round(x))), "scene/size")} />
        </Row>
        <Row label="Background">
          <ColorField value={typeof scene.background === "string" ? scene.background : "#1F1F24"} onChange={(c) => set("background", c, "scene/bg")} />
        </Row>
      </Section>
      <Section title="Global variables" icon="variable">
        <VariablesEditor vars={isObject(scene.variables) ? scene.variables : {}} onChange={(v, key) => set("variables", v, key)} />
      </Section>
      <div class="muted small pad">Select an object in the tree or the canvas to edit it and its Events.</div>
    </div>
  );
}

interface ObjectProps {
  scene: JsonObject;
  at: number[];
  catalog: Catalog;
  objectPaths: string[];
  onChange: (scene: JsonObject, key?: string) => void;
  pick: (request: PickRequest) => void;
}

export function ObjectInspector({ scene, at, catalog, objectPaths, onChange, pick }: ObjectProps) {
  const o = objectAt(scene, at)!;
  const v = view(o);
  const key = at.join(".");
  const set = (field: string, value: Json | undefined, merge = true) => {
    const next = structuredClone(scene);
    setField(objectAt(next, at)!, field, value);
    onChange(next, merge ? `${key}/${field}` : undefined);
  };
  const events = Array.isArray(o.events) ? (o.events as Json[]) : [];
  const globals = isObject(scene.variables) ? Object.keys(scene.variables) : [];
  const locals = isObject(o.locals) ? Object.keys(o.locals) : [];
  const variables = [...new Set([...locals, ...globals])];
  const save = isObject(o.save) ? o.save : undefined;

  const writeEvents = (list: Json[], mergeKey?: string) => {
    const next = structuredClone(scene);
    setField(objectAt(next, at)!, "events", list.length ? list : undefined);
    onChange(next, mergeKey);
  };

  return (
    <div class="inspector">
      <div class="inspector-title">
        <Check value={v.active} title="Active: inactive objects are not drawn, do not collide and their Events are off." onChange={(b) => set("active", b, false)} />
        <input class="name-input" value={v.name} spellcheck={false} onInput={(e) => set("name", e.currentTarget.value.replace(/\//g, ""))} />
      </div>
      <Section title="Transform" icon="move-3d">
        <Row label="Position" title="Center, relative to the parent, in pixels (y down).">
          <VectorField size={2} value={v.position} onChange={(p) => set("position", p.map(round))} />
        </Row>
        <Row label="Size" title="Before scaling. Also the collider and the click area.">
          <VectorField size={2} value={v.size} onChange={(p) => set("size", p.map(round))} />
        </Row>
        <Row label="Rotation" title="Degrees, clockwise on screen.">
          <NumberField value={v.rotation} onChange={(n) => set("rotation", n)} />
        </Row>
        <Row label="Scale">
          <VectorField size={2} value={v.scale} onChange={(p) => set("scale", p)} />
        </Row>
      </Section>
      <Section title="Look" icon="image">
        <Row label="Shape">
          <select value={v.shape} onChange={(e) => set("shape", e.currentTarget.value, false)}>
            {SHAPES.map((s) => (
              <option key={s} value={s}>
                {s}
              </option>
            ))}
          </select>
        </Row>
        {v.shape === "sprite" && (
          <Row label="Sprite" title="An image relative to the scene file (PNG in the MonoGame player).">
            <TextField mono value={v.sprite ?? ""} placeholder="images/hero.png" onChange={(s) => set("sprite", s.length ? s : undefined)} />
          </Row>
        )}
        <Row label="Color" title="Fill or sprite tint. Its alpha also fades the text and children.">
          <ColorField value={typeof o.color === "string" ? o.color : "#FFFFFF"} onChange={(c) => set("color", c)} />
        </Row>
        <Row label="Layer" title="Higher layers are drawn in front and get clicks first.">
          <NumberField integer value={v.layer} onChange={(n) => set("layer", n)} />
        </Row>
        <Row label="Visible">
          <Check value={v.visible} onChange={(b) => set("visible", b, false)} />
        </Row>
        <Row label="Text">
          <TextField multiline value={v.text} onChange={(s) => set("text", s)} />
        </Row>
        {v.text.length > 0 && (
          <>
            <Row label="Text color">
              <ColorField value={typeof o.textColor === "string" ? o.textColor : "#000000"} onChange={(c) => set("textColor", c)} />
            </Row>
            <Row label="Text size">
              <NumberField value={v.textSize} onChange={(n) => set("textSize", Math.max(1, n))} />
            </Row>
          </>
        )}
      </Section>
      <Section title="Collider and tags" icon="box">
        <Row label="Collider" title="Area: overlaps fire On enter and On exit. Solid: also stops moving solids.">
          <select value={v.collider} onChange={(e) => set("collider", e.currentTarget.value, false)}>
            {COLLIDERS.map((s) => (
              <option key={s} value={s}>
                {s}
              </option>
            ))}
          </select>
        </Row>
        <Row label="Tags" title="Separated by commas; compared ignoring case.">
          <TextField
            value={v.tags.join(", ")}
            placeholder="player, enemy"
            onChange={(s) => set("tags", s.split(",").map((t) => t.trim()).filter((t) => t.length > 0))}
          />
        </Row>
      </Section>
      <Section title="Local variables" icon="variable" open={locals.length > 0}>
        <VariablesEditor vars={isObject(o.locals) ? o.locals : {}} onChange={(vars, k) => set("locals", vars, k !== undefined)} />
      </Section>
      <Section title="Save" icon="save" open={save !== undefined}>
        <Row label="Save it" title="Save game keeps this object.">
          <Check value={save !== undefined} onChange={(b) => set("save", b ? {} : undefined, false)} />
        </Row>
        {save && (
          <>
            <Row label="Id" title="Default: the object's path.">
              <TextField mono value={typeof save.id === "string" ? save.id : ""} placeholder={objectPath(scene, at)} onChange={(s) => set("save", withKey(save, "id", s.length ? s : undefined))} />
            </Row>
            <Row label="Keeps">
              <span class="inline">
                <Check label="Locals" value={save.locals !== false} onChange={(b) => set("save", withKey(save, "locals", b ? undefined : false), false)} />
                <Check label="Transform" value={save.transform === true} onChange={(b) => set("save", withKey(save, "transform", b ? true : undefined), false)} />
                <Check label="Active" value={save.active === true} onChange={(b) => set("save", withKey(save, "active", b ? true : undefined), false)} />
              </span>
            </Row>
          </>
        )}
      </Section>
      <div class="events-head">
        <Icon name="zap" size={15} /> Events <span class="muted">({events.length})</span>
        <span class="spacer" />
        <button
          onClick={() => {
            const taken = new Set(events.map((e) => (isObject(e) && isObject(e.document) && typeof e.document.id === "string" ? e.document.id : "")));
            const doc: JsonObject = { format: EVENT_FORMAT, id: newEventId(v.name + " event", taken), name: "New Event", triggers: [], instructions: [] };
            writeEvents([...events, { document: doc }]);
          }}
        >
          <Icon name="plus" size={14} /> Event
        </button>
      </div>
      {events.map((e, i) => (
        <EventPanel
          key={`${key}/${i}`}
          entry={isObject(e) ? e : {}}
          catalog={catalog}
          objectPaths={objectPaths}
          variables={variables}
          pick={pick}
          onChange={(entry, merge) => writeEvents(events.map((old, j) => (j === i ? entry : old)), merge === undefined ? undefined : `${key}/events/${i}/${merge}`)}
          tools={{
            up: i > 0 ? () => writeEvents(move(events, i, -1)) : undefined,
            down: i < events.length - 1 ? () => writeEvents(move(events, i, 1)) : undefined,
            duplicate: () => {
              const copy = structuredClone(e) as JsonObject;
              if (isObject(copy.document)) copy.document.id = newEventId(typeof copy.document.name === "string" ? copy.document.name : "event");
              writeEvents([...events.slice(0, i + 1), copy, ...events.slice(i + 1)]);
            },
            remove: () => writeEvents(events.filter((_, j) => j !== i)),
          }}
        />
      ))}
    </div>
  );
}

function withKey(o: JsonObject, key: string, value: Json | undefined): JsonObject {
  const next = { ...o };
  if (value === undefined) delete next[key];
  else next[key] = value;
  return next;
}

function move<T>(list: T[], i: number, delta: number): T[] {
  const next = [...list];
  const [x] = next.splice(i, 1);
  next.splice(i + delta, 0, x);
  return next;
}

interface PanelProps {
  entry: JsonObject;
  catalog: Catalog;
  objectPaths: string[];
  variables: string[];
  pick: (request: PickRequest) => void;
  onChange: (entry: JsonObject, mergeKey?: string) => void;
  tools?: { up?: () => void; down?: () => void; duplicate?: () => void; remove?: () => void };
  /** Event-file mode: no references or collapse. */
  standalone?: boolean;
}

/** One Event: header, cards or JSON, references. */
export function EventPanel({ entry, catalog, objectPaths, variables, pick, onChange, tools, standalone }: PanelProps) {
  const [open, setOpen] = useState(true);
  const [tab, setTab] = useState<"cards" | "json">("cards");
  const doc = isObject(entry.document) ? entry.document : undefined;
  const references = Array.isArray(entry.references) ? entry.references.map((r) => (typeof r === "string" ? r : "")) : [];
  const problems: Problem[] = useMemo(() => (doc ? validateEvent(doc, catalog) : []), [doc, catalog]);

  const env: EventEnv = useMemo(
    () => ({
      catalog,
      display: { catalog, reference: (i: number) => references[i] },
      problems,
      references,
      objectPaths,
      variables,
      pick,
      set: (path: Path, value: Json | undefined, key?: string) => onChange(tidy(setIn(entry, path, value) as JsonObject, path, value), key),
      apply: (change, key) => onChange(change(entry), key),
    }),
    [entry, catalog, problems, objectPaths, variables, pick],
  );

  if (!doc) {
    return (
      <div class="event-panel">
        <div class="event-head">
          <Icon name="file-json" size={15} />
          <span class="event-name">{typeof entry.file === "string" ? entry.file : "(no document)"}</span>
        </div>
        <div class="muted small pad">
          {typeof entry.file === "string" ? "This Event is in its own file, relative to the scene. Open that file to edit it." : "This entry has no document."}
        </div>
      </div>
    );
  }

  const name = typeof doc.name === "string" ? doc.name : "";
  const enabled = doc.enabled !== false;
  return (
    <EventContext.Provider value={env}>
      <div class={"event-panel" + (enabled ? "" : " off")}>
        <div class="event-head">
          {!standalone && (
            <button class="tool" title={open ? "Fold" : "Unfold"} onClick={() => setOpen(!open)}>
              <Icon name={open ? "chevron-down" : "chevron-right"} size={14} />
            </button>
          )}
          <Check value={enabled} title="Enabled: a disabled Event does not listen to its Triggers." onChange={(b) => env.set(["document", "enabled"], b ? undefined : false)} />
          <input class="event-name" value={name} placeholder="Event name" spellcheck={false} onInput={(e) => env.set(["document", "name"], e.currentTarget.value || undefined, "name")} />
          {problems.length > 0 && (
            <span class="badge warn" title={problems.map((p) => `${p.path}: ${p.message}`).join("\n")}>
              <Icon name="triangle-alert" size={12} /> {problems.length}
            </span>
          )}
          <span class="tabs">
            <button class={tab === "cards" ? "on" : ""} onClick={() => setTab("cards")}>
              Cards
            </button>
            <button class={tab === "json" ? "on" : ""} onClick={() => setTab("json")}>
              JSON
            </button>
          </span>
          {tools && (
            <span class="card-tools">
              <button class="tool" title="Move up" disabled={!tools.up} onClick={tools.up}>
                <Icon name="chevron-up" size={14} />
              </button>
              <button class="tool" title="Move down" disabled={!tools.down} onClick={tools.down}>
                <Icon name="chevron-down" size={14} />
              </button>
              <button class="tool" title="Duplicate" onClick={tools.duplicate}>
                <Icon name="layers" size={14} />
              </button>
              <button class="tool danger" title="Delete this Event" onClick={tools.remove}>
                <Icon name="trash-2" size={14} />
              </button>
            </span>
          )}
        </div>
        {(open || standalone) &&
          (tab === "cards" ? (
            <>
              <EventBody doc={doc} />
              {!standalone && <References refs={references} onChange={(refs) => env.set(["references"], refs.length ? refs : undefined, "refs")} />}
            </>
          ) : (
            <JsonTab key={JSON.stringify(doc)} doc={doc} onApply={(d) => env.set(["document"], d)} />
          ))}
      </div>
    </EventContext.Provider>
  );
}

/** Removes a params object left empty by a reset. */
function tidy(entry: JsonObject, path: Path, value: Json | undefined): JsonObject {
  if (value !== undefined || path.length < 2 || path[path.length - 2] !== "params") return entry;
  const nodePath = path.slice(0, -2);
  let node: Json | undefined = entry;
  for (const k of nodePath) node = node === null || typeof node !== "object" ? undefined : Array.isArray(node) ? node[k as number] : (node as JsonObject)[k as string];
  if (isObject(node) && isObject(node.params) && Object.keys(node.params).length === 0) return setIn(entry, [...nodePath, "params"], undefined) as JsonObject;
  return entry;
}

function References({ refs, onChange }: { refs: string[]; onChange: (refs: string[]) => void }) {
  const [open, setOpen] = useState(false);
  return (
    <div class="references">
      <button class="ghost small" onClick={() => setOpen(!open)} title='What "#0", "#1"... mean in this Event: object paths or files relative to the scene.'>
        <Icon name={open ? "chevron-down" : "chevron-right"} size={13} /> References ({refs.length})
      </button>
      {open && (
        <div class="ref-list">
          {refs.map((r, i) => (
            <div class="ref-row" key={i}>
              <code>#{i}</code>
              <TextField mono value={r} onChange={(s) => onChange(refs.map((x, j) => (j === i ? s : x)))} />
              <button class="tool danger" title="Remove (later references move up: check the #numbers)" onClick={() => onChange(refs.filter((_, j) => j !== i))}>
                <Icon name="x" size={13} />
              </button>
            </div>
          ))}
          <button class="ghost small" onClick={() => onChange([...refs, ""])}>
            <Icon name="plus" size={13} /> Reference
          </button>
        </div>
      )}
    </div>
  );
}
