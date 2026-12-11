// Strand Editor for the desktop: the web editor (tools/editor-web) in a native window, with native
// open and save dialogs, Play through a Strand Stage player, and a warning before closing with unsaved
// changes. The web code talks to this file through window.__TAURI__ (see editor-web src/model/host.ts).
#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

mod files;
mod player;

use std::ffi::OsString;
use std::path::{Path, PathBuf};
use std::sync::{Arc, Mutex};

use tauri::{AppHandle, Emitter, Manager, RunEvent, State, WebviewWindow, WindowEvent};
use tauri_plugin_dialog::{DialogExt, MessageDialogButtons, MessageDialogKind};

use files::{DesktopFile, SavedFile};
use player::{Lookup, PlayerEvent, PlayerInfo, PlayerKind, Runner, Sink};

const FILTER: &str = "Strand scene or Event";
/// The event the editor listens to for player output and exits.
const PLAYER_EVENT: &str = "strand-player";

#[derive(Default)]
struct Editor {
    /// Unsaved changes, and the document's name, for the warning on close.
    dirty: Mutex<bool>,
    name: Mutex<String>,
    /// A file given on the command line ("Open with"), handed to the editor once.
    startup: Mutex<Option<PathBuf>>,
    runner: Runner,
}

fn env_var(name: &str) -> Option<OsString> {
    std::env::var_os(name)
}

fn lookup(app: &AppHandle) -> Lookup<'static> {
    // A debug build run from a clone also finds the players built in the repository.
    let repo = if cfg!(debug_assertions) { Path::new(env!("CARGO_MANIFEST_DIR")).join("../..").canonicalize().ok() } else { None };
    Lookup { resources: app.path().resource_dir().ok(), repo, var: &env_var }
}

fn folder_of(path: Option<&str>) -> Option<PathBuf> {
    Path::new(path?).parent().filter(|d| d.is_dir()).map(Path::to_path_buf)
}

/// Opens `path`, or asks for a file (starting next to `near`). None when the person cancels.
#[tauri::command]
async fn open_document(window: WebviewWindow, path: Option<String>, near: Option<String>) -> Result<Option<DesktopFile>, String> {
    let path = match path {
        Some(p) => PathBuf::from(p),
        None => {
            let mut dialog = window.dialog().file().set_parent(&window).set_title("Open a scene file or an Event document").add_filter(FILTER, &["json"]);
            if let Some(dir) = folder_of(near.as_deref()) {
                dialog = dialog.set_directory(dir);
            }
            match dialog.blocking_pick_file() {
                Some(p) => p.into_path().map_err(|e| e.to_string())?,
                None => return Ok(None),
            }
        }
    };
    files::read(&path).map(Some)
}

/// Writes to `path`, or asks where (named `suggested_name`, next to `near`). None when the person cancels.
#[tauri::command]
async fn save_document(
    window: WebviewWindow,
    text: String,
    path: Option<String>,
    suggested_name: String,
    near: Option<String>,
) -> Result<Option<SavedFile>, String> {
    let path = match path {
        Some(p) => PathBuf::from(p),
        None => {
            let mut dialog = window.dialog().file().set_parent(&window).set_title("Save").add_filter(FILTER, &["json"]).set_file_name(suggested_name);
            if let Some(dir) = folder_of(near.as_deref()) {
                dialog = dialog.set_directory(dir);
            }
            match dialog.blocking_save_file() {
                Some(p) => files::with_json_extension(p.into_path().map_err(|e| e.to_string())?),
                None => return Ok(None),
            }
        }
    };
    files::write(&path, &text).map(Some)
}

/// The file given on the command line, once.
#[tauri::command]
fn startup_document(state: State<'_, Editor>) -> Result<Option<DesktopFile>, String> {
    match state.startup.lock().unwrap().take() {
        Some(path) => files::read(&path).map(Some),
        None => Ok(None),
    }
}

/// The window title and whether there are unsaved changes.
#[tauri::command]
fn document_state(window: WebviewWindow, state: State<'_, Editor>, title: String, name: String, dirty: bool) {
    *state.dirty.lock().unwrap() = dirty;
    *state.name.lock().unwrap() = name;
    let _ = window.set_title(&title);
}

#[tauri::command]
fn players(app: AppHandle) -> Vec<PlayerInfo> {
    player::list(&lookup(&app))
}

fn sink(app: &AppHandle) -> Sink {
    let app = app.clone();
    Arc::new(move |event: PlayerEvent| {
        let _ = app.emit(PLAYER_EVENT, event);
    })
}

/// Plays a saved scene file. Returns the run's id, which the player events carry.
#[tauri::command]
async fn play_scene(app: AppHandle, state: State<'_, Editor>, path: String, player: PlayerKind) -> Result<u64, String> {
    let launch = player::launch(player, Path::new(&path), &lookup(&app))?;
    state.runner.start(&launch, sink(&app))
}

#[tauri::command]
async fn stop_scene(app: AppHandle, state: State<'_, Editor>) -> Result<bool, String> {
    Ok(state.runner.stop(&sink(&app)))
}

fn main() {
    let startup = std::env::args_os().skip(1).map(PathBuf::from).find(|p| !p.to_string_lossy().starts_with('-') && p.is_file());
    let app = tauri::Builder::default()
        .plugin(tauri_plugin_dialog::init())
        .manage(Editor { startup: Mutex::new(startup), ..Default::default() })
        .invoke_handler(tauri::generate_handler![open_document, save_document, startup_document, document_state, players, play_scene, stop_scene])
        .on_window_event(|window, event| {
            if let WindowEvent::CloseRequested { api, .. } = event {
                let state = window.state::<Editor>();
                if !*state.dirty.lock().unwrap() {
                    return;
                }
                api.prevent_close();
                let name = state.name.lock().unwrap().clone();
                let target = window.clone();
                window
                    .dialog()
                    .message(format!(
                        "{name} has unsaved changes. Close the editor anyway?\n\nA draft is kept: it comes back the next time you open the editor."
                    ))
                    .title("Unsaved changes")
                    .kind(MessageDialogKind::Warning)
                    .buttons(MessageDialogButtons::OkCancelCustom("Close".into(), "Cancel".into()))
                    .parent(window)
                    .show(move |close| {
                        if close {
                            let _ = target.destroy();
                        }
                    });
            }
        })
        .build(tauri::generate_context!())
        .expect("could not start Strand Editor");
    app.run(|app, event| {
        if let RunEvent::Exit = event {
            // The game started with Play closes with the editor.
            let state = app.state::<Editor>();
            state.runner.stop(&sink(app));
        }
    });
}
