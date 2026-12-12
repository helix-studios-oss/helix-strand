//! Edits of JSON documents by path.

use crate::{Json, JsonObject};
use std::collections::HashSet;
use std::fmt;
use unicode_normalization::UnicodeNormalization;

/// One step of a path: an object key or a list index.
#[derive(Debug, Clone, PartialEq, Eq, Hash)]
pub enum Key {
    Field(String),
    Index(usize),
}

impl From<&str> for Key {
    fn from(s: &str) -> Self {
        Key::Field(s.into())
    }
}

impl From<String> for Key {
    fn from(s: String) -> Self {
        Key::Field(s)
    }
}

impl From<usize> for Key {
    fn from(i: usize) -> Self {
        Key::Index(i)
    }
}

impl fmt::Display for Key {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        match self {
            Key::Field(s) => f.write_str(s),
            Key::Index(i) => write!(f, "{i}"),
        }
    }
}

pub type Path = Vec<Key>;

/// Builds a path: `path!["instructions", 0, "params", "then"]`.
#[macro_export]
macro_rules! path {
    ($($k:expr),* $(,)?) => {{
        let path: $crate::edit::Path = vec![$($crate::edit::Key::from($k)),*];
        path
    }};
}

pub fn get_in<'a>(root: &'a Json, path: &[Key]) -> Option<&'a Json> {
    path.iter().try_fold(root, |v, k| match (v, k) {
        (Json::Array(a), Key::Index(i)) => a.get(*i),
        (Json::Object(o), Key::Field(f)) => o.get(f),
        _ => None,
    })
}

pub fn get_in_mut<'a>(root: &'a mut Json, path: &[Key]) -> Option<&'a mut Json> {
    path.iter().try_fold(root, |v, k| match (v, k) {
        (Json::Array(a), Key::Index(i)) => a.get_mut(*i),
        (Json::Object(o), Key::Field(f)) => o.get_mut(f),
        _ => None,
    })
}

/// Sets the value at `path` (`None` removes it: a list item is taken out, a key deleted). Missing or
/// mistyped containers on the way are replaced by empty ones; a list grows with nulls to reach an index.
pub fn set_in(root: &mut Json, path: &[Key], value: Option<Json>) {
    let Some((last, parents)) = path.split_last() else {
        *root = value.unwrap_or(Json::Null);
        return;
    };
    let mut v = root;
    for k in parents {
        v = match k {
            Key::Index(i) => {
                if !v.is_array() {
                    *v = Json::Array(vec![]);
                }
                let a = v.as_array_mut().unwrap();
                while a.len() <= *i {
                    a.push(Json::Null);
                }
                &mut a[*i]
            }
            Key::Field(f) => {
                if !v.is_object() {
                    *v = Json::Object(JsonObject::new());
                }
                v.as_object_mut().unwrap().entry(f.clone()).or_insert(Json::Null)
            }
        };
    }
    match last {
        Key::Index(i) => {
            if !v.is_array() {
                *v = Json::Array(vec![]);
            }
            let a = v.as_array_mut().unwrap();
            match value {
                None => {
                    if *i < a.len() {
                        a.remove(*i);
                    }
                }
                Some(x) => {
                    while a.len() <= *i {
                        a.push(Json::Null);
                    }
                    a[*i] = x;
                }
            }
        }
        Key::Field(f) => {
            if !v.is_object() {
                *v = Json::Object(JsonObject::new());
            }
            let o = v.as_object_mut().unwrap();
            match value {
                None => {
                    o.shift_remove(f);
                }
                Some(x) => {
                    o.insert(f.clone(), x);
                }
            }
        }
    }
}

/// A copy of `root` with the value at `path` set (or removed).
pub fn with(root: &Json, path: &[Key], value: Option<Json>) -> Json {
    let mut next = root.clone();
    set_in(&mut next, path, value);
    next
}

/// Removes a params object that became empty.
pub fn tidy_params(node: &mut JsonObject) {
    if node.get("params").and_then(Json::as_object).is_some_and(JsonObject::is_empty) {
        node.shift_remove("params");
    }
}

/// The problem path of a node path: the same segments without "params", joined by "/".
pub fn problem_path(path: &[Key]) -> String {
    path.iter().filter(|k| !matches!(k, Key::Field(f) if f == "params")).map(Key::to_string).collect::<Vec<_>>().join("/")
}

/// "Open the Door!" → "open-the-door"; accents dropped; "event" when nothing is left.
pub fn slug(text: &str) -> String {
    let mut out = String::new();
    let mut dash = false;
    for c in text.to_lowercase().nfkd().filter(|c| !('\u{300}'..='\u{36f}').contains(c)) {
        if c.is_ascii_lowercase() || c.is_ascii_digit() {
            if dash && !out.is_empty() {
                out.push('-');
            }
            dash = false;
            out.push(c);
        } else {
            dash = true;
        }
    }
    if out.is_empty() {
        "event".into()
    } else {
        out
    }
}

/// A new Event id from its name: the slug and four random characters ("open-door-k3x9").
pub fn new_event_id(name: &str, taken: &HashSet<String>) -> String {
    let base = slug(name);
    loop {
        let tail: String = (0..4).map(|_| fastrand::alphanumeric().to_ascii_lowercase()).collect();
        let id = format!("{base}-{tail}");
        if !taken.contains(&id) {
            return id;
        }
    }
}
