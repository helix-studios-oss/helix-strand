// The model tests of the web editor (tools/editor-web/tests/model.test.ts), in Rust: summary templates,
// sentences, validation against the conformance suite and the demos, scene edits, history and files.

use serde_json::json;
use std::collections::HashSet;
use std::path::{Path, PathBuf};
use std::time::Duration;
use strand_model::catalog::{readable, returns_compatible};
use strand_model::edit::{get_in, problem_path, slug, with};
use strand_model::history::History;
use strand_model::io::{kind_of, parse_document, serialize, DocKind};
use strand_model::scene::*;
use strand_model::summary::{display, render_template, sentence, sentence_parts, template_params, DisplayContext, PartStyle};
use strand_model::validate::validate_event;
use strand_model::{bundled, path, Catalog, Json, JsonObject, Kind, ParamDesc, ParamType, ProblemCode};

fn root() -> PathBuf {
    Path::new(env!("CARGO_MANIFEST_DIR")).join("../..").canonicalize().unwrap()
}

fn read(rel: impl AsRef<Path>) -> Json {
    let p = root().join(rel);
    serde_json::from_str(&std::fs::read_to_string(&p).unwrap_or_else(|e| panic!("{}: {e}", p.display()))).unwrap()
}

fn cat(id: &str) -> Catalog {
    bundled::catalog(id).unwrap()
}

fn obj(v: Json) -> JsonObject {
    v.as_object().unwrap().clone()
}

fn text(template: &str, values: &[(&str, &str)], defaults: &[&str]) -> Result<String, String> {
    let parts = render_template(
        template,
        |n| values.iter().find(|(k, _)| *k == n).map_or(n.to_string(), |(_, v)| v.to_string()),
        |n| defaults.contains(&n),
        |s| s.to_string(),
    )?;
    Ok(parts.concat())
}

#[test]
fn templates_drop_optional_segments_at_their_default() {
    assert_eq!(text("Wait {seconds} seconds[ of {clock} time]", &[("seconds", "2"), ("clock", "game")], &["clock"]).unwrap(), "Wait 2 seconds");
    assert_eq!(text("Wait {seconds} seconds[ of {clock} time]", &[("seconds", "2"), ("clock", "real")], &[]).unwrap(), "Wait 2 seconds of real time");
}

#[test]
fn templates_keep_doubled_characters_and_reject_malformed_ones() {
    assert_eq!(text("{{a}} [[b]] {x}", &[("x", "1")], &[]).unwrap(), "{a} [b] 1");
    assert!(text("{a", &[], &[]).unwrap_err().contains("Unclosed '{'"));
    assert!(text("[a [b]]", &[], &[]).unwrap_err().contains("Nested"));
    assert!(text("a]", &[], &[]).unwrap_err().contains("Unopened"));
    assert!(text("[a", &[], &[]).unwrap_err().contains("Unclosed '['"));
    assert_eq!(template_params("Set {name}[ ({scope})] to {value}").unwrap(), ["name", "scope", "value"]);
}

#[test]
fn every_summary_in_every_catalog_names_only_its_params() {
    let catalogs = bundled::catalogs();
    assert_eq!(catalogs.iter().map(|c| c.engine.as_str()).collect::<Vec<_>>(), ["stage", "unity", "godot", "unreal"]);
    for c in &catalogs {
        assert!(c.nodes.len() > 50, "{}", c.engine);
        for n in &c.nodes {
            if let Some(s) = &n.summary {
                for p in template_params(s).unwrap_or_else(|e| panic!("{} {e}", n.id)) {
                    assert!(n.param(&p).is_some(), "{} {{{p}}}", n.id);
                }
            }
        }
    }
    // The Unity catalog has the official modules' nodes too.
    let unity = cat("unity");
    for module in ["inventory", "quest", "dialogue", "behavior", "camera", "character"] {
        assert!(unity.nodes.iter().any(|n| n.module() == module), "{module}");
    }
}

#[test]
fn sentences_show_values_option_labels_signals_and_references() {
    let stage = cat("stage");
    let refs = ["Door".to_string(), "sounds/door.wav".to_string()];
    let ctx = DisplayContext { catalog: &stage, references: &refs };
    let s = |v: Json| sentence(Some(&v), &ctx);
    assert_eq!(s(json!({"type": "core.control.wait-seconds@1", "params": {"seconds": 2}})), "Wait 2 seconds");
    assert_eq!(s(json!({"type": "core.control.wait-seconds@1", "params": {"seconds": 0.5, "clock": "real"}})), "Wait 0.5 seconds of real time");
    assert_eq!(s(json!({"type": "input.button.on-press@1", "params": {"binding": "<Keyboard>/space"}})), "On press <Keyboard>/space");
    assert_eq!(
        s(json!({"type": "core.logic.is-true@1", "params": {"value": {"signal": "core.variables.get@1", "params": {"name": "hasKey"}}}})),
        "(hasKey) is true"
    );
    assert_eq!(s(json!({"type": "stage.object.set-active@1", "params": {"target": {"object": "#0"}, "active": false}})), "Set Door active: false");
    assert_eq!(
        s(json!({"type": "core.control.wait-seconds@1", "enabled": false, "note": "pause", "params": {"seconds": 1}})),
        "[off] Wait 1 seconds  // pause"
    );
    assert_eq!(s(json!({"type": "nope.nope.nope@1"})), "nope.nope.nope@1 (not in the stage catalog)");

    let parts = sentence_parts(Some(&json!({"type": "stage.object.set-active@1", "params": {"target": {"object": "#0"}, "active": false}})), &ctx);
    assert!(parts.iter().any(|p| p.style == PartStyle::Object && p.param.as_deref() == Some("target")));
    assert!(parts.iter().any(|p| p.style == PartStyle::Value && p.text == "false"));
}

#[test]
fn display_numbers_vectors_and_empty_values_like_the_mcp_preview() {
    let stage = cat("stage");
    let refs = ["Door".to_string(), "sounds/door.wav".to_string()];
    let ctx = DisplayContext { catalog: &stage, references: &refs };
    let p = |ty: ParamType| ParamDesc {
        name: "x".into(),
        ty,
        required: true,
        default: None,
        values: None,
        option_labels: None,
        label: None,
        hint: None,
        description: None,
    };
    assert_eq!(display(Some(&p(ParamType::Vector3)), Some(&json!([0, -169.0, 1.23456])), true, &ctx), "(0, -169, 1.2346)");
    assert_eq!(display(Some(&p(ParamType::Object)), Some(&Json::Null), true, &ctx), "Self");
    assert_eq!(display(Some(&p(ParamType::Object)), Some(&json!({"object": "target"})), true, &ctx), "Target");
    assert_eq!(display(Some(&p(ParamType::Asset)), Some(&json!({"asset": "#1"})), true, &ctx), "door.wav");
    assert_eq!(display(Some(&p(ParamType::String)), Some(&json!("")), true, &ctx), "\"\"");
}

#[test]
fn validation_passes_the_conformance_cases_with_the_cores_paths_and_codes() {
    let stage = cat("stage");
    let dir = root().join("conformance/cases/validation");
    let mut files: Vec<_> = std::fs::read_dir(&dir).unwrap().map(|e| e.unwrap().path()).collect();
    files.sort();
    let mut checked = 0;
    for f in files {
        let case = read(&f);
        let Some(expect) = case.get("expectProblems").and_then(Json::as_array) else { continue };
        let mut found: Vec<String> = validate_event(&case["event"], &stage)
            .into_iter()
            .filter(|p| p.code != ProblemCode::InvalidDocument)
            .map(|p| format!("{} {}", p.path, p.code.name()))
            .collect();
        found.sort();
        let mut wanted: Vec<String> = expect.iter().map(|p| format!("{} {}", p["path"].as_str().unwrap(), p["code"].as_str().unwrap())).collect();
        wanted.sort();
        assert_eq!(found, wanted, "{}", case["id"]);
        checked += 1;
    }
    assert!(checked >= 5, "{checked} cases");
}

fn unity_demos() -> Vec<PathBuf> {
    let r = root();
    let mut files = vec![
        r.join("engines/unity/com.helixstudios.strand/Editor/Demos/Data/quiz.json"),
        r.join("engines/unity/com.helixstudios.strand/Editor/Demos/Data/shooter.json"),
    ];
    for m in std::fs::read_dir(r.join("modules")).unwrap() {
        let d = m.unwrap().path().join("unity/Editor/Demo/Data");
        if d.is_dir() {
            for f in std::fs::read_dir(d).unwrap() {
                let f = f.unwrap().path();
                if f.extension().is_some_and(|x| x == "json") {
                    files.push(f);
                }
            }
        }
    }
    files
}

#[test]
fn validation_finds_no_problems_in_the_unity_demos() {
    let unity = cat("unity");
    let mut count = 0;
    for f in unity_demos() {
        let demo = read(&f);
        for e in demo["events"].as_array().unwrap() {
            let problems = validate_event(&e["document"], &unity);
            assert!(problems.is_empty(), "{} {}: {problems:?}", f.display(), e["document"]["id"]);
            count += 1;
        }
    }
    assert!(count > 50, "{count}");
}

#[test]
fn validation_of_scenes_reports_scene_and_event_problems_with_full_paths() {
    let stage = cat("stage");
    let basics = Json::Object(bundled::sample_scene());
    assert_eq!(validate_scene(&basics, &stage), vec![]);
    let broken = with(&basics, &path!["objects", 5, "colour"], Some(json!("#fff")));
    let broken = with(&broken, &path!["objects", 5, "events", 0, "document", "triggers", 0, "params", "nope"], Some(json!(1)));
    let problems = validate_scene(&broken, &stage);
    let mut paths: Vec<_> = problems.iter().map(|p| p.problem.path.clone()).collect();
    paths.sort();
    assert_eq!(paths, ["objects/5/colour", "objects/5/events/0/document/triggers/0/nope"]);
    assert!(problems.iter().all(|p| p.object.as_deref() == Some(&[5][..])));
    assert_eq!(problems.iter().find(|p| p.problem.path.contains("events")).unwrap().event, Some(0));
}

#[test]
fn validation_checks_what_the_schema_asks_for() {
    let stage = cat("stage");
    let p = validate_event(&json!({"format": "strand.event/0", "id": "", "triggers": [{"type": "Bad Id"}], "instructions": {}}), &stage);
    let found: Vec<_> = p.iter().map(|x| format!("{} {}", x.path, x.code.name())).collect();
    assert_eq!(found, ["triggers/0 unknown-node", "id invalid-document", "instructions invalid-document", "triggers/0/type invalid-document"]);
}

#[test]
fn signals_must_return_a_type_the_param_takes() {
    assert!(returns_compatible(Some(ParamType::Number), ParamType::Integer));
    assert!(returns_compatible(Some(ParamType::String), ParamType::Enum));
    assert!(!returns_compatible(Some(ParamType::Vector3), ParamType::Number));
    let doc = json!({"format": "strand.event/0", "id": "x", "triggers": [], "instructions": [{"type": "core.control.wait-seconds@1", "params": {"seconds": {"signal": "stage.random.number@1"}}}]});
    assert_eq!(validate_event(&doc, &cat("stage")), vec![]);
}

#[test]
fn new_nodes_of_every_kind_validate_in_every_engine() {
    assert_eq!(readable("moveSpeed"), "Move Speed");
    assert_eq!(readable("max-health"), "Max Health");
    for c in bundled::catalogs() {
        for d in &c.nodes {
            let node = Json::Object(d.new_node());
            let doc = match d.kind {
                Kind::Trigger => json!({"format": "strand.event/0", "id": "x", "triggers": [node], "instructions": []}),
                Kind::Instruction => json!({"format": "strand.event/0", "id": "x", "triggers": [], "instructions": [node]}),
                Kind::Condition => {
                    json!({"format": "strand.event/0", "id": "x", "triggers": [], "instructions": [{"type": "core.control.if@1", "params": {"conditions": [node]}}]})
                }
                Kind::Signal => {
                    json!({"format": "strand.event/0", "id": "x", "triggers": [], "instructions": [{"type": "core.debug.log@1", "params": {"text": node}}]})
                }
            };
            let problems: Vec<_> = validate_event(&doc, &c).into_iter().filter(|p| !(d.kind == Kind::Signal && p.message.contains("returns"))).collect();
            assert!(problems.is_empty(), "{} {}: {problems:?}", c.engine, d.id);
        }
    }
}

#[test]
fn world_transforms_match_strand_stage() {
    let scene = obj(
        json!({"format": "strand.scene/0", "objects": [{"name": "A", "position": [100, 100], "rotation": 90, "scale": [2, 2], "children": [{"name": "B", "position": [10, 0]}]}]}),
    );
    let flat = flatten(&scene);
    let b = flat.iter().find(|f| f.view.name == "B").unwrap();
    let [x, y] = apply(b.matrix, 0.0, 0.0);
    assert!((x - 100.0).abs() < 1e-9 && (y - 120.0).abs() < 1e-9, "{x} {y}");
    assert_eq!(object_path(&scene, &[0, 0]), "A/B");
}

#[test]
fn objects_are_added_duplicated_reordered_and_removed_with_unique_names() {
    let basics = bundled::sample_scene();
    let count = roots(&basics).len();
    let (s, at) = add_object(&basics, &[], &obj(json!({"name": "Door"})), None);
    assert_eq!(object_at(&s, &at).unwrap()["name"], "Door 2");
    let (s, at) = duplicate_object(&s, &at);
    assert_eq!(object_at(&s, &at).unwrap()["name"], "Door 3");
    let before = object_at(&s, &[at[0] - 1]).unwrap()["name"].clone();
    let (moved, at) = reorder(&s, &at, -1);
    assert_eq!(object_at(&moved, &at).unwrap()["name"], "Door 3");
    assert_eq!(object_at(&moved, &[at[0] + 1]).unwrap()["name"], before);
    let removed = remove_object(&moved, &at);
    assert!(!serde_json::to_string(&removed).unwrap().contains("Door 3"));
    assert_eq!(roots(&basics).len(), count);
}

#[test]
fn indent_and_outdent_keep_the_world_position() {
    let scene = obj(
        json!({"format": "strand.scene/0", "objects": [{"name": "Parent", "position": [200, 100], "rotation": 90}, {"name": "Child", "position": [250, 100]}]}),
    );
    let (inside, at) = indent(&scene, &[1]);
    assert_eq!(at, [0, 0]);
    let w = world_of(&inside, &at);
    assert!((w[4] - 250.0).abs() < 1e-9 && (w[5] - 100.0).abs() < 1e-9);
    let local = view(object_at(&inside, &at).unwrap()).position;
    assert!(local[0].abs() < 1e-9 && (local[1] + 50.0).abs() < 1e-9, "{local:?}");
    let (out, at) = outdent(&inside, &at);
    assert_eq!(at, [1]);
    assert_eq!(view(object_at(&out, &at).unwrap()).position, [250.0, 100.0]);
    assert_eq!(object_at(&out, &at).unwrap()["position"], json!([250, 100]));
    assert!(!object_at(&out, &[0]).unwrap().contains_key("children"));
}

#[test]
fn history_merges_quick_edits_of_one_field() {
    let ms = Duration::from_millis;
    let mut h = History::new(1);
    h.commit(2, Some("a"), ms(1000));
    h.commit(3, Some("a"), ms(1500));
    h.commit(4, Some("b"), ms(1600));
    assert_eq!(h.past, [1, 3]);
    h.undo();
    assert_eq!(h.present, 3);
    h.redo();
    assert_eq!(h.present, 4);
    h.replace(9);
    h.commit_from(4, 10, ms(2000));
    assert_eq!(h.past, [1, 3, 4]);
    h.undo();
    assert_eq!(h.present, 4);
}

#[test]
fn edits_by_path() {
    let doc = json!({"a": [{"b": 1}]});
    let next = with(&doc, &path!["a", 0, "c"], Some(json!(2)));
    assert_eq!(doc, json!({"a": [{"b": 1}]}));
    assert_eq!(get_in(&next, &path!["a", 0, "c"]), Some(&json!(2)));
    assert_eq!(with(&next, &path!["a", 0, "b"], None), json!({"a": [{"c": 2}]}));
    assert_eq!(problem_path(&path!["instructions", 0, "params", "then", 1, "params", "seconds"]), "instructions/0/then/1/seconds");
    assert_eq!(slug("¡Abrí la Puerta!"), "abri-la-puerta");
    assert_eq!(slug("!!!"), "event");
    let id = strand_model::edit::new_event_id("Open door", &HashSet::new());
    assert!(id.starts_with("open-door-") && id.len() == "open-door-".len() + 4, "{id}");
}

#[test]
fn files_know_scenes_and_events_and_write_scenes_back_unchanged() {
    let basics = bundled::sample_scene();
    assert_eq!(kind_of(&Json::Object(basics.clone())), Some(DocKind::Scene));
    assert_eq!(kind_of(&json!({"format": "strand.event/0"})), Some(DocKind::Event));
    assert!(parse_document(r#"{"format":"strand.demo/0"}"#, "x.json").unwrap_err().0.contains("not a scene file"));
    let text = serialize(DocKind::Scene, &basics);
    let (kind, again) = parse_document(&text, "basics.scene.json").unwrap();
    assert_eq!(kind, DocKind::Scene);
    assert_eq!(again, basics);
    // The demo file is written by the same rules, so it comes back byte for byte.
    let original = std::fs::read_to_string(root().join("engines/stage/demo/basics.scene.json")).unwrap();
    assert_eq!(text, original);
}
