// Colors of node kinds and modules: the same as the Unity and Godot editors.
import { Kind, NodeDesc, categoryOf, moduleOf } from "../model/catalog";
import modules from "../generated/modules.json";

export const KIND_COLORS: Record<Kind, string> = {
  trigger: "#F5B040",
  instruction: "#A78BFA",
  condition: "#4ADE80",
  signal: "#60A5FA",
};

export const KIND_NAMES: Record<Kind, string> = {
  trigger: "Trigger",
  instruction: "Instruction",
  condition: "Condition",
  signal: "Signal",
};

const CORE_CATEGORY: Record<string, string> = {
  lifecycle: "#F5B040", event: "#F5B040", control: "#A78BFA", variables: "#60A5FA", debug: "#94A3B8",
  logic: "#4ADE80", compare: "#4ADE80", math: "#38BDF8", text: "#38BDF8", args: "#38BDF8", time: "#38BDF8",
};

const ENGINE_MODULES: Record<string, { name: string; color: string; icon: string }> = {
  core: { name: "Core", color: "#A78BFA", icon: "sparkles" },
  stage: { name: "Stage", color: "#C4B5FD", icon: "clapperboard" },
  unity: { name: "Unity", color: "#CBD5E1", icon: "box" },
  godot: { name: "Godot", color: "#478CBF", icon: "box" },
};

const PALETTE = ["#F472B6", "#22D3EE", "#FB923C", "#4ADE80", "#FACC15", "#818CF8", "#2DD4BF"];

function hashColor(s: string): string {
  let h = 0;
  for (const c of s) h = (h * 31 + c.charCodeAt(0)) | 0;
  return PALETTE[Math.abs(h) % PALETTE.length];
}

export function moduleInfo(id: string): { name: string; color: string; icon: string } {
  const m = ENGINE_MODULES[id] ?? (modules as Record<string, { name: string; color: string; icon: string }>)[id];
  return m ?? { name: id[0]?.toUpperCase() + id.slice(1), color: hashColor(id), icon: "box" };
}

export function nodeColor(d: NodeDesc | undefined, id: string): string {
  const m = moduleOf(d?.id ?? id);
  if (m === "core") return CORE_CATEGORY[categoryOf(d?.id ?? id)] ?? "#A78BFA";
  return moduleInfo(m).color;
}

/** Modules in picker order: core, the engine's own module, then by name. */
export function moduleOrder(a: string, b: string, engine: string): number {
  const rank = (m: string) => (m === "core" ? 0 : m === engine ? 1 : 2);
  return rank(a) - rank(b) || a.localeCompare(b);
}
