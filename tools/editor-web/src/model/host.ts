// The desktop app (tools/editor-desktop, Tauri) runs this same editor and exposes window.__TAURI__.
// In a browser there is no host and the editor uses the browser's file APIs.

export type PlayerId = "monogame" | "love";

export interface DesktopFile {
  path: string;
  name: string;
  text: string;
}

export interface PlayerInfo {
  id: PlayerId;
  title: string;
  available: boolean;
  /** The program Play runs, or what is missing. */
  detail: string;
}

export type PlayerEvent =
  | { type: "output"; run: number; stream: "stdout" | "stderr"; line: string }
  | { type: "exit"; run: number; code: number | null; stopped: boolean };

interface TauriGlobal {
  core: { invoke<T>(cmd: string, args?: Record<string, unknown>): Promise<T> };
  event: { listen<T>(event: string, handler: (e: { payload: T }) => void): Promise<() => void> };
}

export interface DesktopHost {
  /** Opens `path`, or asks for a file next to `near`. Undefined when cancelled. */
  open(path?: string, near?: string): Promise<DesktopFile | undefined>;
  /** Writes to `path`, or asks where. Undefined when cancelled. */
  save(text: string, suggestedName: string, path?: string, near?: string): Promise<{ path: string; name: string } | undefined>;
  /** The file the app was started with, once. */
  startup(): Promise<DesktopFile | undefined>;
  state(title: string, name: string, dirty: boolean): Promise<void>;
  players(): Promise<PlayerInfo[]>;
  play(path: string, player: PlayerId): Promise<number>;
  stop(): Promise<boolean>;
  onPlayer(handler: (e: PlayerEvent) => void): Promise<() => void>;
  /** Files dropped on the window, with their paths. */
  onDrop(handler: (paths: string[]) => void): Promise<() => void>;
}

/** Tauri rejects with the command's error string; the editor shows Error messages. */
async function call<T>(t: TauriGlobal, cmd: string, args?: Record<string, unknown>): Promise<T> {
  try {
    return await t.core.invoke<T>(cmd, args);
  } catch (e) {
    throw e instanceof Error ? e : new Error(String(e));
  }
}

let cached: DesktopHost | null | undefined;

export function desktop(): DesktopHost | undefined {
  if (cached !== undefined) return cached ?? undefined;
  const t = typeof window === "undefined" ? undefined : (window as unknown as { __TAURI__?: TauriGlobal }).__TAURI__;
  if (!t?.core?.invoke) {
    cached = null;
    return undefined;
  }
  const orUndefined = <T,>(v: T | null) => v ?? undefined;
  cached = {
    open: async (path, near) => orUndefined(await call<DesktopFile | null>(t, "open_document", { path: path ?? null, near: near ?? null })),
    save: async (text, suggestedName, path, near) => orUndefined(await call<{ path: string; name: string } | null>(t, "save_document", { text, suggestedName, path: path ?? null, near: near ?? null })),
    startup: async () => orUndefined(await call<DesktopFile | null>(t, "startup_document")),
    state: (title, name, dirty) => call<void>(t, "document_state", { title, name, dirty }),
    players: () => call<PlayerInfo[]>(t, "players"),
    play: (path, player) => call<number>(t, "play_scene", { path, player }),
    stop: () => call<boolean>(t, "stop_scene"),
    onPlayer: (handler) => t.event.listen<PlayerEvent>("strand-player", (e) => handler(e.payload)),
    onDrop: (handler) =>
      t.event.listen<{ paths?: string[] }>("tauri://drag-drop", (e) => {
        if (e.payload?.paths?.length) handler(e.payload.paths);
      }),
  };
  return cached;
}

export const isDesktop = () => desktop() !== undefined;
