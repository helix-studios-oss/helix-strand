// Writes dist/strand-editor.html: the built editor in one file (scripts, styles and icon inlined), which
// opens from disk with a double click; module scripts loaded from file:// would be blocked.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const dist = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..", "dist");
let html = fs.readFileSync(path.join(dist, "index.html"), "utf8");
const read = (ref) => fs.readFileSync(path.join(dist, ref.replace(/^\.\//, "")), "utf8");

html = html.replace(/<script type="module" crossorigin src="([^"]+)"><\/script>/g, (_, src) => {
  const js = read(src).replace(/<\/script/gi, "<\\/script");
  return `<script type="module">${js}</script>`;
});
html = html.replace(/<link rel="stylesheet" crossorigin href="([^"]+)">/g, (_, href) => `<style>${read(href)}</style>`);
html = html.replace(/<link rel="icon" type="image\/svg\+xml" href="([^"]+)" \/>/, (_, href) => {
  const svg = read(href);
  return `<link rel="icon" type="image/svg+xml" href="data:image/svg+xml;base64,${Buffer.from(svg).toString("base64")}" />`;
});
if (/src="\.\/assets|href="\.\/assets/.test(html)) throw new Error("single-file: an asset was not inlined");
fs.writeFileSync(path.join(dist, "strand-editor.html"), html);
console.log(`single-file: dist/strand-editor.html (${Math.round(html.length / 1024)} KB)`);
