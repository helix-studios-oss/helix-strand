//! The Inspector, in its floating panel: the selected object's name and sections (Transform, Look, Collider
//! and tags, Local variables, Save, Events), or the scene's own settings. It hugs what it shows.

use super::events;
use super::hierarchy::{glyph, paint_glyph, Glyph};
use super::widgets::{self, choice_with, color, ghost, hint, multiline, number_with, row, section, text, tool_small, vector, Tag};
use crate::editor::Editor;
use crate::icons::icon;
use crate::theme;
use egui::{Align, Layout, Rect, RichText, Role, Sense, Ui, Vec2, WidgetInfo};
use serde_json::{json, Value};
use strand_model::catalog::readable;
use strand_model::scene::{object_at, object_path, scene_size, update_object, view, COLLIDERS, SHAPES};
use strand_model::summary::same;
use strand_model::{number as num, Json, JsonObject};

pub const WIDTH: f32 = 336.0;

/// Object fields at these values are left out of the file.
fn default_of(key: &str) -> Option<Json> {
    Some(match key {
        "position" | "size" => json!([0, 0]),
        "rotation" | "layer" => json!(0),
        "scale" => json!([1, 1]),
        "shape" => json!("rect"),
        "color" => json!("#FFFFFF"),
        "text" => json!(""),
        "textColor" => json!("#000000"),
        "textSize" => json!(20),
        "active" | "visible" => json!(true),
        "tags" => json!([]),
        "collider" => json!("none"),
        _ => return None,
    })
}

/// Writes a field, leaving it out when it is at its default (`None` removes it).
pub fn set_field(o: &mut JsonObject, key: &str, value: Option<Json>) {
    match value {
        Some(v) if !default_of(key).is_some_and(|d| same(&d, &v)) => {
            o.insert(key.into(), v);
        }
        _ => {
            o.shift_remove(key);
        }
    }
}

fn nums(v: &[f64]) -> Json {
    Json::Array(v.iter().map(|x| num(*x)).collect())
}

/// A name, type and value table, for global and local variables. Returns the new table (`None`: remove it)
/// and a merge key.
fn variables(ui: &mut Ui, id: &str, vars: &JsonObject) -> Option<(Option<JsonObject>, Option<String>)> {
    let mut out = None;
    if vars.is_empty() {
        hint(ui, "None yet. Events read and change them by name.");
    }
    for (name, value) in vars {
        ui.horizontal(|ui| {
            ui.spacing_mut().item_spacing.x = 5.0;
            if let Some(n) = widgets::text_commit(ui, (id, name), name, "name", true, 92.0) {
                if !n.is_empty() && !vars.contains_key(&n) {
                    let renamed: JsonObject = vars.iter().map(|(k, v)| (if k == name { n.clone() } else { k.clone() }, v.clone())).collect();
                    out = Some((Some(renamed), None));
                }
            }
            let kind = match value {
                Value::Number(_) => "Number",
                Value::String(_) => "Text",
                Value::Bool(_) => "Bool",
                Value::Array(_) => "Vector",
                _ => "None",
            };
            if let Some(k) = choice_with(ui, kind, &["Number", "Text", "Bool", "Vector", "None"], 78.0, str::to_string) {
                let v = match k.as_str() {
                    "Number" => json!(0),
                    "Text" => json!(""),
                    "Bool" => json!(false),
                    "Vector" => json!([0, 0]),
                    _ => Json::Null,
                };
                let mut next = vars.clone();
                next.insert(name.clone(), v);
                out = Some((Some(next), None));
            }
            let key = Some(format!("var/{id}/{name}"));
            let width = (ui.available_width() - 31.0).max(40.0);
            let new_value = match value {
                Value::Number(n) => number_with(ui, n.as_f64().unwrap_or(0.0), false, width, Tag::default()).map(num),
                Value::String(s) => widgets::text_sized(ui, s, "", false, width).map(Json::from),
                Value::Bool(b) => widgets::switch(ui, *b, name).map(Json::from),
                Value::Array(a) => {
                    let v: Vec<f64> = a.iter().map(|x| x.as_f64().unwrap_or(0.0)).collect();
                    ui.allocate_ui_with_layout(Vec2::new(width, theme::FIELD), Layout::left_to_right(Align::Center), |ui| vector(ui, &v, &[]))
                        .inner
                        .map(|v| nums(&v))
                }
                _ => None,
            };
            if let Some(v) = new_value {
                let mut next = vars.clone();
                next.insert(name.clone(), v);
                out = Some((Some(next), key));
            }
            ui.with_layout(Layout::right_to_left(Align::Center), |ui| {
                if tool_small(ui, "x", &format!("Remove {name}"), true).clicked() {
                    let mut next = vars.clone();
                    next.shift_remove(name);
                    out = Some(((!next.is_empty()).then_some(next), None));
                }
            });
        });
    }
    if ghost(ui, "Add variable", "Add a variable").clicked() {
        let mut n = 1;
        while vars.contains_key(&format!("variable{n}")) {
            n += 1;
        }
        let mut next = vars.clone();
        next.insert(format!("variable{n}"), json!(0));
        out = Some((Some(next), None));
    }
    out
}

/// The panel's content. `max_height` is the room it may take before its sections scroll.
pub fn show(ui: &mut Ui, ed: &mut Editor, max_height: f32) {
    let Some(scene) = ed.scene().cloned() else { return };
    match ed.selection() {
        Some(at) => object(ui, ed, &scene, &at, max_height),
        None => scene_settings(ui, ed, &scene, max_height),
    }
}

/// The top of the panel: a tile that pictures the thing, its name and, for objects, whether it is active.
fn header(ui: &mut Ui, tile: &Glyph, name: &str, name_hint: &str, active: Option<bool>) -> (Option<String>, Option<bool>) {
    let p = theme::p();
    let mut out = (None, None);
    egui::Frame::new().inner_margin(egui::Margin { left: 12, right: 12, top: 10, bottom: 10 }).show(ui, |ui| {
        ui.horizontal(|ui| {
            ui.spacing_mut().item_spacing.x = 8.0;
            let (rect, _) = ui.allocate_exact_size(Vec2::splat(30.0), Sense::hover());
            ui.painter().rect_filled(rect, 8.0, p.raise1);
            paint_glyph(ui, rect.center(), tile, 1.3);
            let width = ui.available_width() - if active.is_some() { 38.0 } else { 0.0 };
            let mut s = name.to_string();
            let edit = egui::TextEdit::singleline(&mut s)
                .font(theme::semibold(14.0))
                .hint_text(RichText::new(name_hint).color(p.text3))
                .margin(egui::Margin::symmetric(8, 0))
                .align(egui::Align2::LEFT_CENTER);
            if ui.add_sized([width, 30.0], edit).changed() {
                out.0 = Some(s);
            }
            if let Some(on) = active {
                out.1 = widgets::switch(ui, on, "Active");
            }
        });
    });
    out
}

/// The sections, scrolling when they are taller than the room.
fn body(ui: &mut Ui, max_height: f32, sections: impl FnOnce(&mut Ui)) {
    egui::ScrollArea::vertical().max_height((max_height - 52.0).max(120.0)).auto_shrink([false, true]).show(ui, |ui| {
        ui.spacing_mut().item_spacing.y = 0.0;
        sections(ui);
    });
}

fn scene_settings(ui: &mut Ui, ed: &mut Editor, scene: &JsonObject, max_height: f32) {
    let mut edit: Option<(JsonObject, Option<&str>)> = None;
    let mut set = |key: &str, value: Option<Json>, merge: Option<&'static str>| {
        let mut next = scene.clone();
        match value {
            Some(v) => {
                next.insert(key.into(), v);
            }
            None => {
                next.shift_remove(key);
            }
        }
        edit = Some((next, merge));
    };
    let (name, _) = header(ui, &Glyph::Scene, scene.get("name").and_then(Json::as_str).unwrap_or(""), "Scene", None);
    if let Some(s) = name {
        set("name", (!s.is_empty()).then(|| Json::from(s)), Some("scene/name"));
    }
    let mut globals = None;
    body(ui, max_height, |ui| {
        section(ui, "scene", "Scene", None, true, |ui| {
            row(ui, "Size", Some("Logical size of the view in pixels; players scale it to their window."), |ui| {
                if let Some(v) = vector(ui, &scene_size(scene), &["W", "H"]) {
                    set("size", Some(json!([v[0].round().max(1.0) as i64, v[1].round().max(1.0) as i64])), Some("scene/size"));
                }
            });
            row(ui, "Background", Some("The scene's color. The world around the stage takes it too, dimmed."), |ui| {
                if let Some(c) = color(ui, scene.get("background").and_then(Json::as_str).unwrap_or("#1F1F24")) {
                    set("background", Some(Json::from(c)), Some("scene/bg"));
                }
            });
        });
        let empty = JsonObject::new();
        let vars = scene.get("variables").and_then(Json::as_object).unwrap_or(&empty);
        let count = if vars.is_empty() { "None".to_string() } else { vars.len().to_string() };
        section(ui, "globals", "Global variables", Some(&count), true, |ui| {
            globals = variables(ui, "globals", vars);
        });
        widgets::hairline(ui);
        egui::Frame::new().inner_margin(egui::Margin { left: 14, right: 12, top: 10, bottom: 12 }).show(ui, |ui| {
            hint(ui, "Select an object in the tree or on the stage to edit it and its Events.");
        });
    });
    if let Some((vars, key)) = globals {
        let mut next = scene.clone();
        match vars {
            Some(v) => {
                next.insert("variables".into(), Json::Object(v));
            }
            None => {
                next.shift_remove("variables");
            }
        }
        ed.change(next, key.as_deref());
    } else if let Some((next, key)) = edit {
        ed.change(next, key);
    }
}

/// One Event of the object, in the Inspector: click it to see it in the drawer.
fn event_link(ui: &mut Ui, name: &str, shown: bool, enabled: bool) -> egui::Response {
    let p = theme::p();
    let (rect, resp) = ui.allocate_exact_size(Vec2::new(ui.available_width(), 30.0), Sense::click());
    if ui.is_rect_visible(rect) {
        ui.painter().rect_filled(rect, theme::R_ROW, if shown || resp.hovered() { p.raise2 } else { p.raise1 });
        let y = rect.center().y;
        icon("zap", 14.0, if enabled { p.trigger } else { p.text3 }).paint_at(ui, Rect::from_center_size(egui::pos2(rect.left() + 15.0, y), Vec2::splat(14.0)));
        let tail = ui.painter().layout_no_wrap(if shown { "shown below" } else { "show below" }.into(), egui::FontId::proportional(12.0), p.text3);
        let right = rect.right() - 28.0 - tail.size().x;
        ui.painter().galley(egui::pos2(right, y - tail.size().y / 2.0), tail, p.text3);
        icon("arrow-down", 13.0, p.text3).paint_at(ui, Rect::from_center_size(egui::pos2(rect.right() - 15.0, y), Vec2::splat(13.0)));
        let color = if enabled { p.text } else { p.text3 };
        let galley = ui.painter().layout_job(widgets::one_line(name, theme::semibold(12.5), color, right - rect.left() - 37.0));
        ui.painter().galley(egui::pos2(rect.left() + 29.0, y - galley.size().y / 2.0), galley, color);
    }
    resp.widget_info(|| WidgetInfo::labeled(Role::Button, true, format!("Show the Event {name}")));
    resp.on_hover_text("Show this Event in the drawer below")
}

fn object(ui: &mut Ui, ed: &mut Editor, scene: &JsonObject, at: &[usize], max_height: f32) {
    let p = theme::p();
    let o = object_at(scene, at).unwrap().clone();
    let v = view(&o);
    let id = at.iter().map(usize::to_string).collect::<Vec<_>>().join(".");
    let mut edit: Option<(JsonObject, Option<String>)> = None;
    let mut set = |field: &str, value: Option<Json>, merge: bool| {
        let next = update_object(scene, at, |o| set_field(o, field, value));
        edit = Some((next, merge.then(|| format!("{id}/{field}"))));
    };
    let mut show_event: Option<usize> = None;
    let mut add_event = false;

    let (name, active) = header(ui, &glyph(&v), &v.name, "Name", Some(v.active));
    if let Some(name) = name {
        set("name", Some(Json::from(name.replace('/', ""))), true);
    }
    if let Some(b) = active {
        set("active", Some(Json::from(b)), false);
    }

    body(ui, max_height, |ui| {
        let at_text = format!("{}, {}", v.position[0], v.position[1]);
        section(ui, "transform", "Transform", Some(&at_text), true, |ui| {
            row(ui, "Position", Some("Center, relative to the parent, in pixels (y down)."), |ui| {
                if let Some(p) = vector(ui, &v.position, &["X", "Y"]) {
                    set("position", Some(nums(&p)), true);
                }
            });
            row(ui, "Size", Some("Before scaling. Also the collider and the click area."), |ui| {
                if let Some(p) = vector(ui, &v.size, &["W", "H"]) {
                    set("size", Some(nums(&p)), true);
                }
            });
            row(ui, "Rotation", Some("Degrees, clockwise on screen."), |ui| {
                let width = ((ui.available_width() - 5.0) / 2.0).floor();
                if let Some(n) = number_with(ui, v.rotation, false, width, Tag { letter: None, unit: Some("°") }) {
                    set("rotation", Some(num(n)), true);
                }
            });
            row(ui, "Scale", None, |ui| {
                if let Some(p) = vector(ui, &v.scale, &["X", "Y"]) {
                    set("scale", Some(nums(&p)), true);
                }
            });
        });

        section(ui, "look", "Look", Some(&readable(&v.shape)), true, |ui| {
            row(ui, "Shape", None, |ui| {
                let width = ui.available_width();
                if let Some(s) = choice_with(ui, &v.shape, &SHAPES, width, readable) {
                    set("shape", Some(Json::from(s)), false);
                }
            });
            if v.shape == "sprite" {
                row(ui, "Sprite", Some("An image relative to the scene file (PNG in the MonoGame player)."), |ui| {
                    if let Some(s) = text(ui, v.sprite.as_deref().unwrap_or(""), "images/hero.png", true) {
                        set("sprite", (!s.is_empty()).then(|| Json::from(s)), true);
                    }
                });
            }
            row(ui, "Color", Some("Fill or sprite tint. Its alpha also fades the text and children."), |ui| {
                if let Some(c) = color(ui, o.get("color").and_then(Json::as_str).unwrap_or("#FFFFFF")) {
                    set("color", Some(Json::from(c)), true);
                }
            });
            row(ui, "Layer", Some("Higher layers are drawn in front and get clicks first."), |ui| {
                if let Some(n) = number_with(ui, v.layer as f64, true, 80.0, Tag::default()) {
                    set("layer", Some(num(n)), true);
                }
                ui.with_layout(Layout::right_to_left(Align::Center), |ui| {
                    if let Some(b) = widgets::switch(ui, v.visible, "Visible") {
                        set("visible", Some(Json::from(b)), false);
                    }
                    ui.label(RichText::new("Visible").color(p.text2));
                });
            });
            row(ui, "Text", None, |ui| {
                let rows = v.text.lines().count().clamp(1, 4);
                if let Some(s) = multiline(ui, &v.text, rows, "No text") {
                    set("text", Some(Json::from(s)), true);
                }
            });
            if !v.text.is_empty() {
                row(ui, "Text color", None, |ui| {
                    if let Some(c) = color(ui, o.get("textColor").and_then(Json::as_str).unwrap_or("#000000")) {
                        set("textColor", Some(Json::from(c)), true);
                    }
                });
                row(ui, "Text size", None, |ui| {
                    if let Some(n) = number_with(ui, v.text_size, false, 80.0, Tag { letter: None, unit: Some("px") }) {
                        set("textSize", Some(num(n.max(1.0))), true);
                    }
                });
            }
        });

        let has_collider = v.collider != "none" || !v.tags.is_empty();
        let collider = match (v.collider.as_str(), v.tags.is_empty()) {
            ("none", true) => "No collider".to_string(),
            ("none", false) => v.tags.join(", "),
            (c, true) => readable(c),
            (c, false) => format!("{} · {}", readable(c), v.tags.join(", ")),
        };
        section(ui, &format!("collider/{has_collider}"), "Collider and tags", Some(&collider), has_collider, |ui| {
            row(ui, "Collider", Some("Area: overlaps fire On enter and On exit. Solid: also stops moving solids."), |ui| {
                let width = ui.available_width();
                if let Some(s) = widgets::segmented(ui, &v.collider, &COLLIDERS, width, readable) {
                    set("collider", Some(Json::from(s)), false);
                }
            });
            row(ui, "Tags", Some("Separated by commas; compared ignoring case."), |ui| {
                if let Some(s) = text(ui, &v.tags.join(", "), "player, enemy", false) {
                    let tags: Vec<Json> = s.split(',').map(str::trim).filter(|t| !t.is_empty()).map(Json::from).collect();
                    set("tags", Some(Json::Array(tags)), true);
                }
            });
        });

        let locals = o.get("locals").and_then(Json::as_object).cloned().unwrap_or_default();
        let count = if locals.is_empty() { "None".to_string() } else { locals.len().to_string() };
        section(ui, &format!("locals/{}", !locals.is_empty()), "Local variables", Some(&count), !locals.is_empty(), |ui| {
            if let Some((vars, key)) = variables(ui, &format!("locals/{id}"), &locals) {
                set("locals", vars.map(Json::Object), key.is_some());
            }
        });

        let save = o.get("save").and_then(Json::as_object).cloned();
        section(ui, &format!("save/{}", save.is_some()), "Save", Some(if save.is_some() { "Saved" } else { "Not saved" }), save.is_some(), |ui| {
            row(ui, "Save it", Some("Save game keeps this object."), |ui| {
                if let Some(b) = widgets::switch(ui, save.is_some(), "Save it") {
                    set("save", b.then(|| json!({})), false);
                }
            });
            if let Some(save) = &save {
                let with = |key: &str, value: Option<Json>| {
                    let mut s = save.clone();
                    match value {
                        Some(v) => {
                            s.insert(key.into(), v);
                        }
                        None => {
                            s.shift_remove(key);
                        }
                    }
                    Some(Json::Object(s))
                };
                row(ui, "Id", Some("Default: the object's path."), |ui| {
                    if let Some(s) = text(ui, save.get("id").and_then(Json::as_str).unwrap_or(""), &object_path(scene, at), true) {
                        set("save", with("id", (!s.is_empty()).then(|| Json::from(s))), true);
                    }
                });
                for (label, key, default_on, tip) in [
                    ("Locals", "locals", true, "Keep its local variables."),
                    ("Transform", "transform", false, "Keep its position, rotation and scale."),
                    ("Active", "active", false, "Keep whether it is active."),
                ] {
                    row(ui, label, Some(tip), |ui| {
                        let on = save.get(key).and_then(Json::as_bool).unwrap_or(default_on);
                        if let Some(b) = widgets::switch(ui, on, label) {
                            set("save", with(key, (b != default_on).then_some(Json::Bool(b))), false);
                        }
                    });
                }
            }
        });

        let list: Vec<Json> = o.get("events").and_then(Json::as_array).cloned().unwrap_or_default();
        let shown = matches!(&ed.shared.node, Some((events::Owner::Object { at: a, .. }, _)) if a == at).then(|| ed.shared.event_of(at));
        section(ui, "events", "Events", Some(&list.len().to_string()), true, |ui| {
            ui.spacing_mut().item_spacing.y = 4.0;
            for (i, e) in list.iter().enumerate() {
                let name = e.pointer("/document/name").and_then(Json::as_str).or_else(|| e.get("file").and_then(Json::as_str)).unwrap_or("Event");
                let enabled = e.pointer("/document/enabled") != Some(&Json::Bool(false));
                if event_link(ui, name, shown == Some(i) || (shown.is_none() && i == 0), enabled).clicked() {
                    show_event = Some(i);
                }
            }
            if ghost(ui, "Add Event", "Add an Event to this object").clicked() {
                add_event = true;
            }
        });
    });

    if let Some((next, key)) = edit {
        ed.change(next, key.as_deref());
    } else if add_event {
        events::add_event(ed, at);
    }
    if let Some(i) = show_event {
        ed.shared.select_event(at, i);
    }
}
