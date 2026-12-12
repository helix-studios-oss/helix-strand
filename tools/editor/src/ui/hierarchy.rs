//! The object tree, in its floating panel: select, add, duplicate, delete, reorder and parent objects.

use super::widgets::{self, micro, micro_colored, tool_small};
use crate::editor::Editor;
use crate::icons::icon;
use crate::presets::PRESETS;
use crate::theme;
use egui::{Role, Sense, Stroke, Ui, Vec2, WidgetInfo};
use std::collections::HashSet;
use strand_model::scene::{add_object, children, duplicate_object, flatten, indent, outdent, remove_object, reorder, roots, view, ObjectView};
use strand_model::JsonObject;

pub const WIDTH: f32 = 252.0;

/// The middle of the scene's view, where new root objects go.
fn scene_center(scene: &JsonObject) -> [f64; 2] {
    let size = scene.get("size").and_then(|s| s.as_array()).map(|a| [a[0].as_f64().unwrap_or(960.0), a[1].as_f64().unwrap_or(540.0)]).unwrap_or([960.0, 540.0]);
    [size[0] / 2.0, size[1] / 2.0]
}

#[derive(Default)]
pub struct HierarchyState {
    pub folded: HashSet<Vec<usize>>,
}

/// The Create menu's lines; adds the chosen ready-made object (inside the selected one with Shift).
pub fn create_menu(ui: &mut Ui, ed: &mut Editor) {
    let Some(scene) = ed.scene().cloned() else { return };
    let selected = ed.selection();
    let inside = ui.input(|i| i.modifiers.shift) && selected.is_some();
    widgets::menu_width(ui, 220.0);
    ui.spacing_mut().item_spacing.y = 1.0;
    ui.horizontal(|ui| {
        ui.add_space(8.0);
        micro(ui, if inside { "Create inside the selected object" } else { "Create · Shift: inside the selected" });
    });
    ui.add_space(3.0);
    for p in PRESETS {
        if p.group_start {
            ui.add_space(3.0);
            widgets::hairline(ui);
            ui.add_space(3.0);
        }
        if widgets::menu_item(ui, Some(p.icon), p.name, None, true, false).on_hover_text(p.description).clicked() {
            let parent = if inside { selected.clone().unwrap_or_default() } else { vec![] };
            let at = if parent.is_empty() { scene_center(&scene) } else { [0.0, 0.0] };
            let (s, at) = add_object(&scene, &parent, &p.object(&scene, at), None);
            ed.change(s, None);
            ed.selected = Some(at);
            ui.close();
        }
    }
}

/// What a row shows of its object: a swatch of its shape and color.
pub enum Glyph {
    Scene,
    Object { shape: String, color: egui::Color32, text: bool },
}

pub fn glyph(v: &ObjectView) -> Glyph {
    // A see-through color shows as it does on the panel.
    let c = theme::color(&v.color);
    let color = theme::mix(theme::p().glass_solid, theme::opaque(c), c.a() as f32 / 255.0);
    Glyph::Object { shape: v.shape.clone(), color, text: v.shape == "none" && !v.text.is_empty() }
}

/// Paints the glyph around `center`; `k` is 1 in the tree and bigger in the Inspector's header.
pub fn paint_glyph(ui: &Ui, center: egui::Pos2, glyph: &Glyph, k: f32) {
    let p = theme::p();
    let image = |name: &str, size: f32| icon(name, size * k, p.text2).paint_at(ui, egui::Rect::from_center_size(center, Vec2::splat(size * k)));
    match glyph {
        Glyph::Scene => image("clapperboard", 13.0),
        Glyph::Object { text: true, .. } => image("type", 12.0),
        Glyph::Object { shape, color, .. } => match shape.as_str() {
            "none" => {
                ui.painter().circle_stroke(center, 3.5 * k, Stroke::new(1.5, p.text3));
            }
            "ellipse" => {
                ui.painter().circle_filled(center, 5.0 * k, *color);
                ui.painter().circle_stroke(center, 5.0 * k - 0.5, Stroke::new(1.0, p.edge));
            }
            "sprite" => image("image", 12.0),
            _ => widgets::swatch(ui, egui::Rect::from_center_size(center, Vec2::splat(10.0 * k)), *color, 2.5 * k),
        },
    }
}

struct Row<'a> {
    depth: usize,
    caret: Option<bool>,
    glyph: Glyph,
    name: &'a str,
    selected: bool,
    active: bool,
    events: usize,
    problem: bool,
    hidden: bool,
}

fn tree_row(ui: &mut Ui, row: Row) -> egui::Response {
    let p = theme::p();
    let (rect, resp) = ui.allocate_exact_size(Vec2::new(ui.available_width(), theme::ROW), Sense::click());
    resp.widget_info(|| WidgetInfo::selected(Role::TreeItem, true, row.selected, row.name));
    if !ui.is_rect_visible(rect) {
        return resp;
    }
    let painter = ui.painter_at(rect);
    if row.selected {
        painter.rect_filled(rect, theme::R_ROW, p.raise2);
    } else if resp.hovered() {
        painter.rect_filled(rect, theme::R_ROW, p.raise1);
    }
    let y = rect.center().y;
    let mut x = rect.left() + 6.0 + row.depth as f32 * 15.0;
    if let Some(open) = row.caret {
        icon(if open { "chevron-down" } else { "chevron-right" }, 13.0, p.text3)
            .paint_at(ui, egui::Rect::from_center_size(egui::pos2(x + 6.5, y), Vec2::splat(13.0)));
    }
    x += 18.0;
    paint_glyph(ui, egui::pos2(x + 7.0, y), &row.glyph, 1.0);
    x += 19.0;
    // Badges, from the right: Events, hidden, a problem.
    let mut right = rect.right() - 8.0;
    if row.events > 0 {
        let g = painter.layout_no_wrap(row.events.to_string(), theme::mono(10.5), p.trigger);
        right -= g.size().x;
        painter.galley(egui::pos2(right, y - g.size().y / 2.0), g, p.trigger);
        right -= 13.0;
        icon("zap", 11.0, p.trigger).paint_at(ui, egui::Rect::from_center_size(egui::pos2(right + 5.5, y), Vec2::splat(11.0)));
        right -= 5.0;
    }
    if row.hidden {
        right -= 13.0;
        icon("eye-off", 12.0, p.text3).paint_at(ui, egui::Rect::from_center_size(egui::pos2(right + 6.0, y), Vec2::splat(12.0)));
        right -= 5.0;
    }
    if row.problem {
        right -= 13.0;
        icon("triangle-alert", 12.0, p.warn).paint_at(ui, egui::Rect::from_center_size(egui::pos2(right + 6.0, y), Vec2::splat(12.0)));
        right -= 5.0;
    }
    let strong = row.selected || row.depth == 0;
    let color = match (strong, row.active) {
        (true, _) => p.text,
        (false, true) => p.text2,
        (false, false) => p.text3,
    };
    let font = if strong { theme::semibold(12.5) } else { theme::body() };
    let galley = painter.layout_job(widgets::one_line(row.name, font, color, right - x));
    painter.galley(egui::pos2(x, y - galley.size().y / 2.0), galley, color);
    resp
}

/// The panel's content. `max_rows_height` is the room the rows may take before they scroll.
pub fn show(ui: &mut Ui, ed: &mut Editor, state: &mut HierarchyState, max_rows_height: f32) {
    let Some(scene) = ed.scene().cloned() else { return };
    let p = theme::p();
    let selected = ed.selection();
    let has = selected.is_some();

    // Header: what this is, how many objects, and Create.
    ui.allocate_ui_with_layout(Vec2::new(ui.available_width(), 38.0), egui::Layout::left_to_right(egui::Align::Center), |ui| {
        ui.add_space(14.0);
        micro(ui, "Hierarchy");
        micro_colored(ui, &flatten(&scene).len().to_string(), p.text2);
        ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
            ui.add_space(6.0);
            let create = tool_small(ui, "plus", "Create an object (hold Shift to put it inside the selected one)", true);
            egui::Popup::menu(&create).show(|ui| create_menu(ui, ed));
        });
    });

    let Some(scene) = ed.scene().cloned() else { return };
    let selected = if has { ed.selection() } else { selected };
    let problem_objects: HashSet<Vec<usize>> = ed.problems().iter().filter_map(|p| p.object.clone()).collect();
    let mut select: Option<Option<Vec<usize>>> = None;
    egui::ScrollArea::vertical().max_height(max_rows_height.max(theme::ROW * 3.0)).auto_shrink([false, true]).show(ui, |ui| {
        egui::Frame::new().inner_margin(egui::Margin { left: 6, right: 6, top: 0, bottom: 6 }).show(ui, |ui| {
            ui.spacing_mut().item_spacing.y = 0.0;
            let scene_name = scene.get("name").and_then(|n| n.as_str()).unwrap_or("Scene");
            let top = Row {
                depth: 0,
                caret: Some(true),
                glyph: Glyph::Scene,
                name: scene_name,
                selected: selected.is_none(),
                active: true,
                events: 0,
                problem: false,
                hidden: false,
            };
            if tree_row(ui, top).clicked() {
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
                    let name = if v.name.is_empty() { "(no name)".to_string() } else { v.name.clone() };
                    let resp = tree_row(
                        ui,
                        Row {
                            depth,
                            caret,
                            glyph: glyph(&v),
                            name: &name,
                            selected: selected.as_deref() == Some(&at[..]),
                            active: v.active,
                            events: o.get("events").and_then(|e| e.as_array()).map_or(0, Vec::len),
                            problem: problems.contains(&at),
                            hidden: !v.visible,
                        },
                    );
                    if resp.clicked() {
                        *select = Some(Some(at.clone()));
                    }
                    let caret_hit = resp.interact_pointer_pos().is_some_and(|p| p.x < resp.rect.left() + 6.0 + depth as f32 * 15.0 + 16.0);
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
        });
    });

    // Footer: what can be done with the selected object.
    widgets::hairline(ui);
    let mut result: Option<(JsonObject, Option<Vec<usize>>)> = None;
    ui.allocate_ui_with_layout(Vec2::new(ui.available_width(), 38.0), egui::Layout::left_to_right(egui::Align::Center), |ui| {
        let gap = ((ui.available_width() - 12.0 - 6.0 * 26.0) / 5.0).max(0.0);
        ui.spacing_mut().item_spacing.x = gap;
        ui.add_space(6.0);
        let at = selected.clone().unwrap_or_default();
        if tool_small(ui, "copy", "Duplicate (Ctrl+D)", has).clicked() {
            let (s, at) = duplicate_object(&scene, &at);
            result = Some((s, Some(at)));
        }
        if tool_small(ui, "arrow-up", "Move up", has).clicked() {
            let (s, at) = reorder(&scene, &at, -1);
            result = Some((s, Some(at)));
        }
        if tool_small(ui, "arrow-down", "Move down", has).clicked() {
            let (s, at) = reorder(&scene, &at, 1);
            result = Some((s, Some(at)));
        }
        if tool_small(ui, "indent-decrease", "Move it out of its parent", has && at.len() > 1).clicked() {
            let (s, at) = outdent(&scene, &at);
            result = Some((s, Some(at)));
        }
        if tool_small(ui, "indent-increase", "Make it a child of the object above", has && at.last().is_some_and(|i| *i > 0)).clicked() {
            let (s, at) = indent(&scene, &at);
            result = Some((s, Some(at)));
        }
        if tool_small(ui, "trash-2", "Delete (Del)", has).clicked() {
            result = Some((remove_object(&scene, &at), None));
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
