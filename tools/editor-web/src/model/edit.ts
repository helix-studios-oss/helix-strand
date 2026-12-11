// Immutable edits of JSON documents by path.
import { Json, JsonObject } from "./catalog";

export type Path = (string | number)[];

export function getIn(root: Json | undefined, path: Path): Json | undefined {
  let v: Json | undefined = root;
  for (const k of path) {
    if (v === null || typeof v !== "object") return undefined;
    v = Array.isArray(v) ? (typeof k === "number" ? v[k] : undefined) : (v as JsonObject)[String(k)];
  }
  return v;
}

/** A copy of root with the value at path set (undefined removes it). Missing containers are created. */
export function setIn(root: Json | undefined, path: Path, value: Json | undefined): Json {
  if (path.length === 0) return value === undefined ? null : value;
  const [k, ...rest] = path;
  if (typeof k === "number") {
    const list = Array.isArray(root) ? [...root] : [];
    const child = setIn(list[k], rest, value);
    if (value === undefined && rest.length === 0) list.splice(k, 1);
    else list[k] = child;
    return list;
  }
  const obj: JsonObject = root !== null && typeof root === "object" && !Array.isArray(root) ? { ...(root as JsonObject) } : {};
  if (value === undefined && rest.length === 0) delete obj[k];
  else obj[k] = setIn(obj[k], rest, value);
  return obj;
}

export function updateIn(root: Json, path: Path, change: (old: Json | undefined) => Json | undefined): Json {
  return setIn(root, path, change(getIn(root, path)));
}

/** Removes a params object that became empty. */
export function tidyParams(node: JsonObject): JsonObject {
  if (node.params !== undefined && node.params !== null && typeof node.params === "object" && !Array.isArray(node.params) && Object.keys(node.params).length === 0) {
    const { params: _drop, ...rest } = node;
    return rest;
  }
  return node;
}

/** The problem path of a node path: the same segments without "params". */
export const problemPath = (path: Path) => path.filter((k) => k !== "params").join("/");

export function slug(text: string): string {
  const s = text.toLowerCase().normalize("NFKD").replace(/[̀-ͯ]/g, "").replace(/[^a-z0-9]+/g, "-").replace(/^-+|-+$/g, "");
  return s.length > 0 ? s : "event";
}

export function newEventId(name: string, taken: Set<string> = new Set()): string {
  const base = slug(name);
  for (;;) {
    const id = `${base}-${Math.random().toString(36).slice(2, 6)}`;
    if (!taken.has(id)) return id;
  }
}
