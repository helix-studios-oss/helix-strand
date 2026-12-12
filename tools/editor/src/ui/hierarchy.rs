//! The object tree: select, add, duplicate, delete, reorder and parent objects.

use super::widgets::tool;
use crate::editor::Editor;
use crate::icons::icon;
use crate::presets::PRESETS;
use crate::theme;
use egui::{Sense, Ui};
use serde_json::json;
use std::collections::HashSet;
use strand_model::scene::{add_object, children, duplicate_object, indent, outdent, remove_object, reorder, roots, view};
use strand_model::JsonObject;

/// The middle of the scene's view, where new root objects go.
fn scene_center(scene: &JsonObject) -> [f64; 2] {
    let size = scene.get("size").and_then(|s| s.as_array()).map(|a| [a[0].as_f64().unwrap_or(960.0), a[1].as_f64().unwrap_or(540.0)]).unwrap_or([960.0, 540.0]);
    [size[0] / 2.0, size[1] / 2.0]
}

pub fn new_object() -> JsonObject {
    json!({ "name": "Box", "position": [480, 270], "size": [80, 80], "color": "#A78BFA" }).as_object().unwrap().clone()
}

fn shape_icon(shape: &str, text: &str) -> &'static str {
    match shape {
        "ellipse" => "circle",
        "sprite" => "image",
        "none" if !text.is_empty() => "type",
        "none" => "circle-dot",
        _ => "square",
    }
}

#[derive(Default)]
pub struct HierarchyState {
    pub folded: HashSet<Vec<usize>>,
}

pub fn show(ui: &mut Ui, ed: &mut Editor, state: &mut HierarchyState) {
    let Some(scene) = ed.scene().cloned() else { return };
    let selected = ed.selection();
    let has = selected.is_some();
    let mut result: Option<(JsonObject, Option<Vec<usize>>)> = None;

    ui.horizontal(|ui| {
        let shift = ui.input(|i| i.modifiers.shift);
        let create = tool(ui, "plus", "Create an object (hold Shift to put it inside the selected one)", true);
        egui::Popup::menu(&create).show(|ui| {
            ui.set_min_width(220.0);
            let inside = shift && selected.is_some();
            ui.label(
                egui::RichText::new(if inside { "Create inside the selected object" } else { "Create (Shift: inside the selected one)" })
                    .small()
                    .color(theme::MUTED),
            );
            for p in PRESETS {
                if p.group_start {
                    ui.separator();
                }
                let item = ui.add(egui::Button::image_and_text(icon(p.icon, 15.0, theme::TEXT), p.name)).on_hover_text(p.description);
                if item.clicked() {
                    let parent = if inside { selected.clone().unwrap_or_default() } else { vec![] };
                    let at = if parent.is_empty() { scene_center(&scene) } else { [0.0, 0.0] };
                    let (s, at) = add_object(&scene, &parent, &p.object(&scene, at), None);
                    result = Some((s, Some(at)));
                    ui.close();
                }
            }
        });
        if tool(ui, "indent-increase", "Add a child of the selected object", has).clicked() {
            let mut child = new_object();
            child.insert("position".into(), json!([0, 0]));
            child.insert("size".into(), json!([40, 40]));
            let (s, at) = add_object(&scene, selected.as_ref().unwrap(), &child, None);
            result = Some((s, Some(at)));
        }
        if tool(ui, "copy", "Duplicate (Ctrl+D)", has).clicked() {
            let (s, at) = duplicate_object(&scene, selected.as_ref().unwrap());
            result = Some((s, Some(at)));
        }
        if tool(ui, "arrow-up", "Move up", has).clicked() {
            let (s, at) = reorder(&scene, selected.as_ref().unwrap(), -1);
            result = Some((s, Some(at)));
        }
        if tool(ui, "arrow-down", "Move down", has).clicked() {
            let (s, at) = reorder(&scene, selected.as_ref().unwrap(), 1);
            result = Some((s, Some(at)));
        }
        let can_indent = selected.as_ref().is_some_and(|s| *s.last().unwrap() > 0);
        if tool(ui, "chevron-right", "Make it a child of the object above", can_indent).clicked() {
            let (s, at) = indent(&scene, selected.as_ref().unwrap());
            result = Some((s, Some(at)));
        }
        let can_outdent = selected.as_ref().is_some_and(|s| s.len() > 1);
        if tool(ui, "chevron-left", "Move it out of its parent", can_outdent).clicked() {
            let (s, at) = outdent(&scene, selected.as_ref().unwrap());
            result = Some((s, Some(at)));
        }
        ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
            if tool(ui, "trash-2", "Delete (Del)", has).clicked() {
                result = Some((remove_object(&scene, selected.as_ref().unwrap()), None));
            }
        });
    });
    ui.separator();

    let problem_objects: HashSet<Vec<usize>> = ed.problems().iter().filter_map(|p| p.object.clone()).collect();
    let mut select: Option<Option<Vec<usize>>> = None;
    egui::ScrollArea::vertical().auto_shrink([false, false]).show(ui, |ui| {
        let scene_name = scene.get("name").and_then(|n| n.as_str()).unwrap_or("Scene");
        if tree_row(ui, 0, None, "clapperboard", theme::BRAND_2, scene_name, selected.is_none(), true, &[]).clicked() {
            select = Some(None);
        }
        #[allow(clippy::too_many_arguments)]
        fn rows(
            ui: &mut Ui,
            list: Vec<&JsonObject>,
            prefix: &[usize],
            depth: usize,
            selected: &Option<Vec<usize>>,
            state: &mut HierarchyState,
            problems: &HashSet<Vec<usize>>,
            select: &mut Option<Option<Vec<usize>>>,
        ) {
            for (i, o) in list.into_iter().enumerate() {
                let mut at = prefix.to_vec();
                at.push(i);
                let v = view(o);
                let kids = children(o);
                let open = !state.folded.contains(&at);
                let caret = (!kids.is_empty()).then_some(open);
                let events = o.get("events").and_then(|e| e.as_array()).map_or(0, Vec::len);
                let mut badges: Vec<(&str, String)> = vec![];
                if problems.contains(&at) {
                    badges.push(("triangle-alert", String::new()));
                }
                if events > 0 {
                    badges.push(("zap", events.to_string()));
                }
                if !v.visible {
                    badges.push(("eye-off", String::new()));
                }
                let tint = if v.shape == "none" { theme::MUTED } else { theme::opaque(theme::color(&v.color)) };
                let name = if v.name.is_empty() { "(no name)".to_string() } else { v.name.clone() };
                let resp = tree_row(ui, depth, caret, shape_icon(&v.shape, &v.text), tint, &name, selected.as_deref() == Some(&at[..]), v.active, &badges);
                if resp.clicked() {
                    *select = Some(Some(at.clone()));
                }
                let caret_hit = resp.interact_pointer_pos().is_some_and(|p| p.x < resp.rect.left() + 8.0 + depth as f32 * 14.0 + 14.0);
                if caret.is_some() && resp.clicked() && caret_hit {
                    if open {
                        state.folded.insert(at.clone());
                    } else {
                        state.folded.remove(&at);
                    }
                }
                if !kids.is_empty() && open {
                    rows(ui, kids, &at, depth + 1, selected, state, problems, select);
                }
            }
        }
        rows(ui, roots(&scene), &[], 1, &selected, state, &problem_objects, &mut select);
        // A click below the rows selects the scene.
        let rest = ui.allocate_response(ui.available_size().max(egui::vec2(0.0, 20.0)), Sense::click());
        if rest.clicked() {
            select = Some(None);
        }
    });

    if let Some(s) = select {
        ed.selected = s;
    }
    if let Some((s, at)) = result {
        ed.change(s, None);
        ed.selected = at;
    }
}

#[allow(clippy::too_many_arguments)]
fn tree_row(
    ui: &mut Ui,
    depth: usize,
    caret: Option<bool>,
    icon_name: &str,
    tint: egui::Color32,
    name: &str,
    selected: bool,
    active: bool,
    badges: &[(&str, String)],
) -> egui::Response {
    let height = 22.0;
    let (rect, resp) = ui.allocate_exact_size(egui::vec2(ui.available_width(), height), Sense::click());
    resp.widget_info(|| egui::WidgetInfo::selected(egui::Role::TreeItem, true, selected, name));
    let painter = ui.painter_at(rect);
    if selected {
        painter.rect_filled(rect, 4.0, theme::BRAND.gamma_multiply(0.8));
    } else if resp.hovered() {
        painter.rect_filled(rect, 4.0, theme::CARD);
    }
    let mut x = rect.left() + 6.0 + depth as f32 * 14.0;
    let y = rect.center().y;
    let text_color = if active { theme::TEXT } else { theme::MUTED };
    if let Some(open) = caret {
        let r = egui::Rect::from_center_size(egui::pos2(x + 6.0, y), egui::vec2(12.0, 12.0));
        icon(if open { "chevron-down" } else { "chevron-right" }, 12.0, theme::MUTED).paint_at(ui, r);
    }
    x += 16.0;
    icon(icon_name, 14.0, tint).paint_at(ui, egui::Rect::from_center_size(egui::pos2(x + 7.0, y), egui::vec2(14.0, 14.0)));
    x += 20.0;
    let font = egui::TextStyle::Body.resolve(ui.style());
    painter.text(egui::pos2(x, y), egui::Align2::LEFT_CENTER, name, font.clone(), text_color);
    let mut right = rect.right() - 6.0;
    for (b, label) in badges.iter().rev() {
        if !label.is_empty() {
            let g = painter.text(egui::pos2(right, y), egui::Align2::RIGHT_CENTER, label, egui::FontId::proportional(11.0), theme::MUTED);
            right = g.left() - 2.0;
        }
        let tint = if *b == "triangle-alert" { theme::WARN } else { theme::MUTED };
        icon(b, 12.0, tint).paint_at(ui, egui::Rect::from_center_size(egui::pos2(right - 6.0, y), egui::vec2(12.0, 12.0)));
        right -= 18.0;
    }
    resp
}
