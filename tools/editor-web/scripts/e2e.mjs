// End-to-end check of the built editor in Chromium: select, drag, undo, add nodes with the picker,
// edit a param, break and fix a document, Event-file mode, download. node scripts/e2e.mjs
import path from "node:path";
import fs from "node:fs";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright";
import { serve } from "./serve.mjs";

const here = path.dirname(fileURLToPath(import.meta.url));
const server = await serve(path.resolve(here, "..", "dist"));
const browser = await chromium.launch();
const page = await browser.newPage({ viewport: { width: 1600, height: 960 }, acceptDownloads: true });
const errors = [];
page.on("pageerror", (e) => errors.push(e.message));
page.on("console", (m) => m.type() === "error" && errors.push(m.text()));
let step = "start";
/** Polls a condition for up to two seconds: renders happen after the input event. */
const check = async (cond, what) => {
  const until = Date.now() + 2000;
  for (;;) {
    const ok = typeof cond === "function" ? await cond() : cond;
    if (ok) return;
    if (Date.now() > until) throw new Error(`${step}: ${typeof what === "function" ? await what() : what}`);
    await new Promise((r) => setTimeout(r, 50));
  }
};
const status = () => page.locator(".problems-button").innerText();
const tree = (name) => page.locator(".tree-row").filter({ has: page.locator(".tree-name", { hasText: new RegExp(`^${name}$`) }) });
const posX = () => page.locator(".right .section-box").first().locator("input").first().inputValue();

try {
  step = "load";
  await page.goto(server.url);
  await page.waitForSelector(".scene-view svg");
  await check(async () => (await status()).includes("Valid"), "the sample scene is valid");
  await check(async () => (await page.locator(".tree-row").count()) === 23, "22 objects and the scene row");

  step = "select";
  await tree("Door").click();
  await check(async () => (await page.locator(".name-input").inputValue()) === "Door", "the inspector shows the Door");
  await check(async () => (await posX()) === "480", "Door x is 480");

  step = "drag";
  const box = await page.locator(".selection polygon").boundingBox();
  await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
  await page.mouse.down();
  await page.mouse.move(box.x + box.width / 2 + 30, box.y + box.height / 2, { steps: 5 });
  await page.mouse.move(box.x + box.width / 2 + 60, box.y + box.height / 2, { steps: 5 });
  await page.mouse.up();
  await check(async () => (await posX()) !== "480", "the drag moved the Door");
  const moved = Number(await posX());
  await check(async () => moved > 520 && moved < 560, async () => `Door moved right (x = ${moved})`);
  await check(async () => (await page.locator(".file-name .dirty").count()) === 1, "unsaved changes are marked");

  step = "undo";
  await page.locator(".scene-view").click({ position: { x: 5, y: 5 } });
  await tree("Door").click();
  await page.keyboard.press("Control+z");
  await check(async () => (await posX()) === "480", "undo puts the Door back");
  await page.keyboard.press("Control+Shift+z");
  await check(async () => Number(await posX()) === moved, async () => `redo moves it again (x = ${await posX()}, wanted ${moved})`);
  await page.keyboard.press("Control+z");

  step = "add a trigger with the picker";
  const panel = page.locator(".right .event-panel").first();
  await panel.locator(".list-trigger > .list-actions button.add").click();
  await page.locator(".picker input").fill("on click");
  await page.keyboard.press("Enter");
  await panel.locator(".card-head", { hasText: "On click" }).waitFor();
  await check(async () => (await status()).includes("Valid"), "still valid after adding On click");

  step = "add and edit an instruction";
  await panel.locator(".event-body > .section.do > .node-list > .list-actions button.add").click();
  await page.locator(".picker input").fill("wait seconds");
  await page.keyboard.press("Enter");
  const wait = panel.locator(".event-body > .section.do > .node-list > .card").last();
  await wait.locator(".card-body .row", { hasText: "Seconds" }).locator("input").fill("3");
  await check(async () => (await wait.locator(".card-head .sentence").innerText()) === "Wait 3 seconds", "the sentence follows the param");

  step = "use a Signal";
  await wait.locator(".card-body .row", { hasText: "Seconds" }).locator("button.fx").click();
  await page.locator(".picker input").fill("random number");
  await page.keyboard.press("Enter");
  const waitSentence = () => wait.locator(".card-head .sentence").innerText();
  await check(async () => (await waitSentence()).startsWith("Wait (") && (await status()).includes("Valid"), async () => `the Signal shows in the sentence (${await waitSentence()})`);

  step = "break it in the JSON tab";
  await panel.locator(".tabs button", { hasText: "JSON" }).click();
  const json = panel.locator(".json-tab textarea");
  const doc = JSON.parse(await json.inputValue());
  doc.triggers[0].params.bogus = 1;
  await json.fill(JSON.stringify(doc, null, 2));
  await panel.locator(".json-actions button", { hasText: "Apply" }).click();
  await check(async () => (await status()).includes("1 problem"), "an unknown param is one problem");
  await page.locator(".problems-button").click();
  await check(async () => (await page.locator(".problem-row code").first().innerText()).endsWith("triggers/0/bogus"), "the problem has the full path");
  await page.locator(".problems-panel .tool").click();
  await page.locator(".scene-view").click({ position: { x: 5, y: 5 } });
  await page.keyboard.press("Control+z");
  await check(async () => (await status()).includes("Valid"), "undo fixes it");

  step = "add and delete objects";
  await page.locator(".hierarchy .panel-tools .tool").first().click();
  await check(async () => (await page.locator(".name-input").inputValue()) === "Box", "a new Box is selected");
  await page.keyboard.press("Control+d");
  await check(async () => (await page.locator(".name-input").inputValue()) === "Box 2", "Ctrl+D duplicates");
  await page.keyboard.press("Delete");
  await check(async () => (await tree("Box 2").count()) === 0, "Del deletes");

  step = "Event-file mode";
  await page.locator(".toolbar button", { hasText: "Event" }).click();
  await page.locator(".engine select").selectOption("unity");
  await check(async () => (await page.locator(".status").innerText()).includes("Unity:"), "the Unity catalog is in use");
  await page.locator(".list-trigger > .list-actions button.add").click();
  await page.locator(".picker input").fill("quest");
  await check(async () => (await page.locator(".pick").count()) > 0, "module Triggers are in the Unity picker");
  await page.keyboard.press("Enter");
  await check(async () => (await status()).includes("Valid"), "a new Quest Trigger is valid");

  step = "download";
  await page.evaluate(() => {
    delete window.showSaveFilePicker;
    delete window.showOpenFilePicker;
  });
  const [download] = await Promise.all([page.waitForEvent("download"), page.locator(".toolbar button", { hasText: "Save as" }).click()]);
  const file = await download.path();
  const saved = JSON.parse(fs.readFileSync(file, "utf8"));
  await check(async () => saved.format === "strand.event/0" && saved.triggers.length === 1 && saved.triggers[0].type.startsWith("quest."), "the download is the Event");

  step = "reload keeps a draft";
  await page.reload();
  await page.waitForSelector(".event-panel");
  await check(async () => (await page.locator(".card-head").count()) === 1, "the draft came back after a reload");

  await check(async () => errors.length === 0, "no page errors: " + errors.join(" | "));
  console.log("e2e: all checks passed");
} catch (e) {
  await page.screenshot({ path: path.join(process.env.TMPDIR ?? "/tmp", "strand-editor-e2e-failure.png") });
  console.error(e.message);
  if (errors.length) console.error("page errors:\n" + errors.join("\n"));
  process.exitCode = 1;
} finally {
  await browser.close();
  server.close();
}
