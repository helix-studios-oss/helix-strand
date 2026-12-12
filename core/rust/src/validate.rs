//! Validation of Event documents against a catalog (spec/format-v0.md §6), with the same paths and codes
//! as the C# core's Validator, plus the structure the event schema asks for.

use crate::catalog::{is_node_id, returns_compatible, Catalog, Kind, ParamDesc, ParamType};
use crate::{Json, JsonObject};

pub const EVENT_FORMAT: &str = "strand.event/0";
const POLICIES: [&str; 4] = ["ignore", "restart", "queue", "parallel"];

#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash)]
pub enum ProblemCode {
    InvalidFormat,
    UnknownNode,
    UnknownParameter,
    MissingParameter,
    InvalidValue,
    /// What the schemas ask for and the core reads leniently.
    InvalidDocument,
}

impl ProblemCode {
    pub fn name(self) -> &'static str {
        match self {
            ProblemCode::InvalidFormat => "invalid-format",
            ProblemCode::UnknownNode => "unknown-node",
            ProblemCode::UnknownParameter => "unknown-parameter",
            ProblemCode::MissingParameter => "missing-parameter",
            ProblemCode::InvalidValue => "invalid-value",
            ProblemCode::InvalidDocument => "invalid-document",
        }
    }
}

#[derive(Debug, Clone, PartialEq)]
pub struct Problem {
    /// Slash-separated path, relative to the document: "instructions/0/then/1/seconds".
    pub path: String,
    pub code: ProblemCode,
    pub message: String,
}

/// `#RRGGBB` or `#RRGGBBAA`.
pub fn is_color(v: Option<&Json>) -> bool {
    v.and_then(Json::as_str).is_some_and(|s| (s.len() == 7 || s.len() == 9) && s.starts_with('#') && s[1..].bytes().all(|b| b.is_ascii_hexdigit()))
}

/// `{"object": "..."}` or `{"asset": "..."}` (only that kind when given).
fn is_reference(v: &Json, kind: Option<&str>) -> bool {
    let Some(o) = v.as_object() else { return false };
    if o.len() != 1 {
        return false;
    }
    let (key, value) = o.iter().next().unwrap();
    (key == "object" || key == "asset") && value.is_string() && kind.is_none_or(|k| k == key)
}

struct Validator<'a> {
    catalog: &'a Catalog,
    problems: Vec<Problem>,
}

impl Validator<'_> {
    fn add(&mut self, path: impl Into<String>, code: ProblemCode, message: impl Into<String>) {
        self.problems.push(Problem { path: path.into(), code, message: message.into() });
    }

    fn node_list(&mut self, list: Option<&Json>, kind: Kind, path: &str) {
        let Some(items) = list.and_then(Json::as_array) else { return };
        for (i, node) in items.iter().enumerate() {
            let p = format!("{path}/{i}");
            let ty = node.get("type").and_then(Json::as_str).unwrap_or("");
            let Some(d) = self.catalog.get(ty, kind) else {
                self.add(p, ProblemCode::UnknownNode, format!("unknown {} {ty}", kind.name()));
                continue;
            };
            let empty = JsonObject::new();
            let raw = node.get("params").and_then(Json::as_object).unwrap_or(&empty);
            self.node_params(&d.params, raw, &p);
        }
    }

    fn node_params(&mut self, defs: &[ParamDesc], raw: &JsonObject, path: &str) {
        for (key, value) in raw {
            if key.starts_with("x-") {
                continue;
            }
            let p = format!("{path}/{key}");
            let Some(def) = defs.iter().find(|d| &d.name == key) else {
                self.add(p, ProblemCode::UnknownParameter, format!("unknown parameter {key}"));
                continue;
            };
            if def.ty.is_list() {
                if !value.is_array() {
                    self.add(p, ProblemCode::InvalidValue, "expected a list of nodes");
                    continue;
                }
                let kind = if def.ty == ParamType::Instructions { Kind::Instruction } else { Kind::Condition };
                self.node_list(Some(value), kind, &p);
            } else {
                self.param_value(value, def.ty, Some(def), &p);
            }
        }
        for def in defs {
            if def.required && !raw.contains_key(&def.name) {
                self.add(format!("{path}/{}", def.name), ProblemCode::MissingParameter, format!("missing parameter {}", def.name));
            }
        }
    }

    fn invalid(&mut self, path: &str, ty: ParamType) -> bool {
        self.add(path, ProblemCode::InvalidValue, format!("expected {}", ty.name()));
        false
    }

    fn param_value(&mut self, v: &Json, ty: ParamType, def: Option<&ParamDesc>, path: &str) -> bool {
        if let Some(signal) = v.get("signal").and_then(Json::as_str) {
            let Some(sd) = self.catalog.get(signal, Kind::Signal) else {
                self.add(path, ProblemCode::UnknownNode, format!("unknown signal {signal}"));
                return false;
            };
            if !returns_compatible(sd.returns, ty) {
                let returns = sd.returns.map_or("any", ParamType::name);
                self.add(path, ProblemCode::InvalidValue, format!("{signal} returns {returns}, expected {}", ty.name()));
            }
            let empty = JsonObject::new();
            let raw = v.get("params").and_then(Json::as_object).unwrap_or(&empty);
            let params = sd.params.clone();
            self.node_params(&params, raw, path);
            return true;
        }
        match ty {
            ParamType::Any => {
                if let Some(list) = v.as_array() {
                    if !list.iter().all(Json::is_number) {
                        self.add(path, ProblemCode::InvalidValue, "expected a vector literal");
                        return false;
                    }
                } else if v.is_object() && !is_reference(v, None) {
                    self.add(path, ProblemCode::InvalidValue, "expected a value");
                    return false;
                }
                true
            }
            ParamType::Values => {
                let Some(list) = v.as_array() else {
                    self.add(path, ProblemCode::InvalidValue, "expected a list of values");
                    return false;
                };
                let mut ok = true;
                for (i, item) in list.iter().enumerate() {
                    ok &= self.param_value(item, ParamType::Any, None, &format!("{path}/{i}"));
                }
                ok
            }
            ParamType::Enum => {
                let values = def.and_then(|d| d.values.as_deref()).unwrap_or(&[]);
                if !v.as_str().is_some_and(|s| values.iter().any(|x| x == s)) {
                    self.add(path, ProblemCode::InvalidValue, format!("expected one of {}", values.join(", ")));
                    return false;
                }
                true
            }
            ParamType::Number | ParamType::Integer => v.is_number() || self.invalid(path, ty),
            ParamType::String => v.is_string() || self.invalid(path, ty),
            ParamType::Bool => v.is_boolean() || self.invalid(path, ty),
            ParamType::Vector2 | ParamType::Vector3 => {
                let size = if ty == ParamType::Vector2 { 2 } else { 3 };
                v.as_array().is_some_and(|a| a.len() == size && a.iter().all(Json::is_number)) || self.invalid(path, ty)
            }
            ParamType::Color => is_color(Some(v)) || self.invalid(path, ty),
            ParamType::Object | ParamType::Asset => v.is_null() || is_reference(v, Some(ty.name())) || self.invalid(path, ty),
            _ => self.invalid(path, ty),
        }
    }

    /// Node fields the schema types: type id, flags, note and params.
    fn structure(&mut self, list: Option<&Json>, path: &str) {
        let Some(list) = list.and_then(Json::as_array) else { return };
        for (i, node) in list.iter().enumerate() {
            let p = format!("{path}/{i}");
            let Some(node) = node.as_object() else {
                self.add(p, ProblemCode::InvalidDocument, "expected a node object");
                continue;
            };
            if let Some(ty) = node.get("type").and_then(Json::as_str) {
                if !ty.is_empty() && !is_node_id(ty) {
                    self.add(format!("{p}/type"), ProblemCode::InvalidDocument, "expected a node id like module.category.name@1");
                }
            }
            for flag in ["enabled", "breakpoint", "negate"] {
                if node.get(flag).is_some_and(|v| !v.is_boolean()) {
                    self.add(format!("{p}/{flag}"), ProblemCode::InvalidDocument, "expected true or false");
                }
            }
            if node.get("note").is_some_and(|v| !v.is_string()) {
                self.add(format!("{p}/note"), ProblemCode::InvalidDocument, "expected text");
            }
            match node.get("params") {
                Some(Json::Object(params)) => {
                    for (key, value) in params {
                        if value.as_array().is_some_and(|a| a.iter().any(|x| x.get("type").is_some_and(Json::is_string))) {
                            self.structure(Some(value), &format!("{p}/{key}"));
                        }
                    }
                }
                Some(_) => self.add(format!("{p}/params"), ProblemCode::InvalidDocument, "expected an object"),
                None => {}
            }
        }
    }
}

/// Validates an Event document. Problems the core finds come first, in its order.
pub fn validate_event(doc: &Json, catalog: &Catalog) -> Vec<Problem> {
    let mut v = Validator { catalog, problems: vec![] };
    let Some(d) = doc.as_object() else {
        v.add("", ProblemCode::InvalidDocument, "An Event document must be a JSON object");
        return v.problems;
    };
    if d.get("format").and_then(Json::as_str) != Some(EVENT_FORMAT) {
        v.add("format", ProblemCode::InvalidFormat, format!("expected {EVENT_FORMAT}"));
    }
    if let Some(reentry) = d.get("reentry").filter(|r| !r.is_null()) {
        let policy = reentry.get("policy").and_then(Json::as_str);
        if !policy.is_some_and(|p| POLICIES.contains(&p)) {
            v.add("reentry/policy", ProblemCode::InvalidValue, "expected ignore, restart, queue or parallel");
        }
        if let Some(limit) = reentry.get("limit").filter(|l| !l.is_null()) {
            let ok = limit.as_f64().is_some_and(|n| (1.0..=2147483647.0).contains(&n) && n.fract() == 0.0);
            if !ok {
                v.add("reentry/limit", ProblemCode::InvalidValue, "expected an integer of at least 1");
            }
        }
    }
    v.node_list(d.get("triggers"), Kind::Trigger, "triggers");
    v.node_list(d.get("instructions"), Kind::Instruction, "instructions");

    if !d.get("id").and_then(Json::as_str).is_some_and(|s| !s.is_empty()) {
        v.add("id", ProblemCode::InvalidDocument, "expected a non-empty id");
    }
    for key in ["triggers", "instructions"] {
        if !d.get(key).is_some_and(Json::is_array) {
            v.add(key, ProblemCode::InvalidDocument, "expected a list of nodes");
        }
    }
    for key in ["name", "note"] {
        if d.get(key).is_some_and(|x| !x.is_string()) {
            v.add(key, ProblemCode::InvalidDocument, "expected text");
        }
    }
    if d.get("enabled").is_some_and(|x| !x.is_boolean()) {
        v.add("enabled", ProblemCode::InvalidDocument, "expected true or false");
    }
    v.structure(d.get("triggers"), "triggers");
    v.structure(d.get("instructions"), "instructions");
    v.problems
}
