//! Reading and writing documents: which kind a file is, and the JSON text the editor writes.

use crate::scene::{ordered, SCENE_FORMAT};
use crate::validate::EVENT_FORMAT;
use crate::{Json, JsonObject};
use std::fmt;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum DocKind {
    Scene,
    Event,
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct ParseError(pub String);

impl fmt::Display for ParseError {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        f.write_str(&self.0)
    }
}

impl std::error::Error for ParseError {}

pub fn kind_of(data: &Json) -> Option<DocKind> {
    match data.get("format").and_then(Json::as_str) {
        Some(SCENE_FORMAT) => Some(DocKind::Scene),
        Some(EVENT_FORMAT) => Some(DocKind::Event),
        _ => None,
    }
}

/// Reads a scene file or an Event document; `name` is for the error messages.
pub fn parse_document(text: &str, name: &str) -> Result<(DocKind, JsonObject), ParseError> {
    let data: Json = serde_json::from_str(text).map_err(|e| ParseError(format!("{name} is not JSON: {e}")))?;
    let Some(kind) = kind_of(&data) else {
        let format = data.get("format").and_then(Json::as_str).unwrap_or("no format");
        return Err(ParseError(format!("{name} is not a scene file ({SCENE_FORMAT}) or an Event document ({EVENT_FORMAT}); it has {format}.")));
    };
    match data {
        Json::Object(o) => Ok((kind, o)),
        _ => unreachable!(),
    }
}

/// The text the editor writes: two-space JSON and a final newline; scene fields and object fields in
/// spec order, unknown fields kept after them.
pub fn serialize(kind: DocKind, data: &JsonObject) -> String {
    let out = match (kind, data.get("objects")) {
        (DocKind::Scene, Some(Json::Array(objects))) => {
            let mut out = JsonObject::new();
            for k in ["format", "name", "size", "background", "variables"] {
                if let Some(v) = data.get(k) {
                    out.insert(k.into(), v.clone());
                }
            }
            out.insert("objects".into(), Json::Array(objects.iter().map(|o| o.as_object().map_or_else(|| o.clone(), |o| Json::Object(ordered(o)))).collect()));
            for (k, v) in data {
                if !out.contains_key(k) {
                    out.insert(k.clone(), v.clone());
                }
            }
            out
        }
        _ => data.clone(),
    };
    let mut text = serde_json::to_string_pretty(&Json::Object(out)).expect("JSON");
    text.push('\n');
    text
}
