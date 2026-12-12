//! Events, authored like Game Creator's Inspector: an Event is When (Triggers) and Do (Instructions);
//! each node is a foldable card with its icon and sentence, and its params as fields. A type picker with
//! search and icons adds nodes, and every value can be a constant, a variable or a Signal.
//!
//! Paths start at the Event entry: `["document", "instructions", 0, "params", "then", 1]`. A standalone
//! Event document is edited as the entry `{ "document": doc }`.

use super::widgets::{self, check, choice, color, hint, number, text, tool, vector};
use crate::icons::icon;
use crate::theme;
use egui::{Color32, CornerRadius, RichText, Stroke, Ui};
use serde_json::json;
use std::collections::HashSet;
use strand_model::catalog::returns_compatible;
use strand_model::edit::{get_in, problem_path, set_in, tidy_params, Key, Path};
use strand_model::summary::{display, node_type, same, sentence_parts, DisplayContext, PartStyle};
use strand_model::validate::{validate_event, Problem};
use strand_model::{number as num, path, Catalog, Json, JsonObject, Kind, NodeDesc, ParamDesc, ParamType};

/// Common key bindings, offered for params with the "input" hint.
const INPUT_BINDINGS: [&str; 23] = [
    "<Keyboard>/space",
    "<Keyboard>/enter",
    "<Keyboard>/escape",
    "<Keyboard>/leftArrow",
    "<Keyboard>/rightArrow",
    "<Keyboard>/upArrow",
    "<Keyboard>/downArrow",
    "<Keyboard>/w",
    "<Keyboard>/a",
    "<Keyboard>/s",
    "<Keyboard>/d",
    "<Keyboard>/e",
    "<Keyboard>/f",
    "<Keyboard>/k",
    "<Keyboard>/q",
    "<Keyboard>/r",
    "<Keyboard>/f5",
    "<Keyboard>/f9",
    "<Mouse>/leftButton",
    "<Mouse>/rightButton",
    "<Gamepad>/buttonSouth",
    "<Gamepad>/buttonEast",
    "<Gamepad>/start",
];

const VARIABLE_SIGNAL: &str = "core.variables.get@1";

/// Which Event an edit or a pick is for.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Owner {
    /// The Event document that is open.
    Document,
    /// An Event entry of a scene object.
    Object { at: Vec<usize>, event: usize },
}

#[derive(Debug, Clone, PartialEq)]
pub enum PickTarget {
    /// Add the node at the end of the list at this path.
    Append(Path),
    /// Make the node the value at this path (a Signal).
    Set(Path),
}

/// The type picker, open.
#[derive(Debug, Clone)]
pub struct PickRequest {
    pub owner: Owner,
    pub kind: Kind,
    /// For Signals: the type of the param it goes into.
    pub param_type: Option<ParamType>,
    pub title: String,
    pub target: PickTarget,
}

/// What Event panels share across frames: the picker request, the copied node and cards to open.
#[derive(Default)]
pub struct Shared {
    pub pick: Option<PickRequest>,
    pub clipboard: Option<(Kind, JsonObject)>,
    /// Card ids that start open (nodes just added).
    pub open: HashSet<String>,
}

/// A scene's variables, for the Variable menu: (name, is local).
pub type Variables = Vec<(String, bool)>;

/// Everything a card needs while one Event entry is drawn; edits go to `out`.
pub struct Env<'a> {
    pub catalog: &'a Catalog,
    pub refs: Vec<String>,
    pub problems: Vec<Problem>,
    pub object_paths: &'a [String],
    pub variables: &'a Variables,
    pub owner: Owner,
    /// Ui id prefix.
    pub id: String,
    pub entry: &'a JsonObject,
    pub shared: &'a mut Shared,
    pub out: Option<(JsonObject, Option<String>)>,
}

impl Env<'_> {
    fn current(&self) -> Json {
        Json::Object(self.out.as_ref().map_or_else(|| self.entry.clone(), |(e, _)| e.clone()))
    }

    fn commit(&mut self, entry: Json, key: Option<String>) {
        if let Json::Object(o) = entry {
            self.out = Some((o, key));
        }
    }

    /// Sets (or with `None` removes) the value at `path`; an emptied params object is removed.
    pub fn set(&mut self, path: &[Key], value: Option<Json>, key: Option<String>) {
        let mut e = self.current();
        let removed = value.is_none();
        set_in(&mut e, path, value);
        if removed && path.len() >= 2 && path[path.len() - 2] == Key::Field("params".into()) {
            if let Some(Json::Object(node)) = strand_model::edit::get_in_mut(&mut e, &path[..path.len() - 2]) {
                tidy_params(node);
            }
        }
        self.commit(e, key);
    }

    /// Changes the list at `path`.
    fn list(&mut self, path: &[Key], change: impl FnOnce(&mut Vec<Json>)) {
        let mut e = self.current();
        let mut list = get_in(&e, path).and_then(Json::as_array).cloned().unwrap_or_default();
        change(&mut list);
        set_in(&mut e, path, Some(Json::Array(list)));
        self.commit(e, None);
    }

    fn display(&self) -> DisplayContext<'_> {
        DisplayContext { catalog: self.catalog, references: &self.refs }
    }

    fn problems_at(&self, base: &str, exact: bool) -> Vec<Problem> {
        self.problems.iter().filter(|p| p.path == base || (!exact && p.path.starts_with(&format!("{base}/")))).cloned().collect()
    }

    fn ui_id(&self, path: &[Key]) -> String {
        format!("{}/{}", self.id, path.iter().map(Key::to_string).collect::<Vec<_>>().join("/"))
    }

    fn pick(&mut self, kind: Kind, param_type: Option<ParamType>, title: String, target: PickTarget) {
        self.shared.pick = Some(PickRequest { owner: self.owner.clone(), kind, param_type, title, target });
    }
}

/// The problem path of an entry path: without "document" and "params".
fn doc_path(path: &[Key]) -> String {
    problem_path(&path[1.min(path.len())..])
}

fn part_color(style: PartStyle) -> Color32 {
    match style {
        PartStyle::Text => theme::TEXT,
        PartStyle::Value => theme::VALUE,
        PartStyle::Signal => theme::SIGNAL,
        PartStyle::Object => theme::OBJECT,
        PartStyle::Missing => theme::MISSING,
        PartStyle::List => theme::MUTED,
    }
}

/// A node's sentence as a colored layout job.
fn sentence_job(ui: &Ui, node: &Json, ctx: &DisplayContext, width: f32) -> egui::text::LayoutJob {
    let mut job = egui::text::LayoutJob::default();
    let font = egui::TextStyle::Body.resolve(ui.style());
    for p in sentence_parts(Some(node), ctx) {
        job.append(&p.text, 0.0, egui::TextFormat::simple(font.clone(), part_color(p.style)));
    }
    if let Some(note) = node.get("note").and_then(Json::as_str).filter(|n| !n.is_empty()) {
        job.append(&format!("  // {note}"), 0.0, egui::TextFormat::simple(font, theme::MUTED));
    }
    job.wrap.max_width = width;
    job
}

fn kind_icon(kind: Kind) -> &'static str {
    match kind {
        Kind::Trigger => "zap",
        Kind::Instruction => "play",
        Kind::Condition => "circle-help",
        Kind::Signal => "sigma",
    }
}

fn kind_name(kind: Kind) -> &'static str {
    match kind {
        Kind::Trigger => "Trigger",
        Kind::Instruction => "Instruction",
        Kind::Condition => "Condition",
        Kind::Signal => "Signal",
    }
}

/// A list of node cards with the buttons that add to it.
fn node_list(ui: &mut Ui, env: &mut Env, path: Path, kind: Kind, label: Option<String>) {
    let nodes: Vec<Json> = get_in(&Json::Object(env.entry.clone()), &path).and_then(Json::as_array).cloned().unwrap_or_default();
    if let Some(l) = label {
        ui.label(RichText::new(l).small().strong().color(theme::MUTED));
    }
    if nodes.is_empty() {
        hint(
            ui,
            match kind {
                Kind::Trigger => "No Triggers: it runs only when something calls it.",
                Kind::Condition => "No Conditions: always true.",
                _ => "Nothing.",
            },
        );
    }
    for (i, node) in nodes.iter().enumerate() {
        let mut p = path.clone();
        p.push(Key::Index(i));
        node_card(ui, env, node, p, kind, i, nodes.len(), &path);
    }
    ui.horizontal(|ui| {
        let name = kind_name(kind);
        let add = ui.add(
            egui::Button::image_and_text(icon("plus", 14.0, theme::kind_color(kind)), RichText::new(format!("Add {name}")).color(theme::kind_color(kind)))
                .frame(false),
        );
        if add.on_hover_text(format!("Pick a {name}: search by name, module or description")).clicked() {
            env.pick(kind, None, format!("Add {} {name}", if kind == Kind::Instruction { "an" } else { "a" }), PickTarget::Append(path.clone()));
        }
        if let Some((k, node)) = env.shared.clipboard.clone() {
            if k == kind
                && ui
                    .add(egui::Button::image_and_text(icon("clipboard-paste", 14.0, theme::MUTED), "Paste").frame(false))
                    .on_hover_text("Paste the copied node")
                    .clicked()
            {
                let mut np = path.clone();
                np.push(Key::Index(nodes.len()));
                env.shared.open.insert(env.ui_id(&np));
                env.list(&path, |l| l.push(Json::Object(node)));
            }
        }
    });
}

#[allow(clippy::too_many_arguments)]
fn node_card(ui: &mut Ui, env: &mut Env, node: &Json, path: Path, kind: Kind, index: usize, count: usize, list_path: &Path) {
    let empty = JsonObject::new();
    let obj = node.as_object().unwrap_or(&empty);
    let ty = node_type(obj).to_string();
    let d = env.catalog.by_id(&ty).cloned();
    let wrong_kind = d.as_ref().is_some_and(|d| d.kind != kind);
    let base = doc_path(&path);
    let all = env.problems_at(&base, false);
    let accent = d.as_ref().map_or(theme::MISSING, |d| theme::node_color(Some(d), &ty));
    let enabled = obj.get("enabled") != Some(&Json::Bool(false));
    let id = env.ui_id(&path);
    let fold = ui.make_persistent_id(("card", &id));
    let fresh = env.shared.open.remove(&id);
    let mut state = egui::collapsing_header::CollapsingState::load_with_default_open(ui.ctx(), fold, false);
    if fresh {
        state.set_open(true);
    }
    let open = state.is_open();

    let frame = egui::Frame::new()
        .fill(if open { theme::CARD } else { theme::CARD.gamma_multiply(0.92) })
        .stroke(Stroke::new(1.0, if all.is_empty() { theme::LINE } else { theme::WARN.gamma_multiply(0.7) }))
        .corner_radius(CornerRadius::same(5))
        .inner_margin(egui::Margin { left: 9, right: 4, top: 3, bottom: 3 });
    let shown = frame.show(ui, |ui| {
        ui.set_width(ui.available_width());
        if !enabled {
            ui.multiply_opacity(0.55);
        }
        // Header: icon, sentence, problems, tools.
        let header = ui.horizontal_top(|ui| {
            let icon_name = d.as_ref().and_then(|d| d.icon.clone()).unwrap_or_else(|| kind_icon(kind).into());
            ui.add(icon(&icon_name, 16.0, accent))
                .on_hover_text(d.as_ref().map_or(ty.clone(), |d| format!("{}\n{}", d.title, d.description.clone().unwrap_or_default())));
            let gap = ui.spacing().item_spacing.x;
            let tools = if kind == Kind::Condition { 4.0 } else { 3.0 };
            // Icon, then tools of 22 px, and the warning icon.
            let tools_width = tools * (22.0 + gap) + gap + if all.is_empty() { 0.0 } else { 14.0 + gap };
            let width = (ui.available_width() - tools_width).max(60.0);
            let job = sentence_job(ui, node, &env.display(), width);
            let title = ui.allocate_ui(egui::vec2(width, 0.0), |ui| ui.add(egui::Label::new(job).wrap().sense(egui::Sense::click()))).inner;
            if title.clicked() {
                state.toggle(ui);
            }
            let more = |ui: &mut Ui, env: &mut Env| {
                if ui.add_enabled(index > 0, egui::Button::image_and_text(icon("chevron-up", 14.0, theme::TEXT), "Move up")).clicked() {
                    env.list(list_path, |l| l.swap(index, index - 1));
                }
                if ui.add_enabled(index + 1 < count, egui::Button::image_and_text(icon("chevron-down", 14.0, theme::TEXT), "Move down")).clicked() {
                    env.list(list_path, |l| l.swap(index, index + 1));
                }
                ui.separator();
                if ui
                    .add(egui::Button::image_and_text(icon("copy", 14.0, theme::TEXT), "Copy"))
                    .on_hover_text("Then Paste in any list of the same kind")
                    .clicked()
                {
                    env.shared.clipboard = Some((kind, obj.clone()));
                }
                if ui.add(egui::Button::image_and_text(icon("layers", 14.0, theme::TEXT), "Duplicate")).clicked() {
                    let copy = node.clone();
                    env.list(list_path, |l| l.insert(index + 1, copy));
                }
                ui.separator();
                if ui.add(egui::Button::image_and_text(icon("trash-2", 14.0, theme::MISSING), "Delete")).clicked() {
                    env.list(list_path, |l| {
                        l.remove(index);
                    });
                }
            };
            title.context_menu(|ui| more(ui, env));
            ui.with_layout(egui::Layout::right_to_left(egui::Align::Min), |ui| {
                if tool(ui, if open { "chevron-down" } else { "chevron-right" }, if open { "Fold" } else { "Unfold" }, true).clicked() {
                    state.toggle(ui);
                }
                let menu = tool(ui, "ellipsis-vertical", "More: move, copy, duplicate, delete", true);
                egui::Popup::menu(&menu).show(|ui| more(ui, env));
                let power = tool(ui, if enabled { "power" } else { "power-off" }, if enabled { "Turn off" } else { "Turn on" }, true);
                if power.clicked() {
                    let mut p = path.clone();
                    p.push("enabled".into());
                    env.set(&p, enabled.then_some(Json::Bool(false)), None);
                }
                if kind == Kind::Condition {
                    let negate = obj.get("negate") == Some(&Json::Bool(true));
                    let r = tool(ui, "ban", "Negate (not)", true);
                    if negate {
                        ui.painter().rect_stroke(r.rect, 4.0, Stroke::new(1.0, theme::BRAND_2), egui::StrokeKind::Inside);
                    }
                    if r.clicked() {
                        let mut p = path.clone();
                        p.push("negate".into());
                        env.set(&p, (!negate).then_some(Json::Bool(true)), None);
                    }
                }
                if !all.is_empty() {
                    let tip = all.iter().map(|p| p.message.clone()).collect::<Vec<_>>().join("\n");
                    ui.add(icon("triangle-alert", 14.0, theme::WARN)).on_hover_text(tip);
                }
            });
        });
        let _ = header;

        if d.is_none() || wrong_kind {
            let why = match &d {
                None => format!("{ty} is not in the {} catalog.", env.catalog.title),
                Some(d) => format!("{} is a {}, not a {}.", d.title, kind_name(d.kind), kind_name(kind)),
            };
            ui.label(RichText::new(why).color(theme::MISSING));
        }

        let values = obj.get("params").and_then(Json::as_object).cloned().unwrap_or_default();
        if open {
            ui.add_space(2.0);
            egui::Frame::new().fill(theme::CARD_BODY).corner_radius(CornerRadius::same(4)).inner_margin(6).show(ui, |ui| {
                ui.set_width(ui.available_width());
                if let Some(desc) = d.as_ref().and_then(|d| d.description.clone()) {
                    ui.label(RichText::new(desc).small().color(theme::MUTED));
                    ui.add_space(2.0);
                }
                if let Some(d) = &d {
                    for p in d.params.iter().filter(|p| !p.ty.is_list()) {
                        let mut pp = path.clone();
                        pp.push("params".into());
                        pp.push(Key::Field(p.name.clone()));
                        param_row(ui, env, p, values.get(&p.name), pp);
                    }
                }
                widgets::row(ui, "Note", Some("A comment for people; the runtime ignores it."), |ui| {
                    if let Some(s) = text(ui, obj.get("note").and_then(Json::as_str).unwrap_or(""), "A comment for people", false) {
                        let mut p = path.clone();
                        p.push("note".into());
                        let key = Some(format!("{id}/note"));
                        env.set(&p, (!s.is_empty()).then(|| Json::from(s)), key);
                    }
                });
                // Problems not shown next to a field.
                for x in all.iter().filter(|x| {
                    if x.path == base {
                        return false;
                    }
                    let first = x.path[base.len() + 1..].split('/').next().unwrap_or("");
                    !d.as_ref().is_some_and(|d| d.param(first).is_some())
                }) {
                    problem_line(ui, &format!("{}: {}", &x.path[base.len() + 1..], x.message));
                }
            });
        }

        // Nested lists: Then, Else, Body, Conditions.
        if let Some(d) = &d {
            let lists: Vec<&ParamDesc> = d.params.iter().filter(|p| p.ty.is_list()).collect();
            for p in &lists {
                let nested_kind = if p.ty == ParamType::Conditions { Kind::Condition } else { Kind::Instruction };
                let show_label = lists.len() > 1 || (p.name != "then" && p.name != "body");
                let mut lp = path.clone();
                lp.push("params".into());
                lp.push(Key::Field(p.name.clone()));
                ui.add_space(2.0);
                egui::Frame::new()
                    .fill(theme::NESTED)
                    .corner_radius(CornerRadius::same(4))
                    .inner_margin(egui::Margin { left: 10, right: 2, top: 4, bottom: 2 })
                    .show(ui, |ui| {
                        ui.set_width(ui.available_width());
                        node_list(ui, env, lp, nested_kind, show_label.then(|| p.label()));
                    });
            }
        }
    });
    // The accent bar of the node's color.
    let r = shown.response.rect;
    ui.painter().rect_filled(egui::Rect::from_min_max(r.min, egui::pos2(r.min.x + 4.0, r.max.y)), CornerRadius { nw: 5, sw: 5, ne: 0, se: 0 }, accent);
    state.store(ui.ctx());
    ui.add_space(3.0);
}

fn problem_line(ui: &mut Ui, message: &str) {
    ui.horizontal_wrapped(|ui| {
        ui.add(icon("triangle-alert", 12.0, theme::WARN));
        ui.label(RichText::new(message).small().color(theme::WARN));
    });
}

/// One param: label, field and the source button; its problems below.
fn param_row(ui: &mut Ui, env: &mut Env, p: &ParamDesc, value: Option<&Json>, path: Path) {
    let base = doc_path(&path);
    let problems = env.problems_at(&base, false);
    let label = if p.required { format!("{} *", p.label()) } else { p.label() };
    let tip = p.description.clone().unwrap_or_else(|| p.name.clone());
    widgets::row(ui, &label, Some(&tip), |ui| {
        ui.vertical(|ui| {
            param_field(ui, env, p, value, path.clone());
            for x in &problems {
                let rel = if x.path == base { String::new() } else { format!("{}: ", &x.path[base.len() + 1..]) };
                problem_line(ui, &format!("{rel}{}", x.message));
            }
        });
    });
}

fn is_signal(v: &Json) -> bool {
    v.get("signal").is_some_and(Json::is_string) || v.get("type").is_some_and(Json::is_string)
}

/// A param's value: a constant field, or a Signal card; with the source button (constant, variable, Signal)
/// and Reset.
fn param_field(ui: &mut Ui, env: &mut Env, p: &ParamDesc, value: Option<&Json>, path: Path) {
    let present = value.is_some();
    let current = value.cloned().or_else(|| p.default.clone()).unwrap_or(Json::Null);
    let key = Some(env.ui_id(&path));
    let compatible: Vec<NodeDesc> =
        env.catalog.of_kind(Kind::Signal).filter(|s| s.deprecated.is_none() && returns_compatible(s.returns, p.ty)).cloned().collect();
    let can_variable = compatible.iter().any(|s| s.id == VARIABLE_SIGNAL);

    if is_signal(&current) {
        signal_value(ui, env, p, &current, path);
        return;
    }
    ui.horizontal(|ui| {
        let reserve =
            if compatible.is_empty() { 0.0 } else { 40.0 } + if present && p.default.as_ref().is_some_and(|d| !same(d, &current)) { 40.0 } else { 0.0 };
        let width = (ui.available_width() - reserve).max(80.0);
        ui.allocate_ui_with_layout(egui::vec2(width, 20.0), egui::Layout::left_to_right(egui::Align::Center), |ui| {
            literal(ui, env, p, &current, &path, key.clone());
        });
        if present {
            if let Some(d) = p.default.as_ref().filter(|d| !same(d, &current)) {
                let tip = format!("Reset to {}", display(Some(p), Some(d), true, &env.display()));
                if tool(ui, "rotate-ccw", &tip, true).clicked() {
                    env.set(&path, None, None);
                }
            }
        }
        if !compatible.is_empty() {
            source_menu(ui, env, p, &path, false, can_variable);
        }
    });
}

/// The Game Creator style source button: keep a constant, read a variable, or use any Signal.
fn source_menu(ui: &mut Ui, env: &mut Env, p: &ParamDesc, path: &Path, is_signal_now: bool, can_variable: bool) {
    let button = egui::Button::image(icon(if is_signal_now { "sigma" } else { "chevron-down" }, 13.0, theme::SIGNAL))
        .fill(theme::INPUT)
        .min_size(egui::vec2(22.0, 20.0));
    let resp = ui.add(button).on_hover_text("Where the value comes from: a constant, a variable or a Signal");
    egui::Popup::menu(&resp).show(|ui| {
        ui.set_min_width(200.0);
        if ui.add(egui::Button::image_and_text(icon("hash", 14.0, theme::VALUE), "Constant").selected(!is_signal_now)).clicked() && is_signal_now {
            env.set(path, None, None);
        }
        if can_variable {
            ui.menu_image_text_button(icon("variable", 14.0, theme::SIGNAL), "Variable", |ui| {
                if env.variables.is_empty() {
                    ui.label(RichText::new("No variables yet: add them in the Inspector").small().color(theme::MUTED));
                }
                for (name, local) in env.variables.clone() {
                    let label = if local { format!("{name} (local)") } else { name.clone() };
                    if ui.button(label).clicked() {
                        let mut params = json!({ "name": name });
                        if local {
                            params["scope"] = json!("local");
                        }
                        env.set(path, Some(json!({ "signal": VARIABLE_SIGNAL, "params": params })), None);
                        ui.close();
                    }
                }
                ui.separator();
                if ui.button("By name…").clicked() {
                    env.shared.open.insert(env.ui_id(path));
                    env.set(path, Some(json!({ "signal": VARIABLE_SIGNAL, "params": { "name": "" } })), None);
                    ui.close();
                }
            });
        }
        if ui.add(egui::Button::image_and_text(icon("sigma", 14.0, theme::SIGNAL), "Signal…")).on_hover_text("A value read when the node runs").clicked() {
            env.pick(Kind::Signal, Some(p.ty), format!("Signal for {}", p.label()), PickTarget::Set(path.clone()));
        }
    });
}

/// A Signal as a param's value: a small card with its sentence and its own params.
fn signal_value(ui: &mut Ui, env: &mut Env, p: &ParamDesc, value: &Json, path: Path) {
    let empty = JsonObject::new();
    let obj = value.as_object().unwrap_or(&empty);
    let id = node_type(obj).to_string();
    let d = env.catalog.get(&id, Kind::Signal).cloned();
    let accent = d.as_ref().map_or(theme::MISSING, |d| theme::node_color(Some(d), &id));
    let uid = env.ui_id(&path);
    let fold = ui.make_persistent_id(("signal", &uid));
    let fresh = env.shared.open.remove(&uid);
    let mut state = egui::collapsing_header::CollapsingState::load_with_default_open(ui.ctx(), fold, false);
    if fresh {
        state.set_open(true);
    }
    let values = obj.get("params").and_then(Json::as_object).cloned().unwrap_or_default();
    let params: Vec<ParamDesc> = d.as_ref().map(|d| d.params.iter().filter(|p| !p.ty.is_list()).cloned().collect()).unwrap_or_default();
    egui::Frame::new()
        .fill(theme::INPUT)
        .stroke(Stroke::new(1.0, accent.gamma_multiply(0.6)))
        .corner_radius(CornerRadius::same(4))
        .inner_margin(egui::Margin::symmetric(5, 2))
        .show(ui, |ui| {
            ui.set_width(ui.available_width());
            ui.horizontal(|ui| {
                ui.add(icon(d.as_ref().and_then(|d| d.icon.as_deref()).unwrap_or("sigma"), 14.0, accent));
                let job = match &d {
                    Some(_) => sentence_job(ui, value, &env.display(), (ui.available_width() - 56.0).max(40.0)),
                    None => {
                        let mut j = egui::text::LayoutJob::default();
                        j.append(
                            &format!("{id} is not a Signal of the {} catalog", env.catalog.title),
                            0.0,
                            egui::TextFormat::simple(egui::FontId::proportional(13.0), theme::MISSING),
                        );
                        j
                    }
                };
                if ui.add(egui::Label::new(job).sense(egui::Sense::click())).clicked() && !params.is_empty() {
                    state.toggle(ui);
                }
                ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                    let can_variable = env.catalog.get(VARIABLE_SIGNAL, Kind::Signal).is_some_and(|s| returns_compatible(s.returns, p.ty));
                    source_menu(ui, env, p, &path, true, can_variable);
                    if !params.is_empty() && tool(ui, if state.is_open() { "chevron-down" } else { "chevron-right" }, "Its params", true).clicked() {
                        state.toggle(ui);
                    }
                });
            });
            if state.is_open() {
                for sp in &params {
                    let mut pp = path.clone();
                    pp.push("params".into());
                    pp.push(Key::Field(sp.name.clone()));
                    param_row(ui, env, sp, values.get(&sp.name), pp);
                }
            }
        });
    state.store(ui.ctx());
}

/// A constant value of the param's type.
fn literal(ui: &mut Ui, env: &mut Env, p: &ParamDesc, value: &Json, path: &Path, key: Option<String>) {
    let id = env.ui_id(path);
    match p.ty {
        ParamType::Number | ParamType::Integer => {
            if let Some(n) = number(ui, value.as_f64().unwrap_or(0.0), p.ty == ParamType::Integer) {
                env.set(path, Some(num(n)), key);
            }
        }
        ParamType::String => {
            let s = value.as_str().unwrap_or("");
            let suggestions: Vec<String> = match p.hint.as_deref() {
                Some("input") => INPUT_BINDINGS.iter().map(|s| s.to_string()).collect(),
                Some("variable-name") => env.variables.iter().map(|(n, _)| n.clone()).collect::<HashSet<_>>().into_iter().collect(),
                _ => vec![],
            };
            if p.hint.as_deref() == Some("multiline") {
                if let Some(t) = widgets::multiline(ui, s, 2) {
                    env.set(path, Some(Json::from(t)), key);
                }
                return;
            }
            let field_width = ui.available_width() - if suggestions.is_empty() { 0.0 } else { 26.0 };
            let mut t = s.to_string();
            if ui
                .add(egui::TextEdit::singleline(&mut t).desired_width(field_width).font(if p.hint.is_some() {
                    egui::TextStyle::Monospace
                } else {
                    egui::TextStyle::Body
                }))
                .changed()
            {
                env.set(path, Some(Json::from(t)), key);
            }
            if !suggestions.is_empty() {
                let mut suggestions = suggestions;
                suggestions.sort();
                let r = ui
                    .add(egui::Button::image(icon("chevron-down", 13.0, theme::MUTED)).fill(theme::INPUT).min_size(egui::vec2(22.0, 20.0)))
                    .on_hover_text("Pick");
                egui::Popup::menu(&r).show(|ui| {
                    egui::ScrollArea::vertical().max_height(260.0).show(ui, |ui| {
                        for sug in suggestions {
                            if ui.selectable_label(sug == s, egui::RichText::new(&sug).monospace()).clicked() {
                                env.set(path, Some(Json::from(sug)), None);
                                ui.close();
                            }
                        }
                    });
                });
            }
        }
        ParamType::Bool => {
            if let Some(b) = check(ui, value.as_bool().unwrap_or(false), "") {
                env.set(path, Some(Json::Bool(b)), None);
            }
        }
        ParamType::Enum => {
            let values = p.values.clone().unwrap_or_default();
            let label = |v: &str| p.option_labels.as_ref().and_then(|l| l.get(v)).cloned().unwrap_or_else(|| v.to_string());
            let current = value.as_str().unwrap_or("");
            let shown = if values.iter().any(|v| v == current) { label(current) } else { format!("{current} (unknown)") };
            egui::ComboBox::from_id_salt(("enum", &id)).selected_text(shown).width(ui.available_width().min(200.0)).show_ui(ui, |ui| {
                for v in &values {
                    if ui.selectable_label(v == current, label(v)).clicked() && v != current {
                        env.set(path, Some(Json::from(v.clone())), None);
                    }
                }
            });
        }
        ParamType::Vector2 | ParamType::Vector3 => {
            let size = if p.ty == ParamType::Vector2 { 2 } else { 3 };
            let mut v: Vec<f64> = value.as_array().map(|a| a.iter().map(|x| x.as_f64().unwrap_or(0.0)).collect()).unwrap_or_default();
            v.resize(size, 0.0);
            if let Some(n) = vector(ui, &v, &["X", "Y", "Z"][..size]) {
                env.set(path, Some(Json::Array(n.into_iter().map(num).collect())), key);
            }
        }
        ParamType::Color => {
            if let Some(c) = color(ui, value.as_str().unwrap_or("#FFFFFF")) {
                env.set(path, Some(Json::from(c)), key);
            }
        }
        ParamType::Object => object_field(ui, env, value, path, &id),
        ParamType::Asset => {
            let a = value.get("asset").and_then(Json::as_str).unwrap_or("");
            let reference = a.strip_prefix('#').and_then(|i| i.parse::<usize>().ok()).filter(|i| *i < env.refs.len());
            let shown = reference.map_or(a.to_string(), |i| env.refs[i].clone());
            if let Some(s) = text(ui, &shown, "(none) sounds/door.wav", true) {
                match reference {
                    Some(i) => {
                        let p = path!["references", i];
                        env.set(&p, Some(Json::from(s)), Some(format!("ref/{i}")));
                    }
                    None => env.set(path, Some(if s.trim().is_empty() { Json::Null } else { json!({ "asset": s }) }), key),
                }
            }
        }
        ParamType::Values => {
            let items = value.as_array().cloned().unwrap_or_default();
            ui.vertical(|ui| {
                for (i, item) in items.iter().enumerate() {
                    ui.horizontal(|ui| {
                        if let Some(v) = any_field(ui, item, &format!("{id}/{i}")) {
                            let mut next = items.clone();
                            next[i] = v;
                            env.set(path, Some(Json::Array(next)), key.clone());
                        }
                        if tool(ui, "x", "Remove", true).clicked() {
                            let mut next = items.clone();
                            next.remove(i);
                            env.set(path, Some(Json::Array(next)), None);
                        }
                    });
                }
                if ui.add(egui::Button::image_and_text(icon("plus", 13.0, theme::MUTED), "Value").frame(false)).clicked() {
                    let mut next = items.clone();
                    next.push(Json::from(""));
                    env.set(path, Some(Json::Array(next)), None);
                }
            });
        }
        _ => {
            if let Some(v) = any_field(ui, value, &id) {
                env.set(path, Some(v), key);
            }
        }
    }
}

/// A value of any type: a type dropdown and the value.
fn any_field(ui: &mut Ui, value: &Json, id: &str) -> Option<Json> {
    let kind = match value {
        Json::Number(_) => "Number",
        Json::String(_) => "Text",
        Json::Bool(_) => "Bool",
        Json::Array(_) => "Vector",
        _ => "None",
    };
    let mut out = None;
    ui.scope(|ui| {
        ui.set_max_width(90.0);
        if let Some(k) = choice(ui, &format!("{id}/any"), kind, &["Number", "Text", "Bool", "Vector", "None"]) {
            out = Some(match k.as_str() {
                "Number" => json!(0),
                "Text" => json!(""),
                "Bool" => json!(false),
                "Vector" => json!([0, 0, 0]),
                _ => Json::Null,
            });
        }
    });
    match value {
        Json::Number(n) => {
            if let Some(v) = number(ui, n.as_f64().unwrap_or(0.0), false) {
                out = Some(num(v));
            }
        }
        Json::String(s) => {
            if let Some(v) = text(ui, s, "", false) {
                out = Some(Json::from(v));
            }
        }
        Json::Bool(b) => {
            if let Some(v) = check(ui, *b, "") {
                out = Some(Json::Bool(v));
            }
        }
        Json::Array(a) => {
            let v: Vec<f64> = a.iter().map(|x| x.as_f64().unwrap_or(0.0)).collect();
            if let Some(v) = vector(ui, &v, &[]) {
                out = Some(Json::Array(v.into_iter().map(num).collect()));
            }
        }
        _ => {}
    }
    out
}

/// An object: Self, Target, an object of the scene (kept as a reference "#i"), or any path.
fn object_field(ui: &mut Ui, env: &mut Env, value: &Json, path: &Path, id: &str) {
    let o = match value {
        Json::Null => Some(String::new()),
        v => v.get("object").and_then(Json::as_str).map(String::from),
    };
    let ref_path = o.as_deref().and_then(|o| o.strip_prefix('#')).and_then(|i| i.parse::<usize>().ok()).and_then(|i| env.refs.get(i).cloned());
    let custom_id = ui.make_persistent_id(("object-custom", id));
    let mut custom = ui.data(|d| d.get_temp::<bool>(custom_id).unwrap_or(false));
    let selected = match o.as_deref() {
        Some("") | Some("self") => "Self (this object)".to_string(),
        Some("target") => "Target (of the run)".to_string(),
        _ => match &ref_path {
            Some(p) if env.object_paths.contains(p) => p.clone(),
            _ => {
                custom = true;
                format!("Other: {}", ref_path.clone().or(o.clone()).unwrap_or_default())
            }
        },
    };
    let shown = if custom && !selected.starts_with("Other") { "Other path or #reference…".to_string() } else { selected.clone() };
    ui.vertical(|ui| {
        egui::ComboBox::from_id_salt(("object", id)).selected_text(shown).width(ui.available_width().min(220.0)).show_ui(ui, |ui| {
            if ui.selectable_label(selected.starts_with("Self"), "Self (this object)").clicked() {
                custom = false;
                env.set(path, Some(Json::Null), None);
            }
            if ui.selectable_label(selected.starts_with("Target"), "Target (of the run)").clicked() {
                custom = false;
                env.set(path, Some(json!({ "object": "target" })), None);
            }
            for p in env.object_paths.iter().cloned() {
                if ui.selectable_label(selected == p, &p).clicked() {
                    custom = false;
                    // Objects of the scene are kept in the Event's references.
                    let mut e = env.current();
                    let mut refs: Vec<Json> = e.get("references").and_then(Json::as_array).cloned().unwrap_or_default();
                    let i = refs.iter().position(|r| r.as_str() == Some(&p)).unwrap_or_else(|| {
                        refs.push(Json::from(p.clone()));
                        refs.len() - 1
                    });
                    set_in(&mut e, &path!["references"], Some(Json::Array(refs)));
                    set_in(&mut e, path, Some(json!({ "object": format!("#{i}") })));
                    env.commit(e, None);
                }
            }
            if ui.selectable_label(custom, "Other path or #reference…").clicked() {
                custom = true;
            }
        });
        if custom {
            if let Some(s) = text(ui, o.as_deref().unwrap_or(""), "../Door, Game/Door or #0", true) {
                let v = if s.trim().is_empty() { Json::Null } else { json!({ "object": s }) };
                env.set(path, Some(v), Some(format!("{id}/custom")));
            }
        }
    });
    ui.data_mut(|d| d.insert_temp(custom_id, custom));
}

/// The settings, When and Do of one Event document (at entry path "document").
fn body(ui: &mut Ui, env: &mut Env, standalone: bool) {
    let doc = env.entry.get("document").and_then(Json::as_object).cloned().unwrap_or_default();
    let reentry = doc.get("reentry").and_then(Json::as_object).cloned().unwrap_or_default();
    let policy = reentry.get("policy").and_then(Json::as_str).unwrap_or("ignore").to_string();
    let settings_id = format!("{}/settings", env.id);
    widgets::section(ui, &settings_id, "settings", "Settings", false, |ui| {
        widgets::row(ui, "Id", Some("Stable id: traces, saves and the debugger use it."), |ui| {
            if let Some(s) = text(ui, doc.get("id").and_then(Json::as_str).unwrap_or(""), "", true) {
                env.set(&path!["document", "id"], Some(Json::from(s)), Some(format!("{}/doc/id", env.id)));
            }
        });
        widgets::row(ui, "Reentry", Some("What happens when a Trigger fires while a run is still going."), |ui| {
            let labels = ["ignore", "restart", "queue", "parallel"];
            if let Some(v) = choice(ui, &format!("{}/reentry", env.id), &policy, &labels) {
                let mut r = reentry.clone();
                r.insert("policy".into(), Json::from(v.clone()));
                let value = if v == "ignore" && !r.contains_key("limit") { None } else { Some(Json::Object(r)) };
                env.set(&path!["document", "reentry"], value, None);
            }
            if policy == "queue" || policy == "parallel" {
                ui.label(RichText::new("Limit").color(theme::MUTED));
                let limit = reentry.get("limit").and_then(Json::as_f64).unwrap_or(if policy == "parallel" { 4.0 } else { 1.0 });
                if let Some(n) = number(ui, limit, true) {
                    env.set(&path!["document", "reentry", "limit"], Some(num(n.max(1.0))), Some(format!("{}/doc/limit", env.id)));
                }
            }
        });
        widgets::row(ui, "Note", None, |ui| {
            if let Some(s) = widgets::multiline(ui, doc.get("note").and_then(Json::as_str).unwrap_or(""), 2) {
                env.set(&path!["document", "note"], (!s.is_empty()).then(|| Json::from(s)), Some(format!("{}/doc/note", env.id)));
            }
        });
    });
    for (label, key, kind) in [("When", "triggers", Kind::Trigger), ("Do", "instructions", Kind::Instruction)] {
        ui.horizontal(|ui| {
            ui.add(icon(if kind == Kind::Trigger { "zap" } else { "list-ordered" }, 15.0, theme::kind_color(kind)));
            ui.label(RichText::new(label).strong().color(theme::kind_color(kind)));
        });
        node_list(ui, env, path!["document", key], kind, None);
        ui.add_space(6.0);
    }
    if !standalone {
        references(ui, env);
    }
}

/// What "#0", "#1"... mean in this Event: object paths or files relative to the scene.
fn references(ui: &mut Ui, env: &mut Env) {
    let refs = env.refs.clone();
    let id = format!("{}/refs", env.id);
    widgets::section(ui, &id, "list-tree", &format!("References ({})", refs.len()), false, |ui| {
        for (i, r) in refs.iter().enumerate() {
            ui.horizontal(|ui| {
                ui.label(RichText::new(format!("#{i}")).monospace().color(theme::MUTED));
                let w = ui.available_width() - 28.0;
                let mut s = r.clone();
                if ui.add(egui::TextEdit::singleline(&mut s).font(egui::TextStyle::Monospace).desired_width(w)).changed() {
                    env.set(&path!["references", i], Some(Json::from(s)), Some(format!("{id}/{i}")));
                }
                if tool(ui, "x", "Remove (later references move up: check the #numbers)", true).clicked() {
                    let mut next: Vec<Json> = refs.iter().map(|r| Json::from(r.clone())).collect();
                    next.remove(i);
                    env.set(&path!["references"], (!next.is_empty()).then_some(Json::Array(next)), None);
                }
            });
        }
        if ui.add(egui::Button::image_and_text(icon("plus", 13.0, theme::MUTED), "Reference").frame(false)).clicked() {
            let mut next: Vec<Json> = refs.iter().map(|r| Json::from(r.clone())).collect();
            next.push(Json::from(""));
            env.set(&path!["references"], Some(Json::Array(next)), None);
        }
    });
}

/// The JSON of an Event document as text, applied with a button.
fn json_tab(ui: &mut Ui, env: &mut Env) {
    let doc = env.entry.get("document").cloned().unwrap_or(Json::Null);
    let original = serde_json::to_string_pretty(&doc).unwrap_or_default();
    let id = ui.make_persistent_id(("json", &env.id));
    let (mut text, mut error): (String, Option<String>) =
        ui.data(|d| d.get_temp::<(String, Option<String>, String)>(id)).filter(|(_, _, o)| *o == original).map_or((original.clone(), None), |(t, e, _)| (t, e));
    ui.add(egui::TextEdit::multiline(&mut text).code_editor().desired_rows(12).desired_width(f32::INFINITY));
    ui.horizontal(|ui| {
        let changed = text != original;
        if ui.add_enabled(changed, egui::Button::image_and_text(icon("check", 14.0, theme::TEXT), "Apply")).clicked() {
            match serde_json::from_str::<Json>(&text) {
                Ok(Json::Object(mut o)) => {
                    tidy_params(&mut o);
                    env.set(&path!["document"], Some(Json::Object(o)), None);
                    error = None;
                }
                Ok(_) => error = Some("An Event document must be a JSON object".into()),
                Err(e) => error = Some(e.to_string()),
            }
        }
        if ui.add_enabled(changed, egui::Button::new("Revert")).clicked() {
            text = original.clone();
            error = None;
        }
        if let Some(e) = &error {
            ui.label(RichText::new(e).color(theme::MISSING));
        }
    });
    ui.data_mut(|d| d.insert_temp(id, (text, error, original)));
}

/// What the person did to an Event entry of an object.
pub enum EntryAction {
    Up,
    Down,
    Duplicate,
    Remove,
    /// The entry changed; the merge key for quick edits of one field.
    Set(JsonObject, Option<String>),
}

/// Context for one panel.
pub struct PanelContext<'a> {
    pub catalog: &'a Catalog,
    pub object_paths: &'a [String],
    pub variables: &'a Variables,
    pub shared: &'a mut Shared,
}

/// Cards or JSON.
fn tabs(ui: &mut Ui, id: &str) -> bool {
    let tab_id = ui.make_persistent_id(("event-tab", id));
    let mut json = ui.data(|d| d.get_temp::<bool>(tab_id).unwrap_or(false));
    ui.selectable_value(&mut json, true, "JSON");
    ui.selectable_value(&mut json, false, "Cards");
    ui.data_mut(|d| d.insert_temp(tab_id, json));
    json
}

/// One Event entry of an object: header (fold, enabled, name, problems, tools) and its cards.
#[allow(clippy::too_many_arguments)]
pub fn entry_panel(ui: &mut Ui, id: &str, entry: &JsonObject, cx: &mut PanelContext, owner: Owner, index: usize, count: usize) -> Option<EntryAction> {
    let mut action = None;
    let refs: Vec<String> =
        entry.get("references").and_then(Json::as_array).map(|r| r.iter().map(|x| x.as_str().unwrap_or("").to_string()).collect()).unwrap_or_default();
    let Some(doc) = entry.get("document").and_then(Json::as_object) else {
        egui::Frame::new().fill(theme::PANEL_2).stroke(Stroke::new(1.0, theme::LINE)).corner_radius(CornerRadius::same(6)).inner_margin(6).show(ui, |ui| {
            ui.set_width(ui.available_width());
            ui.horizontal(|ui| {
                ui.add(icon("file-json", 15.0, theme::MUTED));
                ui.label(entry.get("file").and_then(Json::as_str).unwrap_or("(no document)"));
                ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                    if tool(ui, "trash-2", "Delete this Event", true).clicked() {
                        action = Some(EntryAction::Remove);
                    }
                });
            });
            hint(ui, "This Event is in its own file, relative to the scene. Open that file to edit it.");
        });
        return action;
    };
    let problems = validate_event(&Json::Object(doc.clone()), cx.catalog);
    let enabled = doc.get("enabled") != Some(&Json::Bool(false));
    egui::Frame::new().fill(theme::PANEL_2).stroke(Stroke::new(1.0, theme::LINE)).corner_radius(CornerRadius::same(6)).inner_margin(6).show(ui, |ui| {
        ui.set_width(ui.available_width());
        let fold = ui.make_persistent_id(("event", id));
        let mut state = egui::collapsing_header::CollapsingState::load_with_default_open(ui.ctx(), fold, true);
        let mut json = false;
        ui.horizontal(|ui| {
            let open = state.is_open();
            if tool(ui, if open { "chevron-down" } else { "chevron-right" }, if open { "Fold" } else { "Unfold" }, true).clicked() {
                state.toggle(ui);
            }
            if let Some(b) = check(ui, enabled, "") {
                let mut e = Json::Object(entry.clone());
                set_in(&mut e, &path!["document", "enabled"], (!b).then_some(Json::Bool(false)));
                action = Some(EntryAction::Set(e.as_object().unwrap().clone(), None));
            }
            let mut name = doc.get("name").and_then(Json::as_str).unwrap_or("").to_string();
            if ui.add(egui::TextEdit::singleline(&mut name).hint_text("Event name").desired_width((ui.available_width() - 240.0).max(80.0))).changed() {
                let mut e = Json::Object(entry.clone());
                set_in(&mut e, &path!["document", "name"], (!name.is_empty()).then(|| Json::from(name)));
                action = Some(EntryAction::Set(e.as_object().unwrap().clone(), Some("name".into())));
            }
            ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                if tool(ui, "trash-2", "Delete this Event", true).clicked() {
                    action = Some(EntryAction::Remove);
                }
                if tool(ui, "layers", "Duplicate", true).clicked() {
                    action = Some(EntryAction::Duplicate);
                }
                if tool(ui, "chevron-down", "Move down", index + 1 < count).clicked() {
                    action = Some(EntryAction::Down);
                }
                if tool(ui, "chevron-up", "Move up", index > 0).clicked() {
                    action = Some(EntryAction::Up);
                }
                json = tabs(ui, id);
                if !problems.is_empty() {
                    let tip = problems.iter().map(|p| format!("{}: {}", p.path, p.message)).collect::<Vec<_>>().join("\n");
                    ui.add(icon("triangle-alert", 14.0, theme::WARN)).on_hover_text(tip);
                }
            });
        });
        state.store(ui.ctx());
        if state.is_open() {
            let mut env = Env {
                catalog: cx.catalog,
                refs,
                problems,
                object_paths: cx.object_paths,
                variables: cx.variables,
                owner,
                id: id.to_string(),
                entry,
                shared: cx.shared,
                out: None,
            };
            ui.scope(|ui| {
                if !enabled {
                    ui.multiply_opacity(0.6);
                }
                if json {
                    json_tab(ui, &mut env);
                } else {
                    body(ui, &mut env, false);
                }
            });
            if let Some((e, key)) = env.out {
                action = Some(EntryAction::Set(e, key));
            }
        }
    });
    ui.add_space(6.0);
    action
}

/// An Event document on its own. Returns the new document and a merge key when it changed.
pub fn document(ui: &mut Ui, doc: &JsonObject, cx: &mut PanelContext) -> Option<(JsonObject, Option<String>)> {
    let entry: JsonObject = json!({ "document": doc }).as_object().unwrap().clone();
    let problems = validate_event(&Json::Object(doc.clone()), cx.catalog);
    let mut out = None;
    egui::ScrollArea::vertical().auto_shrink([false, false]).show(ui, |ui| {
        ui.set_max_width(980.0);
        let mut json = false;
        ui.horizontal(|ui| {
            ui.add(icon("zap", 18.0, theme::kind_color(Kind::Trigger)));
            let enabled = doc.get("enabled") != Some(&Json::Bool(false));
            if let Some(b) = check(ui, enabled, "") {
                let mut d = doc.clone();
                if b {
                    d.shift_remove("enabled");
                } else {
                    d.insert("enabled".into(), Json::Bool(false));
                }
                out = Some((d, None));
            }
            let mut name = doc.get("name").and_then(Json::as_str).unwrap_or("").to_string();
            if ui
                .add(
                    egui::TextEdit::singleline(&mut name)
                        .hint_text("Event name")
                        .font(egui::TextStyle::Heading)
                        .desired_width((ui.available_width() - 140.0).max(120.0)),
                )
                .changed()
            {
                let mut d = doc.clone();
                if name.is_empty() {
                    d.shift_remove("name");
                } else {
                    d.insert("name".into(), Json::from(name));
                }
                out = Some((d, Some("doc/name".into())));
            }
            ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                json = tabs(ui, "document");
            });
        });
        ui.add_space(6.0);
        let mut env = Env {
            catalog: cx.catalog,
            refs: vec![],
            problems,
            object_paths: cx.object_paths,
            variables: cx.variables,
            owner: Owner::Document,
            id: "document".into(),
            entry: &entry,
            shared: cx.shared,
            out: None,
        };
        if json {
            json_tab(ui, &mut env);
        } else {
            body(ui, &mut env, true);
        }
        if let Some((e, key)) = env.out {
            if let Some(Json::Object(d)) = e.get("document") {
                out = Some((d.clone(), key));
            }
        }
        ui.add_space(8.0);
        hint(
            ui,
            &format!(
                "{}. {} nodes. Object params here are Self, Target, a path or a reference number (#0) that the engine's component resolves.",
                cx.catalog.note,
                cx.catalog.nodes.len()
            ),
        );
    });
    out
}

/// Puts a picked node where the request said, in an entry. Returns the ui id of its card, to open it.
pub fn place(entry: &mut JsonObject, request: &PickRequest, node: &NodeDesc, id: &str) -> String {
    let mut e = Json::Object(entry.clone());
    let value = Json::Object(node.new_node());
    let at = match &request.target {
        PickTarget::Append(list) => {
            let len = get_in(&e, list).and_then(Json::as_array).map_or(0, Vec::len);
            let mut p = list.clone();
            p.push(Key::Index(len));
            p
        }
        PickTarget::Set(p) => p.clone(),
    };
    set_in(&mut e, &at, Some(value));
    *entry = e.as_object().unwrap().clone();
    format!("{id}/{}", at.iter().map(Key::to_string).collect::<Vec<_>>().join("/"))
}
