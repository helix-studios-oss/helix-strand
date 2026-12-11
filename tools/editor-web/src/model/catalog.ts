// Node catalogs (spec/catalog-v0.md): what the editor knows about each node type.

export type Kind = "trigger" | "instruction" | "condition" | "signal";
export type ParamType =
  | "any" | "number" | "integer" | "string" | "bool" | "enum" | "values" | "instructions" | "conditions"
  | "vector2" | "vector3" | "color" | "object" | "asset";

export type Json = null | boolean | number | string | Json[] | { [key: string]: Json };
export type JsonObject = { [key: string]: Json };

export interface ParamDesc {
  name: string;
  type: ParamType;
  required: boolean;
  default?: Json;
  values?: string[];
  optionLabels?: Record<string, string>;
  label?: string;
  hint?: string;
  description?: string;
}

export interface NodeDesc {
  id: string;
  kind: Kind;
  title: string;
  description?: string;
  returns?: ParamType;
  icon?: string;
  summary?: string;
  deprecated?: string;
  params: ParamDesc[];
}

export interface CatalogFile {
  file: string;
  package: string;
  version: string;
  nodes: NodeDesc[];
}

export interface EngineBundle {
  id: string;
  title: string;
  note: string;
  catalogs: CatalogFile[];
}

export const NODE_ID = /^[a-z][a-z0-9-]*(\.[a-z][a-z0-9-]*)+@[0-9]+$/;

export class Catalog {
  readonly byId = new Map<string, NodeDesc>();
  readonly nodes: NodeDesc[] = [];

  constructor(readonly engine: string, readonly title: string, files: { nodes: NodeDesc[] }[]) {
    for (const file of files) {
      for (const node of file.nodes) {
        if (this.byId.has(node.id)) continue;
        this.byId.set(node.id, node);
        this.nodes.push(node);
      }
    }
  }

  static fromBundle(bundle: EngineBundle): Catalog {
    return new Catalog(bundle.id, bundle.title, bundle.catalogs);
  }

  /** The node with that id, when it has that kind (the core's TryGet). */
  get(id: string, kind?: Kind): NodeDesc | undefined {
    const d = this.byId.get(id);
    return d && (!kind || d.kind === kind) ? d : undefined;
  }

  ofKind(kind: Kind): NodeDesc[] {
    return this.nodes.filter((n) => n.kind === kind);
  }
}

export const moduleOf = (id: string) => id.split(".")[0] ?? "";
export const categoryOf = (id: string) => id.split(".")[1] ?? "";

export function param(d: NodeDesc | undefined, name: string): ParamDesc | undefined {
  return d?.params.find((p) => p.name === name);
}

/** "moveSpeed" → "Move Speed", "max-health" → "Max Health". */
export function readable(name: string): string {
  const words = name
    .replace(/([a-z0-9])([A-Z])/g, "$1 $2")
    .split(/[\s_-]+/)
    .filter((w) => w.length > 0);
  return words.map((w) => w[0].toUpperCase() + w.slice(1)).join(" ");
}

export const paramLabel = (p: ParamDesc) => p.label ?? readable(p.name);

export const isList = (t: ParamType) => t === "instructions" || t === "conditions";

/** Whether a Signal returning `returns` fits a param of `type` (the core's ReturnsCompatible). */
export function returnsCompatible(returns: ParamType | undefined, type: ParamType): boolean {
  const r = returns ?? "any";
  if (r === "any" || type === "any") return true;
  if (type === "number" || type === "integer") return r === "number";
  if (type === "enum") return r === "string";
  return r === type;
}

/** A value of the param's type to start with: its default, or an empty value of the type. */
export function initialValue(p: ParamDesc): Json {
  if (p.default !== undefined) return structuredClone(p.default);
  switch (p.type) {
    case "number":
    case "integer":
      return 0;
    case "string":
      return "";
    case "bool":
      return false;
    case "enum":
      return p.values?.[0] ?? "";
    case "vector2":
      return [0, 0];
    case "vector3":
      return [0, 0, 0];
    case "color":
      return "#FFFFFF";
    case "instructions":
    case "conditions":
    case "values":
      return [];
    default:
      return null;
  }
}

/** A new node of that type, with the required params filled in. */
export function newNode(d: NodeDesc): JsonObject {
  const params: JsonObject = {};
  for (const p of d.params) if (p.required) params[p.name] = initialValue(p);
  const node: JsonObject = d.kind === "signal" ? { signal: d.id } : { type: d.id };
  if (Object.keys(params).length > 0) node.params = params;
  return node;
}
