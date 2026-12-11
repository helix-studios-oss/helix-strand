// Opening and saving files: native dialogs and paths in the desktop app, the File System Access API
// where the browser has it (Save writes back to the same file), otherwise a file input and downloads.
import { Json, JsonObject } from "./catalog";
import { desktop } from "./host";
import { SCENE_FORMAT, ordered } from "./scene";
import { isObject } from "./summary";
import { EVENT_FORMAT } from "./validate";

export type DocKind = "scene" | "event";

export interface OpenedFile {
  kind: DocKind;
  data: JsonObject;
  name: string;
  handle?: FileSystemFileHandleLike;
  /** The file's path, in the desktop app. */
  path?: string;
}

/** Where a document lives: a browser file handle or, in the desktop app, a path. */
export interface FileTarget {
  handle?: FileSystemFileHandleLike;
  path?: string;
}

/** The part of FileSystemFileHandle the editor uses. */
export interface FileSystemFileHandleLike {
  name: string;
  getFile(): Promise<File>;
  createWritable(): Promise<{ write(data: string): Promise<void>; close(): Promise<void> }>;
}

interface PickerWindow {
  showOpenFilePicker?: (options?: unknown) => Promise<FileSystemFileHandleLike[]>;
  showSaveFilePicker?: (options?: unknown) => Promise<FileSystemFileHandleLike>;
}

const pickerTypes = [{ description: "Strand scene or Event", accept: { "application/json": [".json"] } }];

export function kindOf(data: Json): DocKind | undefined {
  if (!isObject(data)) return undefined;
  if (data.format === SCENE_FORMAT) return "scene";
  if (data.format === EVENT_FORMAT) return "event";
  return undefined;
}

export function parseDocument(text: string, name: string): OpenedFile {
  let data: Json;
  try {
    data = JSON.parse(text);
  } catch (e) {
    throw new Error(`${name} is not JSON: ${(e as Error).message}`);
  }
  const kind = kindOf(data);
  if (!kind) {
    const format = isObject(data) && typeof data.format === "string" ? data.format : "no format";
    throw new Error(`${name} is not a scene file (${SCENE_FORMAT}) or an Event document (${EVENT_FORMAT}); it has ${format}.`);
  }
  return { kind, data: data as JsonObject, name };
}

export function serialize(kind: DocKind, data: JsonObject): string {
  if (kind === "scene" && Array.isArray(data.objects)) {
    const { format, name, size, background, variables, objects, ...rest } = data;
    const out: JsonObject = { format };
    if (name !== undefined) out.name = name;
    if (size !== undefined) out.size = size;
    if (background !== undefined) out.background = background;
    if (variables !== undefined) out.variables = variables;
    out.objects = (objects as Json[]).map((o) => (isObject(o) ? ordered(o) : o));
    Object.assign(out, rest);
    return JSON.stringify(out, null, 2) + "\n";
  }
  return JSON.stringify(data, null, 2) + "\n";
}

export const canPick = () => desktop() !== undefined || typeof (window as PickerWindow).showOpenFilePicker === "function";

/** Asks for a file (in the desktop app, next to `near`). Resolves undefined when the person cancels. */
export async function openFile(near?: string): Promise<OpenedFile | undefined> {
  const host = desktop();
  if (host) {
    const f = await host.open(undefined, near);
    return f ? { ...parseDocument(f.text, f.name), path: f.path } : undefined;
  }
  const w = window as PickerWindow;
  if (w.showOpenFilePicker) {
    let handles: FileSystemFileHandleLike[];
    try {
      handles = await w.showOpenFilePicker({ types: pickerTypes, multiple: false });
    } catch (e) {
      if ((e as Error).name === "AbortError") return undefined;
      throw e;
    }
    const file = await handles[0].getFile();
    return { ...parseDocument(await file.text(), file.name), handle: handles[0] };
  }
  const file = await new Promise<File | undefined>((resolve) => {
    const input = document.createElement("input");
    input.type = "file";
    input.accept = ".json,application/json";
    input.onchange = () => resolve(input.files?.[0]);
    input.addEventListener("cancel", () => resolve(undefined));
    input.click();
  });
  return file ? parseDocument(await file.text(), file.name) : undefined;
}

/** Opens a file by path (desktop app only). */
export async function openPath(path: string): Promise<OpenedFile> {
  const host = desktop();
  if (!host) throw new Error("Opening a path needs the desktop app.");
  const f = (await host.open(path))!;
  return { ...parseDocument(f.text, f.name), path: f.path };
}

/** Writes to the file it came from, or asks where to save, or downloads. Returns where it wrote. */
export async function saveFile(text: string, name: string, target: FileTarget = {}, saveAs = false): Promise<(FileTarget & { name: string }) | undefined> {
  const host = desktop();
  if (host) {
    const saved = await host.save(text, name, saveAs ? undefined : target.path, target.path);
    return saved && { path: saved.path, name: saved.name };
  }
  const { handle } = target;
  const w = window as PickerWindow;
  if (handle && !saveAs) {
    const writable = await handle.createWritable();
    await writable.write(text);
    await writable.close();
    return { handle, name: handle.name };
  }
  if (w.showSaveFilePicker) {
    let h: FileSystemFileHandleLike;
    try {
      h = await w.showSaveFilePicker({ suggestedName: name, types: pickerTypes });
    } catch (e) {
      if ((e as Error).name === "AbortError") return undefined;
      throw e;
    }
    const writable = await h.createWritable();
    await writable.write(text);
    await writable.close();
    return { handle: h, name: h.name };
  }
  download(text, name);
  return { name };
}

export function download(text: string, name: string) {
  const url = URL.createObjectURL(new Blob([text], { type: "application/json" }));
  const a = document.createElement("a");
  a.href = url;
  a.download = name;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
