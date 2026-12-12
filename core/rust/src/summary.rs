//! Node summaries (spec/catalog-v0.md "Summary templates"): the sentence a card shows, the way the C#
//! core (SummaryTemplate) and the MCP server (Preview) render them.

use crate::catalog::{Catalog, NodeDesc, ParamDesc, ParamType};
use crate::{Json, JsonObject};

/// How a part of a sentence is drawn.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum PartStyle {
    Text,
    Value,
    Signal,
    Object,
    Missing,
    List,
}

#[derive(Debug, Clone, PartialEq)]
pub struct Part {
    pub text: String,
    /// The param this part shows; `None` for plain text.
    pub param: Option<String>,
    pub style: PartStyle,
}

impl Part {
    pub fn text(text: impl Into<String>) -> Self {
        Part { text: text.into(), param: None, style: PartStyle::Text }
    }
}

/// A piece of a parsed template.
#[derive(Debug, Clone, PartialEq)]
pub enum Piece {
    Text(String),
    Param(String),
    /// `[ ... ]`: shown only when a param inside it is not at its default.
    Optional(Vec<Piece>),
}

/// Parses a template: `{param}`, `[ optional ]`, doubled characters are literal, brackets do not nest.
pub fn parse_template(template: &str) -> Result<Vec<Piece>, String> {
    let chars: Vec<char> = template.chars().collect();
    let mut parts: Vec<Piece> = vec![];
    let mut optional: Option<Vec<Piece>> = None;
    let mut optional_start = 0;
    let mut buffer = String::new();
    let flush = |buffer: &mut String, into: &mut Vec<Piece>| {
        if !buffer.is_empty() {
            into.push(Piece::Text(std::mem::take(buffer)));
        }
    };
    let mut i = 0;
    while i < chars.len() {
        let c = chars[i];
        let doubled = i + 1 < chars.len() && chars[i + 1] == c;
        if matches!(c, '{' | '}' | '[' | ']') && doubled {
            buffer.push(c);
            i += 2;
            continue;
        }
        match c {
            '{' => {
                let Some(end) = chars[i + 1..].iter().position(|&x| x == '}').map(|p| p + i + 1) else {
                    return Err(format!("Unclosed '{{' at {i} in \"{template}\""));
                };
                let name: String = chars[i + 1..end].iter().collect();
                let target = optional.as_mut().unwrap_or(&mut parts);
                flush(&mut buffer, target);
                target.push(Piece::Param(name));
                i = end;
            }
            '[' => {
                if optional.is_some() {
                    return Err(format!("Nested '[' at {i} in \"{template}\""));
                }
                flush(&mut buffer, &mut parts);
                optional = Some(vec![]);
                optional_start = i;
            }
            ']' => {
                let Some(mut inner) = optional.take() else {
                    return Err(format!("Unopened ']' at {i} in \"{template}\""));
                };
                flush(&mut buffer, &mut inner);
                parts.push(Piece::Optional(inner));
            }
            _ => buffer.push(c),
        }
        i += 1;
    }
    if optional.is_some() {
        return Err(format!("Unclosed '[' at {optional_start} in \"{template}\""));
    }
    flush(&mut buffer, &mut parts);
    Ok(parts)
}

/// Renders a template: `{param}` becomes `display(param)`, and `[ ... ]` is kept only when a param inside
/// it is not at its default.
pub fn render_template<T>(
    template: &str,
    mut display: impl FnMut(&str) -> T,
    is_default: impl Fn(&str) -> bool,
    text: impl Fn(&str) -> T,
) -> Result<Vec<T>, String> {
    let mut out = vec![];
    for piece in parse_template(template)? {
        match piece {
            Piece::Text(s) => out.push(text(&s)),
            Piece::Param(p) => out.push(display(&p)),
            Piece::Optional(inner) => {
                let shown = inner.iter().any(|x| matches!(x, Piece::Param(p) if !is_default(p)));
                if shown {
                    for x in inner {
                        match x {
                            Piece::Text(s) => out.push(text(&s)),
                            Piece::Param(p) => out.push(display(&p)),
                            Piece::Optional(_) => unreachable!(),
                        }
                    }
                }
            }
        }
    }
    Ok(out)
}

/// The names of the params a template mentions, in order.
pub fn template_params(template: &str) -> Result<Vec<String>, String> {
    let mut names = vec![];
    fn walk(pieces: &[Piece], names: &mut Vec<String>) {
        for p in pieces {
            match p {
                Piece::Param(n) => names.push(n.clone()),
                Piece::Optional(inner) => walk(inner, names),
                Piece::Text(_) => {}
            }
        }
    }
    walk(&parse_template(template)?, &mut names);
    Ok(names)
}

/// What sentences need besides the node: the catalog and what `#i` stands for in the Event's references.
pub struct DisplayContext<'a> {
    pub catalog: &'a Catalog,
    pub references: &'a [String],
}

impl<'a> DisplayContext<'a> {
    pub fn new(catalog: &'a Catalog) -> Self {
        DisplayContext { catalog, references: &[] }
    }

    fn reference(&self, index: &str) -> Option<&str> {
        index.parse::<usize>().ok().and_then(|i| self.references.get(i)).map(String::as_str)
    }
}

/// The node type of a node object: its `type`, or its `signal`.
pub fn node_type(node: &JsonObject) -> &str {
    node.get("type").and_then(Json::as_str).or_else(|| node.get("signal").and_then(Json::as_str)).unwrap_or("(no type)")
}

/// JSON equality that treats 1 and 1.0 as the same number.
pub fn same(a: &Json, b: &Json) -> bool {
    match (a, b) {
        (Json::Number(x), Json::Number(y)) => x.as_f64() == y.as_f64(),
        (Json::Array(x), Json::Array(y)) => x.len() == y.len() && x.iter().zip(y).all(|(a, b)| same(a, b)),
        (Json::Object(x), Json::Object(y)) => x.len() == y.len() && x.iter().all(|(k, v)| y.get(k).is_some_and(|w| same(v, w))),
        _ => a == b,
    }
}

/// A number as the MCP preview shows it: at most four decimals, no "-0", no trailing ".0".
pub fn format_number(n: f64) -> String {
    if !n.is_finite() {
        return if n.is_nan() {
            "NaN".into()
        } else if n > 0.0 {
            "Infinity".into()
        } else {
            "-Infinity".into()
        };
    }
    let r = (n * 10000.0 + 0.5).floor() / 10000.0;
    let r = if r == 0.0 { 0.0 } else { r };
    format!("{r}")
}

fn reference_name(text: &str) -> &str {
    let trimmed = text.trim_end_matches('/');
    trimmed.rsplit_once('/').map_or(trimmed, |(_, last)| last)
}

/// Whether a param's value is its default (a param without a default never is).
pub fn is_default(p: Option<&ParamDesc>, value: Option<&Json>) -> bool {
    matches!((p.and_then(|p| p.default.as_ref()), value), (Some(d), Some(v)) if same(d, v))
}

/// The parts of a node's sentence: prefix ("[off] ", "not "), then the summary (or title) with values.
pub fn sentence_parts(node: Option<&Json>, ctx: &DisplayContext) -> Vec<Part> {
    let Some(node) = node.and_then(Json::as_object) else {
        return vec![Part { text: "(not a node)".into(), param: None, style: PartStyle::Missing }];
    };
    let ty = node_type(node);
    let mut out = vec![];
    if node.get("enabled") == Some(&Json::Bool(false)) {
        out.push(Part::text("[off] "));
    }
    if node.get("negate") == Some(&Json::Bool(true)) {
        out.push(Part::text("not "));
    }
    let Some(d) = ctx.catalog.by_id(ty) else {
        out.push(Part { text: format!("{ty} (not in the {} catalog)", ctx.catalog.engine), param: None, style: PartStyle::Missing });
        return out;
    };
    out.extend(body_parts(d, node.get("params").and_then(Json::as_object), ctx));
    out
}

fn body_parts(d: &NodeDesc, values: Option<&JsonObject>, ctx: &DisplayContext) -> Vec<Part> {
    let template = d.summary.as_deref().unwrap_or(&d.title);
    fn value<'v>(values: Option<&'v JsonObject>, p: &str) -> Option<&'v Json> {
        values.and_then(|v| v.get(p))
    }
    render_template(
        template,
        |p| display_part(d.param(p), value(values, p), ctx, p),
        |p| value(values, p).is_none() || is_default(d.param(p), value(values, p)),
        |s| Part::text(s),
    )
    .unwrap_or_else(|_| vec![Part::text(d.title.clone())])
}

/// A node's sentence as text, with its note after "//".
pub fn sentence(node: Option<&Json>, ctx: &DisplayContext) -> String {
    let mut text: String = sentence_parts(node, ctx).into_iter().map(|p| p.text).collect();
    if let Some(note) = node.and_then(|n| n.get("note")).and_then(Json::as_str).filter(|n| !n.is_empty()) {
        text += "  // ";
        text += note;
    }
    text
}

fn display_part(p: Option<&ParamDesc>, value: Option<&Json>, ctx: &DisplayContext, name: &str) -> Part {
    let ty = p.map_or(ParamType::Any, |p| p.ty);
    let value = value.or_else(|| p.and_then(|p| p.default.as_ref()));
    let style = if ty.is_list() {
        PartStyle::List
    } else if value.and_then(Json::as_object).is_some_and(|o| o.get("signal").is_some_and(Json::is_string) || o.get("type").is_some_and(Json::is_string)) {
        PartStyle::Signal
    } else if ty == ParamType::Object || value.and_then(Json::as_object).is_some_and(|o| o.get("object").is_some_and(Json::is_string)) {
        PartStyle::Object
    } else {
        PartStyle::Value
    };
    Part { text: display(p, value, true, ctx), param: Some(name.into()), style }
}

/// The display text of a param value (the MCP server's Preview.Display, with references resolved).
/// When `present` is false the param's default is shown.
pub fn display(p: Option<&ParamDesc>, value: Option<&Json>, present: bool, ctx: &DisplayContext) -> String {
    let ty = p.map_or(ParamType::Any, |p| p.ty);
    let value = if present { value } else { p.and_then(|p| p.default.as_ref()) };
    if ty == ParamType::Conditions {
        let list = value.and_then(Json::as_array).map(Vec::as_slice).unwrap_or(&[]);
        return if list.is_empty() { "always".into() } else { list.iter().map(|c| sentence(Some(c), ctx)).collect::<Vec<_>>().join(" and ") };
    }
    if ty == ParamType::Instructions {
        return "…".into();
    }
    let value = match value {
        None | Some(Json::Null) => {
            return match ty {
                ParamType::Object => "Self",
                ParamType::Asset => "(none)",
                _ => "(empty)",
            }
            .into()
        }
        Some(v) => v,
    };
    match value {
        Json::Object(o) => {
            if o.get("signal").is_some_and(Json::is_string) || o.get("type").is_some_and(Json::is_string) {
                return format!("({})", sentence(Some(value), ctx));
            }
            if let Some(obj) = o.get("object").and_then(Json::as_str) {
                return match obj {
                    "target" => "Target".into(),
                    "" | "self" => "Self".into(),
                    _ if obj.starts_with('#') => ctx.reference(&obj[1..]).map_or_else(|| format!("object {obj}"), |r| reference_name(r).into()),
                    _ => reference_name(obj).into(),
                };
            }
            if let Some(a) = o.get("asset").and_then(Json::as_str) {
                return match a.strip_prefix('#') {
                    Some(i) => ctx.reference(i).map_or_else(|| format!("asset {a}"), |r| reference_name(r).into()),
                    None => reference_name(a).into(),
                };
            }
            value.to_string()
        }
        Json::Array(list) => {
            if list.iter().all(Json::is_number) {
                format!("({})", list.iter().map(|x| format_number(x.as_f64().unwrap_or(0.0))).collect::<Vec<_>>().join(", "))
            } else {
                format!("[{}]", list.iter().map(|x| display(None, Some(x), true, ctx)).collect::<Vec<_>>().join(", "))
            }
        }
        Json::Bool(b) => b.to_string(),
        Json::Number(n) => format_number(n.as_f64().unwrap_or(0.0)),
        Json::String(s) => {
            if ty == ParamType::Enum {
                if let Some(label) = p.and_then(|p| p.option_labels.as_ref()).and_then(|l| l.get(s)) {
                    return label.clone();
                }
            }
            if s.is_empty() {
                "\"\"".into()
            } else {
                s.clone()
            }
        }
        Json::Null => unreachable!(),
    }
}

/// The title shown for a node type in pickers and errors.
pub fn node_title<'a>(d: Option<&'a NodeDesc>, id: &'a str) -> &'a str {
    d.map_or(id, |d| d.title.as_str())
}
