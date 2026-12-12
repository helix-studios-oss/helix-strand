//! The window. The world fills it; on it float the top bar's three pills (the document and the menus,
//! Play, what runs it and whether it is valid), the Hierarchy, the Inspector, the scene's tools and the
//! drawer (Events, Problems, Output). Also keys, files, Play and the dialogs.

use crate::editor::Editor;
use crate::files::with_json_extension;
use crate::icons::{icon, mark};
use crate::player::PlayerKind;
use crate::theme::{self, Mode, BAR, GAP};
use crate::ui::hierarchy::HierarchyState;
use crate::ui::scene_view::SceneViewState;
use crate::ui::widgets::{self, menu_choice, menu_item, tool, Btn, Look};
use crate::ui::{events, hierarchy, inspector, panels, picker, scene_view};
use egui::{Align, Align2, Color32, Key, KeyboardShortcut, Modifiers, Pos2, Rect, RichText, Role, Sense, Stroke, Vec2, WidgetInfo};
use std::path::PathBuf;
use strand_model::io::DocKind;
use strand_model::scene::{duplicate_object, remove_object, round, update_object, vec2_json, view};

/// What the drawer shows.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum DrawerTab {
    Events,
    Problems,
    Output,
}

const ENGINE_KEY: &str = "strand-editor/engine";
const PLAYER_KEY: &str = "strand-editor/player";
const DRAFT_KEY: &str = "strand-editor/draft";
const THEME_KEY: &str = "strand-editor/theme";

/// The height of the drawer's own bar, which is all that shows of it when it is hidden.
const DRAWER_HEAD: f32 = 38.0;

pub struct App {
    pub ed: Editor,
    hierarchy: HierarchyState,
    view: SceneViewState,
    mode: Mode,
    tab: DrawerTab,
    drawer_open: bool,
    /// The drawer's height once it was dragged; before that it follows the window.
    drawer_height: Option<f32>,
    show_hierarchy: bool,
    show_inspector: bool,
    confirm_close: bool,
    allow_close: bool,
    /// A draft left by the last session, offered on start.
    pending_draft: Option<String>,
    /// "Don't save" on close: forget the draft too.
    discard_draft: bool,
    show_help: bool,
    title: String,
}

/// Where things go this frame.
struct Places {
    /// The y under the top bar, where panels start.
    top: f32,
    drawer: Rect,
    /// The part of the world no panel covers: the stage is fitted in it.
    free: Rect,
}

/// A floating panel at `pos` (its `pivot` corner), in its own layer above the world.
fn float(ctx: &egui::Context, id: &'static str, pivot: Align2, pos: Pos2, radius: u8, body: impl FnOnce(&mut egui::Ui)) -> Rect {
    egui::Area::new(egui::Id::unique(id))
        .order(egui::Order::Middle)
        .pivot(pivot)
        .fixed_pos(pos)
        .constrain(false)
        .show(ctx, |ui| {
            widgets::glass(radius).show(ui, body);
        })
        .response
        .rect
}

/// A floating bar: one row that hugs what it holds.
fn pill(ctx: &egui::Context, id: &'static str, pivot: Align2, pos: Pos2, small: bool, body: impl FnOnce(&mut egui::Ui)) -> Rect {
    let (radius, margin, height) =
        if small { (theme::R_PILL, egui::Margin::symmetric(5, 4), 26.0) } else { (theme::R_PANEL, egui::Margin::symmetric(7, 6), BAR - 14.0) };
    float(ctx, id, pivot, pos, radius, |ui| {
        ui.style_mut().wrap_mode = Some(egui::TextWrapMode::Extend);
        egui::Frame::new().inner_margin(margin).show(ui, |ui| {
            ui.horizontal(|ui| {
                ui.set_min_height(height);
                ui.spacing_mut().item_spacing.x = 2.0;
                body(ui);
            });
        });
    })
}

/// A menu under a button of a bar.
fn menu<'a>(button: &'a egui::Response) -> egui::Popup<'a> {
    egui::Popup::menu(button).gap(10.0)
}

fn menu_sep(ui: &mut egui::Ui) {
    ui.add_space(3.0);
    widgets::hairline(ui);
    ui.add_space(3.0);
}

/// A quiet dropdown in a bar: an icon, what is chosen and a chevron.
fn face(ui: &mut egui::Ui, name: Option<&str>, label: &str, describe: &str) -> egui::Response {
    let p = theme::p();
    let text = ui.painter().layout_no_wrap(label.to_string(), theme::body(), Color32::PLACEHOLDER);
    let lead = if name.is_some() { 21.0 } else { 0.0 };
    let (rect, resp) = ui.allocate_exact_size(Vec2::new(9.0 + lead + text.size().x + 5.0 + 13.0 + 6.0, 28.0), Sense::click());
    if ui.is_rect_visible(rect) {
        let open = egui::Popup::is_id_open(ui.ctx(), egui::Popup::default_response_id(&resp));
        if open || resp.hovered() {
            ui.painter().rect_filled(rect, 8.0, if open { p.raise2 } else { p.raise1 });
        }
        let y = rect.center().y;
        let mut x = rect.left() + 9.0;
        if let Some(name) = name {
            icon(name, 14.0, p.text2).paint_at(ui, Rect::from_center_size(egui::pos2(x + 7.0, y), Vec2::splat(14.0)));
            x += lead;
        }
        ui.painter().galley(egui::pos2(x, y - text.size().y / 2.0), text, p.text);
        icon("chevron-down", 13.0, p.text3).paint_at(ui, Rect::from_center_size(egui::pos2(rect.right() - 12.5, y), Vec2::splat(13.0)));
    }
    resp.widget_info(|| WidgetInfo::labeled(Role::ComboBox, true, describe));
    resp
}

/// Whether the document is valid, as a button that opens the Problems.
fn validity(ui: &mut egui::Ui, problems: usize) -> egui::Response {
    let p = theme::p();
    let (name, label, color) = if problems == 0 {
        ("check", "Valid".to_string(), p.good)
    } else {
        ("triangle-alert", format!("{problems} problem{}", if problems == 1 { "" } else { "s" }), p.warn)
    };
    let text = ui.painter().layout_no_wrap(label.clone(), theme::semibold(12.5), color);
    let (rect, resp) = ui.allocate_exact_size(Vec2::new(9.0 + 20.0 + text.size().x + 9.0, 28.0), Sense::click());
    if ui.is_rect_visible(rect) {
        if resp.hovered() {
            ui.painter().rect_filled(rect, 8.0, p.raise1);
        }
        icon(name, 14.0, color).paint_at(ui, Rect::from_center_size(egui::pos2(rect.left() + 16.0, rect.center().y), Vec2::splat(14.0)));
        ui.painter().galley(egui::pos2(rect.left() + 29.0, rect.center().y - text.size().y / 2.0), text, color);
    }
    resp.widget_info(|| WidgetInfo::labeled(Role::Button, true, &label));
    resp.on_hover_text("Show the Problems")
}

/// A dialog over everything: a title, then `body`. Returns what `body` did and whether it was dismissed.
fn dialog<R>(ctx: &egui::Context, id: &'static str, width: f32, title: &str, body: impl FnOnce(&mut egui::Ui) -> R) -> (R, bool) {
    let p = theme::p();
    let frame =
        widgets::glass(theme::R_PANEL).inner_margin(egui::Margin::same(18)).shadow(egui::Shadow { offset: [0, 24], blur: 70, spread: 0, color: p.shadow });
    let modal = egui::Modal::new(egui::Id::unique(id)).frame(frame).backdrop_color(p.scrim).show(ctx, |ui| {
        ui.set_width(width);
        ui.spacing_mut().item_spacing.y = 8.0;
        ui.label(RichText::new(title).font(theme::semibold(15.0)).color(p.text));
        body(ui)
    });
    let dismissed = modal.should_close();
    (modal.inner, dismissed)
}

impl App {
    pub fn new(cc: &eframe::CreationContext<'_>, start: Option<PathBuf>) -> Self {
        egui_extras::install_image_loaders(&cc.egui_ctx);
        let mut ed = Editor::new();
        let ctx = cc.egui_ctx.clone();
        ed.set_wake(move || ctx.request_repaint());
        let mut draft = None;
        let mut mode = Mode::Night;
        if let Some(storage) = cc.storage {
            if let Some(engine) = storage.get_string(ENGINE_KEY).filter(|e| ed.catalogs.iter().any(|c| c.engine == *e)) {
                ed.engine = engine;
            }
            draft = storage.get_string(DRAFT_KEY).filter(|d| Editor::draft_name(d).is_some());
            if storage.get_string(PLAYER_KEY).as_deref() == Some("love") {
                ed.player = PlayerKind::Love;
            }
            if storage.get_string(THEME_KEY).as_deref() == Some("day") {
                mode = Mode::Day;
            }
        }
        theme::install(&cc.egui_ctx, mode);
        if let Some(path) = start {
            let _ = ed.open_path(&path);
        }
        let mut app = Self::with_editor(ed);
        app.mode = mode;
        app.pending_draft = draft;
        app
    }

    pub fn with_editor(ed: Editor) -> Self {
        App {
            ed,
            hierarchy: HierarchyState::default(),
            view: SceneViewState::default(),
            mode: Mode::Night,
            tab: DrawerTab::Events,
            drawer_open: true,
            drawer_height: None,
            show_hierarchy: true,
            show_inspector: true,
            confirm_close: false,
            allow_close: false,
            pending_draft: None,
            discard_draft: false,
            show_help: false,
            title: String::new(),
        }
    }

    fn set_mode(&mut self, ctx: &egui::Context, mode: Mode) {
        self.mode = mode;
        theme::apply(ctx, mode);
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

    fn duplicate_selected(&mut self) {
        let (Some(scene), Some(at)) = (self.ed.scene().cloned(), self.ed.selection()) else { return };
        let (s, at) = duplicate_object(&scene, &at);
        self.ed.change(s, None);
        self.ed.selected = Some(at);
    }

    fn delete_selected(&mut self) {
        let (Some(scene), Some(at)) = (self.ed.scene().cloned(), self.ed.selection()) else { return };
        self.ed.change(remove_object(&scene, &at), None);
        self.ed.selected = None;
    }

    /// The node of an Event that is selected in the drawer, when the drawer shows that Event.
    fn selected_node(&self) -> Option<(events::Owner, strand_model::edit::Path)> {
        if !self.drawer_open || self.tab != DrawerTab::Events {
            return None;
        }
        let (owner, path) = self.ed.shared.node.clone().filter(|(_, path)| !path.is_empty())?;
        let current = match &owner {
            events::Owner::Document => self.ed.doc().kind == DocKind::Event,
            events::Owner::Object { at, .. } => self.ed.selection().as_ref() == Some(at),
        };
        current.then_some((owner, path))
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
        // A step selected in the drawer comes first: Delete removes it, Esc lets go of it.
        if let Some((owner, path)) = self.selected_node() {
            if ctx.input(|i| i.key_pressed(Key::Delete)) {
                events::delete_node(&mut self.ed, &owner, &path);
                return;
            }
            if ctx.input(|i| i.key_pressed(Key::Escape)) {
                self.ed.shared.node = Some((owner, vec![]));
                return;
            }
        }
        let (Some(scene), Some(at)) = (self.ed.scene().cloned(), self.ed.selection()) else { return };
        if shortcut(ctx, ctrl, Key::D) {
            self.duplicate_selected();
        } else if ctx.input(|i| i.key_pressed(Key::Delete)) {
            self.delete_selected();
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

    fn places(&self, screen: Rect, scene_mode: bool) -> Places {
        let top = screen.top() + GAP + BAR + GAP;
        let (left, right, bottom) = (screen.left() + GAP, screen.right() - GAP, screen.bottom() - GAP);
        let drawer = if !scene_mode {
            Rect::from_min_max(egui::pos2(left, top), egui::pos2(right, bottom))
        } else {
            let height = if self.drawer_open {
                let most = (bottom - top - 150.0).max(150.0);
                self.drawer_height.unwrap_or((screen.height() * 0.23).clamp(200.0, 320.0)).clamp(150.0, most)
            } else {
                DRAWER_HEAD + 2.0
            };
            Rect::from_min_max(egui::pos2(left, bottom - height), egui::pos2(right, bottom))
        };
        let free_left = if self.show_hierarchy { left + hierarchy::WIDTH + GAP } else { left };
        let free_right = if self.show_inspector { right - inspector::WIDTH - GAP } else { right };
        // The scene's tools sit between the stage and the drawer.
        let free = Rect::from_min_max(egui::pos2(free_left, top), egui::pos2(free_right, drawer.top() - GAP - 36.0 - 6.0));
        Places { top, drawer, free }
    }

    fn menus(&mut self, ui: &mut egui::Ui) {
        let ctx = ui.ctx().clone();
        let scene_mode = self.ed.doc().kind == DocKind::Scene;
        let has = self.ed.selection().is_some();

        let file = widgets::menu_title(ui, "File");
        menu(&file).show(|ui| {
            widgets::menu_width(ui, 250.0);
            ui.spacing_mut().item_spacing.y = 1.0;
            if menu_item(ui, Some("file-plus"), "New scene", None, true, false).clicked() {
                self.ed.new_doc(DocKind::Scene);
            }
            if menu_item(ui, Some("zap"), "New Event document", None, true, false).on_hover_text("An Event on its own, for any engine").clicked() {
                self.ed.new_doc(DocKind::Event);
            }
            if menu_item(ui, Some("folder-open"), "Open…", Some("Ctrl+O"), true, false)
                .on_hover_text("A scene file or an Event document. You can also drop a file on the window.")
                .clicked()
            {
                self.open();
            }
            menu_sep(ui);
            if menu_item(ui, Some("save"), "Save", Some("Ctrl+S"), true, false).clicked() {
                self.save(false);
            }
            if menu_item(ui, Some("download"), "Save as…", Some("Ctrl+Shift+S"), true, false).clicked() {
                self.save(true);
            }
        });

        let edit = widgets::menu_title(ui, "Edit");
        menu(&edit).show(|ui| {
            widgets::menu_width(ui, 230.0);
            ui.spacing_mut().item_spacing.y = 1.0;
            if menu_item(ui, Some("undo-2"), "Undo", Some("Ctrl+Z"), self.ed.hist.can_undo(), false).clicked() {
                self.ed.undo();
            }
            if menu_item(ui, Some("redo-2"), "Redo", Some("Ctrl+Shift+Z"), self.ed.hist.can_redo(), false).clicked() {
                self.ed.redo();
            }
            if scene_mode {
                menu_sep(ui);
                if menu_item(ui, Some("copy"), "Duplicate", Some("Ctrl+D"), has, false).clicked() {
                    self.duplicate_selected();
                }
                if menu_item(ui, Some("x"), "Deselect", Some("Esc"), has, false).clicked() {
                    self.ed.selected = None;
                }
                if menu_item(ui, Some("trash-2"), "Delete", Some("Del"), has, true).clicked() {
                    self.delete_selected();
                }
            }
        });

        if scene_mode {
            let create = widgets::menu_title(ui, "Create");
            menu(&create).show(|ui| hierarchy::create_menu(ui, &mut self.ed));
        }

        let view_menu = widgets::menu_title(ui, "View");
        menu(&view_menu).show(|ui| {
            widgets::menu_width(ui, 230.0);
            ui.spacing_mut().item_spacing.y = 1.0;
            ui.horizontal(|ui| {
                ui.add_space(8.0);
                widgets::micro(ui, "Theme");
            });
            ui.add_space(3.0);
            if widgets::menu_toggle(ui, self.mode == Mode::Night, "Night").clicked() {
                self.set_mode(&ctx, Mode::Night);
            }
            if widgets::menu_toggle(ui, self.mode == Mode::Day, "Day").clicked() {
                self.set_mode(&ctx, Mode::Day);
            }
            if scene_mode {
                menu_sep(ui);
                if widgets::menu_toggle(ui, self.view.grid, "Grid").clicked() {
                    self.view.grid = !self.view.grid;
                }
                if widgets::menu_toggle(ui, self.view.show_hidden, "Inactive and hidden objects").clicked() {
                    self.view.show_hidden = !self.view.show_hidden;
                }
                menu_sep(ui);
                if menu_item(ui, Some("zoom-in"), "Zoom in", None, true, false).clicked() {
                    self.view.zoom_in();
                }
                if menu_item(ui, Some("zoom-out"), "Zoom out", None, true, false).clicked() {
                    self.view.zoom_out();
                }
                if menu_item(ui, Some("maximize"), "Fit the scene", None, true, false).clicked() {
                    self.view.fit();
                }
                menu_sep(ui);
                if widgets::menu_toggle(ui, self.show_hierarchy, "Show the Hierarchy").clicked() {
                    self.show_hierarchy = !self.show_hierarchy;
                }
                if widgets::menu_toggle(ui, self.show_inspector, "Show the Inspector").clicked() {
                    self.show_inspector = !self.show_inspector;
                }
                if widgets::menu_toggle(ui, self.drawer_open, "Show the drawer").clicked() {
                    self.drawer_open = !self.drawer_open;
                }
            }
        });

        let help = widgets::menu_title(ui, "Help");
        menu(&help).show(|ui| {
            widgets::menu_width(ui, 230.0);
            ui.spacing_mut().item_spacing.y = 1.0;
            if menu_item(ui, Some("keyboard"), "Keys and tips", None, true, false).clicked() {
                self.show_help = true;
            }
            menu_sep(ui);
            ui.horizontal(|ui| {
                ui.add_space(8.0);
                widgets::micro(ui, &format!("Strand Editor {}", env!("CARGO_PKG_VERSION")));
            });
            ui.add_space(3.0);
        });
    }

    /// The three pills at the top.
    fn top_bar(&mut self, ctx: &egui::Context, screen: Rect) {
        let p = theme::p();
        let scene_mode = self.ed.doc().kind == DocKind::Scene;
        let y = screen.top() + GAP;
        let roomy = screen.width() >= 1320.0;

        // The document: the mark, the menus, save and undo, and its name.
        let left = pill(ctx, "bar-document", Align2::LEFT_TOP, egui::pos2(screen.left() + GAP, y), false, |ui| {
            ui.add_space(3.0);
            ui.add(mark(22.0));
            ui.add_space(5.0);
            self.menus(ui);
            widgets::vsep(ui, 16.0);
            if tool(ui, "save", "Save (Ctrl+S)", true).clicked() {
                self.save(false);
            }
            if tool(ui, "undo-2", "Undo (Ctrl+Z)", self.ed.hist.can_undo()).clicked() {
                self.ed.undo();
            }
            if tool(ui, "redo-2", "Redo (Ctrl+Shift+Z)", self.ed.hist.can_redo()).clicked() {
                self.ed.redo();
            }
            widgets::vsep(ui, 16.0);
            ui.add_space(3.0);
            let name = self
                .ed
                .doc()
                .data
                .get("name")
                .and_then(|n| n.as_str())
                .filter(|n| !n.is_empty())
                .unwrap_or(if scene_mode { "Scene" } else { "Event" })
                .to_string();
            let tip = self.ed.file.path.as_ref().map_or("Not saved yet: Save asks where".to_string(), |p| p.display().to_string());
            ui.spacing_mut().item_spacing.x = 7.0;
            let shown = ui.add(egui::Label::new(widgets::one_line(&name, theme::semibold(12.5), p.text, 180.0)).selectable(false));
            if roomy {
                ui.add(egui::Label::new(widgets::one_line(&self.ed.file.name, theme::mono_regular(10.5), p.text3, 220.0)).selectable(false))
                    .on_hover_text(&tip);
            }
            shown.on_hover_text(tip);
            if self.ed.dirty() {
                let (dot, resp) = ui.allocate_exact_size(Vec2::splat(6.0), Sense::hover());
                ui.painter().rect_filled(dot, 2.0, p.lav);
                resp.on_hover_text("Unsaved changes");
            }
            ui.add_space(5.0);
        });

        // What runs it, whether it is valid, and help.
        let right = pill(ctx, "bar-status", Align2::RIGHT_TOP, egui::pos2(screen.right() - GAP, y), false, |ui| {
            if scene_mode {
                if screen.width() >= 1180.0 {
                    ui.add_space(8.0);
                    ui.spacing_mut().item_spacing.x = 7.0;
                    ui.add(icon("clapperboard", 14.0, p.text2));
                    ui.add(egui::Label::new(RichText::new("Strand Stage").color(p.text)).selectable(false)).on_hover_text("Scene files run on Strand Stage");
                    ui.spacing_mut().item_spacing.x = 2.0;
                    ui.add_space(3.0);
                    widgets::vsep(ui, 16.0);
                }
            } else {
                ui.add_space(8.0);
                ui.add(egui::Label::new(RichText::new("Engine").color(p.text2)).selectable(false)).on_hover_text("Which engine's nodes the document uses");
                ui.add_space(2.0);
                let title = self.ed.catalog().title.clone();
                let engine = face(ui, None, &title, &format!("Engine: {title}"));
                menu(&engine).show(|ui| {
                    widgets::menu_width(ui, 210.0);
                    ui.spacing_mut().item_spacing.y = 1.0;
                    for c in self.ed.catalogs.clone() {
                        if menu_choice(ui, self.ed.engine == c.engine, &c.title, false).on_hover_text(&c.note).clicked() {
                            self.ed.engine = c.engine.clone();
                        }
                    }
                });
                widgets::vsep(ui, 16.0);
            }
            let n = self.ed.problems().len();
            if validity(ui, n).clicked() {
                self.tab = DrawerTab::Problems;
                self.drawer_open = true;
            }
            if tool(ui, "circle-help", "Keys and tips", true).clicked() {
                self.show_help = true;
            }
        });

        // Play, in the middle; pushed aside when the window is too narrow for the three.
        if scene_mode {
            let id = "bar-play";
            let width = ctx.memory(|m| m.area_rect(egui::Id::unique(id))).map_or(240.0, |r| r.width());
            let least = left.right() + GAP + width / 2.0;
            let most = right.left() - GAP - width / 2.0;
            let x = screen.center().x.min(most).max(least);
            pill(ctx, id, Align2::CENTER_TOP, egui::pos2(x.round(), y), false, |ui| {
                let playing = self.ed.playing.is_some();
                let clicked = if playing {
                    Btn::new("Stop", Look::Danger).icon("square").key("F5").tip("Stop the game (F5)").show(ui).clicked()
                } else {
                    Btn::new("Play", Look::Primary).icon("play").key("F5").tip("Save the scene and play it (F5)").show(ui).clicked()
                };
                if clicked {
                    self.play();
                }
                ui.add_space(4.0);
                let current = self.ed.player_info().map(|p| p.detail.clone()).unwrap_or_default();
                let player = face(ui, Some("monitor-play"), self.ed.player.title(), &format!("Player: {}", self.ed.player.title())).on_hover_text(current);
                menu(&player).show(|ui| {
                    widgets::menu_width(ui, 220.0);
                    ui.spacing_mut().item_spacing.y = 1.0;
                    ui.horizontal(|ui| {
                        ui.add_space(8.0);
                        widgets::micro(ui, "Play with");
                    });
                    ui.add_space(3.0);
                    for info in self.ed.players.clone() {
                        let label = if info.available { info.title.clone() } else { format!("{} (not found)", info.title) };
                        if menu_choice(ui, self.ed.player == info.id, &label, false).on_hover_text(&info.detail).clicked() {
                            self.ed.player = info.id;
                        }
                    }
                });
            });
        }
    }

    /// The drawer: its tabs, where its content is, and the content.
    fn drawer(&mut self, ctx: &egui::Context, rect: Rect, screen: Rect) {
        let p = theme::p();
        let scene_mode = self.ed.doc().kind == DocKind::Scene;
        let open = self.drawer_open || !scene_mode;
        egui::Area::new(egui::Id::unique("drawer")).order(egui::Order::Middle).fixed_pos(rect.min).constrain(false).show(ctx, |ui| {
            widgets::glass(theme::R_PANEL).show(ui, |ui| {
                let (area, _) = ui.allocate_exact_size(rect.size() - Vec2::splat(2.0), Sense::hover());
                // Its top edge can be dragged to make it taller.
                if scene_mode && open {
                    let grip = Rect::from_min_max(egui::pos2(area.left() + 24.0, area.top()), egui::pos2(area.right() - 24.0, area.top() + 5.0));
                    let resp = ui.interact(grip, ui.scope_id().with("drawer-height"), Sense::drag()).on_hover_cursor(egui::CursorIcon::ResizeVertical);
                    if resp.dragged() {
                        ctx.set_cursor_icon(egui::CursorIcon::ResizeVertical);
                        let height = (rect.height() - resp.drag_delta().y).clamp(150.0, (screen.height() * 0.7).max(150.0));
                        self.drawer_height = Some(height);
                    }
                }
                let head = Rect::from_min_size(area.min, Vec2::new(area.width(), DRAWER_HEAD));
                ui.scope_builder(egui::UiBuilder::new().max_rect(head.shrink2(Vec2::new(6.0, 0.0))).layout(egui::Layout::left_to_right(Align::Center)), |ui| {
                    ui.spacing_mut().item_spacing.x = 2.0;
                    let events_count = self.ed.selection().and_then(|at| {
                        let o = strand_model::scene::object_at(self.ed.scene()?, &at)?;
                        Some(o.get("events").and_then(|e| e.as_array()).map_or(0, Vec::len))
                    });
                    let problems = self.ed.problems().len();
                    let tabs = [
                        (DrawerTab::Events, if scene_mode { "Events" } else { "Event" }, events_count, false),
                        (DrawerTab::Problems, "Problems", Some(problems), problems > 0),
                        (DrawerTab::Output, "Output", (!self.ed.output.is_empty()).then_some(self.ed.output.len()), false),
                    ];
                    for (tab, label, count, alert) in tabs {
                        if !scene_mode && tab == DrawerTab::Output {
                            continue;
                        }
                        if widgets::tab(ui, label, count, open && self.tab == tab, alert).clicked() {
                            self.tab = tab;
                            self.drawer_open = true;
                        }
                    }
                    ui.with_layout(egui::Layout::right_to_left(Align::Center), |ui| {
                        if scene_mode {
                            let (name, tip) = if open { ("chevron-down", "Hide the drawer") } else { ("chevron-up", "Show the drawer") };
                            if widgets::tool_small(ui, name, tip, true).clicked() {
                                self.drawer_open = !open;
                            }
                        }
                        if scene_mode && open && self.tab == DrawerTab::Events {
                            let parts = events::breadcrumb(&self.ed);
                            ui.add_space(6.0);
                            ui.with_layout(egui::Layout::left_to_right(Align::Center), |ui| {
                                // Pushed to the right: the room that is left goes before it.
                                let width: f32 =
                                    parts.iter().map(|part| ui.painter().layout_no_wrap(part.clone(), theme::body(), p.text).size().x + 20.0).sum();
                                ui.add_space((ui.available_width() - width).max(8.0));
                                widgets::crumbs(ui, &parts);
                            });
                        }
                    });
                });
                if !open {
                    return;
                }
                ui.painter().hline(area.x_range(), head.bottom() + 0.5, Stroke::new(1.0, p.hair));
                let body = Rect::from_min_max(egui::pos2(area.left(), head.bottom() + 1.0), area.max);
                match self.tab {
                    DrawerTab::Events if scene_mode => events::object_events(ui, &mut self.ed, body),
                    DrawerTab::Events => events::document(ui, &mut self.ed, body),
                    DrawerTab::Problems => panels::problems(ui, &mut self.ed, body),
                    DrawerTab::Output => panels::output(ui, &mut self.ed, body),
                }
            });
        });
    }

    fn dialogs(&mut self, ctx: &egui::Context) {
        let p = theme::p();
        if let Some(request) = self.ed.shared.pick.clone() {
            let catalog = self.ed.catalog().clone();
            let mut crumbs = if matches!(request.owner, events::Owner::Document) { vec![] } else { events::breadcrumb(&self.ed) };
            crumbs.truncate(2);
            match picker::show(ctx, &catalog, &request, &crumbs) {
                picker::Outcome::Open => {}
                picker::Outcome::Cancel => self.ed.shared.pick = None,
                picker::Outcome::Choose(node) => {
                    self.ed.shared.pick = None;
                    if let Some(path) = self.ed.edit_entry(&request.owner, |entry| events::place(entry, &request, &node)) {
                        match &request.target {
                            // A new step shows its fields; a new Signal value opens where it is.
                            events::PickTarget::Append(_) => self.ed.shared.node = Some((request.owner.clone(), path)),
                            events::PickTarget::Set(_) => {
                                self.ed.shared.open.insert(events::value_id(&request.owner, &path));
                            }
                        }
                    }
                }
            }
        }
        if self.confirm_close {
            let name = self.ed.file.name.clone();
            let (_, dismissed) = dialog(ctx, "unsaved", 380.0, "Unsaved changes", |ui| {
                ui.label(RichText::new(format!("Save the changes to {name} before closing?")).color(p.text2));
                ui.add_space(8.0);
                ui.horizontal(|ui| {
                    ui.spacing_mut().item_spacing.x = 8.0;
                    if Btn::new("Save", Look::Primary).show(ui).clicked() && self.save(false) {
                        self.allow_close = true;
                        ctx.send_viewport_cmd(egui::ViewportCommand::Close);
                    }
                    if Btn::new("Don't save", Look::Quiet).show(ui).clicked() {
                        self.allow_close = true;
                        self.discard_draft = true;
                        ctx.send_viewport_cmd(egui::ViewportCommand::Close);
                    }
                    if Btn::new("Cancel", Look::Quiet).show(ui).clicked() {
                        self.confirm_close = false;
                    }
                });
            });
            if dismissed {
                self.confirm_close = false;
            }
        }
        if let Some(draft) = self.pending_draft.clone() {
            let name = Editor::draft_name(&draft).unwrap_or_default();
            let (_, dismissed) = dialog(ctx, "draft", 400.0, "Unsaved changes found", |ui| {
                ui.label(RichText::new(format!("Strand Editor closed with unsaved changes to {name}. Restore them?")).color(p.text2));
                ui.add_space(8.0);
                ui.horizontal(|ui| {
                    ui.spacing_mut().item_spacing.x = 8.0;
                    if Btn::new("Restore", Look::Primary).show(ui).clicked() {
                        if self.ed.restore_draft(&draft) {
                            self.ed.say(format!("Restored the unsaved changes to {name}"), false);
                        }
                        self.pending_draft = None;
                    }
                    if Btn::new("Discard", Look::Quiet).show(ui).clicked() {
                        self.pending_draft = None;
                    }
                });
            });
            if dismissed {
                self.pending_draft = None;
            }
        }
        if self.show_help {
            let (close, dismissed) = dialog(ctx, "help", 560.0, "Keys and tips", |ui| {
                ui.label(
                    RichText::new("Strand Editor edits scene files (strand.scene/0) and Event documents (strand.event/0). Files stay on your computer.")
                        .color(p.text2),
                );
                ui.add_space(4.0);
                ui.spacing_mut().item_spacing.y = 5.0;
                for (keys, what) in [
                    (&["Ctrl+Z", "Ctrl+Shift+Z"][..], "Undo, redo"),
                    (&["Ctrl+S", "Ctrl+Shift+S", "Ctrl+O"][..], "Save, save as, open"),
                    (&["Ctrl+D", "Del"][..], "Duplicate or delete the selected object; Del removes the selected step first"),
                    (&["Arrows"][..], "Nudge the selected object (Shift: 10 px)"),
                    (&["Drag"][..], "Move an object (Shift snaps to 10 px); drag the world to pan, wheel to zoom"),
                    (&["F5"][..], "Save the scene and play it, or stop it"),
                    (&["Esc"][..], "Let go of the step, then of the object"),
                ] {
                    ui.horizontal(|ui| {
                        ui.spacing_mut().item_spacing.x = 4.0;
                        ui.allocate_ui_with_layout(Vec2::new(214.0, 20.0), egui::Layout::left_to_right(Align::Center), |ui| {
                            ui.set_min_width(214.0);
                            for k in keys {
                                widgets::kbd(ui, k);
                            }
                        });
                        ui.add(egui::Label::new(RichText::new(what).color(p.text)).wrap());
                    });
                }
                ui.add_space(4.0);
                ui.label(
                    RichText::new(
                        "Play runs the scene with the player you pick, MonoGame (strand-play) or LÖVE, from the scene's folder, so relative sprite paths work.",
                    )
                    .color(p.text2),
                );
                widgets::hint(
                    ui,
                    concat!(
                        "Strand Editor ",
                        env!("CARGO_PKG_VERSION"),
                        ". Fonts: Inter and JetBrains Mono (SIL Open Font License 1.1). Icons: Lucide (ISC License)."
                    ),
                );
                ui.add_space(8.0);
                Btn::new("Close", Look::Quiet).key("Esc").show(ui).clicked()
            });
            if close || dismissed {
                self.show_help = false;
            }
        }
    }

    fn toast(&mut self, ctx: &egui::Context, top: f32) {
        let Some(t) = self.ed.toast.clone() else { return };
        if std::time::Instant::now() > t.until {
            self.ed.toast = None;
            return;
        }
        let p = theme::p();
        ctx.request_repaint_after(std::time::Duration::from_millis(250));
        let x = ctx.content_rect().center().x;
        egui::Area::new(egui::Id::unique("toast"))
            .order(egui::Order::Foreground)
            .pivot(Align2::CENTER_TOP)
            .fixed_pos(egui::pos2(x, top))
            .interactable(false)
            .show(ctx, |ui| {
                widgets::glass(theme::R_PILL).fill(p.glass_solid).inner_margin(egui::Margin::symmetric(12, 8)).show(ui, |ui| {
                    ui.set_max_width(460.0);
                    ui.horizontal_wrapped(|ui| {
                        ui.spacing_mut().item_spacing.x = 8.0;
                        let (name, tint) = if t.error { ("triangle-alert", p.danger) } else { ("info", p.lav) };
                        ui.add(icon(name, 14.0, tint));
                        ui.label(RichText::new(&t.text).color(p.text));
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

        // What asked to be seen: an Event chosen in the Inspector, a player that failed.
        if std::mem::take(&mut self.ed.shared.reveal) {
            self.tab = DrawerTab::Events;
            self.drawer_open = true;
        }
        if std::mem::take(&mut self.ed.show_output) {
            self.tab = DrawerTab::Output;
            self.drawer_open = true;
        }

        let screen = ctx.content_rect();
        let scene_mode = self.ed.doc().kind == DocKind::Scene;
        if !scene_mode && self.tab == DrawerTab::Output {
            self.tab = DrawerTab::Events;
        }
        let places = self.places(screen, scene_mode);

        // The world, behind everything.
        egui::CentralPanel::default().frame(egui::Frame::new()).show(ui, |ui| {
            if scene_mode {
                scene_view::show(ui, &mut self.ed, &mut self.view, places.free);
            } else {
                ui.painter().rect_filled(ui.max_rect(), 0.0, theme::world(theme::color("#1F1F24")));
            }
        });

        self.top_bar(&ctx, screen);
        if scene_mode {
            let room = places.drawer.top() - GAP - places.top;
            if self.show_hierarchy {
                float(&ctx, "hierarchy", Align2::LEFT_TOP, egui::pos2(screen.left() + GAP, places.top), theme::R_PANEL, |ui| {
                    ui.set_width(hierarchy::WIDTH - 2.0);
                    // An Area offers only the height it had last frame: let it grow into the room.
                    ui.set_max_height(room);
                    ui.spacing_mut().item_spacing.y = 0.0;
                    hierarchy::show(ui, &mut self.ed, &mut self.hierarchy, room - 80.0);
                });
            }
            if self.show_inspector {
                float(&ctx, "inspector", Align2::RIGHT_TOP, egui::pos2(screen.right() - GAP, places.top), theme::R_PANEL, |ui| {
                    ui.set_width(inspector::WIDTH - 2.0);
                    ui.set_max_height(room);
                    ui.spacing_mut().item_spacing.y = 0.0;
                    inspector::show(ui, &mut self.ed, room - 2.0);
                });
            }
            let at = egui::pos2(places.free.center().x.round(), places.drawer.top() - GAP);
            pill(&ctx, "scene-tools", Align2::CENTER_BOTTOM, at, true, |ui| scene_view::tools(ui, &mut self.view));
        }
        self.drawer(&ctx, places.drawer, screen);
        self.dialogs(&ctx);
        self.toast(&ctx, places.top);
    }

    fn save(&mut self, storage: &mut dyn eframe::Storage) {
        storage.set_string(ENGINE_KEY, self.ed.engine.clone());
        storage.set_string(PLAYER_KEY, if self.ed.player == PlayerKind::Love { "love" } else { "monogame" }.into());
        storage.set_string(THEME_KEY, if self.mode == Mode::Day { "day" } else { "night" }.into());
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

    fn harness_sized(width: f32, height: f32) -> Harness<'static, App> {
        let mut h = Harness::builder().with_size(egui::vec2(width, height)).with_accessibility_check(false).build_eframe(|cc| App::new(cc, None));
        h.run();
        h
    }

    fn harness() -> Harness<'static, App> {
        harness_sized(1400.0, 860.0)
    }

    #[test]
    fn shows_the_basics_scene_and_selects_from_the_tree() {
        let mut h = harness();
        h.get_by_label("Hierarchy");
        h.get_by_label("Global variables");
        h.get_by_label("Play");
        h.get_by_label("Valid");
        assert!(h.query_by_label("Transform").is_none());
        h.get_by_label("Door").click();
        h.run();
        assert_eq!(h.state().ed.selection(), Some(vec![5]));
        h.get_by_label("Transform");
        h.get_by_label("Collider and tags");
        // The Inspector's section and the drawer's tab.
        assert_eq!(h.query_all_by_label("Events").count(), 2);
        h.get_by_label("Events of Door");
    }

    #[test]
    fn the_drawer_shows_the_selected_objects_event_as_steps() {
        let mut h = harness();
        h.state_mut().ed.selected = Some(vec![5]);
        h.run();
        h.get_by_label("When");
        h.get_by_label("Do");
        let triggers = |h: &Harness<'static, App>| {
            let scene = h.state().ed.scene().unwrap().clone();
            strand_model::scene::object_at(&scene, &[5]).unwrap()["events"][0]["document"]["triggers"].as_array().unwrap().len()
        };
        let before = triggers(&h);
        assert!(before > 0);
        // A step is selected with a click: its fields show, and Delete removes it, not the object.
        let first = h.state().ed.scene().unwrap()["objects"][5]["events"][0]["document"]["triggers"][0].clone();
        let catalog = h.state().ed.catalog().clone();
        let label = strand_model::summary::sentence(Some(&first), &strand_model::summary::DisplayContext { catalog: &catalog, references: &[] });
        h.get_by_label(&label).click();
        h.run();
        assert!(h.state().selected_node().is_some());
        h.key_press(Key::Delete);
        h.run();
        assert_eq!(triggers(&h), before - 1);
        assert_eq!(h.state().ed.selection(), Some(vec![5]));
        h.key_press_modifiers(Modifiers::COMMAND, Key::Z);
        h.run();
        assert_eq!(triggers(&h), before);
    }

    #[test]
    fn adds_and_deletes_objects_with_undo() {
        let mut h = harness();
        let count = strand_model::scene::roots(h.state().ed.scene().unwrap()).len();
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

    fn new_event_document(h: &mut Harness<'static, App>) {
        h.get_by_label("File").click();
        h.run();
        h.get_by_label("New Event document").click();
        h.run();
        assert_eq!(h.state().ed.doc().kind, DocKind::Event);
    }

    #[test]
    fn new_event_documents_show_when_and_do_and_the_engine() {
        let mut h = harness();
        new_event_document(&mut h);
        h.get_by_label("When");
        h.get_by_label("Do");
        h.get_by_label("Engine");
        assert!(h.query_by_label("Hierarchy").is_none());
        assert!(h.query_by_label("Play").is_none());
    }

    #[test]
    fn picks_a_trigger_and_an_instruction_by_search() {
        let mut h = harness();
        new_event_document(&mut h);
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
        // The new step is the selected one.
        assert!(h.state().selected_node().is_some());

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

    #[test]
    fn the_drawer_hides_and_its_tabs_bring_it_back() {
        // Tall enough for the Inspector to show its Events section without scrolling.
        let mut h = harness_sized(1400.0, 1000.0);
        assert!(h.state().drawer_open);
        h.get_by_label("Hide the drawer").click();
        h.run();
        assert!(!h.state().drawer_open);
        assert!(h.query_by_label("No problems: the document is valid for its engine.").is_none());
        h.get_by_label("Problems").click();
        h.run();
        assert!(h.state().drawer_open);
        assert_eq!(h.state().tab, DrawerTab::Problems);
        // The Inspector's Event rows show the Events again.
        h.state_mut().ed.selected = Some(vec![5]);
        h.run();
        let name = h.state().ed.scene().unwrap()["objects"][5]["events"][0]["document"]["name"].as_str().unwrap().to_string();
        h.get_by_label(&format!("Show the Event {name}")).click();
        h.run();
        assert_eq!(h.state().tab, DrawerTab::Events);
    }

    #[test]
    fn both_themes_and_a_small_window_draw() {
        let mut h = harness_sized(1040.0, 620.0);
        h.state_mut().ed.selected = Some(vec![5]);
        h.run();
        h.get_by_label("View").click();
        h.run();
        h.get_by_label("Day").click();
        h.run();
        assert_eq!(h.state().mode, Mode::Day);
        h.get_by_label("Transform");
        // The theme is one for the whole program: put it back for the other tests.
        let ctx = h.ctx.clone();
        h.state_mut().set_mode(&ctx, Mode::Night);
        h.run();
        assert_eq!(theme::mode(), Mode::Night);
    }
}
