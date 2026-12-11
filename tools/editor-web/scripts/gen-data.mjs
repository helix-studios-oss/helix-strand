// Copies what the editor bundles into src/generated/ (not committed): the node catalogs of each engine,
// the module colors and icons of the registry, the Lucide icons they use (https://lucide.dev, ISC
// license), the demo scene and the validation cases of the conformance suite (used by the tests).
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
const editor = path.resolve(here, "..");
const root = path.resolve(editor, "..", "..");
const out = path.join(editor, "src", "generated");
const read = (p) => JSON.parse(fs.readFileSync(path.join(root, p), "utf8"));
const write = (name, data) => fs.writeFileSync(path.join(out, name), JSON.stringify(data) + "\n");

fs.mkdirSync(out, { recursive: true });

const modules = fs.readdirSync(path.join(root, "modules"))
  .filter((m) => fs.existsSync(path.join(root, "modules", m, `${m}.catalog.json`)))
  .sort()
  .map((m) => `modules/${m}/${m}.catalog.json`);

const engines = [
  { id: "stage", title: "Strand Stage", note: "Scene files (MonoGame player, LÖVE later)", files: ["engines/stage/catalog/stage.catalog.json"] },
  { id: "unity", title: "Unity", note: "Strand for Unity with the official modules", files: ["engines/unity/catalog/unity.catalog.json", ...modules] },
  { id: "godot", title: "Godot", note: "Strand for Godot", files: ["engines/godot/catalog/godot.catalog.json"] },
];
const bundles = engines.map((e) => ({
  id: e.id,
  title: e.title,
  note: e.note,
  catalogs: e.files.map((f) => {
    const c = read(f);
    return { file: f, package: c.package ?? "", version: c.version ?? "", nodes: c.nodes };
  }),
}));
write("engines.json", bundles);

const registry = read("engines/unity/com.helixstudios.strand/Editor/Registry/registry.json");
const moduleInfo = Object.fromEntries(registry.modules.map((m) => [m.id, { name: m.name, color: m.color, icon: m.icon }]));
write("modules.json", moduleInfo);

// Icons the interface uses besides the catalogs' and the registry's.
const ui = [
  "zap", "play", "list-ordered", "circle-help", "plus", "trash-2", "chevron-up", "chevron-down", "chevron-right",
  "chevron-left", "copy", "braces", "triangle-alert", "x", "undo-2", "redo-2", "folder-open", "save", "file-plus",
  "file-json", "search", "square", "circle", "image", "type", "eye", "eye-off", "power", "power-off", "sigma",
  "rotate-ccw", "box", "layers", "settings", "download", "arrow-up", "arrow-down", "indent-increase",
  "indent-decrease", "message-square", "ban", "check", "circle-dot", "variable", "sparkles", "book-open",
  "clapperboard", "scan", "move-3d", "keyboard", "monitor-play", "zoom-in", "zoom-out", "maximize", "grip-vertical", "pencil", "info",
  "terminal",
];
const names = new Set(ui);
for (const b of bundles) for (const c of b.catalogs) for (const n of c.nodes) if (n.icon) names.add(n.icon);
for (const m of Object.values(moduleInfo)) if (m.icon) names.add(m.icon);
const iconDir = path.join(editor, "node_modules", "lucide-static", "icons");
const icons = {};
const missing = [];
for (const name of [...names].sort()) {
  const file = path.join(iconDir, name + ".svg");
  if (!fs.existsSync(file)) { missing.push(name); continue; }
  const svg = fs.readFileSync(file, "utf8").replace(/<!--[\s\S]*?-->/g, "");
  const inner = svg.slice(svg.indexOf(">", svg.indexOf("<svg")) + 1, svg.lastIndexOf("</svg>"));
  icons[name] = inner.split(/\s+/).join(" ").trim();
}
write("icons.json", icons);

const sample = read("engines/stage/demo/basics.scene.json");
write("sample-basics.json", sample);

const cases = [];
const caseDir = path.join(root, "conformance", "cases", "validation");
for (const f of fs.readdirSync(caseDir).sort()) cases.push(JSON.parse(fs.readFileSync(path.join(caseDir, f), "utf8")));
write("validation-cases.json", cases);

const demos = [];
for (const f of [
  "engines/unity/com.helixstudios.strand/Editor/Demos/Data/quiz.json",
  "engines/unity/com.helixstudios.strand/Editor/Demos/Data/shooter.json",
  ...fs.readdirSync(path.join(root, "modules")).flatMap((m) => {
    const d = path.join("modules", m, "unity", "Editor", "Demo", "Data");
    return fs.existsSync(path.join(root, d)) ? fs.readdirSync(path.join(root, d)).filter((x) => x.endsWith(".json")).map((x) => path.join(d, x)) : [];
  }),
]) demos.push({ file: f, ...read(f) });
write("unity-demos.json", demos);

// The favicon: the Strand mark without its metadata.
const mark = fs.readFileSync(path.join(root, "branding", "strand-mark.svg"), "utf8").replace(/<metadata>[\s\S]*?<\/metadata>/, "");
fs.mkdirSync(path.join(editor, "public"), { recursive: true });
fs.writeFileSync(path.join(editor, "public", "favicon.svg"), mark);

const pkg = JSON.parse(fs.readFileSync(path.join(editor, "package.json"), "utf8"));
write("build-info.json", { version: pkg.version });

console.log(`editor data: ${bundles.length} engines, ${Object.keys(icons).length} icons${missing.length ? ` (missing: ${missing.join(", ")})` : ""}, ${cases.length} validation cases, ${demos.length} Unity demos`);
