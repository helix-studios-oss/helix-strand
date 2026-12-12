//! Node catalogs (spec/catalog-v0.md): what the editor knows about each node type.

use crate::{Json, JsonObject};
use serde::{Deserialize, Deserializer, Serialize};
use std::collections::{BTreeMap, HashMap};

#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash, Serialize, Deserialize)]
#[serde(rename_all = "lowercase")]
pub enum Kind {
    Trigger,
    Instruction,
    Condition,
    Signal,
}

impl Kind {
    pub fn name(self) -> &'static str {
        match self {
            Kind::Trigger => "trigger",
            Kind::Instruction => "instruction",
            Kind::Condition => "condition",
            Kind::Signal => "signal",
        }
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash, Serialize, Deserialize)]
#[serde(rename_all = "lowercase")]
pub enum ParamType {
    Any,
    Number,
    Integer,
    String,
    Bool,
    Enum,
    Values,
    Instructions,
    Conditions,
    Vector2,
    Vector3,
    Color,
    Object,
    Asset,
    /// A type this version does not know.
    #[serde(other)]
    Unknown,
}

impl ParamType {
    pub fn name(self) -> &'static str {
        match self {
            ParamType::Any => "any",
            ParamType::Number => "number",
            ParamType::Integer => "integer",
            ParamType::String => "string",
            ParamType::Bool => "bool",
            ParamType::Enum => "enum",
            ParamType::Values => "values",
            ParamType::Instructions => "instructions",
            ParamType::Conditions => "conditions",
            ParamType::Vector2 => "vector2",
            ParamType::Vector3 => "vector3",
            ParamType::Color => "color",
            ParamType::Object => "object",
            ParamType::Asset => "asset",
            ParamType::Unknown => "unknown",
        }
    }

    /// Instructions and conditions hold nested node lists.
    pub fn is_list(self) -> bool {
        matches!(self, ParamType::Instructions | ParamType::Conditions)
    }
}

/// Keeps an explicit `null` as `Some(Null)`, so "default": null differs from no default.
fn present<'de, D: Deserializer<'de>>(d: D) -> Result<Option<Json>, D::Error> {
    Json::deserialize(d).map(Some)
}

#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ParamDesc {
    pub name: String,
    #[serde(rename = "type")]
    pub ty: ParamType,
    #[serde(default)]
    pub required: bool,
    #[serde(default, deserialize_with = "present", skip_serializing_if = "Option::is_none")]
    pub default: Option<Json>,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub values: Option<Vec<String>>,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub option_labels: Option<BTreeMap<String, String>>,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub label: Option<String>,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub hint: Option<String>,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub description: Option<String>,
}

impl ParamDesc {
    /// The label a field shows: its label, or its name made readable.
    pub fn label(&self) -> String {
        self.label.clone().unwrap_or_else(|| readable(&self.name))
    }

    /// A value of the param's type to start with: its default, or an empty value of the type.
    pub fn initial_value(&self) -> Json {
        if let Some(d) = &self.default {
            return d.clone();
        }
        match self.ty {
            ParamType::Number | ParamType::Integer => Json::from(0),
            ParamType::String => Json::from(""),
            ParamType::Bool => Json::from(false),
            ParamType::Enum => Json::from(self.values.as_ref().and_then(|v| v.first()).cloned().unwrap_or_default()),
            ParamType::Vector2 => serde_json::json!([0, 0]),
            ParamType::Vector3 => serde_json::json!([0, 0, 0]),
            ParamType::Color => Json::from("#FFFFFF"),
            ParamType::Instructions | ParamType::Conditions | ParamType::Values => Json::Array(vec![]),
            _ => Json::Null,
        }
    }
}

#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
pub struct NodeDesc {
    pub id: String,
    pub kind: Kind,
    pub title: String,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub description: Option<String>,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub returns: Option<ParamType>,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub icon: Option<String>,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub summary: Option<String>,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub deprecated: Option<String>,
    #[serde(default)]
    pub params: Vec<ParamDesc>,
}

impl NodeDesc {
    pub fn param(&self, name: &str) -> Option<&ParamDesc> {
        self.params.iter().find(|p| p.name == name)
    }

    /// The module part of the id: "core" in "core.control.wait-seconds@1".
    pub fn module(&self) -> &str {
        module_of(&self.id)
    }

    /// The category part of the id: "control" in "core.control.wait-seconds@1".
    pub fn category(&self) -> &str {
        category_of(&self.id)
    }

    /// A new node of this type, with the required params filled in.
    pub fn new_node(&self) -> JsonObject {
        let mut params = JsonObject::new();
        for p in self.params.iter().filter(|p| p.required) {
            params.insert(p.name.clone(), p.initial_value());
        }
        let mut node = JsonObject::new();
        node.insert(if self.kind == Kind::Signal { "signal" } else { "type" }.into(), Json::from(self.id.clone()));
        if !params.is_empty() {
            node.insert("params".into(), Json::Object(params));
        }
        node
    }
}

/// One catalog file: `{ "format", "engine", "package", "version", "nodes": [...] }`.
#[derive(Debug, Clone, Deserialize)]
pub struct CatalogFile {
    #[serde(default)]
    pub package: String,
    #[serde(default)]
    pub version: String,
    pub nodes: Vec<NodeDesc>,
}

/// The nodes one engine knows: its own catalog plus its modules'. The first file that names an id wins.
#[derive(Debug, Clone, Default)]
pub struct Catalog {
    pub engine: String,
    pub title: String,
    pub note: String,
    pub nodes: Vec<NodeDesc>,
    by_id: HashMap<String, usize>,
}

impl Catalog {
    pub fn new(engine: &str, title: &str, files: impl IntoIterator<Item = CatalogFile>) -> Self {
        let mut c = Catalog { engine: engine.into(), title: title.into(), ..Default::default() };
        for file in files {
            for node in file.nodes {
                if c.by_id.contains_key(&node.id) {
                    continue;
                }
                c.by_id.insert(node.id.clone(), c.nodes.len());
                c.nodes.push(node);
            }
        }
        c
    }

    /// Reads catalog files from their JSON text.
    pub fn from_json<'a>(engine: &str, title: &str, files: impl IntoIterator<Item = &'a str>) -> Result<Self, serde_json::Error> {
        let files = files.into_iter().map(serde_json::from_str::<CatalogFile>).collect::<Result<Vec<_>, _>>()?;
        Ok(Self::new(engine, title, files))
    }

    pub fn by_id(&self, id: &str) -> Option<&NodeDesc> {
        self.by_id.get(id).map(|&i| &self.nodes[i])
    }

    /// The node with that id, when it has that kind (the core's TryGet).
    pub fn get(&self, id: &str, kind: Kind) -> Option<&NodeDesc> {
        self.by_id(id).filter(|d| d.kind == kind)
    }

    pub fn of_kind(&self, kind: Kind) -> impl Iterator<Item = &NodeDesc> {
        self.nodes.iter().filter(move |n| n.kind == kind)
    }
}

pub fn module_of(id: &str) -> &str {
    id.split('.').next().unwrap_or("")
}

pub fn category_of(id: &str) -> &str {
    id.split('.').nth(1).unwrap_or("")
}

/// Whether text is a node id like `module.category.name@1` (the event schema's pattern).
pub fn is_node_id(text: &str) -> bool {
    let Some((name, version)) = text.rsplit_once('@') else { return false };
    if version.is_empty() || !version.bytes().all(|b| b.is_ascii_digit()) {
        return false;
    }
    let parts: Vec<&str> = name.split('.').collect();
    parts.len() >= 2
        && parts.iter().all(|p| {
            let mut b = p.bytes();
            matches!(b.next(), Some(c) if c.is_ascii_lowercase()) && b.all(|c| c.is_ascii_lowercase() || c.is_ascii_digit() || c == b'-')
        })
}

/// "moveSpeed" → "Move Speed", "max-health" → "Max Health".
pub fn readable(name: &str) -> String {
    let mut spaced = String::with_capacity(name.len() + 4);
    let mut prev: Option<char> = None;
    for c in name.chars() {
        if c.is_ascii_uppercase() && prev.is_some_and(|p| p.is_ascii_lowercase() || p.is_ascii_digit()) {
            spaced.push(' ');
        }
        spaced.push(c);
        prev = Some(c);
    }
    spaced
        .split(|c: char| c.is_whitespace() || c == '_' || c == '-')
        .filter(|w| !w.is_empty())
        .map(|w| {
            let mut cs = w.chars();
            let first = cs.next().unwrap();
            first.to_uppercase().chain(cs).collect::<String>()
        })
        .collect::<Vec<_>>()
        .join(" ")
}

/// Whether a Signal returning `returns` fits a param of `ty` (the core's ReturnsCompatible).
pub fn returns_compatible(returns: Option<ParamType>, ty: ParamType) -> bool {
    let r = returns.unwrap_or(ParamType::Any);
    if r == ParamType::Any || ty == ParamType::Any {
        return true;
    }
    match ty {
        ParamType::Number | ParamType::Integer => r == ParamType::Number,
        ParamType::Enum => r == ParamType::String,
        _ => r == ty,
    }
}
