//! Ready-made objects for the Create menu, like GameObject > Strand in Unity: a shape, its collider and
//! tags, and the Events that make it work.

use serde_json::{json, Value};
use std::collections::HashSet;
use strand_model::edit::new_event_id;
use strand_model::{Json, JsonObject};

pub struct Preset {
    pub name: &'static str,
    pub icon: &'static str,
    pub description: &'static str,
    /// A separator goes before this one in the menu.
    pub group_start: bool,
    make: fn() -> Value,
}

fn event(id: &str, name: &str, triggers: Value, instructions: Value) -> Value {
    json!({ "document": { "format": "strand.event/0", "id": id, "name": name, "triggers": triggers, "instructions": instructions } })
}

pub const PRESETS: &[Preset] = &[
    Preset {
        name: "Empty",
        icon: "circle-dot",
        description: "No shape: a folder for children, or a holder for Events.",
        group_start: false,
        make: || json!({ "name": "Empty", "shape": "none" }),
    },
    Preset {
        name: "Box",
        icon: "square",
        description: "A rectangle.",
        group_start: false,
        make: || json!({ "name": "Box", "size": [80, 80], "color": "#A78BFA" }),
    },
    Preset {
        name: "Circle",
        icon: "circle",
        description: "An ellipse.",
        group_start: false,
        make: || json!({ "name": "Circle", "size": [80, 80], "shape": "ellipse", "color": "#60A5FA" }),
    },
    Preset {
        name: "Text",
        icon: "type",
        description: "Text with no shape behind it.",
        group_start: false,
        make: || json!({ "name": "Text", "size": [240, 40], "shape": "none", "text": "Text", "textColor": "#FFFFFF", "textSize": 24, "layer": 5 }),
    },
    Preset {
        name: "Player",
        icon: "gamepad-2",
        description: "Tagged player, solid, moves with WASD, the arrows or a gamepad stick from the start.",
        group_start: true,
        make: || {
            json!({ "name": "Player", "size": [48, 48], "color": "#A78BFA", "layer": 2, "tags": ["player"], "collider": "solid",
                "events": [event("player-move", "Move with input", json!([{ "type": "core.lifecycle.on-start@1" }]),
                    json!([{ "type": "input.move.with-input@1", "params": { "speed": 240 } }]))] })
        },
    },
    Preset {
        name: "Wall",
        icon: "brick-wall",
        description: "A solid block that the player and moving objects stop at.",
        group_start: false,
        make: || json!({ "name": "Wall", "size": [240, 32], "color": "#8C9199", "layer": 1, "collider": "solid" }),
    },
    Preset {
        name: "Pickup",
        icon: "gem",
        description: "Disappears with a message when the player touches it.",
        group_start: false,
        make: || {
            json!({ "name": "Pickup", "size": [28, 28], "shape": "ellipse", "color": "#FFCC26", "layer": 2, "tags": ["pickup"], "collider": "area",
                "events": [event("pickup", "Picked up", json!([{ "type": "stage.physics.on-enter@1", "params": { "tag": "player" } }]),
                    json!([{ "type": "stage.ui.show-message@1", "params": { "text": "Picked up!", "seconds": 2 } }, { "type": "stage.object.destroy@1" }]))] })
        },
    },
    Preset {
        name: "Zone",
        icon: "scan",
        description: "An area that shows a message when the player walks in.",
        group_start: false,
        make: || {
            json!({ "name": "Zone", "size": [160, 120], "color": "#60A5FA40", "collider": "area",
                "events": [event("zone-enter", "Player enters", json!([{ "type": "stage.physics.on-enter@1", "params": { "tag": "player" } }]),
                    json!([{ "type": "stage.ui.show-message@1", "params": { "text": "You found the zone.", "seconds": 2 } }]))] })
        },
    },
    Preset {
        name: "Spinner",
        icon: "rotate-cw",
        description: "Turns all the time, from the start.",
        group_start: false,
        make: || {
            json!({ "name": "Spinner", "size": [60, 60], "color": "#F472B6",
                "events": [event("spin", "Spin", json!([{ "type": "core.lifecycle.on-start@1" }]),
                    json!([{ "type": "core.control.while@1", "params": { "body": [
                        { "type": "tween.transform.rotate-by@1", "params": { "angles": [0, 0, 360], "duration": 2, "ease": "linear" } }] } }]))] })
        },
    },
    Preset {
        name: "Mover",
        icon: "move-right",
        description: "Moves right all the time, from the start (a bullet or a platform).",
        group_start: false,
        make: || {
            json!({ "name": "Mover", "size": [40, 20], "color": "#4ADE80",
                "events": [event("move", "Keep moving", json!([{ "type": "core.lifecycle.on-start@1" }]),
                    json!([{ "type": "stage.object.keep-moving@1", "params": { "velocity": [120, 0, 0] } }]))] })
        },
    },
];

/// Every Event id in the scene.
pub fn event_ids(scene: &JsonObject) -> HashSet<String> {
    fn walk(list: Option<&Json>, out: &mut HashSet<String>) {
        for o in list.and_then(Json::as_array).into_iter().flatten() {
            for e in o.get("events").and_then(Json::as_array).into_iter().flatten() {
                if let Some(id) = e.pointer("/document/id").and_then(Json::as_str) {
                    out.insert(id.to_string());
                }
            }
            walk(o.get("children"), out);
        }
    }
    let mut out = HashSet::new();
    walk(scene.get("objects"), &mut out);
    out
}

impl Preset {
    /// The object, placed at `position`, with Event ids that no other Event of the scene has.
    pub fn object(&self, scene: &JsonObject, position: [f64; 2]) -> JsonObject {
        let mut o = (self.make)().as_object().unwrap().clone();
        o.insert("position".into(), json!([position[0].round() as i64, position[1].round() as i64]));
        // Fields in the spec's order: name, position, then the rest.
        let mut ordered = strand_model::scene::ordered(&o);
        let mut taken = event_ids(scene);
        for e in ordered.get_mut("events").and_then(Json::as_array_mut).into_iter().flatten() {
            if let Some(d) = e.get_mut("document").and_then(Json::as_object_mut) {
                let base = d.get("id").and_then(Json::as_str).unwrap_or("event").to_string();
                let id = new_event_id(&base, &taken);
                taken.insert(id.clone());
                d.insert("id".into(), Json::from(id));
            }
        }
        std::mem::swap(&mut o, &mut ordered);
        o
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use strand_model::scene::{add_object, validate_scene};

    #[test]
    fn every_preset_is_a_valid_object_with_unique_event_ids() {
        let catalogs = strand_model::bundled::catalogs();
        let stage = catalogs.iter().find(|c| c.engine == "stage").unwrap();
        let mut scene = crate::editor::new_scene();
        for p in PRESETS {
            for _ in 0..2 {
                let o = p.object(&scene, [100.0, 100.0]);
                assert_eq!(o["name"], p.name);
                scene = add_object(&scene, &[], &o, None).0;
            }
        }
        let problems = validate_scene(&Json::Object(scene.clone()), stage);
        assert!(problems.is_empty(), "{problems:?}");
        let events: usize = PRESETS.iter().map(|p| (p.make)()["events"].as_array().map_or(0, Vec::len)).sum();
        assert_eq!(event_ids(&scene).len(), events * 2);
    }
}
