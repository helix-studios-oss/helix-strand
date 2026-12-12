//! The type picker: a searchable list of the catalog's Triggers, Instructions, Conditions or Signals,
//! grouped by module and category with their icons, and an info pane for the highlighted one. Arrows move,
//! Enter picks, Esc closes.

use super::events::PickRequest;
use crate::icons::icon;
use crate::theme;
use egui::{Key, Modifiers, RichText, Ui};
use strand_model::catalog::{readable, returns_compatible};
use strand_model::{Catalog, NodeDesc};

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
    out.sort_by(|a, b| {
        let order = |d: &NodeDesc| (d.module() != "core", theme::module_info(d.module()).name, d.category().to_string(), d.title.clone());
        order(a).cmp(&order(b))
    });
    out
}

pub fn show(ctx: &egui::Context, catalog: &Catalog, request: &PickRequest) -> Outcome {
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
    let modal = egui::Modal::new(id.with("modal")).show(ctx, |ui| {
        ui.set_width(720.0);
        ui.horizontal(|ui| {
            ui.add(icon(kind_icon(request), 18.0, theme::kind_color(request.kind)));
            ui.label(RichText::new(&request.title).heading());
            ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                if super::widgets::tool(ui, "x", "Close (Esc)", true).clicked() {
                    outcome = Outcome::Cancel;
                }
            });
        });
        ui.add_space(4.0);
        let search = ui.add(egui::TextEdit::singleline(&mut state.query).hint_text("Search by name, module or category").desired_width(f32::INFINITY));
        if !state.focused {
            search.request_focus();
            state.focused = true;
        }
        if search.changed() {
            state.selected = 0;
        }
        ui.add_space(6.0);
        ui.horizontal_top(|ui| {
            ui.allocate_ui_with_layout(egui::vec2(380.0, 420.0), egui::Layout::top_down(egui::Align::Min), |ui| {
                ui.set_min_height(420.0);
                egui::ScrollArea::vertical().id_salt("picker-list").auto_shrink([false, false]).max_height(420.0).show(ui, |ui| {
                    if list.is_empty() {
                        ui.label(RichText::new("Nothing matches.").color(theme::MUTED));
                    }
                    let mut group = String::new();
                    for (i, d) in list.iter().enumerate() {
                        let module = theme::module_info(d.module());
                        let g = format!("{} › {}", module.name, readable(d.category()));
                        if g != group {
                            ui.add_space(4.0);
                            ui.horizontal(|ui| {
                                ui.add(icon(&module.icon, 12.0, theme::color(&module.color)));
                                ui.label(RichText::new(&g).small().color(theme::MUTED));
                            });
                            group = g;
                        }
                        let selected = i == state.selected;
                        let r = row(ui, d, selected);
                        if selected && moved {
                            r.scroll_to_me(Some(egui::Align::Center));
                        }
                        if r.hovered() && ui.input(|i| i.pointer.delta() != egui::Vec2::ZERO) {
                            state.selected = i;
                        }
                        if r.clicked() {
                            outcome = Outcome::Choose((*d).clone());
                        }
                    }
                });
            });
            let (line, _) = ui.allocate_exact_size(egui::vec2(1.0, 420.0), egui::Sense::hover());
            ui.painter().rect_filled(line, 0.0, theme::LINE);
            ui.allocate_ui_with_layout(egui::vec2(300.0, 420.0), egui::Layout::top_down(egui::Align::Min), |ui| {
                ui.set_width(300.0);
                if let Some(d) = list.get(state.selected) {
                    info(ui, d);
                }
            });
        });
        ui.add_space(4.0);
        ui.label(
            RichText::new(format!("{} of {} · Up and Down move · Enter adds · Esc closes", list.len(), catalog.of_kind(request.kind).count()))
                .small()
                .color(theme::MUTED),
        );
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

fn kind_icon(request: &PickRequest) -> &'static str {
    match request.kind {
        strand_model::Kind::Trigger => "zap",
        strand_model::Kind::Instruction => "play",
        strand_model::Kind::Condition => "git-branch",
        strand_model::Kind::Signal => "radio",
    }
}

fn row(ui: &mut Ui, d: &NodeDesc, selected: bool) -> egui::Response {
    let fill = if selected { theme::BRAND.gamma_multiply(0.45) } else { egui::Color32::TRANSPARENT };
    let frame = egui::Frame::new().fill(fill).corner_radius(4).inner_margin(egui::Margin::symmetric(6, 3)).show(ui, |ui| {
        ui.set_width(ui.available_width());
        ui.horizontal(|ui| {
            ui.add(icon(d.icon.as_deref().unwrap_or("circle"), 15.0, theme::node_color(Some(d), &d.id)));
            ui.label(&d.title);
        });
    });
    ui.interact(frame.response.rect, ui.scope_id().with(("pick", &d.id)), egui::Sense::click()).on_hover_cursor(egui::CursorIcon::PointingHand)
}

fn info(ui: &mut Ui, d: &NodeDesc) {
    ui.horizontal(|ui| {
        ui.add(icon(d.icon.as_deref().unwrap_or("circle"), 20.0, theme::node_color(Some(d), &d.id)));
        ui.label(RichText::new(&d.title).strong().size(15.0));
    });
    ui.label(RichText::new(&d.id).small().monospace().color(theme::MUTED));
    ui.add_space(6.0);
    if let Some(desc) = &d.description {
        ui.label(desc);
        ui.add_space(6.0);
    }
    if !d.params.is_empty() {
        ui.label(RichText::new("Fields").small().color(theme::MUTED));
        for p in &d.params {
            ui.horizontal_wrapped(|ui| {
                ui.label(RichText::new(readable(&p.name)).strong());
                ui.label(RichText::new(format!("{:?}", p.ty).to_lowercase()).small().color(theme::MUTED));
            });
            if let Some(desc) = &p.description {
                ui.label(RichText::new(desc).small());
            }
        }
    }
    if let Some(r) = d.returns {
        ui.add_space(4.0);
        ui.label(RichText::new(format!("Returns {}", format!("{r:?}").to_lowercase())).small().color(theme::MUTED));
    }
}
