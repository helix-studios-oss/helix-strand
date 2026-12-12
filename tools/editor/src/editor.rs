//! The editor's state without its window: the document and its undo history, the file it lives in,
//! the selection, the problems, and Play. The UI reads and changes it; tests drive it directly.

use crate::files;
use crate::player::{self, Lookup, PlayerEvent, PlayerInfo, PlayerKind, Runner, Sink};
use serde_json::json;
use std::collections::HashSet;
use std::ffi::OsString;
use std::path::{Path, PathBuf};
use std::sync::{Arc, Mutex};
use std::time::{Duration, Instant};
use strand_model::edit::new_event_id;
use strand_model::history::History;
use strand_model::io::{parse_document, serialize, DocKind};
use strand_model::scene::{object_at, validate_scene, SceneProblem};
use strand_model::validate::{validate_event, EVENT_FORMAT};
use strand_model::{bundled, Catalog, Json, JsonObject};

#[derive(Debug, Clone, PartialEq)]
pub struct Doc {
    pub kind: DocKind,
    pub data: JsonObject,
}

#[derive(Debug, Clone, Default)]
pub struct FileState {
    pub name: String,
    /// Where it was opened from or saved to.
    pub path: Option<PathBuf>,
    /// The document as last saved or opened, to show unsaved changes.
    pub saved: Option<JsonObject>,
}

#[derive(Debug, Clone)]
pub struct Toast {
    pub text: String,
    pub error: bool,
    pub until: Instant,
}

pub const MAX_OUTPUT: usize = 500;

pub fn new_scene() -> JsonObject {
    let v = json!({
        "format": "strand.scene/0",
        "name": "New scene",
        "size": [960, 540],
        "background": "#1F1F24",
        "objects": [{ "name": "Player", "position": [480, 270], "size": [64, 64], "color": "#A78BFA", "tags": ["player"], "collider": "area" }]
    });
    v.as_object().unwrap().clone()
}

pub fn new_event() -> JsonObject {
    let v = json!({ "format": EVENT_FORMAT, "id": new_event_id("new event", &HashSet::new()), "name": "New Event", "triggers": [], "instructions": [] });
    v.as_object().unwrap().clone()
}

fn env_var(name: &str) -> Option<OsString> {
    std::env::var_os(name)
}

/// Where Play looks for players: next to the program (players/monogame, players/love), and in a debug
/// build, the repository's own builds.
fn lookup() -> Lookup<'static> {
    let resources = std::env::current_exe().ok().and_then(|p| p.parent().map(Path::to_path_buf));
    let repo = if cfg!(debug_assertions) { Path::new(env!("CARGO_MANIFEST_DIR")).join("../..").canonicalize().ok() } else { None };
    Lookup { resources, repo, var: &env_var }
}

pub struct Editor {
    pub hist: History<Doc>,
    pub file: FileState,
    /// The engine whose catalog an Event document uses (scenes always use "stage").
    pub engine: String,
    pub catalogs: Vec<Catalog>,
    pub selected: Option<Vec<usize>>,
    pub toast: Option<Toast>,
    /// Event panels' shared state: the open type picker, the copied node, cards to open.
    pub shared: crate::ui::events::Shared,
    problems: Option<(Doc, String, Vec<SceneProblem>)>,
    clock: Instant,
    // Play.
    pub players: Vec<PlayerInfo>,
    pub player: PlayerKind,
    pub playing: Option<u64>,
    pub output: Vec<(&'static str, String)>,
    pub show_output: bool,
    runner: Runner,
    events: Arc<Mutex<Vec<PlayerEvent>>>,
    wake: Arc<dyn Fn() + Send + Sync>,
}

impl Editor {
    pub fn new() -> Self {
        let sample = bundled::sample_scene();
        Editor {
            hist: History::new(Doc { kind: DocKind::Scene, data: sample.clone() }),
            file: FileState { name: "basics.scene.json".into(), path: None, saved: Some(sample) },
            engine: "stage".into(),
            catalogs: bundled::catalogs(),
            selected: None,
            toast: None,
            shared: Default::default(),
            problems: None,
            clock: Instant::now(),
            players: player::list(&lookup()),
            player: PlayerKind::Monogame,
            playing: None,
            output: vec![],
            show_output: false,
            runner: Runner::default(),
            events: Arc::default(),
            wake: Arc::new(|| {}),
        }
    }

    /// Called from the player's threads when it prints or ends, so the window repaints.
    pub fn set_wake(&mut self, wake: impl Fn() + Send + Sync + 'static) {
        self.wake = Arc::new(wake);
    }

    pub fn doc(&self) -> &Doc {
        &self.hist.present
    }

    pub fn scene(&self) -> Option<&JsonObject> {
        (self.doc().kind == DocKind::Scene).then_some(&self.doc().data)
    }

    pub fn dirty(&self) -> bool {
        self.file.saved.as_ref() != Some(&self.doc().data)
    }

    pub fn title(&self) -> String {
        format!("{}{} · Strand Editor", if self.dirty() { "• " } else { "" }, self.file.name)
    }

    /// The catalog the document is checked against: Strand Stage for scenes, the chosen engine for Events.
    pub fn catalog(&self) -> &Catalog {
        let id = if self.doc().kind == DocKind::Scene { "stage" } else { self.engine.as_str() };
        self.catalogs.iter().find(|c| c.engine == id).unwrap_or(&self.catalogs[0])
    }

    pub fn problems(&mut self) -> &[SceneProblem] {
        let fresh = matches!(&self.problems, Some((d, e, _)) if d == self.doc() && *e == self.catalog().engine);
        if !fresh {
            let doc = self.doc().clone();
            let data = Json::Object(doc.data.clone());
            let list = match doc.kind {
                DocKind::Scene => validate_scene(&data, self.catalog()),
                DocKind::Event => {
                    validate_event(&data, self.catalog()).into_iter().map(|problem| SceneProblem { problem, object: None, event: None }).collect()
                }
            };
            self.problems = Some((doc, self.catalog().engine.clone(), list));
        }
        &self.problems.as_ref().unwrap().2
    }

    /// The selection, when it still names an object.
    pub fn selection(&self) -> Option<Vec<usize>> {
        let s = self.selected.as_ref()?;
        object_at(self.scene()?, s).map(|_| s.clone())
    }

    fn now(&self) -> Duration {
        self.clock.elapsed()
    }

    /// Makes `data` the document, as one undo step (quick changes with the same key merge).
    pub fn change(&mut self, data: JsonObject, key: Option<&str>) {
        let kind = self.doc().kind;
        let now = self.now();
        self.hist.commit(Doc { kind, data }, key, now);
    }

    /// Shows `data` without an undo step (a drag in progress).
    pub fn preview(&mut self, data: JsonObject) {
        let kind = self.doc().kind;
        self.hist.replace(Doc { kind, data });
    }

    /// Ends a drag: one undo step from `before`.
    pub fn commit_from(&mut self, before: JsonObject, data: JsonObject) {
        let kind = self.doc().kind;
        let now = self.now();
        self.hist.commit_from(Doc { kind, data: before }, Doc { kind, data }, now);
    }

    /// Changes one Event entry (`{ "document": … }`) of the open Event document or of a scene object.
    pub fn edit_entry<R>(&mut self, owner: &crate::ui::events::Owner, f: impl FnOnce(&mut JsonObject) -> R) -> Option<R> {
        use crate::ui::events::Owner;
        let data = self.doc().data.clone();
        match owner {
            Owner::Document => {
                let mut entry = JsonObject::new();
                entry.insert("document".into(), Json::Object(data));
                let r = f(&mut entry);
                let Some(Json::Object(doc)) = entry.shift_remove("document") else { return None };
                self.change(doc, None);
                Some(r)
            }
            Owner::Object { at, event } => {
                let mut events: Vec<Json> = strand_model::scene::object_at(&data, at)?.get("events")?.as_array()?.clone();
                let mut entry = events.get(*event)?.as_object()?.clone();
                let r = f(&mut entry);
                events[*event] = Json::Object(entry);
                let next = strand_model::scene::update_object(&data, at, |o| {
                    o.insert("events".into(), Json::Array(events));
                });
                self.change(next, None);
                Some(r)
            }
        }
    }

    /// The unsaved document, to keep in case the program closes (`None` when nothing is unsaved).
    pub fn draft(&self) -> Option<String> {
        if !self.dirty() {
            return None;
        }
        let kind = if self.doc().kind == DocKind::Scene { "scene" } else { "event" };
        let path = self.file.path.as_ref().map(|p| p.to_string_lossy().into_owned());
        Some(
            json!({ "format": "strand-editor.draft/0", "kind": kind, "name": self.file.name, "path": path, "engine": self.engine, "data": self.doc().data })
                .to_string(),
        )
    }

    /// The file name a draft is for, if it is one.
    pub fn draft_name(text: &str) -> Option<String> {
        let v: Json = serde_json::from_str(text).ok()?;
        (v.get("format")?.as_str()? == "strand-editor.draft/0").then(|| v.get("name").and_then(Json::as_str).unwrap_or("untitled").to_string())
    }

    /// Opens a draft as an unsaved document. False when the text is not a draft.
    pub fn restore_draft(&mut self, text: &str) -> bool {
        let Ok(v) = serde_json::from_str::<Json>(text) else { return false };
        if v.get("format").and_then(Json::as_str) != Some("strand-editor.draft/0") {
            return false;
        }
        let Some(data) = v.get("data").and_then(Json::as_object).cloned() else { return false };
        let kind = if v.get("kind").and_then(Json::as_str) == Some("event") { DocKind::Event } else { DocKind::Scene };
        let path = v.get("path").and_then(Json::as_str).map(PathBuf::from);
        // Saved: what the file holds now, so the draft shows as unsaved changes to it.
        let saved = path.as_ref().and_then(|p| std::fs::read_to_string(p).ok()).and_then(|t| parse_document(&t, "").ok()).map(|(_, d)| d);
        let name = v.get("name").and_then(Json::as_str).unwrap_or("untitled").to_string();
        if let Some(engine) = v.get("engine").and_then(Json::as_str).filter(|e| self.catalogs.iter().any(|c| c.engine == *e)) {
            self.engine = engine.to_string();
        }
        self.open_doc(kind, data, FileState { name, path, saved });
        true
    }

    pub fn undo(&mut self) {
        self.hist.undo();
    }

    pub fn redo(&mut self) {
        self.hist.redo();
    }

    pub fn say(&mut self, text: impl Into<String>, error: bool) {
        let secs = if error { 7 } else { 3 };
        self.toast = Some(Toast { text: text.into(), error, until: Instant::now() + Duration::from_secs(secs) });
    }

    /// Replaces the document (new or opened), with a fresh history.
    pub fn open_doc(&mut self, kind: DocKind, data: JsonObject, file: FileState) {
        self.hist = History::new(Doc { kind, data });
        self.file = file;
        self.selected = None;
    }

    pub fn new_doc(&mut self, kind: DocKind) {
        match kind {
            DocKind::Scene => self.open_doc(kind, new_scene(), FileState { name: "scene.json".into(), ..Default::default() }),
            DocKind::Event => self.open_doc(kind, new_event(), FileState { name: "event.json".into(), ..Default::default() }),
        }
    }

    /// Opens a file by path. Errors are shown, and returned.
    pub fn open_path(&mut self, path: &Path) -> Result<(), String> {
        let result = files::read(path).and_then(|f| parse_document(&f.text, &f.name).map(|d| (f, d)).map_err(|e| e.0));
        match result {
            Ok((f, (kind, data))) => {
                self.open_doc(kind, data.clone(), FileState { name: f.name.clone(), path: Some(PathBuf::from(&f.path)), saved: Some(data) });
                self.say(format!("Opened {}", f.name), false);
                Ok(())
            }
            Err(e) => {
                self.say(e.clone(), true);
                Err(e)
            }
        }
    }

    /// Writes the document to `path` and makes it the document's file.
    pub fn save_to(&mut self, path: &Path) -> Result<(), String> {
        let text = serialize(self.doc().kind, &self.doc().data);
        match files::write(path, &text) {
            Ok(saved) => {
                self.file = FileState { name: saved.name.clone(), path: Some(PathBuf::from(saved.path)), saved: Some(self.doc().data.clone()) };
                self.say(format!("Saved {}", saved.name), false);
                Ok(())
            }
            Err(e) => {
                self.say(e.clone(), true);
                Err(e)
            }
        }
    }

    /// A folder to start file dialogs in: the document's.
    pub fn folder(&self) -> Option<PathBuf> {
        self.file.path.as_ref().and_then(|p| p.parent()).map(Path::to_path_buf)
    }

    // ---- Play ----

    fn sink(&self) -> Sink {
        let events = Arc::clone(&self.events);
        let wake = Arc::clone(&self.wake);
        Arc::new(move |e| {
            events.lock().unwrap().push(e);
            wake();
        })
    }

    pub fn player_info(&self) -> Option<&PlayerInfo> {
        self.players.iter().find(|p| p.id == self.player)
    }

    /// Plays the saved scene file with the chosen player. The caller saves first when needed.
    pub fn play_file(&mut self, path: &Path) {
        if let Some(info) = self.player_info().filter(|p| !p.available) {
            let why = info.detail.clone();
            self.say(why, true);
            return;
        }
        let launch = match player::launch(self.player, path, &lookup()) {
            Ok(l) => l,
            Err(e) => return self.say(e, true),
        };
        self.output.clear();
        match self.runner.start(&launch, self.sink()) {
            Ok(run) => {
                self.playing = Some(run);
                let name = files::file_name(path);
                self.say(format!("Playing {name} with {}", self.player.title()), false);
            }
            Err(e) => self.say(e, true),
        }
    }

    pub fn stop(&mut self) {
        self.runner.stop(&self.sink());
    }

    /// Takes in what the player printed and whether it ended. Call once a frame.
    pub fn poll_player(&mut self) {
        let events: Vec<PlayerEvent> = std::mem::take(&mut *self.events.lock().unwrap());
        for e in events {
            match e {
                PlayerEvent::Output { stream, line, .. } => {
                    self.output.push((stream, line));
                    if self.output.len() > MAX_OUTPUT {
                        let extra = self.output.len() - MAX_OUTPUT;
                        self.output.drain(..extra);
                    }
                }
                PlayerEvent::Exit { run, code, stopped } => {
                    if Some(run) != self.playing {
                        continue;
                    }
                    self.playing = None;
                    if !stopped && code.is_some_and(|c| c != 0) {
                        self.show_output = true;
                        self.say(format!("The player stopped with exit code {}. Its output is in the Output panel.", code.unwrap()), true);
                    }
                }
            }
        }
    }
}

impl Default for Editor {
    fn default() -> Self {
        Self::new()
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::ui::events::{place, Owner, PickRequest, PickTarget};
    use strand_model::{path, Kind, ParamType};

    #[test]
    fn drafts_keep_unsaved_documents_and_restore_them() {
        let mut ed = Editor::new();
        assert_eq!(ed.draft(), None);
        let mut data = ed.doc().data.clone();
        data.insert("name".into(), json!("Changed"));
        ed.change(data.clone(), None);
        let draft = ed.draft().unwrap();
        assert_eq!(Editor::draft_name(&draft).as_deref(), Some("basics.scene.json"));
        assert_eq!(Editor::draft_name("{}"), None);

        let mut other = Editor::new();
        other.engine = "godot".into();
        assert!(!other.restore_draft("not json"));
        assert!(other.restore_draft(&draft));
        assert_eq!(other.doc().data, data);
        assert_eq!(other.file.name, "basics.scene.json");
        assert_eq!(other.engine, "stage");
        assert!(other.dirty(), "a restored draft is unsaved");
    }

    #[test]
    fn picked_nodes_land_in_object_events_and_signal_values() {
        let mut ed = Editor::new();
        let scene = ed.scene().unwrap().clone();
        let (at, i) = strand_model::scene::all_paths(&scene)
            .into_iter()
            .find_map(|(at, _)| {
                strand_model::scene::object_at(&scene, &at)?.get("events")?.as_array()?.iter().position(|e| e.get("document").is_some()).map(|i| (at, i))
            })
            .unwrap();
        let owner = Owner::Object { at: at.clone(), event: i };
        let catalog = ed.catalog().clone();
        let wait = catalog.by_id("core.control.wait-seconds@1").unwrap().clone();
        let request = PickRequest {
            owner: owner.clone(),
            kind: Kind::Instruction,
            param_type: None,
            title: String::new(),
            target: PickTarget::Append(path!["document", "instructions"]),
        };
        let before = ed.doc().data.clone();
        let card = ed.edit_entry(&owner, |e| place(e, &request, &wait, "x")).unwrap();
        let entry = |ed: &Editor| strand_model::scene::object_at(&ed.doc().data, &at).unwrap()["events"][i].clone();
        let list = entry(&ed)["document"]["instructions"].as_array().unwrap().clone();
        assert_eq!(list.last().unwrap()["type"], "core.control.wait-seconds@1");
        assert_eq!(card, format!("x/document/instructions/{}", list.len() - 1));
        assert!(ed.problems().is_empty(), "{:?}", ed.problems());

        // A Signal as the value of the new node's seconds.
        let var = catalog.by_id("core.variables.get@1").unwrap().clone();
        let seconds = path!["document", "instructions", list.len() - 1, "params", "seconds"];
        let request = PickRequest {
            owner: owner.clone(),
            kind: Kind::Signal,
            param_type: Some(ParamType::Number),
            title: String::new(),
            target: PickTarget::Set(seconds.clone()),
        };
        ed.edit_entry(&owner, |e| place(e, &request, &var, "x"));
        let value = strand_model::edit::get_in(&entry(&ed), &seconds).cloned().unwrap();
        assert_eq!(value["signal"], "core.variables.get@1");
        ed.undo();
        ed.undo();
        assert_eq!(ed.doc().data, before);
    }

    #[test]
    fn starts_with_the_basics_scene_saved_and_valid() {
        let mut ed = Editor::new();
        assert_eq!(ed.doc().kind, DocKind::Scene);
        assert!(!ed.dirty());
        assert!(ed.problems().is_empty());
        assert_eq!(ed.catalog().engine, "stage");
        assert_eq!(ed.title(), "basics.scene.json · Strand Editor");
    }

    #[test]
    fn edits_undo_and_redo_and_show_unsaved_changes() {
        let mut ed = Editor::new();
        let mut data = ed.doc().data.clone();
        data.insert("name".into(), json!("Changed"));
        ed.change(data, None);
        assert!(ed.dirty());
        assert!(ed.title().starts_with("• "));
        ed.undo();
        assert!(!ed.dirty());
        ed.redo();
        assert_eq!(ed.doc().data["name"], "Changed");
    }

    #[test]
    fn saves_opens_and_reports_bad_files() {
        let dir = tempfile::tempdir().unwrap();
        let mut ed = Editor::new();
        let path = dir.path().join("basics.scene.json");
        ed.save_to(&path).unwrap();
        assert_eq!(ed.file.name, "basics.scene.json");
        assert!(!ed.dirty());
        ed.new_doc(DocKind::Event);
        assert_eq!(ed.doc().kind, DocKind::Event);
        assert!(ed.dirty());
        ed.open_path(&path).unwrap();
        assert_eq!(ed.doc().kind, DocKind::Scene);
        assert!(!ed.dirty());
        let bad = dir.path().join("bad.json");
        std::fs::write(&bad, "{\"format\":\"strand.demo/0\"}").unwrap();
        assert!(ed.open_path(&bad).unwrap_err().contains("not a scene file"));
        assert!(ed.toast.as_ref().unwrap().error);
        assert_eq!(ed.file.name, "basics.scene.json");
    }

    #[test]
    fn event_documents_use_the_chosen_engine() {
        let mut ed = Editor::new();
        ed.new_doc(DocKind::Event);
        assert!(ed.problems().is_empty(), "{:?}", ed.problems());
        ed.engine = "unity".into();
        assert_eq!(ed.catalog().engine, "unity");
        let mut data = ed.doc().data.clone();
        data.insert("triggers".into(), json!([{ "type": "stage.pointer.on-click@1" }]));
        ed.change(data, None);
        assert_eq!(ed.problems()[0].problem.path, "triggers/0");
        ed.engine = "stage".into();
        assert!(ed.problems().is_empty());
    }

    #[cfg(unix)]
    #[test]
    fn play_runs_the_player_and_collects_its_output() {
        use std::os::unix::fs::PermissionsExt;
        let dir = tempfile::tempdir().unwrap();
        let program = dir.path().join("play.sh");
        std::fs::write(&program, "#!/bin/sh\necho \"playing $1\"\nexit 2\n").unwrap();
        std::fs::set_permissions(&program, std::fs::Permissions::from_mode(0o755)).unwrap();
        std::env::set_var("STRAND_PLAY", &program);
        let mut ed = Editor::new();
        ed.players = player::list(&lookup());
        let scene = dir.path().join("s.scene.json");
        ed.save_to(&scene).unwrap();
        ed.play_file(&scene);
        assert!(ed.playing.is_some());
        for _ in 0..100 {
            ed.poll_player();
            if ed.playing.is_none() {
                break;
            }
            std::thread::sleep(Duration::from_millis(30));
        }
        assert!(ed.playing.is_none());
        assert!(ed.output.iter().any(|(_, l)| l.starts_with("playing ")), "{:?}", ed.output);
        assert!(ed.show_output);
        assert!(ed.toast.as_ref().unwrap().text.contains("exit code 2"));
    }
}
