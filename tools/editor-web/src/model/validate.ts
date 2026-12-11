// Validation of Event documents against a catalog (spec/format-v0.md §6), with the same paths and codes
// as the C# core's Validator, plus the structure the event schema asks for.
import { Catalog, Json, JsonObject, Kind, NODE_ID, ParamDesc, ParamType } from "./catalog";
import { isObject } from "./summary";

export type ProblemCode = "invalid-format" | "unknown-node" | "unknown-parameter" | "missing-parameter" | "invalid-value" | "invalid-document";

export interface Problem {
  /** Slash-separated path, relative to the document: "instructions/0/then/1/seconds". */
  path: string;
  code: ProblemCode;
  message: string;
}

export const EVENT_FORMAT = "strand.event/0";
const POLICIES = ["ignore", "restart", "queue", "parallel"];

export function isColor(text: unknown): text is string {
  return typeof text === "string" && /^#([0-9a-fA-F]{6}|[0-9a-fA-F]{8})$/.test(text);
}

function isReference(v: Json, kind?: "object" | "asset"): boolean {
  if (!isObject(v)) return false;
  const keys = Object.keys(v);
  if (keys.length !== 1) return false;
  const key = keys[0];
  return (key === "object" || key === "asset") && typeof v[key] === "string" && (!kind || key === kind);
}

/** Validates an Event document. Problems found by the core come first, in its order. */
export function validateEvent(doc: Json, catalog: Catalog): Problem[] {
  const problems: Problem[] = [];
  const add = (path: string, code: ProblemCode, message: string) => problems.push({ path, code, message });
  if (!isObject(doc)) {
    add("", "invalid-document", "An Event document must be a JSON object");
    return problems;
  }

  if (doc.format !== EVENT_FORMAT) add("format", "invalid-format", "expected " + EVENT_FORMAT);
  const reentry = doc.reentry;
  if (reentry !== undefined && reentry !== null) {
    const policy = isObject(reentry) ? reentry.policy : undefined;
    if (typeof policy !== "string" || !POLICIES.includes(policy)) add("reentry/policy", "invalid-value", "expected ignore, restart, queue or parallel");
    const limit = isObject(reentry) ? reentry.limit : undefined;
    if (limit !== undefined && limit !== null && !(typeof limit === "number" && limit >= 1 && limit <= 2147483647 && Math.floor(limit) === limit))
      add("reentry/limit", "invalid-value", "expected an integer of at least 1");
  }

  const nodeList = (list: Json | undefined, kind: Kind, path: string) => {
    const items = Array.isArray(list) ? list : [];
    items.forEach((node, i) => {
      const p = `${path}/${i}`;
      const type = isObject(node) && typeof node.type === "string" ? node.type : "";
      const d = catalog.get(type, kind);
      if (!d) {
        add(p, "unknown-node", `unknown ${kind} ${type}`);
        return;
      }
      nodeParams(d.params, isObject(node) && isObject(node.params) ? node.params : {}, p);
    });
  };

  const nodeParams = (defs: ParamDesc[], raw: JsonObject, path: string) => {
    for (const [key, value] of Object.entries(raw)) {
      if (key.startsWith("x-")) continue;
      const p = `${path}/${key}`;
      const def = defs.find((d) => d.name === key);
      if (!def) {
        add(p, "unknown-parameter", "unknown parameter " + key);
        continue;
      }
      if (def.type === "instructions" || def.type === "conditions") {
        if (!Array.isArray(value)) {
          add(p, "invalid-value", "expected a list of nodes");
          continue;
        }
        nodeList(value, def.type === "instructions" ? "instruction" : "condition", p);
      } else paramValue(value, def.type, def, p);
    }
    for (const def of defs) if (def.required && !Object.prototype.hasOwnProperty.call(raw, def.name)) add(`${path}/${def.name}`, "missing-parameter", "missing parameter " + def.name);
  };

  const invalid = (path: string, type: ParamType) => {
    add(path, "invalid-value", "expected " + type);
    return false;
  };

  const paramValue = (v: Json, type: ParamType, def: ParamDesc | undefined, path: string): boolean => {
    const signalId = isObject(v) && typeof v.signal === "string" ? v.signal : undefined;
    if (signalId !== undefined) {
      const sd = catalog.get(signalId, "signal");
      if (!sd) {
        add(path, "unknown-node", "unknown signal " + signalId);
        return false;
      }
      if (!compatible(sd.returns, type)) add(path, "invalid-value", `${signalId} returns ${sd.returns ?? "any"}, expected ${type}`);
      const raw = isObject(v) && isObject(v.params) ? v.params : {};
      nodeParams(sd.params, raw, path);
      return true;
    }
    switch (type) {
      case "any":
        if (Array.isArray(v)) {
          if (!v.every((x) => typeof x === "number")) {
            add(path, "invalid-value", "expected a vector literal");
            return false;
          }
        } else if (isObject(v) && !isReference(v)) {
          add(path, "invalid-value", "expected a value");
          return false;
        }
        return true;
      case "values": {
        if (!Array.isArray(v)) {
          add(path, "invalid-value", "expected a list of values");
          return false;
        }
        let ok = true;
        v.forEach((item, i) => { if (!paramValue(item, "any", undefined, `${path}/${i}`)) ok = false; });
        return ok;
      }
      case "enum":
        if (typeof v !== "string" || !def?.values?.includes(v)) {
          add(path, "invalid-value", "expected one of " + (def?.values ?? []).join(", "));
          return false;
        }
        return true;
      case "number":
      case "integer":
        return typeof v === "number" || invalid(path, type);
      case "string":
        return typeof v === "string" || invalid(path, type);
      case "bool":
        return typeof v === "boolean" || invalid(path, type);
      case "vector2":
      case "vector3": {
        const size = type === "vector2" ? 2 : 3;
        return (Array.isArray(v) && v.length === size && v.every((x) => typeof x === "number")) || invalid(path, type);
      }
      case "color":
        return isColor(v) || invalid(path, type);
      case "object":
      case "asset":
        return v === null || isReference(v, type) || invalid(path, type);
      default:
        return invalid(path, type);
    }
  };

  nodeList(doc.triggers, "trigger", "triggers");
  nodeList(doc.instructions, "instruction", "instructions");

  // What the event schema asks for and the core reads leniently.
  if (typeof doc.id !== "string" || doc.id.length === 0) add("id", "invalid-document", "expected a non-empty id");
  for (const key of ["triggers", "instructions"]) if (!Array.isArray(doc[key])) add(key, "invalid-document", "expected a list of nodes");
  for (const key of ["name", "note"]) if (doc[key] !== undefined && typeof doc[key] !== "string") add(key, "invalid-document", "expected text");
  if (doc.enabled !== undefined && typeof doc.enabled !== "boolean") add("enabled", "invalid-document", "expected true or false");
  structure(doc.triggers, "triggers", add);
  structure(doc.instructions, "instructions", add);
  return problems;
}

function compatible(returns: ParamType | undefined, type: ParamType) {
  const r = returns ?? "any";
  if (r === "any" || type === "any") return true;
  if (type === "number" || type === "integer") return r === "number";
  if (type === "enum") return r === "string";
  return r === type;
}

/** Node fields the schema types: type id, key, flags and note. */
function structure(list: Json | undefined, path: string, add: (path: string, code: ProblemCode, message: string) => void) {
  if (!Array.isArray(list)) return;
  list.forEach((node, i) => {
    const p = `${path}/${i}`;
    if (!isObject(node)) {
      add(p, "invalid-document", "expected a node object");
      return;
    }
    if (typeof node.type === "string" && node.type.length > 0 && !NODE_ID.test(node.type)) add(`${p}/type`, "invalid-document", "expected a node id like module.category.name@1");
    for (const flag of ["enabled", "breakpoint", "negate"]) if (node[flag] !== undefined && typeof node[flag] !== "boolean") add(`${p}/${flag}`, "invalid-document", "expected true or false");
    if (node.note !== undefined && typeof node.note !== "string") add(`${p}/note`, "invalid-document", "expected text");
    if (node.params !== undefined && !isObject(node.params)) add(`${p}/params`, "invalid-document", "expected an object");
    if (isObject(node.params))
      for (const [key, value] of Object.entries(node.params))
        if (Array.isArray(value) && value.some((x) => isObject(x) && typeof x.type === "string")) structure(value, `${p}/${key}`, add);
  });
}
