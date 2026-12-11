import { describe, expect, it } from "vitest";
import engines from "../src/generated/engines.json";
import sample from "../src/generated/sample-basics.json";
import cases from "../src/generated/validation-cases.json";
import demos from "../src/generated/unity-demos.json";
import { Catalog, EngineBundle, JsonObject, newNode, readable, returnsCompatible } from "../src/model/catalog";
import { getIn, problemPath, setIn } from "../src/model/edit";
import { commit, commitFrom, redo, replace, start, undo } from "../src/model/history";
import { kindOf, parseDocument, serialize } from "../src/model/io";
import {
  addObject, apply, duplicateObject, flatten, indent, objectAt, objectPath, outdent, removeObject, reorder, validateScene, view, worldOf,
} from "../src/model/scene";
import { display, renderTemplate, sentence, templateParams } from "../src/model/summary";
import { validateEvent } from "../src/model/validate";

const bundles = engines as unknown as EngineBundle[];
const catalog = (id: string) => Catalog.fromBundle(bundles.find((b) => b.id === id)!);
const stage = catalog("stage");
const unity = catalog("unity");
const godot = catalog("godot");
const basics = sample as unknown as JsonObject;

const text = (template: string, values: Record<string, string>, defaults: string[] = []) =>
  renderTemplate(template, (n) => ({ text: values[n] ?? n }), (n) => defaults.includes(n), (s) => ({ text: s }))
    .map((p) => p.text)
    .join("");

describe("summary templates (spec/catalog-v0.md)", () => {
  it("drops optional segments whose params are at their default", () => {
    expect(text("Wait {seconds} seconds[ of {clock} time]", { seconds: "2", clock: "game" }, ["clock"])).toBe("Wait 2 seconds");
    expect(text("Wait {seconds} seconds[ of {clock} time]", { seconds: "2", clock: "real" })).toBe("Wait 2 seconds of real time");
  });
  it("keeps doubled characters as literals", () => {
    expect(text("{{a}} [[b]] {x}", { x: "1" })).toBe("{a} [b] 1");
  });
  it("rejects malformed templates", () => {
    expect(() => text("{a", {})).toThrow(/Unclosed '\{'/);
    expect(() => text("[a [b]]", {})).toThrow(/Nested/);
    expect(() => text("a]", {})).toThrow(/Unopened/);
    expect(() => text("[a", {})).toThrow(/Unclosed '\['/);
  });
  it("lists the params of a template", () => {
    expect(templateParams("Set {name}[ ({scope})] to {value}")).toEqual(["name", "scope", "value"]);
  });
  it("every summary in every catalog renders and names only its params", () => {
    for (const c of [stage, unity, godot])
      for (const n of c.nodes)
        if (n.summary) for (const p of templateParams(n.summary)) expect(n.params.map((x) => x.name), `${n.id} {${p}}`).toContain(p);
  });
});

describe("sentences", () => {
  const ctx = { catalog: stage, reference: (i: number) => ["Door", "sounds/door.wav"][i] };
  it("show values, option labels, Signals and references", () => {
    expect(sentence({ type: "core.control.wait-seconds@1", params: { seconds: 2 } }, ctx)).toBe("Wait 2 seconds");
    expect(sentence({ type: "core.control.wait-seconds@1", params: { seconds: 0.5, clock: "real" } }, ctx)).toBe("Wait 0.5 seconds of real time");
    expect(sentence({ type: "input.button.on-press@1", params: { binding: "<Keyboard>/space" } }, ctx)).toBe("On press <Keyboard>/space");
    expect(sentence({ type: "core.logic.is-true@1", params: { value: { signal: "core.variables.get@1", params: { name: "hasKey" } } } }, ctx)).toBe("(hasKey) is true");
    expect(sentence({ type: "stage.object.set-active@1", params: { target: { object: "#0" }, active: false } }, ctx)).toBe("Set Door active: false");
    expect(sentence({ type: "core.control.wait-seconds@1", enabled: false, note: "pause", params: { seconds: 1 } }, ctx)).toBe("[off] Wait 1 seconds  // pause");
    expect(sentence({ type: "nope.nope.nope@1" }, ctx)).toBe("nope.nope.nope@1 (not in the stage catalog)");
  });
  it("display numbers, vectors and empty values like the MCP preview", () => {
    expect(display({ name: "v", type: "vector3", required: true }, [0, -169.0, 1.23456], true, ctx)).toBe("(0, -169, 1.2346)");
    expect(display({ name: "o", type: "object", required: false }, null, true, ctx)).toBe("Self");
    expect(display({ name: "o", type: "object", required: false }, { object: "target" }, true, ctx)).toBe("Target");
    expect(display({ name: "a", type: "asset", required: false }, { asset: "#1" }, true, ctx)).toBe("door.wav");
    expect(display({ name: "s", type: "string", required: true }, "", true, ctx)).toBe('""');
  });
});

describe("validation", () => {
  it("passes the conformance suite's validation cases with the core's paths and codes", () => {
    for (const c of cases as { id: string; event: JsonObject; expectProblems?: { path: string; code: string }[] }[]) {
      if (!c.expectProblems) continue;
      const found = validateEvent(c.event, stage)
        .filter((p) => p.code !== "invalid-document")
        .map((p) => `${p.path} ${p.code}`)
        .sort();
      expect(found, c.id).toEqual(c.expectProblems.map((p) => `${p.path} ${p.code}`).sort());
    }
  });
  it("finds no problems in the Unity demos", () => {
    let count = 0;
    for (const demo of demos as { file: string; events: { document: JsonObject }[] }[])
      for (const e of demo.events) {
        expect(validateEvent(e.document, unity), `${demo.file} ${e.document.id}`).toEqual([]);
        count++;
      }
    expect(count).toBeGreaterThan(50);
  });
  it("finds no problems in the Basics scene, and reports scene and Event problems with full paths", () => {
    expect(validateScene(basics, stage)).toEqual([]);
    const broken = setIn(setIn(basics, ["objects", 5, "colour"], "#fff"), ["objects", 5, "events", 0, "document", "triggers", 0, "params", "nope"], 1) as JsonObject;
    const problems = validateScene(broken, stage);
    expect(problems.map((p) => p.path).sort()).toEqual(["objects/5/colour", "objects/5/events/0/document/triggers/0/nope"]);
    expect(problems.every((p) => p.object?.join() === "5")).toBe(true);
    expect(problems.find((p) => p.path.includes("events"))!.event).toBe(0);
  });
  it("checks what the schema asks for", () => {
    const p = validateEvent({ format: "strand.event/0", id: "", triggers: [{ type: "Bad Id" }], instructions: {} }, stage);
    expect(p.map((x) => `${x.path} ${x.code}`)).toEqual([
      "triggers/0 unknown-node",
      "id invalid-document",
      "instructions invalid-document",
      "triggers/0/type invalid-document",
    ]);
  });
  it("Signals must return a type the param takes", () => {
    expect(returnsCompatible("number", "integer")).toBe(true);
    expect(returnsCompatible("string", "enum")).toBe(true);
    expect(returnsCompatible("vector3", "number")).toBe(false);
    const doc = { format: "strand.event/0", id: "x", triggers: [], instructions: [{ type: "core.control.wait-seconds@1", params: { seconds: { signal: "stage.random.number@1" } } }] };
    expect(validateEvent(doc, stage)).toEqual([]);
  });
});

describe("catalog helpers", () => {
  it("makes names readable and new nodes with their required params", () => {
    expect(readable("moveSpeed")).toBe("Move Speed");
    expect(readable("max-health")).toBe("Max Health");
    const node = newNode(stage.byId.get("core.variables.set@1")!);
    expect(node.type).toBe("core.variables.set@1");
    expect(validateEvent({ format: "strand.event/0", id: "x", triggers: [], instructions: [node] }, stage)).toEqual([]);
  });
  it("new nodes of every kind validate in every engine", () => {
    for (const c of [stage, unity, godot])
      for (const d of c.nodes) {
        const node = newNode(d);
        const doc =
          d.kind === "trigger"
            ? { format: "strand.event/0", id: "x", triggers: [node], instructions: [] }
            : d.kind === "instruction"
              ? { format: "strand.event/0", id: "x", triggers: [], instructions: [node] }
              : d.kind === "condition"
                ? { format: "strand.event/0", id: "x", triggers: [], instructions: [{ type: "core.control.if@1", params: { conditions: [node] } }] }
                : { format: "strand.event/0", id: "x", triggers: [], instructions: [{ type: "core.debug.log@1", params: { text: node } }] };
        const problems = validateEvent(doc, c).filter((p) => !(d.kind === "signal" && p.message.includes("returns")));
        expect(problems, `${c.engine} ${d.id}`).toEqual([]);
      }
  });
});

describe("scene model", () => {
  it("computes world transforms like Strand Stage (local × parent)", () => {
    const scene: JsonObject = {
      format: "strand.scene/0",
      objects: [{ name: "A", position: [100, 100], rotation: 90, scale: [2, 2], children: [{ name: "B", position: [10, 0] }] }],
    };
    const b = flatten(scene).find((f) => f.object.name === "B")!;
    const [x, y] = apply(b.matrix, 0, 0);
    expect(x).toBeCloseTo(100);
    expect(y).toBeCloseTo(120);
    expect(objectPath(scene, [0, 0])).toBe("A/B");
  });
  it("adds, duplicates, reorders and removes objects with unique names", () => {
    let r = addObject(basics, [], { name: "Door" });
    expect(objectAt(r.scene, r.at)!.name).toBe("Door 2");
    r = duplicateObject(r.scene, r.at);
    expect(objectAt(r.scene, r.at)!.name).toBe("Door 3");
    const before = objectAt(r.scene, [r.at[0] - 1])!.name;
    const moved = reorder(r.scene, r.at, -1);
    expect(objectAt(moved.scene, moved.at)!.name).toBe("Door 3");
    expect(objectAt(moved.scene, [moved.at[0] + 1])!.name).toBe(before);
    const removed = removeObject(moved.scene, moved.at);
    expect(JSON.stringify(removed).includes("Door 3")).toBe(false);
    expect(basics.objects).toHaveLength((sample as { objects: unknown[] }).objects.length);
  });
  it("indent and outdent keep the world position", () => {
    const scene: JsonObject = {
      format: "strand.scene/0",
      objects: [
        { name: "Parent", position: [200, 100], rotation: 90 },
        { name: "Child", position: [250, 100] },
      ],
    };
    const inside = indent(scene, [1]);
    expect(inside.at).toEqual([0, 0]);
    const w = worldOf(inside.scene, inside.at);
    expect(w[4]).toBeCloseTo(250);
    expect(w[5]).toBeCloseTo(100);
    const local = view(objectAt(inside.scene, inside.at)!).position;
    expect(local[0]).toBeCloseTo(0);
    expect(local[1]).toBeCloseTo(-50);
    const out = outdent(inside.scene, inside.at);
    expect(out.at).toEqual([1]);
    expect(view(objectAt(out.scene, out.at)!).position).toEqual([250, 100]);
    expect(objectAt(out.scene, [0])!.children).toBeUndefined();
  });
});

describe("history and edits", () => {
  it("merges quick edits of one field, undoes and redoes", () => {
    let h = start(1);
    h = commit(h, 2, "a", 1000);
    h = commit(h, 3, "a", 1500);
    h = commit(h, 4, "b", 1600);
    expect(h.past).toEqual([1, 3]);
    h = undo(h);
    expect(h.present).toBe(3);
    h = redo(h);
    expect(h.present).toBe(4);
    h = replace(h, 9);
    h = commitFrom(h, 4, 10);
    expect(h.past).toEqual([1, 3, 4]);
    expect(undo(h).present).toBe(4);
  });
  it("sets and removes values by path without changing the original", () => {
    const doc = { a: [{ b: 1 }] };
    const next = setIn(doc, ["a", 0, "c"], 2);
    expect(doc).toEqual({ a: [{ b: 1 }] });
    expect(getIn(next, ["a", 0, "c"])).toBe(2);
    expect(setIn(next, ["a", 0, "b"], undefined)).toEqual({ a: [{ c: 2 }] });
    expect(problemPath(["document", "instructions", 0, "params", "then", 1, "params", "seconds"].slice(1))).toBe("instructions/0/then/1/seconds");
  });
});

describe("files", () => {
  it("knows scenes and Events, and writes scenes back unchanged", () => {
    expect(kindOf(basics)).toBe("scene");
    expect(kindOf({ format: "strand.event/0" })).toBe("event");
    expect(() => parseDocument('{"format":"strand.demo/0"}', "x.json")).toThrow(/not a scene file/);
    const again = parseDocument(serialize("scene", basics), "basics.scene.json");
    expect(again.data).toEqual(basics);
  });
});
