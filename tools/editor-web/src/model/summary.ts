// Node summaries (spec/catalog-v0.md "Summary templates"): the sentence a card shows, the same way the
// C# core (SummaryTemplate) and the MCP server (Preview) render them.
import { Catalog, Json, JsonObject, NodeDesc, ParamDesc, param } from "./catalog";

export type PartStyle = "text" | "value" | "signal" | "object" | "missing" | "list";

export interface Part {
  text: string;
  /** The param this part shows; undefined for plain text. */
  param?: string;
  style: PartStyle;
}

/**
 * Renders a template: `{param}` is replaced by the param's display text, and `[ ... ]` is kept only when
 * a param inside it is not at its default. Brackets do not nest; doubled characters are literal.
 * Throws on a malformed template.
 */
export function renderTemplate<T extends { text: string; param?: string }>(
  template: string,
  display: (name: string) => T,
  isDefault: (name: string) => boolean,
  text: (s: string) => T,
): T[] {
  const parts: T[] = [];
  let buffer = "";
  let optional: T[] | null = null;
  let optionalShown = false;
  let optionalStart = 0;
  const flush = (into: T[]) => {
    if (buffer.length === 0) return;
    into.push(text(buffer));
    buffer = "";
  };
  for (let i = 0; i < template.length; i++) {
    const c = template[i];
    const doubled = i + 1 < template.length && template[i + 1] === c;
    if ((c === "{" || c === "}" || c === "[" || c === "]") && doubled) {
      buffer += c;
      i++;
      continue;
    }
    const target = optional ?? parts;
    if (c === "{") {
      const end = template.indexOf("}", i + 1);
      if (end < 0) throw new Error(`Unclosed '{' at ${i} in "${template}"`);
      const name = template.substring(i + 1, end);
      flush(target);
      target.push(display(name));
      if (optional && !isDefault(name)) optionalShown = true;
      i = end;
    } else if (c === "[") {
      if (optional) throw new Error(`Nested '[' at ${i} in "${template}"`);
      flush(parts);
      optional = [];
      optionalShown = false;
      optionalStart = i;
    } else if (c === "]") {
      if (!optional) throw new Error(`Unopened ']' at ${i} in "${template}"`);
      flush(optional);
      if (optionalShown) parts.push(...optional);
      optional = null;
    } else buffer += c;
  }
  if (optional) throw new Error(`Unclosed '[' at ${optionalStart} in "${template}"`);
  flush(parts);
  return parts;
}

/** The names of the params a template mentions, in order. */
export function templateParams(template: string): string[] {
  const names: string[] = [];
  renderTemplate(template, (name) => { names.push(name); return { text: name }; }, () => true, (s) => ({ text: s }));
  return names;
}

export interface DisplayContext {
  catalog: Catalog;
  /** What "#i" stands for (an Event's references), when known. */
  reference?: (index: number) => string | undefined;
}

export const isObject = (v: Json | undefined): v is JsonObject => typeof v === "object" && v !== null && !Array.isArray(v);

export const nodeType = (node: JsonObject): string =>
  typeof node.type === "string" ? node.type : typeof node.signal === "string" ? node.signal : "(no type)";

const deepEqual = (a: Json | undefined, b: Json | undefined): boolean => JSON.stringify(a) === JSON.stringify(b);

export function formatNumber(n: number): string {
  if (!Number.isFinite(n)) return String(n);
  const r = Math.round(n * 10000) / 10000;
  return String(Object.is(r, -0) ? 0 : r);
}

function referenceName(text: string): string {
  const trimmed = text.replace(/\/+$/, "");
  const slash = trimmed.lastIndexOf("/");
  return slash >= 0 ? trimmed.slice(slash + 1) : trimmed;
}

/** The parts of a node's sentence: prefix, summary (or title) with its values, and note. */
export function sentenceParts(node: Json | undefined, ctx: DisplayContext): Part[] {
  if (!isObject(node)) return [{ text: "(not a node)", style: "missing" }];
  const type = nodeType(node);
  const prefix: Part[] = [];
  if (node.enabled === false) prefix.push({ text: "[off] ", style: "text" });
  if (node.negate === true) prefix.push({ text: "not ", style: "text" });
  const d = ctx.catalog.byId.get(type);
  if (!d) return [...prefix, { text: `${type} (not in the ${ctx.catalog.engine} catalog)`, style: "missing" }];
  const values = isObject(node.params) ? node.params : undefined;
  const has = (p: string) => values !== undefined && Object.prototype.hasOwnProperty.call(values, p);
  const template = d.summary ?? d.title ?? type;
  let body: Part[];
  try {
    body = renderTemplate<Part>(
      template,
      (p) => displayPart(param(d, p), values?.[p], has(p), ctx, p),
      (p) => !has(p) || isDefault(param(d, p), values![p]),
      (s) => ({ text: s, style: "text" }),
    );
  } catch {
    body = [{ text: d.title ?? type, style: "text" }];
  }
  return [...prefix, ...body];
}

export function sentence(node: Json | undefined, ctx: DisplayContext): string {
  const text = sentenceParts(node, ctx).map((p) => p.text).join("");
  const note = isObject(node) && typeof node.note === "string" && node.note.length > 0 ? `  // ${node.note}` : "";
  return text + note;
}

export function isDefault(p: ParamDesc | undefined, value: Json | undefined): boolean {
  return p !== undefined && p.default !== undefined && deepEqual(p.default, value);
}

function displayPart(p: ParamDesc | undefined, value: Json | undefined, present: boolean, ctx: DisplayContext, name: string): Part {
  const type = p?.type ?? "any";
  if (!present) value = p?.default;
  if (type === "conditions") {
    const list = Array.isArray(value) ? value : [];
    return { text: list.length === 0 ? "always" : list.map((c) => sentence(c, ctx)).join(" and "), param: name, style: "list" };
  }
  if (type === "instructions") return { text: "…", param: name, style: "list" };
  if (isObject(value) && (typeof value.signal === "string" || typeof value.type === "string"))
    return { text: "(" + sentence(value, ctx) + ")", param: name, style: "signal" };
  if (type === "object" || (isObject(value) && typeof value.object === "string"))
    return { text: display(p, value, true, ctx), param: name, style: "object" };
  return { text: display(p, value, true, ctx), param: name, style: "value" };
}

/** The display text of a param value (the MCP server's Preview.Display, with references resolved). */
export function display(p: ParamDesc | undefined, value: Json | undefined, present: boolean, ctx: DisplayContext): string {
  const type = p?.type ?? "any";
  if (!present) value = p?.default;
  if (type === "conditions") {
    const list = Array.isArray(value) ? value : [];
    return list.length === 0 ? "always" : list.map((c) => sentence(c, ctx)).join(" and ");
  }
  if (type === "instructions") return "…";
  if (value === null || value === undefined) return type === "object" ? "Self" : type === "asset" ? "(none)" : "(empty)";
  if (isObject(value)) {
    if (typeof value.signal === "string" || typeof value.type === "string") return "(" + sentence(value, ctx) + ")";
    if (typeof value.object === "string") {
      const o = value.object;
      if (o === "target") return "Target";
      if (o === "" || o === "self") return "Self";
      if (o.startsWith("#")) {
        const r = ctx.reference?.(Number(o.slice(1)));
        return r ? referenceName(r) : "object " + o;
      }
      return referenceName(o);
    }
    if (typeof value.asset === "string") {
      const a = value.asset;
      if (a.startsWith("#")) {
        const r = ctx.reference?.(Number(a.slice(1)));
        return r ? referenceName(r) : "asset " + a;
      }
      return referenceName(a);
    }
    return JSON.stringify(value);
  }
  if (Array.isArray(value)) {
    if (value.every((x) => typeof x === "number")) return "(" + (value as number[]).map(formatNumber).join(", ") + ")";
    return "[" + value.map((x) => display(undefined, x, true, ctx)).join(", ") + "]";
  }
  if (typeof value === "boolean") return value ? "true" : "false";
  if (typeof value === "number") return formatNumber(value);
  if (typeof value === "string") {
    if (type === "enum" && p?.optionLabels?.[value] !== undefined) return p.optionLabels[value];
    return value.length === 0 ? '""' : value;
  }
  return JSON.stringify(value);
}

/** The title shown for a node type in pickers and errors. */
export const nodeTitle = (d: NodeDesc | undefined, id: string) => d?.title ?? id;
