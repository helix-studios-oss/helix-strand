//! The Inspector: scene settings, or the selected object's sections (Transform, Look, Collider and tags,
//! Local variables, Save) and its Events.

use super::events;
use super::widgets::{self, check, choice, color, hint, multiline, number, row, section, text, tool, vector};
use crate::editor::Editor;
use crate::icons::icon;
use crate::theme;
use egui::{RichText, Ui};
use serde_json::{json, Value};
use std::collections::HashSet;
use strand_model::edit::new_event_id;
use strand_model::scene::{object_at, object_path, scene_size, update_object, view, COLLIDERS, SHAPES};
use strand_model::summary::same;
use strand_model::validate::EVENT_FORMAT;
use strand_model::{number as num, Json, JsonObject};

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

/// A name → value table, for global and local variables. Returns the new table (`None`: remove it) and a
/// merge key.
fn variables(ui: &mut Ui, id: &str, vars: &JsonObject) -> Option<(Option<JsonObject>, Option<String>)> {
    let mut out = None;
    if vars.is_empty() {
        hint(ui, "No variables.");
    }
    for (name, value) in vars {
        ui.horizontal(|ui| {
            let mut n = name.clone();
            let r = ui.add(egui::TextEdit::singleline(&mut n).font(egui::TextStyle::Monospace).desired_width(110.0));
            if r.lost_focus() || (r.changed() && ui.input(|i| i.key_pressed(egui::Key::Enter))) {
                let n = n.trim().to_string();
                if !n.is_empty() && n != *name && !vars.contains_key(&n) {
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
            if let Some(k) = choice(ui, &format!("{id}/{name}/type"), kind, &["Number", "Text", "Bool", "Vector", "None"]) {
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
            let new_value = match value {
                Value::Number(n) => number(ui, n.as_f64().unwrap_or(0.0), false).map(num),
                Value::String(s) => text(ui, s, "", false).map(Json::from),
                Value::Bool(b) => check(ui, *b, "").map(Json::from),
                Value::Array(a) => {
                    let v: Vec<f64> = a.iter().map(|x| x.as_f64().unwrap_or(0.0)).collect();
                    vector(ui, &v, &[]).map(|v| nums(&v))
                }
                _ => None,
            };
            if let Some(v) = new_value {
                let mut next = vars.clone();
                next.insert(name.clone(), v);
                out = Some((Some(next), key));
            }
            ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                if tool(ui, "x", "Remove", true).clicked() {
                    let mut next = vars.clone();
                    next.shift_remove(name);
                    out = Some(((!next.is_empty()).then_some(next), None));
                }
            });
        });
    }
    if widgets::button(ui, "plus", "Variable", "Add a variable").clicked() {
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

pub fn show(ui: &mut Ui, ed: &mut Editor) {
    let Some(scene) = ed.scene().cloned() else { return };
    egui::ScrollArea::vertical().auto_shrink([false, false]).show(ui, |ui| match ed.selection() {
        Some(at) => object(ui, ed, &scene, &at),
        None => scene_settings(ui, ed, &scene),
    });
}

fn title(ui: &mut Ui, name: &str, text: &str) {
    ui.horizontal(|ui| {
        ui.add(icon(name, 18.0, theme::BRAND_2));
        ui.label(RichText::new(text).heading());
    });
    ui.add_space(6.0);
}

fn scene_settings(ui: &mut Ui, ed: &mut Editor, scene: &JsonObject) {
    title(ui, "clapperboard", "Scene");
    let set = |ed: &mut Editor, key: &str, value: Option<Json>, merge: Option<&str>| {
        let mut next = scene.clone();
        match value {
            Some(v) => {
                next.insert(key.into(), v);
            }
            None => {
                next.shift_remove(key);
            }
        }
        ed.change(next, merge);
    };
    section(ui, "scene", "settings", "Scene", true, |ui| {
        row(ui, "Name", None, |ui| {
            if let Some(s) = text(ui, scene.get("name").and_then(Json::as_str).unwrap_or(""), "Scene", false) {
                set(ed, "name", (!s.is_empty()).then(|| Json::from(s)), Some("scene/name"));
            }
        });
        row(ui, "Size", Some("Logical size of the view in pixels; players scale it to their window."), |ui| {
            if let Some(v) = vector(ui, &scene_size(scene), &["W", "H"]) {
                set(ed, "size", Some(json!([v[0].round().max(1.0) as i64, v[1].round().max(1.0) as i64])), Some("scene/size"));
            }
        });
        row(ui, "Background", None, |ui| {
            if let Some(c) = color(ui, scene.get("background").and_then(Json::as_str).unwrap_or("#1F1F24")) {
                set(ed, "background", Some(Json::from(c)), Some("scene/bg"));
            }
        });
    });
    section(ui, "globals", "variable", "Global variables", true, |ui| {
        let empty = JsonObject::new();
        if let Some((vars, key)) = variables(ui, "globals", scene.get("variables").and_then(Json::as_object).unwrap_or(&empty)) {
            set(ed, "variables", vars.map(Json::Object), key.as_deref());
        }
    });
    hint(ui, "Select an object in the tree or the canvas to edit it and its Events.");
}

fn object(ui: &mut Ui, ed: &mut Editor, scene: &JsonObject, at: &[usize]) {
    let o = object_at(scene, at).unwrap().clone();
    let v = view(&o);
    let id = at.iter().map(usize::to_string).collect::<Vec<_>>().join(".");
    let mut edit: Option<(JsonObject, Option<String>)> = None;
    let mut set = |field: &str, value: Option<Json>, merge: bool| {
        let next = update_object(scene, at, |o| set_field(o, field, value));
        edit = Some((next, merge.then(|| format!("{id}/{field}"))));
    };

    ui.horizontal(|ui| {
        if let Some(b) = check(ui, v.active, "") {
            set("active", Some(Json::from(b)), false);
        }
        let mut name = v.name.clone();
        let r = ui.add(egui::TextEdit::singleline(&mut name).font(egui::TextStyle::Heading).desired_width(f32::INFINITY));
        if r.changed() {
            set("name", Some(Json::from(name.replace('/', ""))), true);
        }
    });
    ui.add_space(6.0);

    section(ui, "transform", "move-3d", "Transform", true, |ui| {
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
            if let Some(n) = number(ui, v.rotation, false) {
                set("rotation", Some(num(n)), true);
            }
        });
        row(ui, "Scale", None, |ui| {
            if let Some(p) = vector(ui, &v.scale, &["X", "Y"]) {
                set("scale", Some(nums(&p)), true);
            }
        });
    });

    section(ui, "look", "image", "Look", true, |ui| {
        row(ui, "Shape", None, |ui| {
            if let Some(s) = choice(ui, &format!("{id}/shape"), &v.shape, &SHAPES) {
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
            if let Some(n) = number(ui, v.layer as f64, true) {
                set("layer", Some(num(n)), true);
            }
        });
        row(ui, "Visible", None, |ui| {
            if let Some(b) = check(ui, v.visible, "") {
                set("visible", Some(Json::from(b)), false);
            }
        });
        row(ui, "Text", None, |ui| {
            if let Some(s) = multiline(ui, &v.text, 2) {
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
                if let Some(n) = number(ui, v.text_size, false) {
                    set("textSize", Some(num(n.max(1.0))), true);
                }
            });
        }
    });

    section(ui, "collider", "box", "Collider and tags", true, |ui| {
        row(ui, "Collider", Some("Area: overlaps fire On enter and On exit. Solid: also stops moving solids."), |ui| {
            if let Some(s) = choice(ui, &format!("{id}/collider"), &v.collider, &COLLIDERS) {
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
    section(ui, &format!("locals/{}", !locals.is_empty()), "variable", "Local variables", !locals.is_empty(), |ui| {
        if let Some((vars, key)) = variables(ui, &format!("locals/{id}"), &locals) {
            set("locals", vars.map(Json::Object), key.is_some());
        }
    });

    let save = o.get("save").and_then(Json::as_object).cloned();
    section(ui, &format!("save/{}", save.is_some()), "save", "Save", save.is_some(), |ui| {
        row(ui, "Save it", Some("Save game keeps this object."), |ui| {
            if let Some(b) = check(ui, save.is_some(), "") {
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
            row(ui, "Keeps", None, |ui| {
                if let Some(b) = check(ui, save.get("locals") != Some(&Json::Bool(false)), "Locals") {
                    set("save", with("locals", (!b).then_some(Json::Bool(false))), false);
                }
                if let Some(b) = check(ui, save.get("transform") == Some(&Json::Bool(true)), "Transform") {
                    set("save", with("transform", b.then_some(Json::Bool(true))), false);
                }
                if let Some(b) = check(ui, save.get("active") == Some(&Json::Bool(true)), "Active") {
                    set("save", with("active", b.then_some(Json::Bool(true))), false);
                }
            });
        }
    });

    // Events.
    let list: Vec<Json> = o.get("events").and_then(Json::as_array).cloned().unwrap_or_default();
    ui.add_space(4.0);
    ui.horizontal(|ui| {
        ui.add(icon("zap", 16.0, theme::kind_color(strand_model::Kind::Trigger)));
        ui.label(RichText::new("Events").heading());
        ui.label(RichText::new(format!("({})", list.len())).color(theme::MUTED));
        ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
            if widgets::button(ui, "plus", "Event", "Add an Event to this object").clicked() {
                let taken: HashSet<String> = list.iter().filter_map(|e| e.pointer("/document/id")?.as_str().map(String::from)).collect();
                let doc = json!({ "format": EVENT_FORMAT, "id": new_event_id(&format!("{} event", v.name), &taken), "name": "New Event", "triggers": [], "instructions": [] });
                let mut next = list.clone();
                next.push(json!({ "document": doc }));
                set("events", Some(Json::Array(next)), false);
            }
        });
    });
    ui.add_space(4.0);
    let catalog = ed.catalog().clone();
    let object_paths: Vec<String> = strand_model::scene::all_paths(scene).into_iter().map(|(_, p)| p).collect();
    let mut variables: events::Variables =
        scene.get("variables").and_then(Json::as_object).map(|g| g.keys().map(|k| (k.clone(), false)).collect()).unwrap_or_default();
    variables.extend(o.get("locals").and_then(Json::as_object).map(|l| l.keys().map(|k| (k.clone(), true)).collect::<Vec<_>>()).unwrap_or_default());
    let mut events_change: Option<(Vec<Json>, Option<String>)> = None;
    for (i, e) in list.iter().enumerate() {
        let entry = e.as_object().cloned().unwrap_or_default();
        let mut cx = events::PanelContext { catalog: &catalog, object_paths: &object_paths, variables: &variables, shared: &mut ed.shared };
        let owner = events::Owner::Object { at: at.to_vec(), event: i };
        let Some(action) = events::entry_panel(ui, &format!("{id}/events/{i}"), &entry, &mut cx, owner, i, list.len()) else { continue };
        let mut next = list.clone();
        let mut key = None;
        match action {
            events::EntryAction::Up => next.swap(i, i - 1),
            events::EntryAction::Down => next.swap(i, i + 1),
            events::EntryAction::Duplicate => {
                let mut copy = e.clone();
                let name = copy.pointer("/document/name").and_then(Json::as_str).unwrap_or("event").to_string();
                if let Some(d) = copy.get_mut("document").and_then(Json::as_object_mut) {
                    d.insert("id".into(), Json::from(new_event_id(&name, &HashSet::new())));
                }
                next.insert(i + 1, copy);
            }
            events::EntryAction::Remove => {
                next.remove(i);
            }
            events::EntryAction::Set(entry, merge) => {
                next[i] = Json::Object(entry);
                key = merge.map(|m| format!("{id}/events/{i}/{m}"));
            }
        }
        events_change = Some((next, key));
    }
    if let Some((next, key)) = events_change {
        let next = update_object(scene, at, |o| set_field(o, "events", (!next.is_empty()).then_some(Json::Array(next))));
        edit = Some((next, key));
    }

    if let Some((next, key)) = edit {
        ed.change(next, key.as_deref());
    }
}
