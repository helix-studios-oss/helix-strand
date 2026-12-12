//! Events: an object's Event entries and Event documents, shown as sentence cards.

use super::widgets::{check, hint, tool};
use crate::icons::icon;
use crate::theme;
use egui::{CornerRadius, RichText, Stroke, Ui};
use strand_model::summary::{sentence_parts, DisplayContext, PartStyle};
use strand_model::validate::validate_event;
use strand_model::{Catalog, Json, JsonObject, Kind};

/// What the person did to an Event entry.
pub enum EntryAction {
    Up,
    Down,
    Duplicate,
    Remove,
    /// The entry changed; the merge key for quick edits of one field.
    Set(JsonObject, Option<String>),
}

fn part_color(style: PartStyle) -> egui::Color32 {
    match style {
        PartStyle::Text => theme::TEXT,
        PartStyle::Value => theme::VALUE,
        PartStyle::Signal => theme::SIGNAL,
        PartStyle::Object => theme::OBJECT,
        PartStyle::Missing => theme::MISSING,
        PartStyle::List => theme::MUTED,
    }
}

/// One node's sentence, colored by part.
pub fn sentence(ui: &mut Ui, node: &Json, ctx: &DisplayContext) {
    let mut job = egui::text::LayoutJob::default();
    let font = egui::TextStyle::Body.resolve(ui.style());
    for p in sentence_parts(Some(node), ctx) {
        job.append(&p.text, 0.0, egui::TextFormat::simple(font.clone(), part_color(p.style)));
    }
    if let Some(note) = node.get("note").and_then(Json::as_str).filter(|n| !n.is_empty()) {
        job.append(&format!("  // {note}"), 0.0, egui::TextFormat::simple(font, theme::MUTED));
    }
    job.wrap.max_width = ui.available_width();
    ui.label(job);
}

/// A read-only list of node sentences, with nested lists indented.
fn node_list(ui: &mut Ui, list: Option<&Json>, kind: Kind, ctx: &DisplayContext) {
    let items = list.and_then(Json::as_array).map(Vec::as_slice).unwrap_or(&[]);
    if items.is_empty() {
        hint(
            ui,
            match kind {
                Kind::Trigger => "No Triggers: it runs only when something calls it.",
                Kind::Condition => "No Conditions: always true.",
                _ => "Nothing.",
            },
        );
    }
    for node in items {
        let ty = node.get("type").and_then(Json::as_str).unwrap_or("");
        let d = ctx.catalog.by_id(ty);
        let tint = theme::node_color(d, ty);
        ui.horizontal_top(|ui| {
            let name = d.and_then(|d| d.icon.as_deref()).unwrap_or(match kind {
                Kind::Trigger => "zap",
                Kind::Condition => "circle-help",
                _ => "play",
            });
            ui.add(icon(name, 14.0, tint));
            ui.vertical(|ui| {
                sentence(ui, node, ctx);
                if let (Some(d), Some(params)) = (d, node.get("params").and_then(Json::as_object)) {
                    for p in d.params.iter().filter(|p| p.ty.is_list()) {
                        if let Some(nested) = params.get(&p.name).filter(|v| v.as_array().is_some_and(|a| !a.is_empty())) {
                            let nested_kind = if p.ty == strand_model::ParamType::Conditions { Kind::Condition } else { Kind::Instruction };
                            if nested_kind == Kind::Instruction {
                                ui.label(RichText::new(p.label()).small().color(theme::MUTED));
                                egui::Frame::new().fill(theme::NESTED).corner_radius(CornerRadius::same(4)).inner_margin(4).show(ui, |ui| {
                                    node_list(ui, Some(nested), nested_kind, ctx);
                                });
                            }
                        }
                    }
                }
            });
        });
    }
}

/// The body of an Event document: When (Triggers) and Do (Instructions).
pub fn body(ui: &mut Ui, doc: &JsonObject, ctx: &DisplayContext) {
    for (label, key, kind) in [("When", "triggers", Kind::Trigger), ("Do", "instructions", Kind::Instruction)] {
        ui.label(RichText::new(label).strong().color(theme::kind_color(kind)));
        egui::Frame::new().fill(theme::CARD_BODY).corner_radius(CornerRadius::same(5)).inner_margin(6).show(ui, |ui| {
            ui.set_width(ui.available_width());
            node_list(ui, doc.get(key), kind, ctx);
        });
        ui.add_space(4.0);
    }
}

/// One Event entry of an object: header (enabled, name, problems, tools) and its cards.
pub fn entry_panel(ui: &mut Ui, id: &str, entry: &JsonObject, catalog: &Catalog, index: usize, count: usize) -> Option<EntryAction> {
    let mut action = None;
    let refs: Vec<String> =
        entry.get("references").and_then(Json::as_array).map(|r| r.iter().map(|x| x.as_str().unwrap_or("").to_string()).collect()).unwrap_or_default();
    let ctx = DisplayContext { catalog, references: &refs };
    let doc = entry.get("document").and_then(Json::as_object);
    egui::Frame::new().fill(theme::PANEL_2).stroke(Stroke::new(1.0, theme::LINE)).corner_radius(CornerRadius::same(6)).inner_margin(6).show(ui, |ui| {
        ui.set_width(ui.available_width());
        let Some(doc) = doc else {
            ui.horizontal(|ui| {
                ui.add(icon("file-json", 15.0, theme::MUTED));
                ui.label(entry.get("file").and_then(Json::as_str).unwrap_or("(no document)"));
            });
            hint(ui, "This Event is in its own file, relative to the scene. Open that file to edit it.");
            return;
        };
        let enabled = doc.get("enabled") != Some(&Json::Bool(false));
        let problems = validate_event(&Json::Object(doc.clone()), catalog);
        let fold_id = ui.make_persistent_id(("event", id));
        let mut state = egui::collapsing_header::CollapsingState::load_with_default_open(ui.ctx(), fold_id, true);
        ui.horizontal(|ui| {
            let open = state.is_open();
            if tool(ui, if open { "chevron-down" } else { "chevron-right" }, if open { "Fold" } else { "Unfold" }, true).clicked() {
                state.toggle(ui);
            }
            if let Some(b) = check(ui, enabled, "") {
                let mut e = entry.clone();
                let d = e.get_mut("document").and_then(Json::as_object_mut).unwrap();
                if b {
                    d.shift_remove("enabled");
                } else {
                    d.insert("enabled".into(), Json::Bool(false));
                }
                action = Some(EntryAction::Set(e, None));
            }
            let mut name = doc.get("name").and_then(Json::as_str).unwrap_or("").to_string();
            if ui.add(egui::TextEdit::singleline(&mut name).hint_text("Event name").desired_width(ui.available_width() - 120.0)).changed() {
                let mut e = entry.clone();
                let d = e.get_mut("document").and_then(Json::as_object_mut).unwrap();
                if name.is_empty() {
                    d.shift_remove("name");
                } else {
                    d.insert("name".into(), Json::from(name));
                }
                action = Some(EntryAction::Set(e, Some("name".into())));
            }
            ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                if tool(ui, "trash-2", "Delete this Event", true).clicked() {
                    action = Some(EntryAction::Remove);
                }
                if tool(ui, "layers", "Duplicate", true).clicked() {
                    action = Some(EntryAction::Duplicate);
                }
                if tool(ui, "chevron-down", "Move down", index + 1 < count).clicked() {
                    action = Some(EntryAction::Down);
                }
                if tool(ui, "chevron-up", "Move up", index > 0).clicked() {
                    action = Some(EntryAction::Up);
                }
                if !problems.is_empty() {
                    let tip = problems.iter().map(|p| format!("{}: {}", p.path, p.message)).collect::<Vec<_>>().join("\n");
                    ui.add(icon("triangle-alert", 14.0, theme::WARN)).on_hover_text(tip);
                }
            });
        });
        state.store(ui.ctx());
        if state.is_open() {
            let alpha = if enabled { 1.0 } else { 0.5 };
            ui.scope(|ui| {
                ui.multiply_opacity(alpha);
                body(ui, doc, &ctx);
            });
        }
    });
    ui.add_space(6.0);
    action
}

/// An Event document on its own (an Event file).
pub fn document(ui: &mut Ui, doc: &JsonObject, catalog: &Catalog) {
    let ctx = DisplayContext::new(catalog);
    egui::ScrollArea::vertical().auto_shrink([false, false]).show(ui, |ui| {
        ui.horizontal(|ui| {
            ui.add(icon("zap", 18.0, theme::kind_color(Kind::Trigger)));
            ui.label(RichText::new(doc.get("name").and_then(Json::as_str).unwrap_or("Event")).heading());
            ui.label(RichText::new(doc.get("id").and_then(Json::as_str).unwrap_or("")).monospace().color(theme::MUTED));
        });
        ui.add_space(6.0);
        body(ui, doc, &ctx);
        hint(ui, &format!("{}: {} nodes.", catalog.title, catalog.nodes.len()));
    });
}
