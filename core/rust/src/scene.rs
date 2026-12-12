//! Scene files (spec/scene-v0.md): reading them the way Strand Stage does, the object tree, the
//! transforms the canvas draws with, tree edits and validation.
//!
//! An object is addressed by its index path in the tree: `[2, 0]` is the first child of the third root.

use crate::catalog::Catalog;
use crate::validate::{is_color, validate_event, Problem, ProblemCode};
use crate::{number, Json, JsonObject};

pub const SCENE_FORMAT: &str = "strand.scene/0";
pub const SHAPES: [&str; 4] = ["rect", "ellipse", "sprite", "none"];
pub const COLLIDERS: [&str; 3] = ["none", "area", "solid"];

/// Object fields, in the order the spec lists them (and the editor writes them).
pub const OBJECT_FIELDS: [&str; 20] = [
    "name",
    "position",
    "size",
    "rotation",
    "scale",
    "shape",
    "sprite",
    "color",
    "text",
    "textColor",
    "textSize",
    "layer",
    "active",
    "visible",
    "tags",
    "collider",
    "locals",
    "save",
    "events",
    "children",
];

/// A problem in a scene file.
#[derive(Debug, Clone, PartialEq)]
pub struct SceneProblem {
    pub problem: Problem,
    /// Index path of the object, when the problem is in one.
    pub object: Option<Vec<usize>>,
    /// Index of the Event entry, when the problem is in one.
    pub event: Option<usize>,
}

pub type Vec2 = [f64; 2];

/// An object's fields with the defaults filled in.
#[derive(Debug, Clone, PartialEq)]
pub struct ObjectView {
    pub name: String,
    pub position: Vec2,
    pub size: Vec2,
    pub rotation: f64,
    pub scale: Vec2,
    pub shape: String,
    pub sprite: Option<String>,
    pub color: String,
    pub text: String,
    pub text_color: String,
    pub text_size: f64,
    pub layer: i64,
    pub active: bool,
    pub visible: bool,
    pub tags: Vec<String>,
    pub collider: String,
}

fn num(v: Option<&Json>, d: f64) -> f64 {
    v.and_then(Json::as_f64).unwrap_or(d)
}

pub fn vec2(v: Option<&Json>) -> Option<Vec2> {
    match v.and_then(Json::as_array).map(Vec::as_slice) {
        Some([x, y]) => Some([x.as_f64()?, y.as_f64()?]),
        _ => None,
    }
}

fn text(v: Option<&Json>, d: &str) -> String {
    v.and_then(Json::as_str).unwrap_or(d).to_string()
}

fn boolean(v: Option<&Json>, d: bool) -> bool {
    v.and_then(Json::as_bool).unwrap_or(d)
}

fn color(v: Option<&Json>, d: &str) -> String {
    if is_color(v) {
        text(v, d)
    } else {
        d.into()
    }
}

/// A `[x, y]` JSON array, integers written without ".0".
pub fn vec2_json(v: Vec2) -> Json {
    Json::Array(vec![number(v[0]), number(v[1])])
}

pub fn view(o: &JsonObject) -> ObjectView {
    ObjectView {
        name: text(o.get("name"), ""),
        position: vec2(o.get("position")).unwrap_or([0.0, 0.0]),
        size: vec2(o.get("size")).unwrap_or([0.0, 0.0]),
        rotation: num(o.get("rotation"), 0.0),
        scale: vec2(o.get("scale")).unwrap_or([1.0, 1.0]),
        shape: text(o.get("shape"), "rect"),
        sprite: o.get("sprite").and_then(Json::as_str).map(String::from),
        color: color(o.get("color"), "#FFFFFF"),
        text: text(o.get("text"), ""),
        text_color: color(o.get("textColor"), "#000000"),
        text_size: num(o.get("textSize"), 20.0),
        layer: num(o.get("layer"), 0.0).trunc() as i64,
        active: boolean(o.get("active"), true),
        visible: boolean(o.get("visible"), true),
        tags: o.get("tags").and_then(Json::as_array).map(|t| t.iter().filter_map(Json::as_str).map(String::from).collect()).unwrap_or_default(),
        collider: text(o.get("collider"), "none"),
    }
}

pub fn scene_size(scene: &JsonObject) -> Vec2 {
    vec2(scene.get("size")).unwrap_or([960.0, 540.0])
}

pub fn scene_background(scene: &JsonObject) -> String {
    color(scene.get("background"), "#1F1F24")
}

/// `#RRGGBB[AA]` as (r, g, b, a) bytes; white when it is not a color.
pub fn rgba(color: &str) -> [u8; 4] {
    let byte = |i: usize| color.get(i..i + 2).and_then(|h| u8::from_str_radix(h, 16).ok());
    if is_color(Some(&Json::from(color))) {
        [byte(1).unwrap(), byte(3).unwrap(), byte(5).unwrap(), if color.len() == 9 { byte(7).unwrap() } else { 255 }]
    } else {
        [255; 4]
    }
}

pub fn children(o: &JsonObject) -> Vec<&JsonObject> {
    o.get("children").and_then(Json::as_array).map(|c| c.iter().filter_map(Json::as_object).collect()).unwrap_or_default()
}

pub fn roots(scene: &JsonObject) -> Vec<&JsonObject> {
    scene.get("objects").and_then(Json::as_array).map(|c| c.iter().filter_map(Json::as_object).collect()).unwrap_or_default()
}

pub fn object_at<'a>(scene: &'a JsonObject, at: &[usize]) -> Option<&'a JsonObject> {
    let mut list = roots(scene);
    let mut found = None;
    for &i in at {
        let o = *list.get(i)?;
        found = Some(o);
        list = children(o);
    }
    found
}

/// Indices in `children`/`objects` skip entries that are not objects, as [`object_at`] does.
fn nth_object_mut(list: &mut [Json], i: usize) -> Option<&mut JsonObject> {
    list.iter_mut().filter_map(Json::as_object_mut).nth(i)
}

pub fn object_at_mut<'a>(scene: &'a mut JsonObject, at: &[usize]) -> Option<&'a mut JsonObject> {
    let (&first, rest) = at.split_first()?;
    let mut o = nth_object_mut(scene.get_mut("objects")?.as_array_mut()?, first)?;
    for &i in rest {
        o = nth_object_mut(o.get_mut("children")?.as_array_mut()?, i)?;
    }
    Some(o)
}

/// The object's path as the runtime writes it: "Game/Door".
pub fn object_path(scene: &JsonObject, at: &[usize]) -> String {
    (1..=at.len()).map(|n| object_at(scene, &at[..n]).and_then(|o| o.get("name")).and_then(Json::as_str).unwrap_or("?")).collect::<Vec<_>>().join("/")
}

/// A 2D affine matrix `[a, b, c, d, e, f]`: x' = a x + c y + e, y' = b x + d y + f.
pub type Matrix = [f64; 6];

pub const IDENTITY: Matrix = [1.0, 0.0, 0.0, 1.0, 0.0, 0.0];

/// `a` then `b` (row vectors, like System.Numerics.Matrix3x2: local × parent).
pub fn multiply(a: Matrix, b: Matrix) -> Matrix {
    [
        a[0] * b[0] + a[1] * b[2],
        a[0] * b[1] + a[1] * b[3],
        a[2] * b[0] + a[3] * b[2],
        a[2] * b[1] + a[3] * b[3],
        a[4] * b[0] + a[5] * b[2] + b[4],
        a[4] * b[1] + a[5] * b[3] + b[5],
    ]
}

pub fn local_matrix(v: &ObjectView) -> Matrix {
    let r = v.rotation.to_radians();
    let (sin, cos) = r.sin_cos();
    let [sx, sy] = v.scale;
    [sx * cos, sx * sin, -sy * sin, sy * cos, v.position[0], v.position[1]]
}

pub fn invert(m: Matrix) -> Option<Matrix> {
    let det = m[0] * m[3] - m[1] * m[2];
    if det.abs() < 1e-12 {
        return None;
    }
    let (a, b, c, d) = (m[3] / det, -m[1] / det, -m[2] / det, m[0] / det);
    Some([a, b, c, d, -(m[4] * a + m[5] * c), -(m[4] * b + m[5] * d)])
}

pub fn apply(m: Matrix, x: f64, y: f64) -> Vec2 {
    [m[0] * x + m[2] * y + m[4], m[1] * x + m[3] * y + m[5]]
}

/// One object of [`flatten`], with its world transform.
#[derive(Debug, Clone)]
pub struct Flat {
    pub at: Vec<usize>,
    pub view: ObjectView,
    pub depth: usize,
    pub matrix: Matrix,
    pub alpha: f64,
    pub active_in_hierarchy: bool,
    pub visible_in_hierarchy: bool,
}

/// Every object, parents first, with its world transform.
pub fn flatten(scene: &JsonObject) -> Vec<Flat> {
    fn walk(list: Vec<&JsonObject>, prefix: &[usize], parent: Option<&Flat>, out: &mut Vec<Flat>) {
        for (i, o) in list.into_iter().enumerate() {
            let v = view(o);
            let alpha = rgba(&v.color)[3] as f64 / 255.0;
            let local = local_matrix(&v);
            let mut at = prefix.to_vec();
            at.push(i);
            let f = Flat {
                at,
                depth: prefix.len(),
                matrix: parent.map_or(local, |p| multiply(local, p.matrix)),
                alpha: parent.map_or(alpha, |p| alpha * p.alpha),
                active_in_hierarchy: v.active && parent.is_none_or(|p| p.active_in_hierarchy),
                visible_in_hierarchy: v.visible && parent.is_none_or(|p| p.visible_in_hierarchy),
                view: v,
            };
            out.push(f);
            let f = out.last().unwrap().clone();
            walk(children(o), &f.at, Some(&f), out);
        }
    }
    let mut out = vec![];
    walk(roots(scene), &[], None, &mut out);
    out
}

/// The order the runtime draws in: layer, then scene order.
pub fn draw_order(flat: &[Flat]) -> Vec<&Flat> {
    let mut list: Vec<&Flat> = flat.iter().collect();
    list.sort_by_key(|f| f.view.layer); // stable: scene order within a layer
    list
}

// ---- Tree edits. Each returns a new scene and leaves the old one as it was. ----

fn list_of<'a>(scene: &'a mut JsonObject, parent_at: &[usize]) -> &'a mut Vec<Json> {
    let holder = if parent_at.is_empty() { scene } else { object_at_mut(scene, parent_at).expect("parent object") };
    let key = if parent_at.is_empty() { "objects" } else { "children" };
    if !holder.get(key).is_some_and(Json::is_array) {
        holder.insert(key.into(), Json::Array(vec![]));
    }
    holder.get_mut(key).unwrap().as_array_mut().unwrap()
}

fn tidy(scene: &mut JsonObject, parent_at: &[usize]) {
    if parent_at.is_empty() {
        return;
    }
    if let Some(parent) = object_at_mut(scene, parent_at) {
        if parent.get("children").and_then(Json::as_array).is_some_and(Vec::is_empty) {
            parent.shift_remove("children");
        }
    }
}

/// Position in the raw list of the `i`th object entry (entries that are not objects are skipped).
fn raw_index(list: &[Json], i: usize) -> usize {
    list.iter().enumerate().filter(|(_, x)| x.is_object()).nth(i).map_or(list.len(), |(j, _)| j)
}

pub fn update_object(scene: &JsonObject, at: &[usize], change: impl FnOnce(&mut JsonObject)) -> JsonObject {
    let mut next = scene.clone();
    if let Some(o) = object_at_mut(&mut next, at) {
        change(o);
    }
    next
}

/// A name not used by the siblings: "Box", "Box 2", "Box 3"...
pub fn unique_name(siblings: &[Json], base: &str) -> String {
    let used = |n: &str| siblings.iter().any(|s| s.get("name").and_then(Json::as_str) == Some(n));
    if !used(base) {
        return base.into();
    }
    let stem = match base.rsplit_once(' ') {
        Some((stem, digits)) if !digits.is_empty() && digits.bytes().all(|b| b.is_ascii_digit()) => stem,
        _ => base,
    };
    (2..).map(|n| format!("{stem} {n}")).find(|c| !used(c)).unwrap()
}

/// Adds a copy of `object` under the parent (`[]` for the root), at `index` or last. Returns where it went.
pub fn add_object(scene: &JsonObject, parent_at: &[usize], object: &JsonObject, index: Option<usize>) -> (JsonObject, Vec<usize>) {
    let mut next = scene.clone();
    let list = list_of(&mut next, parent_at);
    let mut o = object.clone();
    let base = o.get("name").and_then(Json::as_str).filter(|n| !n.is_empty()).unwrap_or("Object").to_string();
    o.insert("name".into(), Json::from(unique_name(list, &base)));
    let count = list.iter().filter(|x| x.is_object()).count();
    let i = index.unwrap_or(count).min(count);
    let raw = raw_index(list, i);
    list.insert(raw, Json::Object(o));
    let mut at = parent_at.to_vec();
    at.push(i);
    (next, at)
}

pub fn remove_object(scene: &JsonObject, at: &[usize]) -> JsonObject {
    let mut next = scene.clone();
    let Some((&i, parent_at)) = at.split_last() else { return next };
    let list = list_of(&mut next, parent_at);
    let raw = raw_index(list, i);
    if raw < list.len() {
        list.remove(raw);
    }
    tidy(&mut next, parent_at);
    next
}

pub fn duplicate_object(scene: &JsonObject, at: &[usize]) -> (JsonObject, Vec<usize>) {
    let Some(o) = object_at(scene, at) else { return (scene.clone(), at.to_vec()) };
    let (&i, parent_at) = at.split_last().unwrap();
    add_object(scene, parent_at, o, Some(i + 1))
}

/// Moves an object among its siblings (delta -1 up, +1 down).
pub fn reorder(scene: &JsonObject, at: &[usize], delta: isize) -> (JsonObject, Vec<usize>) {
    let Some((&i, parent_at)) = at.split_last() else { return (scene.clone(), at.to_vec()) };
    let mut next = scene.clone();
    let list = list_of(&mut next, parent_at);
    let count = list.iter().filter(|x| x.is_object()).count() as isize;
    let j = i as isize + delta;
    if j < 0 || j >= count {
        return (scene.clone(), at.to_vec());
    }
    let o = list.remove(raw_index(list, i));
    let raw = raw_index(list, j as usize);
    list.insert(raw, o);
    let mut moved = parent_at.to_vec();
    moved.push(j as usize);
    (next, moved)
}

/// Makes the object the last child of the sibling above it, keeping where it is in the world.
pub fn indent(scene: &JsonObject, at: &[usize]) -> (JsonObject, Vec<usize>) {
    match at.split_last() {
        Some((&i, parent_at)) if i > 0 => {
            let mut new_parent = parent_at.to_vec();
            new_parent.push(i - 1);
            reparent(scene, at, &new_parent, None)
        }
        _ => (scene.clone(), at.to_vec()),
    }
}

/// Moves the object out of its parent, right after it, keeping where it is in the world.
pub fn outdent(scene: &JsonObject, at: &[usize]) -> (JsonObject, Vec<usize>) {
    if at.len() < 2 {
        return (scene.clone(), at.to_vec());
    }
    let parent_at = &at[..at.len() - 1];
    let (&p, grand) = parent_at.split_last().unwrap();
    reparent(scene, at, grand, Some(p + 1))
}

/// The world matrix of the object at that path: its local matrix × its parent's × ... × the root's.
pub fn world_of(scene: &JsonObject, at: &[usize]) -> Matrix {
    let mut result = IDENTITY;
    for n in 1..=at.len() {
        let Some(o) = object_at(scene, &at[..n]) else { break };
        result = multiply(local_matrix(&view(o)), result);
    }
    result
}

/// Where an object's parent space puts a world point.
pub fn to_parent_space(scene: &JsonObject, at: &[usize], world: Vec2) -> Vec2 {
    let parent_at = &at[..at.len().saturating_sub(1)];
    if parent_at.is_empty() {
        return world;
    }
    invert(world_of(scene, parent_at)).map_or(world, |inv| apply(inv, world[0], world[1]))
}

/// Moves an object under a new parent (`[]` for the root) keeping its world position.
pub fn reparent(scene: &JsonObject, at: &[usize], new_parent_at: &[usize], index: Option<usize>) -> (JsonObject, Vec<usize>) {
    if new_parent_at.len() >= at.len() && new_parent_at[..at.len()] == *at {
        return (scene.clone(), at.to_vec());
    }
    let Some(o) = object_at(scene, at) else { return (scene.clone(), at.to_vec()) };
    let world = world_of(scene, at);
    let parent_world = if new_parent_at.is_empty() { IDENTITY } else { world_of(scene, new_parent_at) };
    let local = apply(invert(parent_world).unwrap_or(IDENTITY), world[4], world[5]);
    let mut moved = o.clone();
    moved.insert("position".into(), vec2_json([round(local[0]), round(local[1])]));

    let mut next = remove_object(scene, at);
    let fixed = shift_after_removal(new_parent_at, at);
    let list = list_of(&mut next, &fixed);
    let count = list.iter().filter(|x| x.is_object()).count();
    let i = index.map_or(count, |index| shift_index_after_removal(&fixed, at, index).min(count));
    let raw = raw_index(list, i);
    list.insert(raw, Json::Object(moved));
    let mut new_at = fixed;
    new_at.push(i);
    (next, new_at)
}

fn shift_after_removal(path: &[usize], removed: &[usize]) -> Vec<usize> {
    let parent = &removed[..removed.len() - 1];
    let mut out = path.to_vec();
    if out.len() > parent.len() && out[..parent.len()] == *parent && out[parent.len()] > removed[removed.len() - 1] {
        out[parent.len()] -= 1;
    }
    out
}

fn shift_index_after_removal(new_parent: &[usize], removed: &[usize], index: usize) -> usize {
    let parent = &removed[..removed.len() - 1];
    if new_parent == parent && index > removed[removed.len() - 1] {
        index - 1
    } else {
        index
    }
}

/// Rounds to two decimals (positions the editor writes).
pub fn round(n: f64) -> f64 {
    (n * 100.0 + 0.5).floor() / 100.0
}

/// The path text of every object, for object pickers.
pub fn all_paths(scene: &JsonObject) -> Vec<(Vec<usize>, String)> {
    flatten(scene).into_iter().map(|f| (f.at.clone(), object_path(scene, &f.at))).collect()
}

/// An object's fields in spec order (unknown and x- fields last), dropping nothing.
pub fn ordered(o: &JsonObject) -> JsonObject {
    let mut out = JsonObject::new();
    for k in OBJECT_FIELDS {
        if let Some(v) = o.get(k) {
            let v = match (k, v) {
                ("children", Json::Array(c)) => Json::Array(c.iter().map(|x| x.as_object().map_or_else(|| x.clone(), |o| Json::Object(ordered(o)))).collect()),
                _ => v.clone(),
            };
            out.insert(k.into(), v);
        }
    }
    for (k, v) in o {
        if !out.contains_key(k) {
            out.insert(k.clone(), v.clone());
        }
    }
    out
}

// ---- Validation, as Strand Stage reads scenes (SceneDocument), collecting every problem. ----

struct SceneCheck<'a> {
    catalog: &'a Catalog,
    problems: Vec<SceneProblem>,
}

impl SceneCheck<'_> {
    fn add(&mut self, path: String, code: ProblemCode, message: impl Into<String>, object: Option<&[usize]>, event: Option<usize>) {
        self.problems.push(SceneProblem { problem: Problem { path, code, message: message.into() }, object: object.map(<[usize]>::to_vec), event });
    }

    fn objects(&mut self, list: &Json, path: &str, at: &[usize]) {
        let Some(list) = list.as_array() else {
            self.add(path.into(), ProblemCode::InvalidDocument, "expected a list of objects", (!at.is_empty()).then_some(at), None);
            return;
        };
        for (i, o) in list.iter().enumerate() {
            let mut here = at.to_vec();
            here.push(i);
            let p = format!("{path}/{i}");
            let sub = |k: &str| format!("{p}/{k}");
            let Some(o) = o.as_object() else {
                self.add(p.clone(), ProblemCode::InvalidDocument, "expected an object", Some(&here), None);
                continue;
            };
            let bad = |s: &mut Self, k: &str, message: &str| s.add(sub(k), ProblemCode::InvalidDocument, message, Some(&here), None);
            if !o.get("name").and_then(Json::as_str).is_some_and(|n| !n.is_empty() && !n.contains('/')) {
                bad(self, "name", "expected a name without '/'");
            }
            for (k, v) in o {
                match k.as_str() {
                    "name" => {}
                    "position" | "size" | "scale" => {
                        if vec2(Some(v)).is_none() {
                            bad(self, k, "expected [x, y]");
                        }
                    }
                    "rotation" | "textSize" | "layer" => {
                        if !v.is_number() {
                            bad(self, k, "expected a number");
                        }
                    }
                    "shape" => {
                        if !v.as_str().is_some_and(|s| SHAPES.contains(&s)) {
                            bad(self, k, &format!("expected one of {}", SHAPES.join(", ")));
                        }
                    }
                    "collider" => {
                        if !v.as_str().is_some_and(|s| COLLIDERS.contains(&s)) {
                            bad(self, k, &format!("expected one of {}", COLLIDERS.join(", ")));
                        }
                    }
                    "sprite" | "text" => {
                        if !v.is_string() {
                            bad(self, k, "expected text");
                        }
                    }
                    "color" | "textColor" => {
                        if !is_color(Some(v)) {
                            bad(self, k, "expected a color like \"#FF8800\"");
                        }
                    }
                    "active" | "visible" => {
                        if !v.is_boolean() {
                            bad(self, k, "expected true or false");
                        }
                    }
                    "tags" => {
                        if !v.as_array().is_some_and(|t| t.iter().all(Json::is_string)) {
                            bad(self, k, "expected a list of tags");
                        }
                    }
                    "locals" | "save" => {
                        if !v.is_object() {
                            bad(self, k, "expected an object");
                        }
                    }
                    "events" => match v.as_array() {
                        None => bad(self, k, "expected a list of Events"),
                        Some(events) => {
                            for (j, e) in events.iter().enumerate() {
                                self.event_entry(e, &format!("{p}/events/{j}"), &here, j);
                            }
                        }
                    },
                    "children" => self.objects(v, &sub("children"), &here),
                    _ if k.starts_with("x-") => {}
                    _ => bad(self, k, "unknown field"),
                }
            }
        }
    }

    fn event_entry(&mut self, e: &Json, path: &str, at: &[usize], index: usize) {
        let add = |s: &mut Self, sub: &str, message: &str, code: ProblemCode| {
            let p = if sub.is_empty() { path.to_string() } else { format!("{path}/{sub}") };
            s.add(p, code, message, Some(at), Some(index));
        };
        let Some(e) = e.as_object() else {
            add(self, "", "expected an object", ProblemCode::InvalidDocument);
            return;
        };
        if e.get("document").is_some_and(|d| !d.is_object()) {
            add(self, "document", "expected an Event document", ProblemCode::InvalidDocument);
        }
        if e.get("file").is_some_and(|f| !f.is_string()) {
            add(self, "file", "expected text", ProblemCode::InvalidDocument);
        }
        if e.contains_key("document") == e.contains_key("file") {
            add(self, "", "give either document or file", ProblemCode::InvalidDocument);
        }
        if e.get("references").is_some_and(|r| !r.as_array().is_some_and(|r| r.iter().all(Json::is_string))) {
            add(self, "references", "expected a list", ProblemCode::InvalidDocument);
        }
        for k in e.keys() {
            if !["document", "file", "references"].contains(&k.as_str()) && !k.starts_with("x-") {
                add(self, k, "unknown field", ProblemCode::InvalidDocument);
            }
        }
        if let Some(doc) = e.get("document").filter(|d| d.is_object()) {
            for p in validate_event(doc, self.catalog) {
                let sub = if p.path.is_empty() { "document".to_string() } else { format!("document/{}", p.path) };
                add(self, &sub, &p.message, p.code);
            }
        }
    }
}

/// Validates a scene file the way Strand Stage reads it, with each Event document checked against the catalog.
pub fn validate_scene(scene: &Json, catalog: &Catalog) -> Vec<SceneProblem> {
    let mut c = SceneCheck { catalog, problems: vec![] };
    let Some(s) = scene.as_object() else {
        c.add(String::new(), ProblemCode::InvalidDocument, "A scene must be a JSON object", None, None);
        return c.problems;
    };
    let add = |c: &mut SceneCheck, k: &str, m: &str| c.add(k.into(), ProblemCode::InvalidDocument, m, None, None);
    if s.get("format").and_then(Json::as_str) != Some(SCENE_FORMAT) {
        add(&mut c, "format", &format!("expected {SCENE_FORMAT}"));
    }
    if s.get("name").is_some_and(|n| !n.is_string()) {
        add(&mut c, "name", "expected text");
    }
    if s.get("size").is_some_and(|v| vec2(Some(v)).is_none()) {
        add(&mut c, "size", "expected [x, y]");
    }
    if s.contains_key("background") && !is_color(s.get("background")) {
        add(&mut c, "background", "expected a color like \"#FF8800\"");
    }
    if s.get("variables").is_some_and(|v| !v.is_object()) {
        add(&mut c, "variables", "expected an object");
    }
    for k in s.keys() {
        if !["format", "name", "size", "background", "variables", "objects"].contains(&k.as_str()) && !k.starts_with("x-") {
            add(&mut c, k, "unknown field");
        }
    }
    if let Some(objects) = s.get("objects") {
        c.objects(objects, "objects", &[]);
    }
    c.problems
}
