// Screenshots of the built editor for the docs: node scripts/capture.mjs [outDir]
// Needs a build (npm run build) and Playwright with Chromium.
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright";
import { serve } from "./serve.mjs";

const here = path.dirname(fileURLToPath(import.meta.url));
const dist = path.resolve(here, "..", "dist");
const out = path.resolve(process.argv[2] ?? path.join(here, "..", "docs"));
const scale = Number(process.env.CAPTURE_SCALE ?? 1);
const server = await serve(dist);
const base = server.url;
fs.mkdirSync(out, { recursive: true });

const browser = await chromium.launch();
const page = await browser.newPage({ viewport: { width: 1600, height: 960 }, deviceScaleFactor: scale, colorScheme: "dark" });
const errors = [];
page.on("pageerror", (e) => errors.push(e.message));
page.on("console", (m) => m.type() === "error" && errors.push(m.text()));
await page.goto(base);
await page.waitForSelector(".scene-view svg");

// 1. The Basics scene with the Door selected and its Event open (Look and Collider folded).
await page.locator(".tree-row").filter({ has: page.locator(".tree-name", { hasText: /^Door$/ }) }).click();
for (const title of ["Look", "Collider and tags"]) await page.locator(".right .box-head", { hasText: title }).click();
await page.locator(".card-head", { hasText: "If" }).first().waitFor();
await page.screenshot({ path: path.join(out, "editor-scene.png") });

// 2. The node picker for an Instruction.
await page.locator(".event-panel .list-instruction > .list-actions button.add").first().click();
await page.locator(".picker input").fill("move");
await page.waitForTimeout(150);
await page.screenshot({ path: path.join(out, "editor-picker.png") });
await page.keyboard.press("Escape");

// 3. Event-file mode with a Unity document from the Night Watch demo (Behavior module), cards open.
const demo = JSON.parse(fs.readFileSync(path.resolve(here, "../../../modules/behavior/unity/Editor/Demo/Data/night-watch.json"), "utf8"));
const investigate = demo.events.find((e) => e.object === "Guard" && e.document.name === "Investigate").document;
const tmp = path.join(fs.mkdtempSync(path.join(os.tmpdir(), "strand-capture-")), "investigate.event.json");
fs.writeFileSync(tmp, JSON.stringify(investigate, null, 2));
await page.evaluate(() => delete window.showOpenFilePicker);
const [chooser] = await Promise.all([page.waitForEvent("filechooser"), page.locator(".toolbar button", { hasText: "Open" }).click()]);
await chooser.setFiles(tmp);
await page.locator(".event-layout .event-panel").waitFor();
await page.locator(".engine select").selectOption("unity");
const heads = page.locator(".event-layout .card-head");
for (const i of [1, 2]) await heads.nth(i).click();
await page.mouse.move(5, 5);
await page.locator(".toast").waitFor({ state: "detached", timeout: 8000 });
await page.screenshot({ path: path.join(out, "editor-event.png") });

await browser.close();
server.close();
if (errors.length) {
  console.error("page errors:\n" + errors.join("\n"));
  process.exit(1);
}
console.log("captured editor-scene.png, editor-picker.png, editor-event.png in " + out);
