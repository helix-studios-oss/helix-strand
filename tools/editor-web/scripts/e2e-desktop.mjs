// End-to-end check of the editor as the desktop app (tools/editor-desktop) runs it: a fake window.__TAURI__
// stands in for the Rust side, so this checks the editor's half of open, save, Play, Stop, player output,
// file drops and the window title. node scripts/e2e-desktop.mjs
import path from "node:path";
import fs from "node:fs";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright";
import { serve } from "./serve.mjs";

const here = path.dirname(fileURLToPath(import.meta.url));
const sample = fs.readFileSync(path.resolve(here, "..", "..", "..", "engines", "stage", "demo", "basics.scene.json"), "utf8");
const server = await serve(path.resolve(here, "..", "dist"));
const browser = await chromium.launch();
const page = await browser.newPage({ viewport: { width: 1600, height: 960 } });
const errors = [];
page.on("pageerror", (e) => errors.push(e.message));
page.on("console", (m) => m.type() === "error" && errors.push(m.text()));

// The fake host: an in-memory disk, the command calls it got, and a way to send events.
await page.addInitScript((sampleText) => {
  const disk = { "/work/basics.scene.json": sampleText };
  const listeners = {};
  const host = (window.__fakeHost = { disk, calls: [], players: [], title: "", run: 0, nextSave: "/work/new.scene.json", listeners });
  const file = (path) => ({ path, name: path.split("/").pop(), text: disk[path] });
  window.__TAURI__ = {
    core: {
      invoke: async (cmd, args = {}) => {
        host.calls.push([cmd, args]);
        switch (cmd) {
          case "startup_document":
            return file("/work/basics.scene.json");
          case "document_state":
            host.title = args.title;
            host.dirty = args.dirty;
            return null;
          case "players":
            return [
              { id: "monogame", title: "MonoGame", available: true, detail: "/opt/strand/strand-play" },
              { id: "love", title: "LÖVE", available: false, detail: "LÖVE 11.5 was not found: install it from love2d.org." },
            ];
          case "open_document":
            if (args.path && !(args.path in disk)) throw `Could not open ${args.path}: not found`;
            return args.path ? file(args.path) : null;
          case "save_document": {
            const path = args.path ?? host.nextSave;
            disk[path] = args.text;
            return { path, name: path.split("/").pop() };
          }
          case "play_scene":
            host.playing = args;
            return ++host.run;
          case "stop_scene":
            setTimeout(() => listeners["strand-player"]?.({ payload: { type: "exit", run: host.run, code: null, stopped: true } }));
            return true;
          default:
            throw `unknown command ${cmd}`;
        }
      },
    },
    event: {
      listen: async (name, handler) => {
        listeners[name] = handler;
        return () => delete listeners[name];
      },
    },
  };
}, sample);

let step = "start";
const check = async (cond, what) => {
  const until = Date.now() + 2000;
  for (;;) {
    const ok = typeof cond === "function" ? await cond() : cond;
    if (ok) return;
    if (Date.now() > until) throw new Error(`${step}: ${typeof what === "function" ? await what() : what}`);
    await new Promise((r) => setTimeout(r, 50));
  }
};
const fake = (expr) => page.evaluate(expr);
const calls = (cmd) => fake(`window.__fakeHost.calls.filter((c) => c[0] === ${JSON.stringify(cmd)}).map((c) => c[1])`);
const emit = (name, payload) => page.evaluate(([n, p]) => window.__fakeHost.listeners[n]?.({ payload: p }), [name, payload]);
const tree = (name) => page.locator(".tree-row").filter({ has: page.locator(".tree-name", { hasText: new RegExp(`^${name}$`) }) });
const toast = () => page.locator(".toast").innerText();

try {
  step = "startup file";
  await page.goto(server.url);
  await page.waitForSelector(".scene-view svg");
  await check(async () => (await page.locator(".file-name").innerText()).includes("basics.scene.json"), "the startup file is open");
  await check(async () => (await page.locator(".file-name").getAttribute("title")) === "/work/basics.scene.json", "the file name shows its path");
  await check(async () => (await fake("window.__fakeHost.title")) === "basics.scene.json · Strand Editor", "the window title follows the file");

  step = "players";
  await check(async () => (await page.locator(".player-select option").count()) === 2, "two players are listed");
  await check(async () => (await page.locator(".player-select option").nth(1).innerText()).includes("not found"), "the missing player says so");

  step = "edit marks the document dirty";
  await tree("Door").click();
  await page.keyboard.press("ArrowRight");
  await check(async () => (await fake("window.__fakeHost.dirty")) === true, "the host knows there are unsaved changes");
  await check(async () => (await fake("window.__fakeHost.title")).startsWith("• "), "the title shows unsaved changes");

  step = "Play saves first, then plays the file";
  await page.locator(".play-button").click();
  await check(async () => (await calls("play_scene")).length === 1, "play_scene was called");
  const [save] = await calls("save_document");
  await check(save?.path === "/work/basics.scene.json", "Play saved to the same file");
  await check(JSON.parse(await fake(`window.__fakeHost.disk["/work/basics.scene.json"]`)).objects.some((o) => o.name === "Door"), "the saved text is the scene");
  await check(async () => JSON.stringify((await calls("play_scene"))[0]) === JSON.stringify({ path: "/work/basics.scene.json", player: "monogame" }), "it plays the saved path with MonoGame");
  await check(async () => (await page.locator(".play-button").innerText()).includes("Stop"), "the button turns into Stop");
  await check(async () => (await fake("window.__fakeHost.dirty")) === false, "saved: no unsaved changes");

  step = "player output";
  await emit("strand-player", { type: "output", run: 1, stream: "stdout", line: "[door] Opening..." });
  await emit("strand-player", { type: "output", run: 1, stream: "stderr", line: "Strand error: something" });
  await check(async () => (await page.locator(".output-button").innerText()).includes("(2)"), "the Output button counts lines");
  await page.locator(".output-button").click();
  await check(async () => (await page.locator(".output-line").count()) === 2, "the Output panel shows the lines");
  await check(async () => (await page.locator(".output-line.err").innerText()) === "Strand error: something", "stderr lines are marked");

  step = "F5 stops";
  await page.locator(".scene-view").click({ position: { x: 5, y: 5 } });
  await page.keyboard.press("F5");
  await check(async () => (await calls("stop_scene")).length === 1, "F5 while playing stops");
  await check(async () => (await page.locator(".play-button").innerText()).includes("Play"), "the button is Play again");

  step = "a crash shows the output";
  await page.locator(".output-panel .tool[title=Close]").click();
  await page.keyboard.press("F5");
  await check(async () => (await calls("play_scene")).length === 2, "F5 plays again (nothing to save)");
  await check(async () => (await calls("save_document")).length === 1, "no second save without changes");
  await emit("strand-player", { type: "exit", run: 2, code: 3, stopped: false });
  await check(async () => (await toast()).includes("exit code 3"), "the exit code is reported");
  await check(async () => (await page.locator(".output-panel").count()) === 1, "the Output panel opens");

  step = "a missing player is explained";
  await page.locator(".player-select").selectOption("love");
  await page.locator(".play-button").click();
  await check(async () => (await toast()).includes("love2d.org"), "the reason is shown");
  await check(async () => (await calls("play_scene")).length === 2, "nothing was started");
  await page.locator(".player-select").selectOption("monogame");

  step = "new scene: Save as asks";
  await page.locator(".toolbar button", { hasText: "Scene" }).click();
  await page.locator(".toolbar button", { hasText: "Save" }).first().click();
  await check(async () => (await calls("save_document")).length === 2, "save_document was called");
  const asked = (await calls("save_document"))[1];
  await check(asked.path === null && asked.suggestedName === "scene.json" && asked.near === null, `an untitled scene asks where (${JSON.stringify(asked)})`);
  await check(async () => (await page.locator(".file-name").innerText()).includes("new.scene.json"), "the chosen name is shown");

  step = "drop a file";
  await page.evaluate(() => (window.__fakeHost.disk["/work/other.scene.json"] = window.__fakeHost.disk["/work/basics.scene.json"]));
  await emit("tauri://drag-drop", { paths: ["/work/other.scene.json"], position: { x: 10, y: 10 } });
  await check(async () => (await page.locator(".file-name").innerText()).includes("other.scene.json"), "the dropped file is open");
  await emit("tauri://drag-drop", { paths: ["/work/missing.json"], position: { x: 10, y: 10 } });
  await check(async () => (await toast()).includes("Could not open /work/missing.json"), "a failed open is reported");

  step = "Open asks next to the current file";
  await page.keyboard.press("Control+o");
  await check(async () => (await calls("open_document")).some((a) => a.path === null && a.near === "/work/other.scene.json"), "the dialog starts at the file's folder");

  await check(async () => errors.length === 0, "no page errors: " + errors.join(" | "));
  console.log("e2e desktop: all checks passed");
} catch (e) {
  await page.screenshot({ path: path.join(process.env.TMPDIR ?? "/tmp", "strand-editor-e2e-desktop-failure.png") });
  console.error(e.message);
  if (errors.length) console.error("page errors:\n" + errors.join("\n"));
  process.exitCode = 1;
} finally {
  await browser.close();
  server.close();
}
