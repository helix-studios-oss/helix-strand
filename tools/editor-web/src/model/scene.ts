// Scene files (spec/scene-v0.md): reading them the way Strand Stage does, the object tree, and the
// transforms the canvas draws with.
import { Catalog, Json, JsonObject } from "./catalog";
import { isObject } from "./summary";
import { Problem, isColor, validateEvent } from "./validate";

export const SCENE_FORMAT = "strand.scene/0";
export const SHAPES = ["rect", "ellipse", "sprite", "none"] as const;
export const COLLIDERS = ["none", "area", "solid"] as const;

/** Object fields, in the order the spec lists them (and the editor writes them). */
export const OBJECT_FIELDS = [
  "name", "position", "size", "rotation", "scale", "shape", "sprite", "color", "text", "textColor", "textSize",
  "layer", "active", "visible", "tags", "collider", "locals", "save", "events", "children",
] as const;

export interface SceneProblem extends Problem {
  /** Index path of the object in the tree, when the problem is in one. */
  object?: number[];
  /** Index of the Event entry, when the problem is in one. */
  event?: number;
}

export type Vec2 = [number, number];

export interface ObjectView {
  name: string;
  position: Vec2;
  size: Vec2;
  rotation: number;
  scale: Vec2;
  shape: string;
  sprite?: string;
  color: string;
  text: string;
  textColor: string;
  textSize: number;
  layer: number;
  active: boolean;
  visible: boolean;
  tags: string[];
  collider: string;
}

const num = (v: Json | undefined, d: number) => (typeof v === "number" ? v : d);
const vec = (v: Json | undefined, d: Vec2): Vec2 =>
  Array.isArray(v) && v.length === 2 && typeof v[0] === "number" && typeof v[1] === "number" ? [v[0], v[1]] : d;
const str = (v: Json | undefined, d: string) => (typeof v === "string" ? v : d);
const bool = (v: Json | undefined, d: boolean) => (typeof v === "boolean" ? v : d);

/** An object's fields with the defaults filled in. */
export function view(o: JsonObject): ObjectView {
  return {
    name: str(o.name, ""),
    position: vec(o.position, [0, 0]),
    size: vec(o.size, [0, 0]),
    rotation: num(o.rotation, 0),
    scale: vec(o.scale, [1, 1]),
    shape: str(o.shape, "rect"),
    sprite: typeof o.sprite === "string" ? o.sprite : undefined,
    color: isColor(o.color) ? o.color : "#FFFFFF",
    text: str(o.text, ""),
    textColor: isColor(o.textColor) ? o.textColor : "#000000",
    textSize: num(o.textSize, 20),
    layer: Math.trunc(num(o.layer, 0)),
    active: bool(o.active, true),
    visible: bool(o.visible, true),
    tags: Array.isArray(o.tags) ? o.tags.filter((t): t is string => typeof t === "string") : [],
    collider: str(o.collider, "none"),
  };
}

export const sceneSize = (scene: JsonObject): Vec2 => vec(scene.size, [960, 540]);
export const sceneBackground = (scene: JsonObject): string => (isColor(scene.background) ? scene.background : "#1F1F24");

export function children(o: JsonObject): JsonObject[] {
  return Array.isArray(o.children) ? o.children.filter(isObject) : [];
}

export function roots(scene: JsonObject): JsonObject[] {
  return Array.isArray(scene.objects) ? scene.objects.filter(isObject) : [];
}

export function objectAt(scene: JsonObject, at: number[]): JsonObject | undefined {
  let list = roots(scene);
  let found: JsonObject | undefined;
  for (const i of at) {
    found = list[i];
    if (!found) return undefined;
    list = children(found);
  }
  return found;
}

/** The object's path as the runtime writes it: "Game/Door". */
export function objectPath(scene: JsonObject, at: number[]): string {
  const names: string[] = [];
  for (let n = 1; n <= at.length; n++) names.push(str(objectAt(scene, at.slice(0, n))?.name, "?"));
  return names.join("/");
}

export interface Flat {
  at: number[];
  object: JsonObject;
  depth: number;
  /** World matrix [a, b, c, d, e, f]: x' = a x + c y + e, y' = b x + d y + f. */
  matrix: Matrix;
  alpha: number;
  activeInHierarchy: boolean;
  visibleInHierarchy: boolean;
}

export type Matrix = [number, number, number, number, number, number];

export const IDENTITY: Matrix = [1, 0, 0, 1, 0, 0];

/** a then b (row vectors, like System.Numerics.Matrix3x2: local × parent). */
export function multiply(a: Matrix, b: Matrix): Matrix {
  return [
    a[0] * b[0] + a[1] * b[2],
    a[0] * b[1] + a[1] * b[3],
    a[2] * b[0] + a[3] * b[2],
    a[2] * b[1] + a[3] * b[3],
    a[4] * b[0] + a[5] * b[2] + b[4],
    a[4] * b[1] + a[5] * b[3] + b[5],
  ];
}

export function localMatrix(v: ObjectView): Matrix {
  const r = (v.rotation * Math.PI) / 180;
  const cos = Math.cos(r);
  const sin = Math.sin(r);
  const [sx, sy] = v.scale;
  return [sx * cos, sx * sin, -sy * sin, sy * cos, v.position[0], v.position[1]];
}

export function invert(m: Matrix): Matrix | undefined {
  const det = m[0] * m[3] - m[1] * m[2];
  if (Math.abs(det) < 1e-12) return undefined;
  const a = m[3] / det;
  const b = -m[1] / det;
  const c = -m[2] / det;
  const d = m[0] / det;
  return [a, b, c, d, -(m[4] * a + m[5] * c), -(m[4] * b + m[5] * d)];
}

export const apply = (m: Matrix, x: number, y: number): Vec2 => [m[0] * x + m[2] * y + m[4], m[1] * x + m[3] * y + m[5]];

/** Every object, parents first, with its world transform. */
export function flatten(scene: JsonObject): Flat[] {
  const out: Flat[] = [];
  const walk = (list: JsonObject[], prefix: number[], parent: Flat | undefined) => {
    list.forEach((o, i) => {
      const v = view(o);
      const alpha = parseInt(v.color.length === 9 ? v.color.slice(7, 9) : "FF", 16) / 255;
      const f: Flat = {
        at: [...prefix, i],
        object: o,
        depth: prefix.length,
        matrix: parent ? multiply(localMatrix(v), parent.matrix) : localMatrix(v),
        alpha: parent ? alpha * parent.alpha : alpha,
        activeInHierarchy: v.active && (parent?.activeInHierarchy ?? true),
        visibleInHierarchy: v.visible && (parent?.visibleInHierarchy ?? true),
      };
      out.push(f);
      walk(children(o), f.at, f);
    });
  };
  walk(roots(scene), [], undefined);
  return out;
}

/** The order the runtime draws in: layer, then scene order. */
export function drawOrder(flat: Flat[]): Flat[] {
  return flat
    .map((f, i) => ({ f, i, layer: view(f.object).layer }))
    .sort((a, b) => (a.layer !== b.layer ? a.layer - b.layer : a.i - b.i))
    .map((x) => x.f);
}

export const samePath = (a: number[] | undefined, b: number[] | undefined) =>
  a !== undefined && b !== undefined && a.length === b.length && a.every((x, i) => x === b[i]);

// ---- Tree edits. Each returns a new scene and leaves the old one as it was. ----

const clone = <T>(v: T): T => structuredClone(v);

function listOf(scene: JsonObject, parentAt: number[]): JsonObject[] {
  if (parentAt.length === 0) {
    if (!Array.isArray(scene.objects)) scene.objects = [];
    return scene.objects as JsonObject[];
  }
  const parent = objectAt(scene, parentAt)!;
  if (!Array.isArray(parent.children)) parent.children = [];
  return parent.children as JsonObject[];
}

function tidy(scene: JsonObject, parentAt: number[]) {
  if (parentAt.length === 0) return;
  const parent = objectAt(scene, parentAt);
  if (parent && Array.isArray(parent.children) && parent.children.length === 0) delete parent.children;
}

export function updateObject(scene: JsonObject, at: number[], change: (o: JsonObject) => void): JsonObject {
  const next = clone(scene);
  const o = objectAt(next, at);
  if (o) change(o);
  return next;
}

/** A name not used by the siblings: "Box", "Box 2", "Box 3"... */
export function uniqueName(siblings: JsonObject[], base: string): string {
  const used = new Set(siblings.map((s) => s.name));
  if (!used.has(base)) return base;
  const stem = base.replace(/ \d+$/, "");
  for (let n = 2; ; n++) if (!used.has(`${stem} ${n}`)) return `${stem} ${n}`;
}

export function addObject(scene: JsonObject, parentAt: number[], object: JsonObject, index?: number): { scene: JsonObject; at: number[] } {
  const next = clone(scene);
  const list = listOf(next, parentAt);
  const o = clone(object);
  o.name = uniqueName(list, typeof o.name === "string" && o.name.length > 0 ? o.name : "Object");
  const i = index === undefined ? list.length : Math.max(0, Math.min(index, list.length));
  list.splice(i, 0, o);
  return { scene: next, at: [...parentAt, i] };
}

export function removeObject(scene: JsonObject, at: number[]): JsonObject {
  const next = clone(scene);
  const parentAt = at.slice(0, -1);
  listOf(next, parentAt).splice(at[at.length - 1], 1);
  tidy(next, parentAt);
  return next;
}

export function duplicateObject(scene: JsonObject, at: number[]): { scene: JsonObject; at: number[] } {
  const o = objectAt(scene, at);
  if (!o) return { scene, at };
  return addObject(scene, at.slice(0, -1), o, at[at.length - 1] + 1);
}

/** Moves an object among its siblings (delta -1 up, +1 down). */
export function reorder(scene: JsonObject, at: number[], delta: number): { scene: JsonObject; at: number[] } {
  const parentAt = at.slice(0, -1);
  const i = at[at.length - 1];
  const next = clone(scene);
  const list = listOf(next, parentAt);
  const j = i + delta;
  if (j < 0 || j >= list.length) return { scene, at };
  const [o] = list.splice(i, 1);
  list.splice(j, 0, o);
  return { scene: next, at: [...parentAt, j] };
}

/** Makes the object the last child of the sibling above it, keeping where it is in the world. */
export function indent(scene: JsonObject, at: number[]): { scene: JsonObject; at: number[] } {
  const i = at[at.length - 1];
  if (i === 0) return { scene, at };
  const parentAt = at.slice(0, -1);
  return reparent(scene, at, [...parentAt, i - 1]);
}

/** Moves the object out of its parent, right after it, keeping where it is in the world. */
export function outdent(scene: JsonObject, at: number[]): { scene: JsonObject; at: number[] } {
  if (at.length < 2) return { scene, at };
  const parentAt = at.slice(0, -1);
  return reparent(scene, at, parentAt.slice(0, -1), parentAt[parentAt.length - 1] + 1);
}

/** The world matrix of the object at that path: its local matrix × its parent's × ... × the root's. */
export function worldOf(scene: JsonObject, at: number[]): Matrix {
  let result = IDENTITY;
  for (let n = 1; n <= at.length; n++) {
    const o = objectAt(scene, at.slice(0, n));
    if (!o) break;
    result = multiply(localMatrix(view(o)), result);
  }
  return result;
}

/** Where an object's parent space puts a world point. */
export function toParentSpace(scene: JsonObject, at: number[], world: Vec2): Vec2 {
  const parentAt = at.slice(0, -1);
  if (parentAt.length === 0) return world;
  const inv = invert(worldOf(scene, parentAt));
  return inv ? apply(inv, world[0], world[1]) : world;
}

/** Moves an object under a new parent (index path, [] for the root) keeping its world position. */
export function reparent(scene: JsonObject, at: number[], newParentAt: number[], index?: number): { scene: JsonObject; at: number[] } {
  if (newParentAt.length >= at.length && samePath(newParentAt.slice(0, at.length), at)) return { scene, at };
  const o = objectAt(scene, at);
  if (!o) return { scene, at };
  const world = worldOf(scene, at);
  const position: Vec2 = [world[4], world[5]];
  const parentWorld = newParentAt.length === 0 ? IDENTITY : worldOf(scene, newParentAt);
  const inv = invert(parentWorld) ?? IDENTITY;
  const local = apply(inv, position[0], position[1]);
  const moved = clone(o);
  moved.position = [round(local[0]), round(local[1])];

  // Remove first, then find the new parent's path in the edited tree.
  let next = removeObject(scene, at);
  const fixed = shiftAfterRemoval(newParentAt, at);
  const list = listOf(next, fixed);
  const i = index === undefined ? list.length : Math.max(0, Math.min(shiftIndexAfterRemoval(fixed, at, index), list.length));
  list.splice(i, 0, moved);
  next = clone(next);
  return { scene: next, at: [...fixed, i] };
}

function shiftAfterRemoval(path: number[], removed: number[]): number[] {
  const parent = removed.slice(0, -1);
  const out = [...path];
  if (out.length > parent.length && samePath(out.slice(0, parent.length), parent) && out[parent.length] > removed[removed.length - 1]) out[parent.length]--;
  return out;
}

function shiftIndexAfterRemoval(newParent: number[], removed: number[], index: number): number {
  const parent = removed.slice(0, -1);
  return samePath(newParent, parent) && index > removed[removed.length - 1] ? index - 1 : index;
}

export const round = (n: number) => Math.round(n * 100) / 100;

/** Object paths of every object, for object pickers. */
export function allPaths(scene: JsonObject): { at: number[]; path: string }[] {
  return flatten(scene).map((f) => ({ at: f.at, path: objectPath(scene, f.at) }));
}

/** Writes an object's fields in spec order (unknown and x- fields last), dropping nothing. */
export function ordered(o: JsonObject): JsonObject {
  const out: JsonObject = {};
  for (const k of OBJECT_FIELDS) if (k in o) out[k] = k === "children" && Array.isArray(o.children) ? o.children.map((c) => (isObject(c) ? ordered(c) : c)) : o[k];
  for (const k of Object.keys(o)) if (!(k in out)) out[k] = o[k];
  return out;
}

// ---- Validation, as Strand Stage reads scenes (SceneDocument), collecting every problem. ----

export function validateScene(scene: Json, catalog: Catalog): SceneProblem[] {
  const problems: SceneProblem[] = [];
  const add = (path: string, message: string, extra: Partial<SceneProblem> = {}) =>
    problems.push({ path, code: "invalid-document", message, ...extra });
  if (!isObject(scene)) {
    add("", "A scene must be a JSON object");
    return problems;
  }
  if (scene.format !== SCENE_FORMAT) add("format", `expected ${SCENE_FORMAT}`);
  if (scene.name !== undefined && typeof scene.name !== "string") add("name", "expected text");
  if (scene.size !== undefined && !isVec2(scene.size)) add("size", "expected [x, y]");
  if (scene.background !== undefined && !isColor(scene.background)) add("background", 'expected a color like "#FF8800"');
  if (scene.variables !== undefined && !isObject(scene.variables)) add("variables", "expected an object");
  for (const k of Object.keys(scene))
    if (!["format", "name", "size", "background", "variables", "objects"].includes(k) && !k.startsWith("x-")) add(k, "unknown field");
  if (scene.objects !== undefined) objects(scene.objects, "objects", [], catalog, problems);
  return problems;
}

const isVec2 = (v: Json | undefined) => Array.isArray(v) && v.length === 2 && v.every((x) => typeof x === "number");

function objects(list: Json, path: string, at: number[], catalog: Catalog, problems: SceneProblem[]) {
  if (!Array.isArray(list)) {
    problems.push({ path, code: "invalid-document", message: "expected a list of objects", object: at.length ? at : undefined });
    return;
  }
  list.forEach((o, i) => {
    const here = [...at, i];
    const p = `${path}/${i}`;
    const add = (sub: string, message: string, extra: Partial<SceneProblem> = {}) =>
      problems.push({ path: sub ? `${p}/${sub}` : p, code: "invalid-document", message, object: here, ...extra });
    if (!isObject(o)) {
      add("", "expected an object");
      return;
    }
    if (typeof o.name !== "string" || o.name.length === 0 || o.name.includes("/")) add("name", "expected a name without '/'");
    for (const [k, v] of Object.entries(o)) {
      switch (k) {
        case "name":
          break;
        case "position":
        case "size":
        case "scale":
          if (!isVec2(v)) add(k, "expected [x, y]");
          break;
        case "rotation":
        case "textSize":
        case "layer":
          if (typeof v !== "number") add(k, "expected a number");
          break;
        case "shape":
          if (typeof v !== "string" || !(SHAPES as readonly string[]).includes(v)) add(k, "expected one of " + SHAPES.join(", "));
          break;
        case "collider":
          if (typeof v !== "string" || !(COLLIDERS as readonly string[]).includes(v)) add(k, "expected one of " + COLLIDERS.join(", "));
          break;
        case "sprite":
        case "text":
          if (typeof v !== "string") add(k, "expected text");
          break;
        case "color":
        case "textColor":
          if (!isColor(v)) add(k, 'expected a color like "#FF8800"');
          break;
        case "active":
        case "visible":
          if (typeof v !== "boolean") add(k, "expected true or false");
          break;
        case "tags":
          if (!Array.isArray(v) || !v.every((t) => typeof t === "string")) add(k, "expected a list of tags");
          break;
        case "locals":
        case "save":
          if (!isObject(v)) add(k, "expected an object");
          break;
        case "events":
          if (!Array.isArray(v)) add(k, "expected a list of Events");
          else v.forEach((e, j) => eventEntry(e, `${p}/events/${j}`, here, j, catalog, problems));
          break;
        case "children":
          objects(v, `${p}/children`, here, catalog, problems);
          break;
        default:
          if (!k.startsWith("x-")) add(k, "unknown field");
      }
    }
  });
}

function eventEntry(e: Json, path: string, at: number[], index: number, catalog: Catalog, problems: SceneProblem[]) {
  const add = (sub: string, message: string, code: SceneProblem["code"] = "invalid-document") =>
    problems.push({ path: sub ? `${path}/${sub}` : path, code, message, object: at, event: index });
  if (!isObject(e)) {
    add("", "expected an object");
    return;
  }
  if (e.document !== undefined && !isObject(e.document)) add("document", "expected an Event document");
  if (e.file !== undefined && typeof e.file !== "string") add("file", "expected text");
  if ((e.document === undefined) === (e.file === undefined)) add("", "give either document or file");
  if (e.references !== undefined && (!Array.isArray(e.references) || !e.references.every((r) => typeof r === "string")))
    add("references", "expected a list");
  for (const k of Object.keys(e)) if (!["document", "file", "references"].includes(k) && !k.startsWith("x-")) add(k, "unknown field");
  if (isObject(e.document)) for (const p of validateEvent(e.document, catalog)) add(p.path ? `document/${p.path}` : "document", p.message, p.code);
}
