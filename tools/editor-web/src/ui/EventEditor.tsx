// The Event card editor: When (Triggers), Do (Instructions) with nested lists, params, Signals.
import { useState } from "preact/hooks";
import { Json, JsonObject, Kind, NodeDesc, ParamDesc, isList, newNode, paramLabel, returnsCompatible } from "../model/catalog";
import { Path, problemPath, setIn, tidyParams } from "../model/edit";
import { Part, display, isObject, nodeType, sentenceParts } from "../model/summary";
import { Problem } from "../model/validate";
import { useEventEnv } from "./context";
import { Check, ColorField, NumberField, TextField, VectorField } from "./fields";
import { Icon } from "./Icon";
import { KIND_COLORS, KIND_NAMES, nodeColor } from "./theme";

/** Nodes the person just added: their cards start open. */
const fresh = new WeakSet<object>();
/** The node copied with Copy, for Paste. */
let clipboard: { kind: Kind; node: JsonObject } | undefined;

const INPUT_BINDINGS = [
  "<Keyboard>/space", "<Keyboard>/enter", "<Keyboard>/escape", "<Keyboard>/leftArrow", "<Keyboard>/rightArrow",
  "<Keyboard>/upArrow", "<Keyboard>/downArrow", "<Keyboard>/w", "<Keyboard>/a", "<Keyboard>/s", "<Keyboard>/d",
  "<Keyboard>/e", "<Keyboard>/f", "<Keyboard>/k", "<Keyboard>/q", "<Keyboard>/r", "<Keyboard>/f5", "<Keyboard>/f9",
  "<Mouse>/leftButton", "<Mouse>/rightButton", "<Gamepad>/buttonSouth", "<Gamepad>/buttonEast", "<Gamepad>/start",
];

const docPath = (path: Path) => problemPath(path.slice(1));

function problemsAt(problems: Problem[], base: string, exact = false): Problem[] {
  return problems.filter((p) => p.path === base || (!exact && p.path.startsWith(base + "/")));
}

export function Sentence({ parts }: { parts: Part[] }) {
  return (
    <span class="sentence">
      {parts.map((p, i) => (
        <span key={i} class={p.style === "text" ? undefined : "v-" + p.style}>
          {p.text}
        </span>
      ))}
    </span>
  );
}

export function NodeList({ kind, path, nodes, label }: { kind: Kind; path: Path; nodes: Json[]; label?: string }) {
  const env = useEventEnv();
  const add = (d: NodeDesc) => {
    const node = newNode(d);
    fresh.add(node);
    env.set([...path, nodes.length], node);
  };
  const paste = clipboard && clipboard.kind === kind ? clipboard : undefined;
  const empty =
    kind === "trigger" ? "No Triggers: it runs only when something calls it." : kind === "condition" ? "No Conditions: always true." : "Nothing.";
  return (
    <div class={"node-list list-" + kind}>
      {label && <div class="list-label">{label}</div>}
      {nodes.length === 0 && <div class="empty">{empty}</div>}
      {nodes.map((n, i) => (
        <NodeCard key={i} node={n} path={[...path, i]} kind={kind} index={i} count={nodes.length} listPath={path} />
      ))}
      <div class="list-actions">
        <button class="add" onClick={() => env.pick({ kind, onPick: add })} title={`Add a ${KIND_NAMES[kind]}`}>
          <Icon name="plus" size={14} /> {KIND_NAMES[kind]}
        </button>
        {paste && (
          <button
            class="ghost"
            title="Paste the copied node"
            onClick={() => {
              const node = structuredClone(paste.node);
              fresh.add(node);
              env.set([...path, nodes.length], node);
            }}
          >
            <Icon name="copy" size={14} /> Paste
          </button>
        )}
      </div>
    </div>
  );
}

function NodeCard({ node, path, kind, index, count, listPath }: {
  node: Json;
  path: Path;
  kind: Kind;
  index: number;
  count: number;
  listPath: Path;
}) {
  const env = useEventEnv();
  const [open, setOpen] = useState(() => isObject(node) && fresh.has(node));
  const obj = isObject(node) ? node : {};
  const type = nodeType(obj);
  const d = env.catalog.byId.get(type);
  const wrongKind = d !== undefined && d.kind !== kind;
  const base = docPath(path);
  const all = problemsAt(env.problems, base);
  const color = d ? nodeColor(d, type) : "#F87171";
  const enabled = obj.enabled !== false;
  const params = d ? d.params.filter((p) => !isList(p.type)) : [];
  const lists = d ? d.params.filter((p) => isList(p.type)) : [];
  const values = isObject(obj.params) ? obj.params : {};
  const move = (delta: number) =>
    env.apply((entry) => {
      const list = [...((listAt(entry, listPath) as Json[]) ?? [])];
      const [n] = list.splice(index, 1);
      list.splice(index + delta, 0, n);
      return setList(entry, listPath, list);
    });
  const remove = () =>
    env.apply((entry) => {
      const list = [...((listAt(entry, listPath) as Json[]) ?? [])];
      list.splice(index, 1);
      return setList(entry, listPath, list);
    });
  const duplicate = () =>
    env.apply((entry) => {
      const list = [...((listAt(entry, listPath) as Json[]) ?? [])];
      list.splice(index + 1, 0, structuredClone(node));
      return setList(entry, listPath, list);
    });
  const setFlag = (flag: string, on: boolean, def: boolean) => env.set([...path, flag], on === def ? undefined : on);

  return (
    <div class={"card" + (enabled ? "" : " off") + (all.length ? " has-problems" : "")} style={{ "--accent": color }}>
      <div class="card-head" onClick={() => setOpen(!open)}>
        <span class="card-icon">
          <Icon name={d?.icon} color={color} size={16} />
        </span>
        <span class="card-title" title={d?.description ?? type}>
          <Sentence parts={sentenceParts(node, env.display)} />
          {typeof obj.note === "string" && obj.note.length > 0 && <span class="note">{obj.note}</span>}
        </span>
        {all.length > 0 && (
          <span class="badge warn" title={all.map((p) => p.message).join("\n")}>
            <Icon name="triangle-alert" size={12} /> {all.length}
          </span>
        )}
        <span class="card-tools" onClick={(e) => e.stopPropagation()}>
          {kind === "condition" && (
            <button class={"tool" + (obj.negate === true ? " on" : "")} title="Negate (not)" onClick={() => setFlag("negate", !(obj.negate === true), false)}>
              <Icon name="ban" size={14} />
            </button>
          )}
          <button class={"tool" + (enabled ? "" : " on")} title={enabled ? "Turn off" : "Turn on"} onClick={() => setFlag("enabled", !enabled, true)}>
            <Icon name={enabled ? "power" : "power-off"} size={14} />
          </button>
          <button class="tool" title="Move up" disabled={index === 0} onClick={() => move(-1)}>
            <Icon name="chevron-up" size={14} />
          </button>
          <button class="tool" title="Move down" disabled={index === count - 1} onClick={() => move(1)}>
            <Icon name="chevron-down" size={14} />
          </button>
          <button class="tool" title="Copy" onClick={() => (clipboard = { kind, node: structuredClone(obj) })}>
            <Icon name="copy" size={14} />
          </button>
          <button class="tool" title="Duplicate" onClick={duplicate}>
            <Icon name="layers" size={14} />
          </button>
          <button class="tool danger" title="Delete" onClick={remove}>
            <Icon name="trash-2" size={14} />
          </button>
        </span>
        <Icon name={open ? "chevron-down" : "chevron-right"} size={14} class="caret" />
      </div>
      {(!d || wrongKind) && (
        <div class="card-problem">
          {!d ? `${type} is not in the ${env.catalog.title} catalog.` : `${d.title} is a ${KIND_NAMES[d.kind]}, not a ${KIND_NAMES[kind]}.`}
        </div>
      )}
      {open && (
        <div class="card-body">
          {d?.description && <div class="description">{d.description}</div>}
          {params.map((p) => (
            <ParamRow key={p.name} p={p} value={values[p.name]} present={p.name in values} path={[...path, "params", p.name]} />
          ))}
          <div class="row">
            <span class="label">Note</span>
            <TextField value={typeof obj.note === "string" ? obj.note : ""} placeholder="A comment for people" onChange={(s) => env.set([...path, "note"], s.length ? s : undefined, path.join("/") + "/note")} />
          </div>
          {all
            .filter((x) => {
              if (x.path === base) return false;
              const first = x.path.slice(base.length + 1).split("/")[0];
              return !d || !d.params.some((dp) => dp.name === first);
            })
            .map((x, i) => (
              <div key={i} class="problem">
                <Icon name="triangle-alert" size={12} /> {x.path.slice(base.length + 1)}: {x.message}
              </div>
            ))}
        </div>
      )}
      {lists.map((p) => {
        const nested = Array.isArray(values[p.name]) ? (values[p.name] as Json[]) : [];
        const showLabel = lists.length > 1 || (p.name !== "then" && p.name !== "body");
        return (
          <div class="nested" key={p.name}>
            <NodeList
              kind={p.type === "instructions" ? "instruction" : "condition"}
              path={[...path, "params", p.name]}
              nodes={nested}
              label={showLabel ? paramLabel(p) : undefined}
            />
          </div>
        );
      })}
    </div>
  );
}

function listAt(entry: JsonObject, path: Path): Json | undefined {
  let v: Json | undefined = entry;
  for (const k of path) v = v === null || typeof v !== "object" ? undefined : Array.isArray(v) ? v[k as number] : (v as JsonObject)[k as string];
  return v;
}

function setList(entry: JsonObject, path: Path, list: Json[]): JsonObject {
  const write = (v: Json | undefined, i: number): Json => {
    if (i === path.length) return list;
    const k = path[i];
    if (typeof k === "number") {
      const arr = Array.isArray(v) ? [...v] : [];
      arr[k] = write(arr[k], i + 1);
      return arr;
    }
    const o: JsonObject = isObject(v) ? { ...v } : {};
    o[k] = write(o[k], i + 1);
    return o;
  };
  return write(entry, 0) as JsonObject;
}

function ParamRow({ p, value, present, path }: { p: ParamDesc; value: Json | undefined; present: boolean; path: Path }) {
  const env = useEventEnv();
  const base = docPath(path);
  const problems = problemsAt(env.problems, base);
  return (
    <div class={"row" + (problems.length ? " bad" : "")}>
      <span class="label" title={p.description ?? p.name}>
        {paramLabel(p)}
        {p.required && <span class="req">*</span>}
      </span>
      <div class="field">
        <ParamField p={p} value={value} present={present} path={path} />
        {problems.map((x, i) => (
          <div key={i} class="problem">
            <Icon name="triangle-alert" size={12} /> {x.path === base ? "" : x.path.slice(base.length + 1) + ": "}
            {x.message}
          </div>
        ))}
      </div>
    </div>
  );
}

export function ParamField({ p, value, present, path }: { p: ParamDesc; value: Json | undefined; present: boolean; path: Path }) {
  const env = useEventEnv();
  const key = path.join("/");
  const set = (v: Json | undefined, merge = true) => env.set(path, v, merge ? key : undefined);
  const current = present ? value : p.default ?? null;
  const signals = env.catalog.ofKind("signal").some((s) => !s.deprecated && returnsCompatible(s.returns, p.type));

  if (isObject(current) && (typeof current.signal === "string" || typeof current.type === "string"))
    return <SignalEditor p={p} value={current} path={path} />;

  const pickSignal = () =>
    env.pick({
      kind: "signal",
      paramType: p.type,
      title: `Signal for ${paramLabel(p)}`,
      onPick: (d) => {
        const node = newNode(d);
        fresh.add(node);
        set(node, false);
      },
    });

  return (
    <div class="param">
      <div class="param-input">
        <Literal p={p} value={current} set={set} path={path} />
      </div>
      {signals && (
        <button class="tool fx" title="Use a Signal (a value read when the node runs)" onClick={pickSignal}>
          ƒ
        </button>
      )}
      {present && p.default !== undefined && JSON.stringify(value) !== JSON.stringify(p.default) && (
        <button class="tool" title={"Reset to " + display(p, p.default, true, env.display)} onClick={() => set(undefined, false)}>
          <Icon name="rotate-ccw" size={13} />
        </button>
      )}
    </div>
  );
}

function Literal({ p, value, set, path }: { p: ParamDesc; value: Json | undefined; set: (v: Json | undefined, merge?: boolean) => void; path: Path }) {
  const env = useEventEnv();
  const listId = p.hint === "variable-name" ? "dl-variables" : p.hint === "input" ? "dl-input" : undefined;
  switch (p.type) {
    case "number":
    case "integer":
      return <NumberField value={typeof value === "number" ? value : 0} integer={p.type === "integer"} onChange={(n) => set(n)} />;
    case "string":
      return (
        <>
          <TextField value={typeof value === "string" ? value : ""} list={listId} multiline={p.hint === "multiline"} onChange={(s) => set(s)} />
          {listId === "dl-input" && (
            <datalist id="dl-input">
              {INPUT_BINDINGS.map((b) => (
                <option key={b} value={b} />
              ))}
            </datalist>
          )}
          {listId === "dl-variables" && (
            <datalist id="dl-variables">
              {env.variables.map((b) => (
                <option key={b} value={b} />
              ))}
            </datalist>
          )}
        </>
      );
    case "bool":
      return <Check value={value === true} onChange={(b) => set(b, false)} />;
    case "enum":
      return (
        <select value={typeof value === "string" ? value : ""} onChange={(e) => set(e.currentTarget.value, false)}>
          {(p.values ?? []).map((v) => (
            <option key={v} value={v}>
              {p.optionLabels?.[v] ?? v}
            </option>
          ))}
          {typeof value === "string" && !(p.values ?? []).includes(value) && <option value={value}>{value} (unknown)</option>}
        </select>
      );
    case "vector2":
    case "vector3":
      return <VectorField size={p.type === "vector2" ? 2 : 3} value={Array.isArray(value) ? (value as number[]) : []} onChange={(v) => set(v)} />;
    case "color":
      return <ColorField value={typeof value === "string" ? value : "#FFFFFF"} onChange={(c) => set(c)} />;
    case "object":
      return <ObjectField value={value} set={set} path={path} />;
    case "asset":
      return <AssetField value={value} set={set} />;
    case "values":
      return <ValuesField value={Array.isArray(value) ? value : []} set={set} />;
    default:
      return <AnyField value={value ?? null} set={set} />;
  }
}

function ObjectField({ value, set, path }: { value: Json | undefined; set: (v: Json | undefined, merge?: boolean) => void; path: Path }) {
  const env = useEventEnv();
  const o = isObject(value) && typeof value.object === "string" ? value.object : value === null || value === undefined ? "" : undefined;
  const [custom, setCustom] = useState(false);
  const refIndex = o?.startsWith("#") ? Number(o.slice(1)) : undefined;
  const refPath = refIndex !== undefined ? env.references[refIndex] : undefined;
  let selected = o === "" || o === "self" ? "self" : o === "target" ? "target" : refPath !== undefined && env.objectPaths.includes(refPath) ? "path:" + refPath : "custom";
  if (custom) selected = "custom";
  const choose = (choice: string) => {
    if (choice === "custom") {
      setCustom(true);
      return;
    }
    setCustom(false);
    if (choice === "self") set(null, false);
    else if (choice === "target") set({ object: "target" }, false);
    else if (choice.startsWith("path:")) {
      const objectPath = choice.slice(5);
      env.apply((entry) => {
        const refs = Array.isArray(entry.references) ? [...(entry.references as Json[])] : [];
        let i = refs.indexOf(objectPath);
        if (i < 0) {
          refs.push(objectPath);
          i = refs.length - 1;
        }
        return setIn({ ...entry, references: refs }, path, { object: "#" + i }) as JsonObject;
      });
    }
  };
  return (
    <span class="object-field">
      <select value={selected} onChange={(e) => choose(e.currentTarget.value)}>
        <option value="self">Self (this object)</option>
        <option value="target">Target (of the run)</option>
        {env.objectPaths.map((p) => (
          <option key={p} value={"path:" + p}>
            {p}
          </option>
        ))}
        <option value="custom">{selected === "custom" && o ? `Other: ${refPath ?? o}` : "Other path or #reference…"}</option>
      </select>
      {selected === "custom" && (
        <TextField
          mono
          value={o ?? ""}
          placeholder="../Door, Game/Door or #0"
          onChange={(s) => set(s.trim().length ? { object: s } : null)}
        />
      )}
    </span>
  );
}

function AssetField({ value, set }: { value: Json | undefined; set: (v: Json | undefined, merge?: boolean) => void }) {
  const env = useEventEnv();
  const a = isObject(value) && typeof value.asset === "string" ? value.asset : "";
  const refIndex = a.startsWith("#") ? Number(a.slice(1)) : undefined;
  const shown = refIndex !== undefined ? env.references[refIndex] ?? a : a;
  return (
    <span class="asset-field">
      <TextField
        mono
        value={shown}
        placeholder="(none) sounds/door.wav"
        list="dl-assets"
        onChange={(s) => {
          if (refIndex !== undefined && env.references[refIndex] !== undefined) {
            const i = refIndex;
            env.apply((entry) => {
              const refs = Array.isArray(entry.references) ? [...(entry.references as Json[])] : [];
              refs[i] = s;
              return { ...entry, references: refs };
            }, "ref/" + i);
          } else set(s.trim().length ? { asset: s } : null);
        }}
      />
      <datalist id="dl-assets">
        {env.references.filter((r) => /\.[a-z0-9]+$/i.test(r)).map((r) => (
          <option key={r} value={r} />
        ))}
      </datalist>
      {refIndex !== undefined && <span class="hint">#{refIndex}</span>}
    </span>
  );
}

type AnyType = "number" | "text" | "bool" | "vector" | "none";

function anyType(v: Json | undefined): AnyType {
  if (typeof v === "number") return "number";
  if (typeof v === "string") return "text";
  if (typeof v === "boolean") return "bool";
  if (Array.isArray(v)) return "vector";
  return "none";
}

function AnyField({ value, set }: { value: Json; set: (v: Json | undefined, merge?: boolean) => void }) {
  const t = anyType(value);
  const to = (nt: AnyType) =>
    set(nt === "number" ? 0 : nt === "text" ? "" : nt === "bool" ? false : nt === "vector" ? [0, 0, 0] : null, false);
  return (
    <span class="any-field">
      <select class="narrow" value={t} onChange={(e) => to(e.currentTarget.value as AnyType)}>
        <option value="number">Number</option>
        <option value="text">Text</option>
        <option value="bool">Bool</option>
        <option value="vector">Vector</option>
        <option value="none">None</option>
      </select>
      {t === "number" && <NumberField value={value as number} onChange={(n) => set(n)} />}
      {t === "text" && <TextField value={value as string} onChange={(s) => set(s)} />}
      {t === "bool" && <Check value={value === true} onChange={(b) => set(b, false)} />}
      {t === "vector" && (
        <VectorField
          size={Math.min(4, Math.max(2, (value as number[]).length))}
          value={value as number[]}
          onChange={(v) => set(v)}
        />
      )}
    </span>
  );
}

function ValuesField({ value, set }: { value: Json[]; set: (v: Json | undefined, merge?: boolean) => void }) {
  return (
    <div class="values-field">
      {value.map((item, i) => (
        <div class="values-row" key={i}>
          <AnyField value={item} set={(v, merge) => set(value.map((old, j) => (j === i ? (v ?? null) : old)), merge)} />
          <button class="tool danger" title="Remove" onClick={() => set(value.filter((_, j) => j !== i), false)}>
            <Icon name="x" size={13} />
          </button>
        </div>
      ))}
      <button class="ghost small" onClick={() => set([...value, ""], false)}>
        <Icon name="plus" size={13} /> Value
      </button>
    </div>
  );
}

function SignalEditor({ p, value, path }: { p: ParamDesc; value: JsonObject; path: Path }) {
  const env = useEventEnv();
  const id = nodeType(value);
  const d = env.catalog.get(id, "signal");
  const [open, setOpen] = useState(() => fresh.has(value));
  const values = isObject(value.params) ? value.params : {};
  const params = d?.params ?? [];
  const replace = () =>
    env.pick({
      kind: "signal",
      paramType: p.type,
      title: `Signal for ${paramLabel(p)}`,
      onPick: (nd) => {
        const node = newNode(nd);
        fresh.add(node);
        env.set(path, node);
      },
    });
  return (
    <div class="signal" style={{ "--accent": d ? nodeColor(d, id) : "#F87171" }}>
      <div class="signal-head" onClick={() => setOpen(!open)}>
        <Icon name={d?.icon ?? "sigma"} size={14} color={d ? nodeColor(d, id) : "#F87171"} />
        <span class="card-title">
          <Sentence parts={d ? sentenceParts(value, env.display) : [{ text: `${id} is not a Signal of the ${env.catalog.title} catalog`, style: "missing" }]} />
        </span>
        <span class="card-tools" onClick={(e) => e.stopPropagation()}>
          <button class="tool fx" title="Another Signal" onClick={replace}>
            ƒ
          </button>
          <button class="tool" title="Back to a fixed value" onClick={() => env.set(path, undefined)}>
            <Icon name="x" size={13} />
          </button>
        </span>
        {params.length > 0 && <Icon name={open ? "chevron-down" : "chevron-right"} size={14} class="caret" />}
      </div>
      {open && params.length > 0 && (
        <div class="signal-body">
          {params.map((sp) =>
            isList(sp.type) ? null : (
              <ParamRow key={sp.name} p={sp} value={values[sp.name]} present={sp.name in values} path={[...path, "params", sp.name]} />
            ),
          )}
        </div>
      )}
    </div>
  );
}

/** Settings and lists of one Event document. Paths start at the entry: ["document", ...]. */
export function EventBody({ doc }: { doc: JsonObject }) {
  const env = useEventEnv();
  const [settings, setSettings] = useState(false);
  const reentry = isObject(doc.reentry) ? doc.reentry : {};
  const policy = typeof reentry.policy === "string" ? reentry.policy : "ignore";
  return (
    <div class="event-body">
      <div class="section-head">
        <button class="ghost small" onClick={() => setSettings(!settings)}>
          <Icon name={settings ? "chevron-down" : "chevron-right"} size={13} /> Settings
        </button>
        <span class="muted small">
          id <code>{typeof doc.id === "string" ? doc.id : "?"}</code>
          {policy !== "ignore" && <> · reentry {policy}</>}
        </span>
      </div>
      {settings && (
        <div class="settings">
          <div class="row">
            <span class="label" title="Stable id: traces, saves and the debugger use it.">Id</span>
            <TextField mono value={typeof doc.id === "string" ? doc.id : ""} onChange={(s) => env.set(["document", "id"], s, "doc/id")} />
          </div>
          <div class="row">
            <span class="label" title="What happens when a Trigger fires while a run is still going.">Reentry</span>
            <span class="inline">
              <select
                value={policy}
                onChange={(e) => {
                  const v = e.currentTarget.value;
                  env.set(["document", "reentry"], v === "ignore" && reentry.limit === undefined ? undefined : { ...reentry, policy: v });
                }}
              >
                <option value="ignore">Ignore (default)</option>
                <option value="restart">Restart</option>
                <option value="queue">Queue</option>
                <option value="parallel">Parallel</option>
              </select>
              {(policy === "queue" || policy === "parallel") && (
                <NumberField
                  label="Limit"
                  integer
                  value={typeof reentry.limit === "number" ? reentry.limit : policy === "parallel" ? 4 : 1}
                  onChange={(n) => env.set(["document", "reentry", "limit"], Math.max(1, n), "doc/limit")}
                />
              )}
            </span>
          </div>
          <div class="row">
            <span class="label">Note</span>
            <TextField multiline value={typeof doc.note === "string" ? doc.note : ""} onChange={(s) => env.set(["document", "note"], s.length ? s : undefined, "doc/note")} />
          </div>
        </div>
      )}
      <div class="section when">
        <div class="section-title" style={{ color: KIND_COLORS.trigger }}>
          <Icon name="zap" size={14} /> When
        </div>
        <NodeList kind="trigger" path={["document", "triggers"]} nodes={Array.isArray(doc.triggers) ? doc.triggers : []} />
      </div>
      <div class="section do">
        <div class="section-title" style={{ color: KIND_COLORS.instruction }}>
          <Icon name="list-ordered" size={14} /> Do
        </div>
        <NodeList kind="instruction" path={["document", "instructions"]} nodes={Array.isArray(doc.instructions) ? doc.instructions : []} />
      </div>
    </div>
  );
}

/** Edits the JSON of an Event document as text. */
export function JsonTab({ doc, onApply }: { doc: JsonObject; onApply: (doc: JsonObject) => void }) {
  const original = JSON.stringify(doc, null, 2);
  const [text, setText] = useState(original);
  const [error, setError] = useState<string | undefined>();
  const changed = text !== original;
  return (
    <div class="json-tab">
      <textarea
        class="mono"
        spellcheck={false}
        value={text}
        rows={Math.min(40, Math.max(10, text.split("\n").length + 1))}
        onInput={(e) => {
          setText(e.currentTarget.value);
          setError(undefined);
        }}
      />
      <div class="json-actions">
        {error && <span class="problem">{error}</span>}
        <button
          disabled={!changed}
          onClick={() => {
            try {
              const parsed = JSON.parse(text);
              if (!isObject(parsed)) throw new Error("An Event document must be a JSON object");
              onApply(tidyParams(parsed));
            } catch (e) {
              setError((e as Error).message);
            }
          }}
        >
          <Icon name="check" size={14} /> Apply
        </button>
        <button class="ghost" disabled={!changed} onClick={() => setText(original)}>
          Revert
        </button>
      </div>
    </div>
  );
}
