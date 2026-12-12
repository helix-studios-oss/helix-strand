//! The window: toolbar, dockable panels (Scene, Hierarchy, Inspector, Problems, Output; or the Event for
//! an Event document), status bar, keys, files, Play and the unsaved-changes dialog.

use crate::editor::Editor;
use crate::files::with_json_extension;
use crate::icons::{icon, mark};
use crate::player::PlayerKind;
use crate::theme;
use crate::ui::hierarchy::HierarchyState;
use crate::ui::scene_view::SceneViewState;
use crate::ui::widgets::{button, tool};
use crate::ui::{events, hierarchy, inspector, panels, picker, scene_view};
use egui::{Key, KeyboardShortcut, Modifiers, RichText};
use egui_dock::{DockArea, DockState, NodeIndex, Style, TabViewer};
use std::path::PathBuf;
use strand_model::io::DocKind;
use strand_model::scene::{duplicate_object, remove_object, round, update_object, vec2_json, view};

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Tab {
    Scene,
    Hierarchy,
    Inspector,
    Event,
    Problems,
    Output,
}

struct Viewer<'a> {
    ed: &'a mut Editor,
    hierarchy: &'a mut HierarchyState,
    view: &'a mut SceneViewState,
}

impl TabViewer for Viewer<'_> {
    type Tab = Tab;

    fn title(&mut self, tab: &mut Tab) -> egui::WidgetText {
        match tab {
            Tab::Scene => "Scene".into(),
            Tab::Hierarchy => "Hierarchy".into(),
            Tab::Inspector => "Inspector".into(),
            Tab::Event => "Event".into(),
            Tab::Problems => {
                let n = self.ed.problems().len();
                if n == 0 {
                    "Problems".into()
                } else {
                    format!("Problems ({n})").into()
                }
            }
            Tab::Output => {
                if self.ed.output.is_empty() {
                    "Output".into()
                } else {
                    format!("Output ({})", self.ed.output.len()).into()
                }
            }
        }
    }

    fn ui(&mut self, ui: &mut egui::Ui, tab: &mut Tab) {
        match tab {
            Tab::Scene => scene_view::show(ui, self.ed, self.view),
            Tab::Hierarchy => hierarchy::show(ui, self.ed, self.hierarchy),
            Tab::Inspector => inspector::show(ui, self.ed),
            Tab::Event => {
                let doc = self.ed.doc().data.clone();
                let catalog = self.ed.catalog().clone();
                let variables = events::Variables::new();
                let mut cx = events::PanelContext { catalog: &catalog, object_paths: &[], variables: &variables, shared: &mut self.ed.shared };
                if let Some((next, key)) = events::document(ui, &doc, &mut cx) {
                    self.ed.change(next, key.as_deref());
                }
            }
            Tab::Problems => panels::problems(ui, self.ed),
            Tab::Output => panels::output(ui, self.ed),
        }
    }

    fn id(&mut self, tab: &mut Tab) -> egui::Id {
        egui::Id::unique(("strand-tab", *tab as u8))
    }

    fn is_closeable(&self, _tab: &Tab) -> bool {
        false
    }

    fn scroll_bars(&self, _tab: &Tab) -> [bool; 2] {
        [false, false]
    }
}

fn scene_dock() -> DockState<Tab> {
    let mut dock = DockState::new(vec![Tab::Scene]);
    let tree = dock.main_surface_mut();
    let [center, _] = tree.split_left(NodeIndex::root(), 0.2, vec![Tab::Hierarchy]);
    let [center, _] = tree.split_right(center, 0.7, vec![Tab::Inspector]);
    tree.split_below(center, 0.74, vec![Tab::Problems, Tab::Output]);
    dock
}

fn event_dock() -> DockState<Tab> {
    let mut dock = DockState::new(vec![Tab::Event]);
    let tree = dock.main_surface_mut();
    tree.split_below(NodeIndex::root(), 0.78, vec![Tab::Problems, Tab::Output]);
    dock
}

const ENGINE_KEY: &str = "strand-editor/engine";
const PLAYER_KEY: &str = "strand-editor/player";
const DRAFT_KEY: &str = "strand-editor/draft";

pub struct App {
    pub ed: Editor,
    hierarchy: HierarchyState,
    view: SceneViewState,
    scene_dock: DockState<Tab>,
    event_dock: DockState<Tab>,
    confirm_close: bool,
    allow_close: bool,
    /// A draft left by the last session, offered on start.
    pending_draft: Option<String>,
    /// "Don't save" on close: forget the draft too.
    discard_draft: bool,
    show_help: bool,
    title: String,
}

impl App {
    pub fn new(cc: &eframe::CreationContext<'_>, start: Option<PathBuf>) -> Self {
        egui_extras::install_image_loaders(&cc.egui_ctx);
        theme::apply(&cc.egui_ctx);
        let mut ed = Editor::new();
        let ctx = cc.egui_ctx.clone();
        ed.set_wake(move || ctx.request_repaint());
        let mut draft = None;
        if let Some(storage) = cc.storage {
            if let Some(engine) = storage.get_string(ENGINE_KEY).filter(|e| ed.catalogs.iter().any(|c| c.engine == *e)) {
                ed.engine = engine;
            }
            draft = storage.get_string(DRAFT_KEY).filter(|d| Editor::draft_name(d).is_some());
            if storage.get_string(PLAYER_KEY).as_deref() == Some("love") {
                ed.player = PlayerKind::Love;
            }
        }
        if let Some(path) = start {
            let _ = ed.open_path(&path);
        }
        let mut app = Self::with_editor(ed);
        app.pending_draft = draft;
        app
    }

    pub fn with_editor(ed: Editor) -> Self {
        App {
            ed,
            hierarchy: HierarchyState::default(),
            view: SceneViewState::default(),
            scene_dock: scene_dock(),
            event_dock: event_dock(),
            confirm_close: false,
            allow_close: false,
            pending_draft: None,
            discard_draft: false,
            show_help: false,
            title: String::new(),
        }
    }

    fn open(&mut self) {
        let mut dialog = rfd::FileDialog::new().add_filter("Strand scene or Event", &["json"]);
        if let Some(dir) = self.ed.folder() {
            dialog = dialog.set_directory(dir);
        }
        if let Some(path) = dialog.pick_file() {
            let _ = self.ed.open_path(&path);
        }
    }

    /// Saves (asking where for a new document, or always with `save_as`). False when cancelled or failed.
    fn save(&mut self, save_as: bool) -> bool {
        let path = match (&self.ed.file.path, save_as) {
            (Some(p), false) => Some(p.clone()),
            _ => {
                let mut dialog = rfd::FileDialog::new().add_filter("Strand scene or Event", &["json"]).set_file_name(&self.ed.file.name);
                if let Some(dir) = self.ed.folder() {
                    dialog = dialog.set_directory(dir);
                }
                dialog.save_file().map(with_json_extension)
            }
        };
        match path {
            Some(p) => self.ed.save_to(&p).is_ok(),
            None => false,
        }
    }

    /// Saves the scene (Play runs the file, so its relative asset paths work), then plays it; or stops.
    fn play(&mut self) {
        if self.ed.doc().kind != DocKind::Scene {
            return;
        }
        if self.ed.playing.is_some() {
            self.ed.stop();
            return;
        }
        if let Some(info) = self.ed.player_info().filter(|p| !p.available) {
            let why = info.detail.clone();
            self.ed.say(why, true);
            return;
        }
        if (self.ed.dirty() || self.ed.file.path.is_none()) && !self.save(false) {
            return;
        }
        if let Some(path) = self.ed.file.path.clone() {
            self.ed.play_file(&path);
        }
    }

    fn keys(&mut self, ctx: &egui::Context) {
        let ctrl = Modifiers::COMMAND;
        let shortcut = |ctx: &egui::Context, m: Modifiers, k: Key| ctx.input_mut(|i| i.consume_shortcut(&KeyboardShortcut::new(m, k)));
        if ctx.input(|i| i.key_pressed(Key::F5)) {
            self.play();
        }
        if shortcut(ctx, ctrl | Modifiers::SHIFT, Key::S) {
            self.save(true);
        } else if shortcut(ctx, ctrl, Key::S) {
            self.save(false);
        }
        if shortcut(ctx, ctrl, Key::O) {
            self.open();
        }
        if ctx.egui_wants_keyboard_input() {
            return;
        }
        if shortcut(ctx, ctrl | Modifiers::SHIFT, Key::Z) || shortcut(ctx, ctrl, Key::Y) {
            self.ed.redo();
        } else if shortcut(ctx, ctrl, Key::Z) {
            self.ed.undo();
        }
        let (Some(scene), Some(at)) = (self.ed.scene().cloned(), self.ed.selection()) else { return };
        if shortcut(ctx, ctrl, Key::D) {
            let (s, at) = duplicate_object(&scene, &at);
            self.ed.change(s, None);
            self.ed.selected = Some(at);
        } else if ctx.input(|i| i.key_pressed(Key::Delete)) {
            self.ed.change(remove_object(&scene, &at), None);
            self.ed.selected = None;
        } else if ctx.input(|i| i.key_pressed(Key::Escape)) {
            self.ed.selected = None;
        } else {
            let step = if ctx.input(|i| i.modifiers.shift) { 10.0 } else { 1.0 };
            let (dx, dy) = ctx.input(|i| {
                let mut d = (0.0, 0.0);
                if i.key_pressed(Key::ArrowLeft) {
                    d.0 -= step;
                }
                if i.key_pressed(Key::ArrowRight) {
                    d.0 += step;
                }
                if i.key_pressed(Key::ArrowUp) {
                    d.1 -= step;
                }
                if i.key_pressed(Key::ArrowDown) {
                    d.1 += step;
                }
                d
            });
            if dx != 0.0 || dy != 0.0 {
                let next = update_object(&scene, &at, |o| {
                    let p = view(o).position;
                    o.insert("position".into(), vec2_json([round(p[0] + dx), round(p[1] + dy)]));
                });
                let key = format!("nudge/{at:?}");
                self.ed.change(next, Some(&key));
            }
        }
    }

    fn toolbar(&mut self, ui: &mut egui::Ui) {
        ui.horizontal(|ui| {
            ui.add(mark(24.0));
            ui.label(RichText::new("Strand").strong().size(15.0));
            ui.label(RichText::new("Editor").size(15.0).color(theme::MUTED));
            ui.separator();
            if button(ui, "file-plus", "Scene", "New scene file").clicked() {
                self.ed.new_doc(DocKind::Scene);
            }
            if button(ui, "zap", "Event", "New Event document").clicked() {
                self.ed.new_doc(DocKind::Event);
            }
            if button(ui, "folder-open", "Open", "Open a scene file or an Event document (Ctrl+O). You can also drop a file on the window.").clicked() {
                self.open();
            }
            if button(ui, "save", "Save", "Save (Ctrl+S)").clicked() {
                self.save(false);
            }
            if button(ui, "download", "Save as", "Save as (Ctrl+Shift+S)").clicked() {
                self.save(true);
            }
            ui.separator();
            if tool(ui, "undo-2", "Undo (Ctrl+Z)", self.ed.hist.can_undo()).clicked() {
                self.ed.undo();
            }
            if tool(ui, "redo-2", "Redo (Ctrl+Shift+Z)", self.ed.hist.can_redo()).clicked() {
                self.ed.redo();
            }
            ui.separator();
            if self.ed.dirty() {
                let (r, _) = ui.allocate_exact_size(egui::vec2(8.0, 8.0), egui::Sense::hover());
                ui.painter().circle_filled(r.center(), 3.5, theme::WARN);
            }
            let name = self.ed.file.name.clone();
            let tip = self.ed.file.path.as_ref().map_or("Not saved yet: Save asks where".to_string(), |p| p.display().to_string());
            ui.label(RichText::new(name).color(if self.ed.dirty() { theme::WARN } else { theme::TEXT })).on_hover_text(tip);

            ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                if tool(ui, "circle-help", "Help", true).clicked() {
                    self.show_help = true;
                }
                let n = self.ed.problems().len();
                let (name, text, color) = if n == 0 {
                    ("check", "Valid".to_string(), theme::GOOD)
                } else {
                    ("triangle-alert", format!("{n} problem{}", if n == 1 { "" } else { "s" }), theme::WARN)
                };
                if ui.add(egui::Button::image_and_text(icon(name, 15.0, color), RichText::new(text).color(color))).on_hover_text("Show the Problems").clicked()
                {
                    let dock = if self.ed.doc().kind == DocKind::Scene { &mut self.scene_dock } else { &mut self.event_dock };
                    if let Some(found) = dock.find_tab(&Tab::Problems) {
                        let _ = dock.set_active_tab(found);
                    }
                }
                ui.separator();
                if self.ed.doc().kind == DocKind::Scene {
                    let playing = self.ed.playing.is_some();
                    let (name, label, tip) = if playing { ("square", "Stop", "Stop the game (F5)") } else { ("play", "Play", "Save and play the scene (F5)") };
                    let fill = if playing { theme::MISSING.gamma_multiply(0.6) } else { theme::BRAND };
                    if ui.add(egui::Button::image_and_text(icon(name, 15.0, theme::TEXT), label).fill(fill)).on_hover_text(tip).clicked() {
                        self.play();
                    }
                    let current = self.ed.player_info().map(|p| p.detail.clone()).unwrap_or_default();
                    egui::ComboBox::from_id_salt("player")
                        .selected_text(self.ed.player.title())
                        .show_ui(ui, |ui| {
                            for p in self.ed.players.clone() {
                                let label = if p.available { p.title.clone() } else { format!("{} (not found)", p.title) };
                                if ui.selectable_label(self.ed.player == p.id, label).on_hover_text(&p.detail).clicked() {
                                    self.ed.player = p.id;
                                }
                            }
                        })
                        .response
                        .on_hover_text(current);
                    ui.add(icon("clapperboard", 14.0, theme::MUTED));
                    ui.label(RichText::new("Strand Stage").color(theme::MUTED)).on_hover_text("Scene files run on Strand Stage");
                } else {
                    let title = self.ed.catalog().title.clone();
                    egui::ComboBox::from_id_salt("engine").selected_text(title).show_ui(ui, |ui| {
                        for c in self.ed.catalogs.clone() {
                            if ui.selectable_label(self.ed.engine == c.engine, &c.title).on_hover_text(&c.note).clicked() {
                                self.ed.engine = c.engine.clone();
                            }
                        }
                    });
                    ui.label(RichText::new("Engine").color(theme::MUTED)).on_hover_text("Which engine's nodes the document uses");
                }
            });
        });
    }

    fn status(&mut self, ui: &mut egui::Ui) {
        ui.horizontal(|ui| {
            let small = |t: String| RichText::new(t).small().color(theme::MUTED);
            ui.label(small(format!("Strand Editor {}", env!("CARGO_PKG_VERSION"))));
            let c = self.ed.catalog();
            ui.label(small(format!("{}: {} nodes", c.title, c.nodes.len())));
            if let Some(scene) = self.ed.scene() {
                ui.label(small(format!("{} objects", strand_model::scene::flatten(scene).len())));
                if let Some(at) = self.ed.selection() {
                    ui.label(small(strand_model::scene::object_path(scene, &at)));
                }
            }
            ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                ui.label(small("Drop a .json file to open it · Ctrl+Z undo · Del deletes · arrows nudge · F5 plays".into()));
            });
        });
    }

    fn dialogs(&mut self, ctx: &egui::Context) {
        if let Some(request) = self.ed.shared.pick.clone() {
            let catalog = self.ed.catalog().clone();
            match picker::show(ctx, &catalog, &request) {
                picker::Outcome::Open => {}
                picker::Outcome::Cancel => self.ed.shared.pick = None,
                picker::Outcome::Choose(node) => {
                    self.ed.shared.pick = None;
                    let prefix = match &request.owner {
                        events::Owner::Document => "document".to_string(),
                        events::Owner::Object { at, event } => format!("{}/events/{event}", at.iter().map(usize::to_string).collect::<Vec<_>>().join(".")),
                    };
                    if let Some(card) = self.ed.edit_entry(&request.owner, |entry| events::place(entry, &request, &node, &prefix)) {
                        self.ed.shared.open.insert(card);
                    }
                }
            }
        }
        if self.confirm_close {
            let modal = egui::Modal::new(egui::Id::unique("unsaved")).show(ctx, |ui| {
                ui.set_width(340.0);
                ui.heading("Unsaved changes");
                ui.label(format!("Save the changes to {} before closing?", self.ed.file.name));
                ui.add_space(8.0);
                ui.horizontal(|ui| {
                    if ui.add(egui::Button::new("Save").fill(theme::BRAND)).clicked() && self.save(false) {
                        self.allow_close = true;
                        ctx.send_viewport_cmd(egui::ViewportCommand::Close);
                    }
                    if ui.button("Don't save").clicked() {
                        self.allow_close = true;
                        self.discard_draft = true;
                        ctx.send_viewport_cmd(egui::ViewportCommand::Close);
                    }
                    if ui.button("Cancel").clicked() {
                        self.confirm_close = false;
                    }
                });
            });
            if modal.should_close() {
                self.confirm_close = false;
            }
        }
        if let Some(draft) = self.pending_draft.clone() {
            let name = Editor::draft_name(&draft).unwrap_or_default();
            let modal = egui::Modal::new(egui::Id::unique("draft")).show(ctx, |ui| {
                ui.set_width(380.0);
                ui.heading("Unsaved changes found");
                ui.label(format!("Strand Editor closed with unsaved changes to {name}. Restore them?"));
                ui.add_space(8.0);
                ui.horizontal(|ui| {
                    if ui.add(egui::Button::new("Restore").fill(theme::BRAND)).clicked() {
                        if self.ed.restore_draft(&draft) {
                            self.ed.say(format!("Restored the unsaved changes to {name}"), false);
                        }
                        self.pending_draft = None;
                    }
                    if ui.button("Discard").clicked() {
                        self.pending_draft = None;
                    }
                });
            });
            if modal.should_close() {
                self.pending_draft = None;
            }
        }
        if self.show_help {
            egui::Window::new("Strand Editor").collapsible(false).resizable(false).open(&mut self.show_help).show(ctx, |ui| {
                ui.label("Edit scene files (strand.scene/0) and Event documents (strand.event/0). Files stay on your computer.");
                ui.add_space(6.0);
                egui::Grid::new("keys").num_columns(2).spacing([16.0, 4.0]).show(ui, |ui| {
                    for (k, what) in [
                        ("Ctrl+Z, Ctrl+Shift+Z (Ctrl+Y)", "Undo, redo"),
                        ("Ctrl+S, Ctrl+Shift+S, Ctrl+O", "Save, save as, open"),
                        ("Ctrl+D, Delete", "Duplicate, delete the selected object"),
                        ("Arrows (Shift: 10 px)", "Nudge the selected object"),
                        ("Drag (Shift: snap to 10 px)", "Move an object; drag the background to pan, wheel to zoom"),
                        ("F5", "Save and play the scene, or stop it"),
                    ] {
                        ui.label(RichText::new(k).monospace());
                        ui.label(what);
                        ui.end_row();
                    }
                });
                ui.add_space(6.0);
                ui.label(
                    "Play runs the scene with the player you pick: MonoGame (strand-play) or LÖVE, from the scene's folder, so relative sprite paths work.",
                );
            });
        }
    }

    fn toast(&mut self, ctx: &egui::Context) {
        let Some(t) = self.ed.toast.clone() else { return };
        if std::time::Instant::now() > t.until {
            self.ed.toast = None;
            return;
        }
        ctx.request_repaint_after(std::time::Duration::from_millis(250));
        egui::Area::new(egui::Id::unique("toast")).anchor(egui::Align2::RIGHT_BOTTOM, [-16.0, -34.0]).order(egui::Order::Foreground).show(ctx, |ui| {
            let (fill, name, tint) =
                if t.error { (theme::MISSING.gamma_multiply(0.25), "triangle-alert", theme::MISSING) } else { (theme::PANEL_2, "info", theme::BRAND_2) };
            egui::Frame::popup(ui.style()).fill(fill).show(ui, |ui| {
                ui.set_max_width(420.0);
                ui.horizontal_wrapped(|ui| {
                    ui.add(icon(name, 15.0, tint));
                    ui.label(&t.text);
                });
            });
        });
    }
}

impl eframe::App for App {
    fn ui(&mut self, ui: &mut egui::Ui, _frame: &mut eframe::Frame) {
        let ctx = ui.ctx().clone();
        self.ed.poll_player();
        // egui draws only on input; wake up so the draft is kept even when nothing else happens.
        if self.ed.dirty() {
            ctx.request_repaint_after(self.auto_save_interval());
        }

        // Files dropped on the window.
        let dropped: Vec<PathBuf> = ctx.input(|i| i.raw.dropped_files.iter().map(|f| f.path().to_path_buf()).filter(|p| !p.as_os_str().is_empty()).collect());
        if let Some(path) = dropped.first() {
            let _ = self.ed.open_path(path);
        }

        // Closing with unsaved changes asks first.
        if ctx.input(|i| i.viewport().close_requested()) && self.ed.dirty() && !self.allow_close {
            ctx.send_viewport_cmd(egui::ViewportCommand::CancelClose);
            self.confirm_close = true;
        }
        if ctx.input(|i| i.viewport().close_requested()) && (self.allow_close || !self.ed.dirty()) {
            self.ed.stop();
        }

        let title = self.ed.title();
        if title != self.title {
            ctx.send_viewport_cmd(egui::ViewportCommand::Title(title.clone()));
            self.title = title;
        }

        if !self.confirm_close {
            self.keys(&ctx);
        }

        egui::Panel::top("toolbar").frame(egui::Frame::new().fill(theme::PANEL_2).inner_margin(egui::Margin::symmetric(8, 6))).show(ui, |ui| self.toolbar(ui));
        egui::Panel::bottom("status").frame(egui::Frame::new().fill(theme::PANEL_2).inner_margin(egui::Margin::symmetric(8, 3))).show(ui, |ui| self.status(ui));
        egui::CentralPanel::default().frame(egui::Frame::new().fill(theme::BG)).show(ui, |ui| {
            let mut style = Style::from_egui(ui.style());
            style.tab_bar.bg_fill = theme::BG;
            style.tab.tab_body.bg_fill = theme::PANEL;
            let dock = if self.ed.doc().kind == DocKind::Scene { &mut self.scene_dock } else { &mut self.event_dock };
            let mut viewer = Viewer { ed: &mut self.ed, hierarchy: &mut self.hierarchy, view: &mut self.view };
            DockArea::new(dock).style(style).show_close_buttons(false).show_leaf_collapse_buttons(false).show_inside(ui, &mut viewer);
        });
        self.dialogs(&ctx);
        self.toast(&ctx);
    }

    fn save(&mut self, storage: &mut dyn eframe::Storage) {
        storage.set_string(ENGINE_KEY, self.ed.engine.clone());
        storage.set_string(PLAYER_KEY, if self.ed.player == PlayerKind::Love { "love" } else { "monogame" }.into());
        // The unsaved document, so a crash or a forced quit loses at most a few seconds. While the last
        // session's draft is still being offered, keep it.
        if self.pending_draft.is_none() {
            let draft = if self.discard_draft { None } else { self.ed.draft() };
            storage.set_string(DRAFT_KEY, draft.unwrap_or_default());
        }
    }

    fn auto_save_interval(&self) -> std::time::Duration {
        std::time::Duration::from_secs(5)
    }

    fn on_exit(&mut self, _gl: Option<&eframe::glow::Context>) {
        self.ed.stop();
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use egui_kittest::kittest::Queryable;
    use egui_kittest::Harness;

    fn harness() -> Harness<'static, App> {
        // egui_dock's splitters have no accessible name, so the harness's accessibility check is off.
        let mut h = Harness::builder().with_size(egui::vec2(1400.0, 860.0)).with_accessibility_check(false).build_eframe(|cc| App::new(cc, None));
        h.run();
        h
    }

    #[test]
    fn shows_the_basics_scene_and_selects_from_the_tree() {
        let mut h = harness();
        h.get_by_label("Hierarchy");
        h.get_by_label("Inspector");
        assert!(h.query_by_label("Transform").is_none());
        h.get_by_label("Door").click();
        h.run();
        assert_eq!(h.state().ed.selection(), Some(vec![5]));
        h.get_by_label("Transform");
        h.get_by_label("Collider and tags");
        h.get_by_label("Events");
    }

    #[test]
    fn adds_and_deletes_objects_with_undo() {
        let mut h = harness();
        let count = strand_model::scene::roots(h.state().ed.scene().unwrap()).len();
        h.get_by_label("Basics").click();
        h.run();
        h.state_mut().ed.selected = Some(vec![0]);
        h.run();
        h.key_press(Key::Delete);
        h.run();
        assert_eq!(strand_model::scene::roots(h.state().ed.scene().unwrap()).len(), count - 1);
        assert!(h.state().ed.dirty());
        h.key_press_modifiers(Modifiers::COMMAND, Key::Z);
        h.run();
        assert_eq!(strand_model::scene::roots(h.state().ed.scene().unwrap()).len(), count);
        assert!(!h.state().ed.dirty());
    }

    #[test]
    fn new_event_documents_show_when_and_do_and_the_engine() {
        let mut h = harness();
        h.get_by_label("Event").click();
        h.run();
        assert_eq!(h.state().ed.doc().kind, DocKind::Event);
        h.get_by_label("When");
        h.get_by_label("Do");
        h.get_by_label("Engine");
        assert!(h.query_by_label("Hierarchy").is_none());
    }

    #[test]
    fn picks_a_trigger_and_an_instruction_by_search() {
        let mut h = harness();
        h.get_by_label("Event").click();
        h.run();
        h.get_by_label("Add Trigger").click();
        h.run();
        assert!(h.state().ed.shared.pick.is_some());
        h.get_by_label("Add a Trigger");
        h.get_by_label("On start");
        h.event(egui::Event::Text("start".into()));
        h.run();
        h.key_press(Key::Enter);
        h.run();
        assert!(h.state().ed.shared.pick.is_none());
        let doc = &h.state().ed.doc().data;
        let triggers = doc["triggers"].as_array().unwrap();
        assert_eq!(triggers.len(), 1);
        assert!(triggers[0]["type"].as_str().unwrap().contains("start"), "{}", triggers[0]);

        h.get_by_label("Add Instruction").click();
        h.run();
        h.key_press(Key::ArrowDown);
        h.run();
        h.key_press(Key::Escape);
        h.run();
        assert!(h.state().ed.shared.pick.is_none());
        assert_eq!(h.state().ed.doc().data["instructions"].as_array().unwrap().len(), 0);

        h.get_by_label("Add Instruction").click();
        h.run();
        h.event(egui::Event::Text("log".into()));
        h.run();
        h.key_press(Key::Enter);
        h.run();
        let instructions = h.state().ed.doc().data["instructions"].as_array().unwrap().clone();
        assert_eq!(instructions.len(), 1);
        h.key_press_modifiers(Modifiers::COMMAND, Key::Z);
        h.run();
        assert_eq!(h.state().ed.doc().data["instructions"].as_array().unwrap().len(), 0);
    }

    #[test]
    fn offers_the_last_draft_and_restores_it() {
        let mut h = harness();
        let mut data = h.state().ed.doc().data.clone();
        data.insert("name".into(), serde_json::json!("From the draft"));
        let mut ed = Editor::new();
        ed.change(data.clone(), None);
        h.state_mut().pending_draft = ed.draft();
        h.run();
        h.get_by_label("Unsaved changes found");
        h.get_by_label("Restore").click();
        h.run();
        assert!(h.state().pending_draft.is_none());
        assert_eq!(h.state().ed.doc().data, data);
        assert!(h.state().ed.dirty());
    }

    #[test]
    fn the_create_menu_adds_ready_made_objects() {
        let mut h = harness();
        let count = strand_model::scene::roots(h.state().ed.scene().unwrap()).len();
        h.get_by_label("Create an object (hold Shift to put it inside the selected one)").click();
        h.run();
        h.get_by_label("Pickup").click();
        h.run();
        let scene = h.state().ed.scene().unwrap().clone();
        assert_eq!(strand_model::scene::roots(&scene).len(), count + 1);
        let at = h.state().ed.selection().unwrap();
        let o = strand_model::scene::object_at(&scene, &at).unwrap();
        assert_eq!(o["collider"], "area");
        assert_eq!(o["position"], serde_json::json!([480, 270]));
        assert!(h.state_mut().ed.problems().is_empty());
    }
}
