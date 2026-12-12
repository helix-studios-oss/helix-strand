//! The type picker: a searchable list of the catalog's Triggers, Instructions, Conditions or Signals,
//! grouped by module and category with their icons, and a pane that tells what the highlighted one does,
//! how it reads and which fields it has. Arrows move, Enter adds, Esc closes.

use super::events::{sentence_job, PickRequest};
use super::widgets;
use crate::icons::icon;
use crate::theme;
use egui::{Key, Modifiers, Rect, RichText, Role, Sense, Stroke, StrokeKind, Ui, Vec2, WidgetInfo};
use strand_model::catalog::{readable, returns_compatible};
use strand_model::summary::{display, DisplayContext};
use strand_model::{Catalog, Json, NodeDesc};

pub enum Outcome {
    Open,
    Cancel,
    Choose(NodeDesc),
}

#[derive(Clone, Default)]
struct State {
    query: String,
    selected: usize,
    focused: bool,
}

const WIDTH: f32 = 800.0;
const LIST: f32 = 380.0;
const HEIGHT: f32 = 410.0;

fn haystack(d: &NodeDesc) -> String {
    let module = theme::module_info(d.module()).name;
    format!("{} {} {} {} {}", d.title, d.id, module, d.category(), d.description.as_deref().unwrap_or("")).to_lowercase()
}

/// The nodes the request can take, matching `query`, in the order they are listed.
pub fn matches<'a>(catalog: &'a Catalog, request: &PickRequest, query: &str) -> Vec<&'a NodeDesc> {
    let terms: Vec<String> = query.split_whitespace().map(str::to_lowercase).collect();
    let mut out: Vec<&NodeDesc> = catalog
        .of_kind(request.kind)
        .filter(|d| d.deprecated.is_none())
        .filter(|d| request.param_type.is_none_or(|t| returns_compatible(d.returns, t)))
        .filter(|d| {
            // Each term starts a word: "move" finds "Keep moving" but not "Removes".
            let h = haystack(d);
            let words: Vec<&str> = h.split(|c: char| !c.is_alphanumeric()).filter(|w| !w.is_empty()).collect();
            terms.iter().all(|t| words.iter().any(|w| w.starts_with(t.as_str())))
        })
        .collect();
    // With a search, the names that are the search or start with it come first: "if" finds If before Else if.
    let q = query.trim().to_lowercase();
    let rank = |d: &NodeDesc| {
        let title = d.title.to_lowercase();
        match () {
            _ if q.is_empty() => 0,
            _ if title == q => 0,
            _ if title.starts_with(&q) => 1,
            _ => 2,
        }
    };
    out.sort_by(|a, b| {
        let order = |d: &NodeDesc| (rank(d), d.module() != "core", theme::module_info(d.module()).name, d.category().to_string(), d.title.clone());
        order(a).cmp(&order(b))
    });
    out
}

/// The search field: an icon, the query and a lavender edge while it has the keyboard.
fn search(ui: &mut Ui, query: &mut String, focus: bool) -> egui::Response {
    let p = theme::p();
    let (rect, _) = ui.allocate_exact_size(Vec2::new(ui.available_width(), 36.0), Sense::hover());
    ui.painter().rect_filled(rect, theme::R_BUTTON, p.field);
    icon("search", 15.0, p.text2).paint_at(ui, Rect::from_center_size(egui::pos2(rect.left() + 20.0, rect.center().y), Vec2::splat(15.0)));
    let inner = Rect::from_min_max(egui::pos2(rect.left() + 34.0, rect.top()), rect.max);
    let edit = egui::TextEdit::singleline(query)
        .hint_text(RichText::new("Search by name, module or category").color(p.text3))
        .font(egui::FontId::proportional(13.5))
        .frame(egui::Frame::NONE)
        .margin(egui::Margin::symmetric(0, 0))
        .align(egui::Align2::LEFT_CENTER);
    let resp = ui.put(inner, edit);
    if focus {
        resp.request_focus();
    }
    if resp.has_focus() || focus {
        ui.painter().rect_stroke(rect, theme::R_BUTTON, Stroke::new(1.0, p.lav), StrokeKind::Inside);
    }
    resp
}

fn row(ui: &mut Ui, d: &NodeDesc, selected: bool) -> egui::Response {
    let p = theme::p();
    let (rect, resp) = ui.allocate_exact_size(Vec2::new(ui.available_width(), theme::STEP), Sense::click());
    if ui.is_rect_visible(rect) {
        if selected {
            ui.painter().rect_filled(rect, theme::R_ROW, p.raise2);
        } else if resp.hovered() {
            ui.painter().rect_filled(rect, theme::R_ROW, p.raise1);
        }
        let y = rect.center().y;
        let name = d.icon.as_deref().unwrap_or("circle");
        icon(name, 14.0, theme::node_color(Some(d), &d.id)).paint_at(ui, Rect::from_center_size(egui::pos2(rect.left() + 15.0, y), Vec2::splat(14.0)));
        let (font, color) = if selected { (theme::semibold(12.5), p.text) } else { (theme::body(), p.text2) };
        let room = rect.width() - 31.0 - if selected { 34.0 } else { 8.0 };
        let galley = ui.painter().layout_job(widgets::one_line(&d.title, font, color, room));
        ui.painter().galley(egui::pos2(rect.left() + 31.0, y - galley.size().y / 2.0), galley, color);
        if selected {
            // Enter adds this one.
            let key = Rect::from_center_size(egui::pos2(rect.right() - 18.0, y), Vec2::new(22.0, 18.0));
            ui.painter().rect_filled(key, theme::R_KEY, p.raise2);
            icon("corner-down-right", 12.0, p.text2).paint_at(ui, Rect::from_center_size(key.center(), Vec2::splat(12.0)));
        }
    }
    resp.widget_info(|| WidgetInfo::selected(Role::ListItem, true, selected, &d.title));
    resp.on_hover_cursor(egui::CursorIcon::PointingHand)
}

/// What the highlighted node does, how it reads once added, and its fields.
fn info(ui: &mut Ui, catalog: &Catalog, d: &NodeDesc) {
    let p = theme::p();
    ui.spacing_mut().item_spacing.y = 0.0;
    ui.horizontal(|ui| {
        ui.spacing_mut().item_spacing.x = 12.0;
        let (tile, _) = ui.allocate_exact_size(Vec2::splat(36.0), Sense::hover());
        ui.painter().rect_filled(tile, 9.0, p.raise1);
        icon(d.icon.as_deref().unwrap_or("circle"), 18.0, theme::node_color(Some(d), &d.id))
            .paint_at(ui, Rect::from_center_size(tile.center(), Vec2::splat(18.0)));
        ui.vertical(|ui| {
            ui.spacing_mut().item_spacing.y = 2.0;
            ui.add(egui::Label::new(RichText::new(&d.title).font(theme::semibold(15.0)).color(p.text)).selectable(false));
            ui.add(egui::Label::new(RichText::new(&d.id).font(theme::mono_regular(10.5)).color(p.text3)).selectable(false));
        });
    });
    if let Some(desc) = &d.description {
        ui.add_space(14.0);
        ui.label(RichText::new(desc).size(13.0).color(p.text));
    }

    ui.add_space(16.0);
    widgets::micro(ui, "How it reads");
    ui.add_space(7.0);
    let node = Json::Object(d.new_node());
    let ctx = DisplayContext { catalog, references: &[] };
    let (line, _) = ui.allocate_exact_size(Vec2::new(ui.available_width(), 34.0), Sense::hover());
    ui.painter().rect_filled(line, theme::R_BUTTON, p.field);
    icon(d.icon.as_deref().unwrap_or("circle"), 14.0, theme::node_color(Some(d), &d.id))
        .paint_at(ui, Rect::from_center_size(egui::pos2(line.left() + 19.0, line.center().y), Vec2::splat(14.0)));
    let mut job = sentence_job(&node, &ctx, p.text2, false);
    widgets::clip(&mut job, line.width() - 46.0);
    let galley = ui.painter().layout_job(job);
    ui.painter().galley(egui::pos2(line.left() + 35.0, line.center().y - galley.size().y / 2.0), galley, p.text2);

    let fields: Vec<_> = d.params.iter().collect();
    if !fields.is_empty() {
        ui.add_space(16.0);
        widgets::micro(ui, "Fields");
        ui.add_space(5.0);
        egui::ScrollArea::vertical().id_salt("picker-fields").auto_shrink([false, true]).show(ui, |ui| {
            for f in fields {
                let (rect, resp) = ui.allocate_exact_size(Vec2::new(ui.available_width(), 24.0), Sense::hover());
                let y = rect.center().y;
                let name = ui.painter().layout_job(widgets::one_line(&f.label(), theme::semibold(12.5), p.text, 108.0));
                ui.painter().galley(egui::pos2(rect.left(), y - name.size().y / 2.0), name, p.text);
                let ty = format!("{:?}", f.ty).to_lowercase();
                ui.painter().text(egui::pos2(rect.left() + 116.0, y), egui::Align2::LEFT_CENTER, ty, theme::mono_regular(10.5), p.text3);
                let what = match (&f.default, f.required) {
                    (Some(v), _) if !f.ty.is_list() => format!("Starts at {}", display(Some(f), Some(v), true, &ctx)),
                    (_, true) => "Needed".to_string(),
                    _ if f.ty.is_list() => "A list you fill in".to_string(),
                    _ => "Optional".to_string(),
                };
                let what = ui.painter().layout_job(widgets::one_line(&what, theme::body(), p.text2, rect.width() - 206.0));
                ui.painter().galley(egui::pos2(rect.left() + 206.0, y - what.size().y / 2.0), what, p.text2);
                if let Some(desc) = &f.description {
                    resp.on_hover_text(desc);
                }
            }
        });
    }
    if let Some(r) = d.returns {
        ui.add_space(12.0);
        widgets::hint(ui, &format!("Gives a {}", format!("{r:?}").to_lowercase()));
    }
}

/// The picker over everything else. `crumbs` says where the node goes.
pub fn show(ctx: &egui::Context, catalog: &Catalog, request: &PickRequest, crumbs: &[String]) -> Outcome {
    let p = theme::p();
    let id = egui::Id::unique("strand-picker");
    let mut state = ctx.data(|d| d.get_temp::<State>(id)).unwrap_or_default();
    let mut outcome = Outcome::Open;
    let list = matches(catalog, request, &state.query);
    let (up, down, enter) = ctx.input_mut(|i| {
        (i.consume_key(Modifiers::NONE, Key::ArrowUp), i.consume_key(Modifiers::NONE, Key::ArrowDown), i.consume_key(Modifiers::NONE, Key::Enter))
    });
    if down && state.selected + 1 < list.len() {
        state.selected += 1;
    }
    if up && state.selected > 0 {
        state.selected -= 1;
    }
    state.selected = state.selected.min(list.len().saturating_sub(1));
    if enter {
        if let Some(d) = list.get(state.selected) {
            outcome = Outcome::Choose((*d).clone());
        }
    }
    let moved = up || down;
    let frame = widgets::glass(theme::R_PANEL).shadow(egui::Shadow { offset: [0, 24], blur: 70, spread: 0, color: p.shadow });
    let modal = egui::Modal::new(id.with("modal")).frame(frame).backdrop_color(p.scrim).show(ctx, |ui| {
        ui.set_width(WIDTH);
        ui.spacing_mut().item_spacing.y = 0.0;
        // Header: what is being added and where, then the search.
        egui::Frame::new().inner_margin(egui::Margin { left: 12, right: 12, top: 10, bottom: 12 }).show(ui, |ui| {
            ui.horizontal(|ui| {
                ui.set_min_height(30.0);
                ui.spacing_mut().item_spacing.x = 8.0;
                ui.add_space(8.0);
                let (dot, _) = ui.allocate_exact_size(Vec2::splat(7.0), Sense::hover());
                ui.painter().rect_filled(dot, 2.0, theme::kind_color(request.kind));
                ui.label(RichText::new(&request.title).font(theme::semibold(15.0)).color(p.text));
                ui.add_space(4.0);
                ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                    if widgets::tool(ui, "x", "Close (Esc)", true).clicked() {
                        outcome = Outcome::Cancel;
                    }
                    ui.with_layout(egui::Layout::left_to_right(egui::Align::Center), |ui| widgets::crumbs(ui, crumbs));
                });
            });
            ui.add_space(8.0);
            let field = search(ui, &mut state.query, !state.focused);
            state.focused = true;
            if field.changed() {
                state.selected = 0;
            }
        });
        widgets::hairline(ui);
        // The list and what the highlighted one is.
        ui.horizontal_top(|ui| {
            ui.spacing_mut().item_spacing.x = 0.0;
            ui.allocate_ui_with_layout(Vec2::new(LIST, HEIGHT), egui::Layout::top_down(egui::Align::Min), |ui| {
                ui.set_min_size(Vec2::new(LIST, HEIGHT));
                egui::ScrollArea::vertical().id_salt("picker-list").auto_shrink([false, false]).max_height(HEIGHT).show(ui, |ui| {
                    egui::Frame::new().inner_margin(egui::Margin { left: 8, right: 12, top: 6, bottom: 8 }).show(ui, |ui| {
                        ui.spacing_mut().item_spacing.y = 0.0;
                        if list.is_empty() {
                            ui.add_space(8.0);
                            ui.horizontal(|ui| {
                                ui.add_space(8.0);
                                widgets::hint(ui, "Nothing matches. Try fewer letters, or a module's name.");
                            });
                        }
                        let mut group = String::new();
                        for (i, d) in list.iter().enumerate() {
                            let module = theme::module_info(d.module());
                            let g = format!("{} › {}", module.name, readable(d.category()));
                            if g != group {
                                ui.allocate_ui_with_layout(Vec2::new(ui.available_width(), 26.0), egui::Layout::left_to_right(egui::Align::Center), |ui| {
                                    ui.spacing_mut().item_spacing.x = 6.0;
                                    ui.add_space(8.0);
                                    ui.add(icon(&module.icon, 12.0, theme::module_color(d.module())));
                                    widgets::micro_colored(ui, &module.name, p.text2);
                                    ui.add(icon("chevron-right", 10.0, p.text3));
                                    widgets::micro_colored(ui, &readable(d.category()), p.text2);
                                });
                                group = g;
                            }
                            let selected = i == state.selected;
                            let r = row(ui, d, selected);
                            if selected && moved {
                                r.scroll_to_me(Some(egui::Align::Center));
                            }
                            if r.hovered() && ui.input(|i| i.pointer.delta() != Vec2::ZERO) {
                                state.selected = i;
                            }
                            if r.clicked() {
                                outcome = Outcome::Choose((*d).clone());
                            }
                        }
                    });
                });
            });
            let (line, _) = ui.allocate_exact_size(Vec2::new(1.0, HEIGHT), Sense::hover());
            ui.painter().rect_filled(line, 0.0, p.hair);
            ui.allocate_ui_with_layout(Vec2::new(WIDTH - LIST - 1.0, HEIGHT), egui::Layout::top_down(egui::Align::Min), |ui| {
                ui.set_min_size(Vec2::new(WIDTH - LIST - 1.0, HEIGHT));
                egui::Frame::new().inner_margin(egui::Margin { left: 20, right: 20, top: 18, bottom: 12 }).show(ui, |ui| {
                    ui.set_width(ui.available_width());
                    if let Some(d) = list.get(state.selected) {
                        info(ui, catalog, d);
                    }
                });
            });
        });
        widgets::hairline(ui);
        // Footer: how many, and the keys.
        egui::Frame::new().inner_margin(egui::Margin::symmetric(16, 0)).show(ui, |ui| {
            ui.horizontal(|ui| {
                ui.set_min_height(40.0);
                ui.spacing_mut().item_spacing.x = 6.0;
                let total = catalog.of_kind(request.kind).filter(|d| d.deprecated.is_none()).count();
                ui.label(RichText::new(format!("{} of {total}", list.len())).color(p.text2));
                ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                    for (key, what) in [("Esc", "closes"), ("Enter", "adds")] {
                        ui.label(RichText::new(what).color(p.text2));
                        widgets::kbd(ui, key);
                        ui.add_space(8.0);
                    }
                    ui.label(RichText::new("move").color(p.text2));
                    widgets::kbd_icon(ui, "arrow-down");
                    ui.spacing_mut().item_spacing.x = 3.0;
                    widgets::kbd_icon(ui, "arrow-up");
                });
            });
        });
    });
    if modal.should_close() && matches!(outcome, Outcome::Open) {
        outcome = Outcome::Cancel;
    }
    if matches!(outcome, Outcome::Open) {
        ctx.data_mut(|d| d.insert_temp(id, state));
    } else {
        ctx.data_mut(|d| d.remove::<State>(id));
    }
    outcome
}
