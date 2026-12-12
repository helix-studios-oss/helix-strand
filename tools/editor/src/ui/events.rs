//! Events, side by side: the Events of the object (or the open Event document), When (Triggers), Do
//! (Instructions, numbered like steps) and the fields of whatever is selected. A type picker with search
//! adds nodes, and every value can be a constant, a variable or a Signal.
//!
//! Paths start at the Event entry: `["document", "instructions", 0, "params", "then", 1]`. A standalone
//! Event document is edited as the entry `{ "document": doc }`.

use super::widgets::{self, check, color, ghost, hint, menu_choice, menu_item, micro_colored, number, text, tool_small, vector};
use crate::editor::Editor;
use crate::icons::icon;
use crate::theme;
use egui::text::{LayoutJob, TextFormat};
use egui::{Color32, Rect, RichText, Role, Sense, Stroke, StrokeKind, Ui, Vec2, WidgetInfo};
use serde_json::json;
use std::collections::HashSet;
use strand_model::catalog::returns_compatible;
use strand_model::edit::{get_in, new_event_id, problem_path, set_in, tidy_params, Key, Path};
use strand_model::scene::{object_at, update_object, view};
use strand_model::summary::{display, node_title, node_type, same, sentence, sentence_parts, DisplayContext, PartStyle};
use strand_model::validate::{validate_event, Problem, EVENT_FORMAT};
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

/// What Event panels share across frames: the picker request, the copied node, what is selected.
#[derive(Default)]
pub struct Shared {
    pub pick: Option<PickRequest>,
    pub clipboard: Option<(Kind, JsonObject)>,
    /// The Event whose columns show, and the path of the node whose fields show (empty: the Event's own).
    pub node: Option<(Owner, Path)>,
    /// Signal values that start open (just added).
    pub open: HashSet<String>,
    /// Set when an Event was chosen somewhere else: the drawer should show the Events.
    pub reveal: bool,
}

impl Shared {
    /// The Event of the object at `at` whose columns show: the selected one, or the first.
    pub fn event_of(&self, at: &[usize]) -> usize {
        match &self.node {
            Some((Owner::Object { at: a, event }, _)) if a == at => *event,
            _ => 0,
        }
    }

    pub fn select_event(&mut self, at: &[usize], event: usize) {
        self.node = Some((Owner::Object { at: at.to_vec(), event }, vec![]));
        self.reveal = true;
    }
}

/// A scene's variables, for the Variable menu: (name, is local).
pub type Variables = Vec<(String, bool)>;

/// Everything a row or a field needs while one Event entry is drawn; edits go to `out`.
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

    /// The path of the selected node of this Event (empty: the Event itself).
    fn selected(&self) -> Option<Path> {
        match &self.shared.node {
            Some((owner, path)) if *owner == self.owner => Some(path.clone()),
            _ => None,
        }
    }

    fn select(&mut self, path: Path) {
        self.shared.node = Some((self.owner.clone(), path));
    }
}

/// The problem path of an entry path: without "document" and "params".
fn doc_path(path: &[Key]) -> String {
    problem_path(&path[1.min(path.len())..])
}

/// A node's sentence: plain words in `base`, its values strong.
pub fn sentence_job(node: &Json, ctx: &DisplayContext, base: Color32, off: bool) -> LayoutJob {
    let p = theme::p();
    let mut job = LayoutJob::default();
    for part in sentence_parts(Some(node), ctx) {
        let (font, color) = match part.style {
            PartStyle::Text => (theme::body(), base),
            PartStyle::Value | PartStyle::Object => (theme::semibold(12.5), p.text),
            PartStyle::Signal => (theme::semibold(12.5), p.signal),
            PartStyle::Missing => (theme::semibold(12.5), p.danger),
            PartStyle::List => (theme::body(), base),
        };
        job.append(&part.text, 0.0, TextFormat::simple(font, if off { p.text3 } else { color }));
    }
    if let Some(note) = node.get("note").and_then(Json::as_str).filter(|n| !n.is_empty()) {
        job.append(&format!("   {note}"), 0.0, TextFormat::simple(theme::body(), p.text3));
    }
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

// ---- Rows ----

/// Where a row's icon starts: after the step number, then one guide per level.
fn indent_of(depth: usize) -> f32 {
    37.0 + depth as f32 * 18.0
}

struct Step<'a> {
    number: &'a str,
    depth: usize,
    icon: &'a str,
    tint: Color32,
    job: LayoutJob,
    label: &'a str,
    selected: bool,
    off: bool,
    problems: &'a [Problem],
    /// Whether its nested steps show, when it has any.
    open: Option<bool>,
}

struct StepResponse {
    row: egui::Response,
    fold: bool,
    more: Option<egui::Response>,
}

/// One node as a row: step number, guides, icon and sentence; at the right what is off or wrong, the fold
/// of its nested steps and, when selected, More.
fn step_row(ui: &mut Ui, step: Step) -> StepResponse {
    let p = theme::p();
    let (rect, row) = ui.allocate_exact_size(Vec2::new(ui.available_width(), theme::STEP), Sense::click());
    row.widget_info(|| WidgetInfo::selected(Role::ListItem, true, step.selected, step.label));
    let mut out = StepResponse { row: row.clone(), fold: false, more: None };
    let y = rect.center().y;
    let mut right = rect.right() - 6.0;
    // Buttons first, so the sentence knows its room.
    if step.selected {
        let r = Rect::from_center_size(egui::pos2(right - 10.0, y), Vec2::splat(22.0));
        let more = ui.interact(r, row.id.with("more"), Sense::click());
        more.widget_info(|| WidgetInfo::labeled(Role::Button, true, "More: move, copy, duplicate, delete"));
        out.more = Some(more.on_hover_text("More: move, copy, duplicate, delete"));
        right -= 22.0;
    }
    let fold_rect = step.open.map(|_| {
        let r = Rect::from_center_size(egui::pos2(right - 10.0, y), Vec2::splat(22.0));
        right -= 22.0;
        r
    });
    if let Some(r) = fold_rect {
        let fold = ui.interact(r, row.id.with("fold"), Sense::click());
        let open = step.open == Some(true);
        fold.widget_info(|| WidgetInfo::labeled(Role::Button, true, if open { "Fold its steps" } else { "Unfold its steps" }));
        out.fold = fold.clicked();
    }
    if !ui.is_rect_visible(rect) {
        return out;
    }
    let painter = ui.painter_at(rect);
    if step.selected {
        painter.rect_filled(rect, theme::R_ROW, p.raise2);
        painter.rect_stroke(rect, theme::R_ROW, Stroke::new(1.0, p.lav), StrokeKind::Inside);
    } else if row.hovered() {
        painter.rect_filled(rect, theme::R_ROW, p.raise1);
    }
    if !step.number.is_empty() {
        let color = if step.selected { p.text2 } else { p.text3 };
        painter.text(egui::pos2(rect.left() + 30.0, y), egui::Align2::RIGHT_CENTER, step.number, theme::mono_regular(10.5), color);
    }
    for level in 0..step.depth {
        painter.vline(rect.left() + 44.0 + level as f32 * 18.0, rect.y_range(), Stroke::new(1.0, p.hair));
    }
    let x = rect.left() + indent_of(step.depth);
    let tint = if step.off { p.text3 } else { step.tint };
    icon(step.icon, 14.0, tint).paint_at(ui, Rect::from_center_size(egui::pos2(x + 7.0, y), Vec2::splat(14.0)));
    if let Some(more) = &out.more {
        icon("ellipsis-vertical", 13.0, if more.hovered() { p.text } else { p.text2 })
            .paint_at(ui, Rect::from_center_size(more.rect.center(), Vec2::splat(13.0)));
    }
    if let (Some(r), Some(open)) = (fold_rect, step.open) {
        icon(if open { "chevron-down" } else { "chevron-right" }, 13.0, p.text3).paint_at(ui, Rect::from_center_size(r.center(), Vec2::splat(13.0)));
    }
    if !step.problems.is_empty() {
        let r = Rect::from_center_size(egui::pos2(right - 9.0, y), Vec2::splat(13.0));
        icon("triangle-alert", 13.0, p.warn).paint_at(ui, r);
        right -= 20.0;
        let tip = step.problems.iter().map(|x| x.message.clone()).collect::<Vec<_>>().join("\n");
        ui.interact(r.expand(3.0), row.id.with("problems"), Sense::hover()).on_hover_text(tip);
    }
    if step.off {
        let g = painter.layout_no_wrap("off".into(), egui::FontId::proportional(11.5), p.text3);
        right -= g.size().x + 4.0;
        painter.galley(egui::pos2(right, y - g.size().y / 2.0), g, p.text3);
        right -= 4.0;
    }
    let mut job = step.job;
    widgets::clip(&mut job, right - (x + 21.0));
    let galley = painter.layout_job(job);
    painter.galley(egui::pos2(x + 21.0, y - galley.size().y / 2.0), galley, p.text2);
    out
}

/// "+ Add …" (and Paste) at the end of the list at `path`.
fn add_row(ui: &mut Ui, env: &mut Env, path: &Path, kind: Kind, depth: usize) {
    ui.horizontal(|ui| {
        ui.spacing_mut().item_spacing.x = 2.0;
        ui.add_space(indent_of(depth) - 6.0);
        let name = kind_name(kind);
        if ghost(ui, &format!("Add {name}"), &format!("Pick a {name}: search by name, module or description")).clicked() {
            env.pick(kind, None, format!("Add {} {name}", if kind == Kind::Instruction { "an" } else { "a" }), PickTarget::Append(path.clone()));
        }
        if let Some((k, node)) = env.shared.clipboard.clone() {
            if k == kind && widgets::Btn::new("Paste", widgets::Look::Ghost).icon("clipboard-paste").tip("Paste the copied node").show(ui).clicked() {
                let at = get_in(&env.current(), path).and_then(Json::as_array).map_or(0, Vec::len);
                let mut np = path.clone();
                np.push(Key::Index(at));
                env.list(path, |l| l.push(Json::Object(node)));
                env.select(np);
            }
        }
    });
}

/// What More offers for the node at `index` of the list at `list_path`.
fn node_menu(ui: &mut Ui, env: &mut Env, list_path: &Path, index: usize, kind: Kind) {
    widgets::menu_width(ui, 190.0);
    ui.spacing_mut().item_spacing.y = 1.0;
    let list = get_in(&env.current(), list_path).and_then(Json::as_array).cloned().unwrap_or_default();
    let Some(node) = list.get(index).cloned() else { return };
    let at = |i: usize| {
        let mut p = list_path.clone();
        p.push(Key::Index(i));
        p
    };
    if menu_item(ui, Some("arrow-up"), "Move up", None, index > 0, false).clicked() {
        env.list(list_path, |l| l.swap(index, index - 1));
        env.select(at(index - 1));
        ui.close();
    }
    if menu_item(ui, Some("arrow-down"), "Move down", None, index + 1 < list.len(), false).clicked() {
        env.list(list_path, |l| l.swap(index, index + 1));
        env.select(at(index + 1));
        ui.close();
    }
    if menu_item(ui, Some("copy"), "Copy", None, true, false).on_hover_text("Then Paste in any list of the same kind").clicked() {
        if let Some(o) = node.as_object() {
            env.shared.clipboard = Some((kind, o.clone()));
        }
        ui.close();
    }
    if menu_item(ui, Some("layers"), "Duplicate", None, true, false).clicked() {
        env.list(list_path, |l| l.insert(index + 1, node.clone()));
        env.select(at(index + 1));
        ui.close();
    }
    ui.add_space(3.0);
    widgets::hairline(ui);
    ui.add_space(3.0);
    if menu_item(ui, Some("trash-2"), "Delete", None, true, true).clicked() {
        env.list(list_path, |l| {
            l.remove(index);
        });
        env.select(vec![]);
        ui.close();
    }
}

/// The rows of the list at `path` and, under each node, the rows of its own lists. Instructions are
/// numbered like steps: 1, 1.1, 1.2, 2…
fn node_rows(ui: &mut Ui, env: &mut Env, path: &Path, kind: Kind, prefix: &str, depth: usize) {
    let p = theme::p();
    let nodes: Vec<Json> = get_in(&Json::Object(env.entry.clone()), path).and_then(Json::as_array).cloned().unwrap_or_default();
    let selected = env.selected();
    for (i, node) in nodes.iter().enumerate() {
        let mut node_path = path.clone();
        node_path.push(Key::Index(i));
        let empty = JsonObject::new();
        let obj = node.as_object().unwrap_or(&empty);
        let ty = node_type(obj).to_string();
        let d = env.catalog.by_id(&ty).cloned();
        let wrong = d.as_ref().is_none_or(|d| d.kind != kind);
        let lists: Vec<ParamDesc> = d.as_ref().map(|d| d.params.iter().filter(|p| p.ty.is_list()).cloned().collect()).unwrap_or_default();
        // Its own problems: not the ones of the nodes in its lists, which have their rows.
        let base = doc_path(&node_path);
        let own: Vec<Problem> = env
            .problems_at(&base, false)
            .into_iter()
            .filter(|x| x.path == base || !lists.iter().any(|l| x.path[base.len() + 1..].split('/').next() == Some(l.name.as_str())))
            .collect();
        let number = if kind == Kind::Instruction { format!("{prefix}{}", i + 1) } else { String::new() };
        let is_selected = selected.as_ref() == Some(&node_path);
        let inside = selected.as_ref().is_some_and(|s| s.starts_with(&node_path));
        let has_steps = lists.iter().any(|l| l.ty == ParamType::Instructions);
        let fold_id = egui::Id::unique(("fold", env.ui_id(&node_path)));
        let open = ui.data(|d| d.get_temp::<bool>(fold_id)).unwrap_or(true);
        let enabled = obj.get("enabled") != Some(&Json::Bool(false));
        let base_color = if wrong {
            p.danger
        } else if is_selected {
            p.text
        } else {
            p.text2
        };
        let label = sentence(Some(node), &env.display());
        let icon_name = d.as_ref().and_then(|d| d.icon.clone()).unwrap_or_else(|| kind_icon(kind).into());
        let r = step_row(
            ui,
            Step {
                number: &number,
                depth,
                icon: &icon_name,
                tint: if wrong { p.danger } else { theme::node_color(d.as_ref(), &ty) },
                job: sentence_job(node, &env.display(), base_color, !enabled),
                label: &label,
                selected: is_selected,
                off: !enabled,
                problems: &own,
                open: has_steps.then_some(open),
            },
        );
        if r.row.clicked() {
            env.select(node_path.clone());
        }
        if r.fold {
            ui.data_mut(|d| d.insert_temp(fold_id, !open));
        }
        r.row.context_menu(|ui| node_menu(ui, env, path, i, kind));
        if let Some(more) = &r.more {
            egui::Popup::menu(more).show(|ui| node_menu(ui, env, path, i, kind));
        }

        for l in &lists {
            let mut lp = node_path.clone();
            lp.push("params".into());
            lp.push(Key::Field(l.name.clone()));
            let is_empty = get_in(&Json::Object(env.entry.clone()), &lp).and_then(Json::as_array).is_none_or(Vec::is_empty);
            if l.ty == ParamType::Conditions {
                // Its sentence already says them: their rows show while the node, or one of them, is selected.
                if is_selected || selected.as_ref().is_some_and(|s| s.starts_with(&lp)) {
                    node_rows(ui, env, &lp, Kind::Condition, "", depth + 1);
                    add_row(ui, env, &lp, Kind::Condition, depth + 1);
                }
            } else if open {
                let named = lists.iter().filter(|x| x.ty == ParamType::Instructions).count() > 1 || (l.name != "then" && l.name != "body");
                if named {
                    ui.horizontal(|ui| {
                        ui.add_space(indent_of(depth + 1));
                        micro_colored(ui, &l.label(), p.text3);
                    });
                }
                node_rows(ui, env, &lp, Kind::Instruction, &format!("{number}."), depth + 1);
                if inside || is_empty {
                    add_row(ui, env, &lp, Kind::Instruction, depth + 1);
                }
            }
        }
    }
}

/// A column's header: a dot of the kind's color and its name.
fn column_head(ui: &mut Ui, label: &str, kind: Kind) {
    let p = theme::p();
    ui.allocate_ui_with_layout(Vec2::new(ui.available_width(), 26.0), egui::Layout::left_to_right(egui::Align::Center), |ui| {
        ui.add_space(10.0);
        let (dot, _) = ui.allocate_exact_size(Vec2::splat(6.0), Sense::hover());
        ui.painter().rect_filled(dot, 2.0, theme::kind_color(kind));
        micro_colored(ui, label, p.text2);
    });
}

fn when_column(ui: &mut Ui, env: &mut Env) {
    column_head(ui, "When", Kind::Trigger);
    let path = path!["document", "triggers"];
    node_rows(ui, env, &path, Kind::Trigger, "", 0);
    if get_in(&Json::Object(env.entry.clone()), &path).and_then(Json::as_array).is_none_or(Vec::is_empty) {
        egui::Frame::new().inner_margin(egui::Margin { left: indent_of(0) as i8, right: 8, top: 5, bottom: 5 }).show(ui, |ui| {
            hint(ui, "No Triggers: it runs only when something calls it.");
        });
    }
    add_row(ui, env, &path, Kind::Trigger, 0);
}

fn do_column(ui: &mut Ui, env: &mut Env) {
    column_head(ui, "Do", Kind::Instruction);
    let path = path!["document", "instructions"];
    node_rows(ui, env, &path, Kind::Instruction, "", 0);
    add_row(ui, env, &path, Kind::Instruction, 0);
}

// ---- Fields ----

fn problem_line(ui: &mut Ui, message: &str) {
    let p = theme::p();
    ui.horizontal_wrapped(|ui| {
        ui.add(icon("triangle-alert", 12.0, p.warn));
        ui.label(RichText::new(message).size(12.0).color(p.warn));
    });
}

/// The width of the labels in the fields column.
const FIELD_LABEL: f32 = 76.0;

/// Fields that need the whole width of the column.
fn is_wide(p: &ParamDesc, value: Option<&Json>) -> bool {
    value.is_some_and(is_signal)
        || matches!(p.ty, ParamType::Vector3 | ParamType::Values | ParamType::Object | ParamType::Any | ParamType::Unknown)
        || (p.ty == ParamType::String && p.hint.as_deref() == Some("multiline"))
}

/// One param: label, field and the source button; its problems below.
fn param_row(ui: &mut Ui, env: &mut Env, p: &ParamDesc, value: Option<&Json>, path: Path, width: f32) {
    let base = doc_path(&path);
    let problems = env.problems_at(&base, false);
    let label = if p.required { format!("{} *", p.label()) } else { p.label() };
    let tip = p.description.clone().unwrap_or_else(|| p.name.clone());
    ui.allocate_ui_with_layout(Vec2::new(width, theme::FIELD), egui::Layout::top_down(egui::Align::Min), |ui| {
        ui.set_width(width);
        widgets::row_sized(ui, &label, Some(&tip), FIELD_LABEL, |ui| {
            ui.vertical(|ui| {
                param_field(ui, env, p, value, path.clone());
                for x in &problems {
                    let rel = if x.path == base { String::new() } else { format!("{}: ", &x.path[base.len() + 1..]) };
                    problem_line(ui, &format!("{rel}{}", x.message));
                }
            });
        });
    });
}

fn is_signal(v: &Json) -> bool {
    v.get("signal").is_some_and(Json::is_string) || v.get("type").is_some_and(Json::is_string)
}

/// A param's value: a constant field, or a Signal with its own fields; with the source button (constant,
/// variable, Signal) and Reset.
fn param_field(ui: &mut Ui, env: &mut Env, p: &ParamDesc, value: Option<&Json>, path: Path) {
    let present = value.is_some();
    let current = value.cloned().or_else(|| p.default.clone()).unwrap_or(Json::Null);
    let key = Some(env.ui_id(&path));
    let compatible = env.catalog.of_kind(Kind::Signal).any(|s| s.deprecated.is_none() && returns_compatible(s.returns, p.ty));
    let can_variable = env.catalog.get(VARIABLE_SIGNAL, Kind::Signal).is_some_and(|s| s.deprecated.is_none() && returns_compatible(s.returns, p.ty));

    if is_signal(&current) {
        signal_value(ui, env, p, &current, path);
        return;
    }
    ui.horizontal(|ui| {
        ui.spacing_mut().item_spacing.x = 4.0;
        // Back to the default: in the source menu, or its own button when the value can only be a constant.
        let reset = (present && p.default.as_ref().is_some_and(|d| !same(d, &current)))
            .then(|| format!("Reset to {}", display(Some(p), p.default.as_ref(), true, &env.display())));
        let width = (ui.available_width() - if compatible || reset.is_some() { 28.0 } else { 0.0 }).max(60.0);
        ui.allocate_ui_with_layout(Vec2::new(width, theme::FIELD), egui::Layout::left_to_right(egui::Align::Center), |ui| {
            ui.set_min_width(width);
            literal(ui, env, p, &current, &path, key.clone());
        });
        if compatible {
            source_menu(ui, env, p, &path, false, can_variable, reset.as_deref());
        } else if let Some(tip) = &reset {
            if tool_small(ui, "rotate-ccw", tip, true).clicked() {
                env.set(&path, None, None);
            }
        }
    });
}

/// The source button: keep a constant, read a variable, or use any Signal.
fn source_menu(ui: &mut Ui, env: &mut Env, p: &ParamDesc, path: &Path, is_signal_now: bool, can_variable: bool, reset: Option<&str>) {
    let pal = theme::p();
    let (rect, resp) = ui.allocate_exact_size(Vec2::new(24.0, theme::FIELD), Sense::click());
    ui.painter().rect_filled(rect, theme::R_ROW, if resp.hovered() { pal.raise2 } else { pal.raise1 });
    icon(if is_signal_now { "sigma" } else { "variable" }, 13.0, pal.signal).paint_at(ui, Rect::from_center_size(rect.center(), Vec2::splat(13.0)));
    let tip = "Where the value comes from: a constant, a variable or a Signal";
    resp.widget_info(|| WidgetInfo::labeled(Role::Button, true, tip));
    let resp = resp.on_hover_text(tip);
    egui::Popup::menu(&resp).show(|ui| {
        widgets::menu_width(ui, 200.0);
        ui.spacing_mut().item_spacing.y = 1.0;
        if menu_choice(ui, !is_signal_now, "Constant", false).clicked() {
            if is_signal_now {
                env.set(path, None, None);
            }
            ui.close();
        }
        if can_variable {
            ui.menu_image_text_button(icon("variable", 14.0, pal.signal), "Variable", |ui| {
                widgets::menu_width(ui, 180.0);
                ui.spacing_mut().item_spacing.y = 1.0;
                if env.variables.is_empty() {
                    hint(ui, "No variables yet: add them in the Inspector");
                }
                for (name, local) in env.variables.clone() {
                    let label = if local { format!("{name} (local)") } else { name.clone() };
                    if menu_item(ui, None, &label, None, true, false).clicked() {
                        let mut params = json!({ "name": name });
                        if local {
                            params["scope"] = json!("local");
                        }
                        env.set(path, Some(json!({ "signal": VARIABLE_SIGNAL, "params": params })), None);
                        ui.close();
                    }
                }
                widgets::hairline(ui);
                if menu_item(ui, None, "By name…", None, true, false).clicked() {
                    env.shared.open.insert(env.ui_id(path));
                    env.set(path, Some(json!({ "signal": VARIABLE_SIGNAL, "params": { "name": "" } })), None);
                    ui.close();
                }
            });
        }
        if menu_item(ui, Some("sigma"), "Signal…", None, true, false).on_hover_text("A value read when the node runs").clicked() {
            env.pick(Kind::Signal, Some(p.ty), format!("Signal for {}", p.label()), PickTarget::Set(path.clone()));
            ui.close();
        }
        if let Some(reset) = reset {
            ui.add_space(3.0);
            widgets::hairline(ui);
            ui.add_space(3.0);
            if menu_item(ui, Some("rotate-ccw"), reset, None, true, false).clicked() {
                env.set(path, None, None);
                ui.close();
            }
        }
    });
}

/// A Signal as a param's value: its sentence, and its own fields when open.
fn signal_value(ui: &mut Ui, env: &mut Env, p: &ParamDesc, value: &Json, path: Path) {
    let pal = theme::p();
    let empty = JsonObject::new();
    let obj = value.as_object().unwrap_or(&empty);
    let id = node_type(obj).to_string();
    let d = env.catalog.get(&id, Kind::Signal).cloned();
    let accent = d.as_ref().map_or(pal.danger, |d| theme::node_color(Some(d), &id));
    let uid = env.ui_id(&path);
    let fold = ui.make_persistent_id(("signal", &uid));
    let fresh = env.shared.open.remove(&uid);
    let mut open = fresh || ui.data(|d| d.get_temp::<bool>(fold)).unwrap_or(false);
    let values = obj.get("params").and_then(Json::as_object).cloned().unwrap_or_default();
    let params: Vec<ParamDesc> = d.as_ref().map(|d| d.params.iter().filter(|p| !p.ty.is_list()).cloned().collect()).unwrap_or_default();
    egui::Frame::new().fill(pal.field).corner_radius(theme::R_ROW).inner_margin(egui::Margin { left: 8, right: 0, top: 0, bottom: 0 }).show(ui, |ui| {
        ui.set_width(ui.available_width());
        ui.horizontal(|ui| {
            ui.spacing_mut().item_spacing.x = 4.0;
            ui.set_min_height(theme::FIELD);
            ui.add(icon(d.as_ref().and_then(|d| d.icon.as_deref()).unwrap_or("sigma"), 14.0, accent));
            let room = (ui.available_width() - if params.is_empty() { 30.0 } else { 58.0 }).max(40.0);
            let mut job = match &d {
                Some(_) => sentence_job(value, &env.display(), pal.text2, false),
                None => LayoutJob::simple_singleline(format!("{id} is not a Signal of the {} catalog", env.catalog.title), theme::body(), pal.danger),
            };
            widgets::clip(&mut job, room);
            if ui.add(egui::Label::new(job).sense(Sense::click())).clicked() && !params.is_empty() {
                open = !open;
            }
            ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                let can_variable = env.catalog.get(VARIABLE_SIGNAL, Kind::Signal).is_some_and(|s| returns_compatible(s.returns, p.ty));
                source_menu(ui, env, p, &path, true, can_variable, None);
                if !params.is_empty() && tool_small(ui, if open { "chevron-down" } else { "chevron-right" }, "Its fields", true).clicked() {
                    open = !open;
                }
            });
        });
        if open {
            egui::Frame::new().inner_margin(egui::Margin { left: 0, right: 8, top: 2, bottom: 8 }).show(ui, |ui| {
                ui.spacing_mut().item_spacing.y = 5.0;
                for sp in &params {
                    let mut pp = path.clone();
                    pp.push("params".into());
                    pp.push(Key::Field(sp.name.clone()));
                    let width = ui.available_width();
                    param_row(ui, env, sp, values.get(&sp.name), pp, width);
                }
            });
        }
    });
    ui.data_mut(|d| d.insert_temp(fold, open));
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
            let mut suggestions: Vec<String> = match p.hint.as_deref() {
                Some("input") => INPUT_BINDINGS.iter().map(|s| s.to_string()).collect(),
                Some("variable-name") => env.variables.iter().map(|(n, _)| n.clone()).collect::<HashSet<_>>().into_iter().collect(),
                _ => vec![],
            };
            if p.hint.as_deref() == Some("multiline") {
                if let Some(t) = widgets::multiline(ui, s, 2, "") {
                    env.set(path, Some(Json::from(t)), key);
                }
                return;
            }
            ui.spacing_mut().item_spacing.x = 4.0;
            let field_width = ui.available_width() - if suggestions.is_empty() { 0.0 } else { 28.0 };
            if let Some(t) = widgets::text_sized(ui, s, "", p.hint.is_some(), field_width) {
                env.set(path, Some(Json::from(t)), key);
            }
            if !suggestions.is_empty() {
                suggestions.sort();
                let pick = tool_small(ui, "chevron-down", "Pick", true);
                egui::Popup::menu(&pick).show(|ui| {
                    ui.spacing_mut().item_spacing.y = 1.0;
                    egui::ScrollArea::vertical().max_height(260.0).show(ui, |ui| {
                        for sug in suggestions {
                            if menu_choice(ui, sug == s, &sug, true).clicked() {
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
            let label = |v: &str| p.option_labels.as_ref().and_then(|l| l.get(v)).cloned().unwrap_or_else(|| strand_model::catalog::readable(v));
            let current = value.as_str().unwrap_or("");
            let options: Vec<&str> = values.iter().map(String::as_str).collect();
            let width = ui.available_width();
            let known = values.iter().any(|v| v == current);
            let short = known && options.len() <= 3 && options.iter().map(|o| label(o).len()).sum::<usize>() <= (width / 8.0) as usize;
            let chosen = if short {
                widgets::segmented(ui, current, &options, width, label)
            } else {
                widgets::choice_with(
                    ui,
                    current,
                    &options,
                    width.min(220.0),
                    |v| if values.iter().any(|x| x == v) { label(v) } else { format!("{v} (unknown)") },
                )
            };
            if let Some(v) = chosen {
                env.set(path, Some(Json::from(v)), None);
            }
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
                        if let Some(v) = any_field(ui, item, 30.0) {
                            let mut next = items.clone();
                            next[i] = v;
                            env.set(path, Some(Json::Array(next)), key.clone());
                        }
                        if tool_small(ui, "x", "Remove", true).clicked() {
                            let mut next = items.clone();
                            next.remove(i);
                            env.set(path, Some(Json::Array(next)), None);
                        }
                    });
                }
                if ghost(ui, "Value", "Add a value").clicked() {
                    let mut next = items.clone();
                    next.push(Json::from(""));
                    env.set(path, Some(Json::Array(next)), None);
                }
            });
        }
        _ => {
            if let Some(v) = any_field(ui, value, 0.0) {
                env.set(path, Some(v), key);
            }
        }
    }
}

/// A value of any type: a type dropdown and the value. `reserve` is room kept at the right.
pub fn any_field(ui: &mut Ui, value: &Json, reserve: f32) -> Option<Json> {
    let kind = match value {
        Json::Number(_) => "Number",
        Json::String(_) => "Text",
        Json::Bool(_) => "Bool",
        Json::Array(_) => "Vector",
        _ => "None",
    };
    let mut out = None;
    ui.spacing_mut().item_spacing.x = 5.0;
    if let Some(k) = widgets::choice_with(ui, kind, &["Number", "Text", "Bool", "Vector", "None"], 84.0, |o| o.to_string()) {
        out = Some(match k.as_str() {
            "Number" => json!(0),
            "Text" => json!(""),
            "Bool" => json!(false),
            "Vector" => json!([0, 0, 0]),
            _ => Json::Null,
        });
    }
    let width = (ui.available_width() - reserve).max(40.0);
    match value {
        Json::Number(n) => {
            if let Some(v) = widgets::number_with(ui, n.as_f64().unwrap_or(0.0), false, width.min(110.0), widgets::Tag::default()) {
                out = Some(num(v));
            }
        }
        Json::String(s) => {
            if let Some(v) = widgets::text_sized(ui, s, "", false, width) {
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
            ui.allocate_ui_with_layout(Vec2::new(width, theme::FIELD), egui::Layout::left_to_right(egui::Align::Center), |ui| {
                if let Some(v) = vector(ui, &v, &[]) {
                    out = Some(Json::Array(v.into_iter().map(num).collect()));
                }
            });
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
        let width = ui.available_width().min(260.0);
        let face = widgets::dropdown_face(ui, &shown, width, false, "Object");
        egui::Popup::menu(&face).show(|ui| {
            widgets::menu_width(ui, width.max(200.0));
            ui.spacing_mut().item_spacing.y = 1.0;
            egui::ScrollArea::vertical().max_height(300.0).show(ui, |ui| {
                if menu_choice(ui, selected.starts_with("Self"), "Self (this object)", false).clicked() {
                    custom = false;
                    env.set(path, Some(Json::Null), None);
                    ui.close();
                }
                if menu_choice(ui, selected.starts_with("Target"), "Target (of the run)", false).clicked() {
                    custom = false;
                    env.set(path, Some(json!({ "object": "target" })), None);
                    ui.close();
                }
                for p in env.object_paths.iter().cloned() {
                    if menu_choice(ui, selected == p, &p, false).clicked() {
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
                        ui.close();
                    }
                }
                if menu_choice(ui, custom, "Other path or #reference…", false).clicked() {
                    custom = true;
                    ui.close();
                }
            });
        });
        if custom {
            if let Some(s) = widgets::text_sized(ui, o.as_deref().unwrap_or(""), "../Door, Game/Door or #0", true, width) {
                let v = if s.trim().is_empty() { Json::Null } else { json!({ "object": s }) };
                env.set(path, Some(v), Some(format!("{id}/custom")));
            }
        }
    });
    ui.data_mut(|d| d.insert_temp(custom_id, custom));
}

/// The header of the fields column: an icon, a title and a small id; tools at the right.
fn fields_head(ui: &mut Ui, name: &str, tint: Color32, title: &str, id: &str, tools: impl FnOnce(&mut Ui)) {
    let p = theme::p();
    ui.allocate_ui_with_layout(Vec2::new(ui.available_width(), 26.0), egui::Layout::left_to_right(egui::Align::Center), |ui| {
        ui.spacing_mut().item_spacing.x = 7.0;
        ui.add(icon(name, 14.0, tint));
        ui.label(RichText::new(title).font(theme::semibold(12.5)).color(p.text));
        ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
            ui.spacing_mut().item_spacing.x = 1.0;
            tools(ui);
            let room = ui.available_width() - 6.0;
            if room > 30.0 {
                ui.with_layout(egui::Layout::left_to_right(egui::Align::Center), |ui| {
                    ui.add(egui::Label::new(widgets::one_line(id, theme::mono_regular(10.5), p.text3, room)).selectable(false));
                });
            }
        });
    });
}

/// The fields of the node at `path`: its params two by two, its note and what is wrong with it.
fn node_fields(ui: &mut Ui, env: &mut Env, path: &Path) {
    let p = theme::p();
    let entry = Json::Object(env.entry.clone());
    let Some(node) = get_in(&entry, path).cloned() else { return };
    let empty = JsonObject::new();
    let obj = node.as_object().unwrap_or(&empty);
    let ty = node_type(obj).to_string();
    let d = env.catalog.by_id(&ty).cloned();
    let kind = d.as_ref().map_or(Kind::Instruction, |d| d.kind);
    let enabled = obj.get("enabled") != Some(&Json::Bool(false));
    let (Some(Key::Index(index)), list_path) = (path.last().cloned(), path[..path.len() - 1].to_vec()) else { return };
    let id = env.ui_id(path);
    let tint = d.as_ref().map_or(p.danger, |d| theme::node_color(Some(d), &ty));
    let icon_name = d.as_ref().and_then(|d| d.icon.clone()).unwrap_or_else(|| kind_icon(kind).into());

    fields_head(ui, &icon_name, tint, node_title(d.as_ref(), &ty), &ty, |ui| {
        let more = tool_small(ui, "ellipsis-vertical", "More: move, copy, duplicate, delete", true);
        egui::Popup::menu(&more).show(|ui| node_menu(ui, env, &list_path, index, kind));
        if tool_small(ui, if enabled { "power" } else { "power-off" }, if enabled { "Turn off" } else { "Turn on" }, true).clicked() {
            let mut at = path.clone();
            at.push("enabled".into());
            env.set(&at, enabled.then_some(Json::Bool(false)), None);
        }
        if kind == Kind::Condition {
            let negate = obj.get("negate") == Some(&Json::Bool(true));
            if widgets::toggle(ui, "ban", "Negate (not)", negate).clicked() {
                let mut at = path.clone();
                at.push("negate".into());
                env.set(&at, (!negate).then_some(Json::Bool(true)), None);
            }
        }
    });

    if d.is_none() {
        ui.label(RichText::new(format!("{ty} is not in the {} catalog.", env.catalog.title)).color(p.danger));
    }
    if let Some(desc) = d.as_ref().and_then(|d| d.description.clone()) {
        hint(ui, &desc);
    }
    ui.add_space(2.0);
    ui.spacing_mut().item_spacing.y = 6.0;
    let values = obj.get("params").and_then(Json::as_object).cloned().unwrap_or_default();
    let full = ui.available_width();
    let two = full >= 400.0;
    let half = ((full - 14.0) / 2.0).floor();
    if let Some(d) = &d {
        let params: Vec<&ParamDesc> = d.params.iter().filter(|p| !p.ty.is_list()).collect();
        let at = |p: &ParamDesc| {
            let mut pp = path.clone();
            pp.push("params".into());
            pp.push(Key::Field(p.name.clone()));
            pp
        };
        let mut i = 0;
        while i < params.len() {
            let a = params[i];
            let pair = two && !is_wide(a, values.get(&a.name)) && params.get(i + 1).is_some_and(|b| !is_wide(b, values.get(&b.name)));
            if pair {
                let b = params[i + 1];
                ui.horizontal_top(|ui| {
                    ui.spacing_mut().item_spacing.x = 14.0;
                    param_row(ui, env, a, values.get(&a.name), at(a), half);
                    param_row(ui, env, b, values.get(&b.name), at(b), half);
                });
                i += 2;
            } else {
                let width = if two && !is_wide(a, values.get(&a.name)) { half } else { full };
                param_row(ui, env, a, values.get(&a.name), at(a), width);
                i += 1;
            }
        }
    }
    widgets::row_sized(ui, "Note", Some("A comment for people; the runtime ignores it."), FIELD_LABEL, |ui| {
        if let Some(s) = text(ui, obj.get("note").and_then(Json::as_str).unwrap_or(""), "A comment for people", false) {
            let mut at = path.clone();
            at.push("note".into());
            env.set(&at, (!s.is_empty()).then(|| Json::from(s)), Some(format!("{id}/note")));
        }
    });
    // Problems not shown next to a field.
    let base = doc_path(path);
    for x in env.problems_at(&base, false).iter().filter(|x| {
        if x.path == base {
            return true;
        }
        let first = x.path[base.len() + 1..].split('/').next().unwrap_or("");
        d.as_ref().is_none_or(|d| d.param(first).is_none())
    }) {
        let rel = if x.path == base { String::new() } else { format!("{}: ", &x.path[base.len() + 1..]) };
        problem_line(ui, &format!("{rel}{}", x.message));
    }
}

/// The Event's own fields: name, id, reentry, note and its references.
fn event_fields(ui: &mut Ui, env: &mut Env, standalone: bool) {
    let p = theme::p();
    let doc = env.entry.get("document").and_then(Json::as_object).cloned().unwrap_or_default();
    let reentry = doc.get("reentry").and_then(Json::as_object).cloned().unwrap_or_default();
    let policy = reentry.get("policy").and_then(Json::as_str).unwrap_or("ignore").to_string();
    let doc_id = doc.get("id").and_then(Json::as_str).unwrap_or("").to_string();
    fields_head(ui, "zap", p.trigger, "Event", &doc_id, |_| {});
    ui.add_space(2.0);
    ui.spacing_mut().item_spacing.y = 6.0;
    let full = ui.available_width();
    let two = full >= 400.0;
    let half = if two { ((full - 14.0) / 2.0).floor() } else { full };
    let cell = |ui: &mut Ui, label: &str, tip: Option<&str>, width: f32, field: &mut dyn FnMut(&mut Ui)| {
        ui.allocate_ui_with_layout(Vec2::new(width, theme::FIELD), egui::Layout::top_down(egui::Align::Min), |ui| {
            ui.set_width(width);
            widgets::row_sized(ui, label, tip, FIELD_LABEL, |ui| field(ui));
        });
    };
    let fields = |ui: &mut Ui, env: &mut Env| {
        cell(ui, "Name", None, half, &mut |ui| {
            if let Some(s) = text(ui, doc.get("name").and_then(Json::as_str).unwrap_or(""), "Event name", false) {
                env.set(&path!["document", "name"], (!s.is_empty()).then(|| Json::from(s)), Some(format!("{}/doc/name", env.id)));
            }
        });
        cell(ui, "Id", Some("Stable id: traces, saves and the debugger use it."), half, &mut |ui| {
            if let Some(s) = text(ui, &doc_id, "", true) {
                env.set(&path!["document", "id"], Some(Json::from(s)), Some(format!("{}/doc/id", env.id)));
            }
        });
    };
    if two {
        ui.horizontal_top(|ui| {
            ui.spacing_mut().item_spacing.x = 14.0;
            fields(ui, env);
        });
    } else {
        fields(ui, env);
    }
    widgets::row_sized(ui, "Reentry", Some("What happens when a Trigger fires while a run is still going."), FIELD_LABEL, |ui| {
        let options = ["ignore", "restart", "queue", "parallel"];
        let limited = policy == "queue" || policy == "parallel";
        let room = ui.available_width() - if limited { 104.0 } else { 0.0 };
        // Side by side when they fit, a dropdown when the column is narrow.
        let chosen = if room >= 250.0 {
            widgets::segmented(ui, &policy, &options, room.min(320.0), strand_model::catalog::readable)
        } else {
            widgets::choice_with(ui, &policy, &options, room.max(90.0), strand_model::catalog::readable)
        };
        if let Some(v) = chosen {
            let mut r = reentry.clone();
            r.insert("policy".into(), Json::from(v.clone()));
            let value = if v == "ignore" && !r.contains_key("limit") { None } else { Some(Json::Object(r)) };
            env.set(&path!["document", "reentry"], value, None);
        }
        if limited {
            ui.label(RichText::new("Limit").color(p.text2));
            let limit = reentry.get("limit").and_then(Json::as_f64).unwrap_or(if policy == "parallel" { 4.0 } else { 1.0 });
            if let Some(n) = widgets::number_with(ui, limit, true, 56.0, widgets::Tag::default()) {
                env.set(&path!["document", "reentry", "limit"], Some(num(n.max(1.0))), Some(format!("{}/doc/limit", env.id)));
            }
        }
    });
    widgets::row_sized(ui, "Note", None, FIELD_LABEL, |ui| {
        if let Some(s) = text(ui, doc.get("note").and_then(Json::as_str).unwrap_or(""), "A comment for people", false) {
            env.set(&path!["document", "note"], (!s.is_empty()).then(|| Json::from(s)), Some(format!("{}/doc/note", env.id)));
        }
    });
    if !standalone {
        references(ui, env);
    }
    for x in env.problems_at("", true) {
        problem_line(ui, &x.message);
    }
}

/// What "#0", "#1"... mean in this Event: object paths or files relative to the scene.
fn references(ui: &mut Ui, env: &mut Env) {
    let p = theme::p();
    let refs = env.refs.clone();
    let id = format!("{}/refs", env.id);
    widgets::row_sized(ui, "References", Some("What #0, #1… mean in this Event: object paths, or files relative to the scene."), FIELD_LABEL, |ui| {
        ui.vertical(|ui| {
            for (i, r) in refs.iter().enumerate() {
                ui.horizontal(|ui| {
                    ui.spacing_mut().item_spacing.x = 4.0;
                    let (rect, _) = ui.allocate_exact_size(Vec2::new(22.0, theme::FIELD), Sense::hover());
                    ui.painter().text(rect.left_center(), egui::Align2::LEFT_CENTER, format!("#{i}"), theme::mono_regular(11.0), p.text3);
                    let width = ui.available_width() - 30.0;
                    if let Some(s) = widgets::text_sized(ui, r, "", true, width) {
                        env.set(&path!["references", i], Some(Json::from(s)), Some(format!("{id}/{i}")));
                    }
                    if tool_small(ui, "x", "Remove (later references move up: check the #numbers)", true).clicked() {
                        let mut next: Vec<Json> = refs.iter().map(|r| Json::from(r.clone())).collect();
                        next.remove(i);
                        env.set(&path!["references"], (!next.is_empty()).then_some(Json::Array(next)), None);
                    }
                });
            }
            if ghost(ui, "Reference", "Add a reference").clicked() {
                let mut next: Vec<Json> = refs.iter().map(|r| Json::from(r.clone())).collect();
                next.push(Json::from(""));
                env.set(&path!["references"], Some(Json::Array(next)), None);
            }
        });
    });
}

/// The JSON of an Event document as text, applied with a button. True when "Back" was pressed.
fn json_editor(ui: &mut Ui, env: &mut Env) -> bool {
    let p = theme::p();
    let doc = env.entry.get("document").cloned().unwrap_or(Json::Null);
    let original = serde_json::to_string_pretty(&doc).unwrap_or_default();
    let id = ui.make_persistent_id(("json", &env.id));
    let (mut text, mut error): (String, Option<String>) =
        ui.data(|d| d.get_temp::<(String, Option<String>, String)>(id)).filter(|(_, _, o)| *o == original).map_or((original.clone(), None), |(t, e, _)| (t, e));
    let mut back = false;
    ui.horizontal(|ui| {
        let changed = text != original;
        if widgets::Btn::new("Back to the Event", widgets::Look::Quiet).icon("chevron-left").show(ui).clicked() {
            back = true;
        }
        if widgets::Btn::new("Apply", widgets::Look::Quiet).icon("check").enabled(changed).show(ui).clicked() {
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
        if widgets::Btn::new("Revert", widgets::Look::Quiet).enabled(changed).show(ui).clicked() {
            text = original.clone();
            error = None;
        }
        if let Some(e) = &error {
            ui.label(RichText::new(e).color(p.danger));
        }
    });
    egui::ScrollArea::vertical().id_salt("json").auto_shrink([false, false]).show(ui, |ui| {
        ui.add(
            egui::TextEdit::multiline(&mut text)
                .code_editor()
                .font(theme::mono(12.0))
                .desired_rows(8)
                .desired_width(f32::INFINITY)
                .margin(egui::Margin::symmetric(8, 6)),
        );
    });
    ui.data_mut(|d| d.insert_temp(id, (text, error, original)));
    back
}

// ---- Columns ----

/// How the columns share `width`: the Events (or the document), When, Do, and the fields.
fn widths(width: f32) -> [f32; 4] {
    let lead = (width * 0.16).clamp(190.0, 250.0);
    let when = (width * 0.19).clamp(210.0, 300.0);
    let fields = (width * 0.30).clamp(300.0, 470.0);
    [lead, when, (width - lead - when - fields - 3.0).max(200.0), fields]
}

/// One scrolling column in `rect`.
fn column(ui: &mut Ui, rect: Rect, salt: &str, pad: [i8; 2], body: impl FnOnce(&mut Ui)) {
    ui.scope_builder(egui::UiBuilder::new().max_rect(rect).layout(egui::Layout::top_down(egui::Align::Min)), |ui| {
        ui.set_clip_rect(rect.intersect(ui.clip_rect()));
        egui::ScrollArea::vertical().id_salt(salt).auto_shrink([false, false]).show(ui, |ui| {
            egui::Frame::new().inner_margin(egui::Margin::symmetric(pad[0], pad[1])).show(ui, |ui| {
                ui.set_width(ui.available_width());
                ui.spacing_mut().item_spacing.y = 0.0;
                body(ui);
            });
        });
    });
}

/// When, Do and the fields of what is selected, in the three rects; or the JSON editor over them.
fn event_columns(ui: &mut Ui, env: &mut Env, rects: [Rect; 3], standalone: bool) {
    let p = theme::p();
    let json_id = egui::Id::unique(("event-json", &env.id));
    if ui.data(|d| d.get_temp::<bool>(json_id)).unwrap_or(false) {
        let all = rects[0].union(rects[2]);
        ui.scope_builder(egui::UiBuilder::new().max_rect(all.shrink2(Vec2::new(10.0, 8.0))).layout(egui::Layout::top_down(egui::Align::Min)), |ui| {
            if json_editor(ui, env) {
                ui.data_mut(|d| d.insert_temp(json_id, false));
            }
        });
        return;
    }
    for r in &rects[1..] {
        ui.painter().vline(r.left() - 0.5, r.y_range(), Stroke::new(1.0, p.hair));
    }
    column(ui, rects[0], "when", [8, 6], |ui| when_column(ui, env));
    column(ui, rects[1], "do", [8, 6], |ui| do_column(ui, env));
    let selected = env.selected().filter(|s| s.is_empty() || get_in(&Json::Object(env.entry.clone()), s).is_some());
    column(ui, rects[2], "fields", [12, 6], |ui| match selected {
        Some(path) if !path.is_empty() => node_fields(ui, env, &path),
        _ => event_fields(ui, env, standalone),
    });
}

/// Splits `rect` into the four columns.
fn split(rect: Rect) -> [Rect; 4] {
    let w = widths(rect.width());
    let mut x = rect.left();
    let mut out = [rect; 4];
    for (i, width) in w.iter().enumerate() {
        out[i] = Rect::from_min_size(egui::pos2(x, rect.top()), Vec2::new(*width, rect.height()));
        x += width + 1.0;
    }
    out
}

struct EventRow<'a> {
    name: &'a str,
    icon: &'a str,
    selected: bool,
    enabled: Option<bool>,
    problems: usize,
}

struct EventRowResponse {
    row: egui::Response,
    more: Option<egui::Response>,
    toggled: Option<bool>,
}

/// One Event in the list: its name, More when selected, and its switch.
fn event_row(ui: &mut Ui, e: EventRow) -> EventRowResponse {
    let p = theme::p();
    let mut out = None;
    let mut toggled = None;
    ui.horizontal(|ui| {
        ui.spacing_mut().item_spacing.x = 8.0;
        let width = ui.available_width() - if e.enabled.is_some() { 38.0 } else { 0.0 };
        let (rect, row) = ui.allocate_exact_size(Vec2::new(width, 30.0), Sense::click());
        row.widget_info(|| WidgetInfo::selected(Role::ListItem, true, e.selected, e.name));
        let y = rect.center().y;
        let mut right = rect.right() - 6.0;
        let more = e.selected.then(|| {
            let r = Rect::from_center_size(egui::pos2(right - 10.0, y), Vec2::splat(22.0));
            right -= 22.0;
            let more = ui.interact(r, row.id.with("more"), Sense::click());
            more.widget_info(|| WidgetInfo::labeled(Role::Button, true, "More: move, duplicate, JSON, delete"));
            more.on_hover_text("More: move, duplicate, JSON, delete")
        });
        if e.selected {
            ui.painter().rect_filled(rect, theme::R_ROW, p.raise2);
        } else if row.hovered() {
            ui.painter().rect_filled(rect, theme::R_ROW, p.raise1);
        }
        icon(e.icon, 14.0, p.trigger).paint_at(ui, Rect::from_center_size(egui::pos2(rect.left() + 15.0, y), Vec2::splat(14.0)));
        if let Some(more) = &more {
            icon("ellipsis-vertical", 13.0, if more.hovered() { p.text } else { p.text2 })
                .paint_at(ui, Rect::from_center_size(more.rect.center(), Vec2::splat(13.0)));
        }
        if e.problems > 0 {
            icon("triangle-alert", 13.0, p.warn).paint_at(ui, Rect::from_center_size(egui::pos2(right - 8.0, y), Vec2::splat(13.0)));
            right -= 20.0;
        }
        let galley = ui.painter().layout_job(widgets::one_line(e.name, theme::semibold(12.5), p.text, right - rect.left() - 29.0));
        ui.painter().galley(egui::pos2(rect.left() + 29.0, y - galley.size().y / 2.0), galley, p.text);
        if let Some(on) = e.enabled {
            toggled = widgets::switch(ui, on, "Event enabled");
        }
        out = Some((row, more));
    });
    let (row, more) = out.expect("the row");
    EventRowResponse { row, more, toggled }
}

/// A new Event for the object named `name`.
fn new_event(name: &str, list: &[Json]) -> Json {
    let taken: HashSet<String> = list.iter().filter_map(|e| e.pointer("/document/id")?.as_str().map(String::from)).collect();
    json!({ "document": { "format": EVENT_FORMAT, "id": new_event_id(&format!("{name} event"), &taken), "name": "New Event", "triggers": [], "instructions": [] } })
}

/// Adds an Event to the object at `at` and shows it.
pub fn add_event(ed: &mut Editor, at: &[usize]) {
    let Some(scene) = ed.scene().cloned() else { return };
    let Some(o) = object_at(&scene, at) else { return };
    let mut list: Vec<Json> = o.get("events").and_then(Json::as_array).cloned().unwrap_or_default();
    list.push(new_event(&view(o).name, &list));
    let index = list.len() - 1;
    ed.change(
        update_object(&scene, at, |o| {
            o.insert("events".into(), Json::Array(list));
        }),
        None,
    );
    ed.shared.select_event(at, index);
}

/// The names of what the columns show, for the drawer's breadcrumb: object, Event, node.
pub fn breadcrumb(ed: &Editor) -> Vec<String> {
    let mut out = vec![];
    let (Some(scene), Some(at)) = (ed.scene(), ed.selection()) else { return out };
    let Some(o) = object_at(scene, &at) else { return out };
    out.push(view(o).name);
    let event = ed.shared.event_of(&at);
    let Some(entry) = o.get("events").and_then(Json::as_array).and_then(|l| l.get(event)) else { return out };
    out.push(entry.pointer("/document/name").and_then(Json::as_str).or_else(|| entry.get("file").and_then(Json::as_str)).unwrap_or("Event").to_string());
    if let Some((Owner::Object { at: a, .. }, path)) = &ed.shared.node {
        if *a == at && !path.is_empty() {
            // Each node on the way down to the selected one.
            for end in 1..=path.len() {
                if let (Key::Index(_), Some(node)) = (&path[end - 1], get_in(entry, &path[..end])) {
                    let ty = node.as_object().map_or("", node_type);
                    out.push(node_title(ed.catalog().by_id(ty), ty).to_string());
                }
            }
        }
    }
    out
}

/// The Events of the selected object, in `rect`: their list, then When, Do and the fields of the shown one.
pub fn object_events(ui: &mut Ui, ed: &mut Editor, rect: Rect) {
    let p = theme::p();
    let hint_at = |ui: &mut Ui, text: &str| {
        ui.painter().text(rect.center(), egui::Align2::CENTER_CENTER, text, theme::body(), p.text3);
    };
    let Some(scene) = ed.scene().cloned() else { return };
    let Some(at) = ed.selection() else {
        hint_at(ui, "Select an object in the tree or on the stage to see and edit its Events.");
        return;
    };
    let o = object_at(&scene, &at).unwrap().clone();
    let v = view(&o);
    let id = at.iter().map(usize::to_string).collect::<Vec<_>>().join(".");
    let list: Vec<Json> = o.get("events").and_then(Json::as_array).cloned().unwrap_or_default();
    let shown = ed.shared.event_of(&at).min(list.len().saturating_sub(1));
    let rects = split(rect);
    let mut next: Option<(Vec<Json>, Option<String>)> = None;
    let mut select: Option<usize> = None;

    // The list of the object's Events.
    column(ui, rects[0], "events", [8, 6], |ui| {
        ui.allocate_ui_with_layout(Vec2::new(ui.available_width(), 26.0), egui::Layout::left_to_right(egui::Align::Center), |ui| {
            ui.add_space(6.0);
            micro_colored(ui, &format!("Events of {}", v.name), p.text2);
        });
        ui.spacing_mut().item_spacing.y = 2.0;
        for (i, e) in list.iter().enumerate() {
            let doc = e.get("document").and_then(Json::as_object);
            let name = doc
                .map_or_else(|| e.get("file").and_then(Json::as_str).unwrap_or("(no document)"), |d| d.get("name").and_then(Json::as_str).unwrap_or("Event"));
            let problems = doc.map_or(0, |d| validate_event(&Json::Object(d.clone()), ed.catalog()).len());
            let r = event_row(
                ui,
                EventRow {
                    name,
                    icon: if doc.is_some() { "zap" } else { "file-json" },
                    selected: i == shown,
                    enabled: doc.map(|d| d.get("enabled") != Some(&Json::Bool(false))),
                    problems,
                },
            );
            if r.row.clicked() {
                select = Some(i);
            }
            if let Some(on) = r.toggled {
                let mut entry = e.clone();
                set_in(&mut entry, &path!["document", "enabled"], (!on).then_some(Json::Bool(false)));
                let mut l = list.clone();
                l[i] = entry;
                next = Some((l, None));
            }
            let mut menu = |ui: &mut Ui| {
                widgets::menu_width(ui, 190.0);
                ui.spacing_mut().item_spacing.y = 1.0;
                if menu_item(ui, Some("arrow-up"), "Move up", None, i > 0, false).clicked() {
                    let mut l = list.clone();
                    l.swap(i, i - 1);
                    next = Some((l, None));
                    select = Some(i - 1);
                    ui.close();
                }
                if menu_item(ui, Some("arrow-down"), "Move down", None, i + 1 < list.len(), false).clicked() {
                    let mut l = list.clone();
                    l.swap(i, i + 1);
                    next = Some((l, None));
                    select = Some(i + 1);
                    ui.close();
                }
                if menu_item(ui, Some("layers"), "Duplicate", None, true, false).clicked() {
                    let mut copy = e.clone();
                    let name = copy.pointer("/document/name").and_then(Json::as_str).unwrap_or("event").to_string();
                    if let Some(d) = copy.get_mut("document").and_then(Json::as_object_mut) {
                        d.insert("id".into(), Json::from(new_event_id(&name, &HashSet::new())));
                    }
                    let mut l = list.clone();
                    l.insert(i + 1, copy);
                    next = Some((l, None));
                    select = Some(i + 1);
                    ui.close();
                }
                if doc.is_some() && menu_item(ui, Some("braces"), "Edit as JSON", None, true, false).clicked() {
                    ui.data_mut(|d| d.insert_temp(egui::Id::unique(("event-json", format!("{id}/events/{i}"))), true));
                    select = Some(i);
                    ui.close();
                }
                ui.add_space(3.0);
                widgets::hairline(ui);
                ui.add_space(3.0);
                if menu_item(ui, Some("trash-2"), "Delete", None, true, true).clicked() {
                    let mut l = list.clone();
                    l.remove(i);
                    next = Some((l, None));
                    select = Some(i.saturating_sub(1));
                    ui.close();
                }
            };
            r.row.context_menu(&mut menu);
            if let Some(more) = &r.more {
                egui::Popup::menu(more).show(&mut menu);
            }
        }
        if ghost(ui, "Add Event", "Add an Event to this object").clicked() {
            let mut l = list.clone();
            l.push(new_event(&v.name, &list));
            select = Some(l.len() - 1);
            next = Some((l, None));
        }
    });
    ui.painter().vline(rects[1].left() - 0.5, rect.y_range(), Stroke::new(1.0, p.hair));

    // The shown Event.
    let rest = [rects[1], rects[2], rects[3]];
    match list.get(shown).and_then(Json::as_object) {
        None => {
            let area = rects[1].union(rects[3]);
            ui.painter().text(
                area.center(),
                egui::Align2::CENTER_CENTER,
                format!("{} has no Events yet. Add one to make it do things.", v.name),
                theme::body(),
                p.text3,
            );
        }
        Some(entry) if entry.get("document").and_then(Json::as_object).is_none() => {
            let area = rects[1].union(rects[3]);
            let text = "This Event is in its own file, relative to the scene. Open that file to edit it.";
            ui.painter().text(area.center(), egui::Align2::CENTER_CENTER, text, theme::body(), p.text3);
        }
        Some(entry) => {
            let catalog = ed.catalog().clone();
            let object_paths: Vec<String> = strand_model::scene::all_paths(&scene).into_iter().map(|(_, p)| p).collect();
            let mut variables: Variables =
                scene.get("variables").and_then(Json::as_object).map(|g| g.keys().map(|k| (k.clone(), false)).collect()).unwrap_or_default();
            variables.extend(o.get("locals").and_then(Json::as_object).map(|l| l.keys().map(|k| (k.clone(), true)).collect::<Vec<_>>()).unwrap_or_default());
            let refs: Vec<String> =
                entry.get("references").and_then(Json::as_array).map(|r| r.iter().map(|x| x.as_str().unwrap_or("").to_string()).collect()).unwrap_or_default();
            let doc = entry.get("document").cloned().unwrap_or(Json::Null);
            let mut env = Env {
                catalog: &catalog,
                refs,
                problems: validate_event(&doc, &catalog),
                object_paths: &object_paths,
                variables: &variables,
                owner: Owner::Object { at: at.clone(), event: shown },
                id: format!("{id}/events/{shown}"),
                entry,
                shared: &mut ed.shared,
                out: None,
            };
            event_columns(ui, &mut env, rest, false);
            if let Some((e, merge)) = env.out {
                let mut l = list.clone();
                l[shown] = Json::Object(e);
                next = Some((l, merge.map(|m| format!("{id}/events/{shown}/{m}"))));
            }
        }
    }

    if let Some((l, key)) = next {
        let s = update_object(&scene, &at, |o| crate::ui::inspector::set_field(o, "events", (!l.is_empty()).then_some(Json::Array(l))));
        ed.change(s, key.as_deref());
    }
    if let Some(i) = select {
        ed.shared.select_event(&at, i);
    }
}

/// An Event document on its own, in `rect`: what it is, then When, Do and the fields.
pub fn document(ui: &mut Ui, ed: &mut Editor, rect: Rect) {
    let p = theme::p();
    let doc = ed.doc().data.clone();
    let catalog = ed.catalog().clone();
    let entry: JsonObject = json!({ "document": doc }).as_object().unwrap().clone();
    let variables = Variables::new();
    let rects = split(rect);
    let mut out: Option<(JsonObject, Option<String>)> = None;

    column(ui, rects[0], "document", [14, 10], |ui| {
        ui.spacing_mut().item_spacing.y = 8.0;
        widgets::micro(ui, "Event document");
        ui.horizontal(|ui| {
            ui.spacing_mut().item_spacing.x = 8.0;
            ui.add(icon("zap", 16.0, p.trigger));
            let enabled = doc.get("enabled") != Some(&Json::Bool(false));
            let name = doc.get("name").and_then(Json::as_str).unwrap_or("");
            if let Some(s) = widgets::text_sized(ui, name, "Event name", false, ui.available_width() - 38.0) {
                let mut d = doc.clone();
                if s.is_empty() {
                    d.shift_remove("name");
                } else {
                    d.insert("name".into(), Json::from(s));
                }
                out = Some((d, Some("doc/name".into())));
            }
            if let Some(b) = widgets::switch(ui, enabled, "Event enabled") {
                let mut d = doc.clone();
                if b {
                    d.shift_remove("enabled");
                } else {
                    d.insert("enabled".into(), Json::Bool(false));
                }
                out = Some((d, None));
            }
        });
        if widgets::button(ui, "braces", "Edit as JSON", "The document as JSON text").clicked() {
            ui.data_mut(|d| d.insert_temp(egui::Id::unique(("event-json", "document")), true));
        }
        hint(
            ui,
            &format!(
                "{}. {} nodes. Object fields here are Self, Target, a path or a reference number (#0) that the engine's component resolves.",
                catalog.note,
                catalog.nodes.len()
            ),
        );
    });
    ui.painter().vline(rects[1].left() - 0.5, rect.y_range(), Stroke::new(1.0, p.hair));

    let mut env = Env {
        catalog: &catalog,
        refs: vec![],
        problems: validate_event(&Json::Object(doc.clone()), &catalog),
        object_paths: &[],
        variables: &variables,
        owner: Owner::Document,
        id: "document".into(),
        entry: &entry,
        shared: &mut ed.shared,
        out: None,
    };
    event_columns(ui, &mut env, [rects[1], rects[2], rects[3]], true);
    if let Some((e, key)) = env.out {
        if let Some(Json::Object(d)) = e.get("document") {
            out = Some((d.clone(), key));
        }
    }
    if let Some((next, key)) = out {
        ed.change(next, key.as_deref());
    }
}

/// Puts a picked node where the request said, in an entry. Returns where it is now.
pub fn place(entry: &mut JsonObject, request: &PickRequest, node: &NodeDesc) -> Path {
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
    at
}

/// The ui id of the value at `path` of the Event `owner`, as the fields use it.
pub fn value_id(owner: &Owner, path: &[Key]) -> String {
    let prefix = match owner {
        Owner::Document => "document".to_string(),
        Owner::Object { at, event } => format!("{}/events/{event}", at.iter().map(usize::to_string).collect::<Vec<_>>().join(".")),
    };
    format!("{prefix}/{}", path.iter().map(Key::to_string).collect::<Vec<_>>().join("/"))
}

/// Removes the node at `path` of the Event `owner` (the Delete key). False when there is no such node.
pub fn delete_node(ed: &mut Editor, owner: &Owner, path: &[Key]) -> bool {
    let Some((Key::Index(index), list_path)) = path.split_last().map(|(k, rest)| (k.clone(), rest.to_vec())) else { return false };
    let done = ed.edit_entry(owner, |entry| {
        let mut e = Json::Object(entry.clone());
        let Some(mut list) = get_in(&e, &list_path).and_then(Json::as_array).cloned() else { return false };
        if index >= list.len() {
            return false;
        }
        list.remove(index);
        set_in(&mut e, &list_path, Some(Json::Array(list)));
        *entry = e.as_object().unwrap().clone();
        true
    });
    ed.shared.node = Some((owner.clone(), vec![]));
    done == Some(true)
}
