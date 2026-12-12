//! The editor's own controls, drawn to the Lienzo system: glass panels, micro-labels, icon and text
//! buttons, the square switch, sections, label + field rows, and the value fields.

use crate::icons::icon;
use crate::theme::{self, FIELD};
use egui::text::{LayoutJob, TextFormat};
use egui::{Align, Color32, CornerRadius, Layout, Response, RichText, Role, Sense, Stroke, StrokeKind, Ui, Vec2, WidgetInfo};
use strand_model::scene::round;

pub const LABEL_WIDTH: f32 = 80.0;

// ---- Panels ----

/// A floating panel: neutral, almost opaque, with one soft shadow. No gradients, no blur.
pub fn glass(radius: u8) -> egui::Frame {
    let p = theme::p();
    egui::Frame::new().fill(p.glass).stroke(Stroke::new(1.0, p.glass_line)).corner_radius(CornerRadius::same(radius)).shadow(egui::Shadow {
        offset: [0, 14],
        blur: 44,
        spread: 0,
        color: p.shadow,
    })
}

/// A 1 px separator across the available width.
pub fn hairline(ui: &mut Ui) {
    let (rect, _) = ui.allocate_exact_size(Vec2::new(ui.available_width(), 1.0), Sense::hover());
    ui.painter().rect_filled(rect, 0.0, theme::p().hair);
}

/// A 1 px vertical separator of `height` in a row.
pub fn vsep(ui: &mut Ui, height: f32) {
    let (rect, _) = ui.allocate_exact_size(Vec2::new(11.0, height), Sense::hover());
    ui.painter().vline(rect.center().x, rect.y_range(), Stroke::new(1.0, theme::p().hair));
}

// ---- Text ----

/// Uppercase, monospace and spaced: the small labels that name panels, sections and columns.
pub fn micro_job(text: &str, color: Color32) -> LayoutJob {
    let mut job = LayoutJob::default();
    job.append(&text.to_uppercase(), 0.0, TextFormat { font_id: theme::mono(10.0), color, extra_letter_spacing: 1.0, ..Default::default() });
    job
}

pub fn micro(ui: &mut Ui, text: &str) -> Response {
    micro_colored(ui, text, theme::p().text3)
}

pub fn micro_colored(ui: &mut Ui, text: &str, color: Color32) -> Response {
    let galley = ui.painter().layout_job(micro_job(text, color));
    let (rect, resp) = ui.allocate_exact_size(galley.size(), Sense::hover());
    ui.painter().galley(rect.min, galley, color);
    resp.widget_info(|| WidgetInfo::labeled(Role::Label, true, text));
    resp
}

/// Muted small text.
pub fn hint(ui: &mut Ui, text: &str) {
    ui.label(RichText::new(text).size(12.0).color(theme::p().text3));
}

/// A key cap.
pub fn kbd(ui: &mut Ui, text: &str) {
    let p = theme::p();
    let galley = ui.painter().layout_no_wrap(text.to_string(), theme::mono(10.5), p.text2);
    let (rect, _) = ui.allocate_exact_size(Vec2::new((galley.size().x + 10.0).max(18.0), 18.0), Sense::hover());
    ui.painter().rect_filled(rect, theme::R_KEY, p.raise2);
    ui.painter().galley(rect.center() - galley.size() / 2.0, galley, p.text2);
}

/// A key cap with an icon (the arrows: the fonts have no glyphs for them).
pub fn kbd_icon(ui: &mut Ui, name: &str) {
    let p = theme::p();
    let (rect, _) = ui.allocate_exact_size(Vec2::new(20.0, 18.0), Sense::hover());
    ui.painter().rect_filled(rect, theme::R_KEY, p.raise2);
    icon(name, 11.0, p.text2).paint_at(ui, egui::Rect::from_center_size(rect.center(), Vec2::splat(11.0)));
}

/// One line of `text` that ends in an ellipsis when it does not fit `width`.
pub fn one_line(text: &str, font: egui::FontId, color: Color32, width: f32) -> LayoutJob {
    let mut job = LayoutJob::simple_singleline(text.to_string(), font, color);
    clip(&mut job, width);
    job
}

/// Makes a job one line that ends in an ellipsis.
pub fn clip(job: &mut LayoutJob, width: f32) {
    job.wrap.max_width = width.max(8.0);
    job.wrap.max_rows = 1;
    job.wrap.break_anywhere = true;
    job.wrap.overflow_character = Some('…');
}

// ---- Buttons ----

fn tool_with(ui: &mut Ui, name: &str, tip: &str, enabled: bool, on: bool, side: f32, size: f32) -> Response {
    let (rect, resp) = ui.allocate_exact_size(Vec2::splat(side), if enabled { Sense::click() } else { Sense::hover() });
    let p = theme::p();
    if ui.is_rect_visible(rect) {
        let hovered = enabled && resp.hovered();
        if on || hovered {
            ui.painter().rect_filled(rect, 8.0, if on { p.raise2 } else { p.raise1 });
        }
        let tint = if !enabled {
            p.text2.gamma_multiply(0.4)
        } else if on || hovered {
            p.text
        } else {
            p.text2
        };
        icon(name, size, tint).paint_at(ui, egui::Rect::from_center_size(rect.center(), Vec2::splat(size)));
    }
    let label = tip.lines().next().unwrap_or(tip).to_string();
    resp.widget_info(|| WidgetInfo::labeled(Role::Button, enabled, &label));
    resp.on_hover_text(tip)
}

/// An icon button with a tooltip.
pub fn tool(ui: &mut Ui, name: &str, tip: &str, enabled: bool) -> Response {
    tool_with(ui, name, tip, enabled, false, 28.0, 15.0)
}

/// A smaller icon button, for panel headers and rows.
pub fn tool_small(ui: &mut Ui, name: &str, tip: &str, enabled: bool) -> Response {
    tool_with(ui, name, tip, enabled, false, 26.0, 14.0)
}

/// A small icon button that stays lit while `on`.
pub fn toggle(ui: &mut Ui, name: &str, tip: &str, on: bool) -> Response {
    tool_with(ui, name, tip, true, on, 26.0, 14.0)
}

#[derive(Clone, Copy, PartialEq, Eq)]
pub enum Look {
    /// The one main action: Play, Save in a dialog.
    Primary,
    /// Everything else in a dialog or a panel.
    Quiet,
    /// Stop, Delete.
    Danger,
    /// "+ Add …" under a list.
    Ghost,
}

/// A text button, with an optional icon and key cap.
pub struct Btn<'a> {
    pub label: &'a str,
    pub icon: Option<&'a str>,
    pub key: Option<&'a str>,
    pub look: Look,
    pub tip: Option<&'a str>,
    pub enabled: bool,
}

impl<'a> Btn<'a> {
    pub fn new(label: &'a str, look: Look) -> Self {
        Btn { label, icon: None, key: None, look, tip: None, enabled: true }
    }
    pub fn icon(mut self, name: &'a str) -> Self {
        self.icon = Some(name);
        self
    }
    pub fn key(mut self, key: &'a str) -> Self {
        self.key = Some(key);
        self
    }
    pub fn tip(mut self, tip: &'a str) -> Self {
        self.tip = Some(tip);
        self
    }
    pub fn enabled(mut self, enabled: bool) -> Self {
        self.enabled = enabled;
        self
    }

    pub fn show(self, ui: &mut Ui) -> Response {
        let p = theme::p();
        let strong = matches!(self.look, Look::Primary | Look::Danger);
        let (height, radius, pad) = match self.look {
            Look::Primary | Look::Danger => (30.0, theme::R_BUTTON as f32, 11.0),
            Look::Quiet => (28.0, 8.0, 10.0),
            Look::Ghost => (theme::STEP, theme::R_ROW as f32, 6.0),
        };
        let font = if strong { theme::semibold(13.0) } else { theme::body() };
        let text = ui.painter().layout_no_wrap(self.label.to_string(), font, Color32::PLACEHOLDER);
        let key = self.key.map(|k| ui.painter().layout_no_wrap(k.to_string(), theme::mono(10.5), Color32::PLACEHOLDER));
        let icon_size = if self.look == Look::Ghost { 13.0 } else { 14.0 };
        let mut width = pad * 2.0 + text.size().x;
        if self.icon.is_some() {
            width += icon_size + 7.0;
        }
        if let Some(k) = &key {
            width += k.size().x + 10.0 + 7.0;
        }
        let (rect, resp) = ui.allocate_exact_size(Vec2::new(width, height), if self.enabled { Sense::click() } else { Sense::hover() });
        if ui.is_rect_visible(rect) {
            let hovered = self.enabled && resp.hovered();
            let (fill, fg) = match self.look {
                Look::Primary => (if hovered { theme::mix(p.prim, p.on_prim, 0.10) } else { p.prim }, p.on_prim),
                Look::Danger => (p.danger_soft, p.danger),
                Look::Quiet => (if hovered { p.raise2 } else { p.raise1 }, p.text),
                Look::Ghost => (if hovered { p.raise1 } else { Color32::TRANSPARENT }, if hovered { p.text } else { p.text3 }),
            };
            let fg = if self.enabled { fg } else { fg.gamma_multiply(0.45) };
            ui.painter().rect_filled(rect, radius, if self.enabled { fill } else { fill.gamma_multiply(0.5) });
            let mut x = rect.left() + pad;
            if let Some(name) = self.icon {
                icon(name, icon_size, fg).paint_at(ui, egui::Rect::from_center_size(egui::pos2(x + icon_size / 2.0, rect.center().y), Vec2::splat(icon_size)));
                x += icon_size + 7.0;
            }
            ui.painter().galley(egui::pos2(x, rect.center().y - text.size().y / 2.0), text.clone(), fg);
            x += text.size().x + 7.0;
            if let Some(k) = key {
                let chip = egui::Rect::from_min_size(egui::pos2(x, rect.center().y - 8.0), Vec2::new(k.size().x + 10.0, 16.0));
                ui.painter().rect_filled(chip, theme::R_KEY, if strong { p.kbd } else { p.raise1 });
                ui.painter().galley(chip.center() - k.size() / 2.0, k, fg);
            }
        }
        let (label, enabled) = (self.label.to_string(), self.enabled);
        resp.widget_info(|| WidgetInfo::labeled(Role::Button, enabled, &label));
        match self.tip {
            Some(tip) => resp.on_hover_text(tip),
            None => resp,
        }
    }
}

/// A quiet button with an icon.
pub fn button(ui: &mut Ui, name: &str, label: &str, tip: &str) -> Response {
    Btn::new(label, Look::Quiet).icon(name).tip(tip).show(ui)
}

/// "+ Add …" under a list.
pub fn ghost(ui: &mut Ui, label: &str, tip: &str) -> Response {
    Btn::new(label, Look::Ghost).icon("plus").tip(tip).show(ui)
}

/// Makes the menu in `ui` this wide (wider when a line needs it). Without it a menu takes all the room
/// it is offered.
pub fn menu_width(ui: &mut Ui, width: f32) {
    ui.set_min_width(width);
    ui.set_max_width(width);
}

/// One line of a menu: icon, label and a key; red for what deletes.
pub fn menu_item(ui: &mut Ui, name: Option<&str>, label: &str, key: Option<&str>, enabled: bool, danger: bool) -> Response {
    let p = theme::p();
    let text = ui.painter().layout_no_wrap(label.to_string(), theme::body(), Color32::PLACEHOLDER);
    let key = key.map(|k| ui.painter().layout_no_wrap(k.to_string(), theme::mono_regular(10.5), Color32::PLACEHOLDER));
    let lead = if name.is_some() { 22.0 } else { 0.0 };
    let wanted = 8.0 + lead + text.size().x + key.as_ref().map_or(0.0, |k| k.size().x + 24.0) + 8.0;
    let width = ui.available_width().max(wanted);
    let (rect, resp) = ui.allocate_exact_size(Vec2::new(width, 28.0), if enabled { Sense::click() } else { Sense::hover() });
    if ui.is_rect_visible(rect) {
        if enabled && resp.hovered() {
            ui.painter().rect_filled(rect, theme::R_ROW, p.raise1);
        }
        let fade = if enabled { 1.0 } else { 0.45 };
        let fg = if danger { p.danger } else { p.text }.gamma_multiply(fade);
        let mut x = rect.left() + 8.0;
        if let Some(name) = name {
            let tint = if danger { p.danger } else { p.text2 }.gamma_multiply(fade);
            icon(name, 14.0, tint).paint_at(ui, egui::Rect::from_center_size(egui::pos2(x + 7.0, rect.center().y), Vec2::splat(14.0)));
            x += lead;
        }
        ui.painter().galley(egui::pos2(x, rect.center().y - text.size().y / 2.0), text, fg);
        if let Some(k) = key {
            ui.painter().galley(egui::pos2(rect.right() - 8.0 - k.size().x, rect.center().y - k.size().y / 2.0), k, p.text3.gamma_multiply(fade));
        }
    }
    resp.widget_info(|| WidgetInfo::labeled(Role::Button, enabled, label));
    resp
}

/// A line of a menu that is one of several choices: the current one is marked.
pub fn menu_choice(ui: &mut Ui, selected: bool, label: &str, mono: bool) -> Response {
    let p = theme::p();
    let font = if mono { theme::mono(12.0) } else { theme::body() };
    let text = ui.painter().layout_no_wrap(label.to_string(), font, Color32::PLACEHOLDER);
    let width = ui.available_width().max(text.size().x + 44.0);
    let (rect, resp) = ui.allocate_exact_size(Vec2::new(width, 28.0), Sense::click());
    if ui.is_rect_visible(rect) {
        if selected || resp.hovered() {
            ui.painter().rect_filled(rect, theme::R_ROW, if selected { p.raise2 } else { p.raise1 });
        }
        ui.painter().galley(egui::pos2(rect.left() + 8.0, rect.center().y - text.size().y / 2.0), text, if selected { p.text } else { p.text2 });
        if selected {
            icon("check", 13.0, p.text).paint_at(ui, egui::Rect::from_center_size(egui::pos2(rect.right() - 14.0, rect.center().y), Vec2::splat(13.0)));
        }
    }
    resp.widget_info(|| WidgetInfo::selected(Role::Button, true, selected, label));
    resp
}

/// A line of a menu that turns something on and off: a check when it is on.
pub fn menu_toggle(ui: &mut Ui, on: bool, label: &str) -> Response {
    let p = theme::p();
    let text = ui.painter().layout_no_wrap(label.to_string(), theme::body(), Color32::PLACEHOLDER);
    let width = ui.available_width().max(text.size().x + 66.0);
    let (rect, resp) = ui.allocate_exact_size(Vec2::new(width, 28.0), Sense::click());
    if ui.is_rect_visible(rect) {
        if resp.hovered() {
            ui.painter().rect_filled(rect, theme::R_ROW, p.raise1);
        }
        if on {
            icon("check", 13.0, p.text).paint_at(ui, egui::Rect::from_center_size(egui::pos2(rect.left() + 15.0, rect.center().y), Vec2::splat(13.0)));
        }
        ui.painter().galley(egui::pos2(rect.left() + 30.0, rect.center().y - text.size().y / 2.0), text, p.text);
    }
    resp.widget_info(|| WidgetInfo::selected(Role::Switch, true, on, label));
    resp
}

/// The title of a menu in the top bar. Open its menu with `egui::Popup::menu`.
pub fn menu_title(ui: &mut Ui, label: &str) -> Response {
    let p = theme::p();
    let text = ui.painter().layout_no_wrap(label.to_string(), theme::body(), Color32::PLACEHOLDER);
    let (rect, resp) = ui.allocate_exact_size(Vec2::new(text.size().x + 16.0, 28.0), Sense::click());
    if ui.is_rect_visible(rect) {
        let open = egui::Popup::is_id_open(ui.ctx(), egui::Popup::default_response_id(&resp));
        if open || resp.hovered() {
            ui.painter().rect_filled(rect, 8.0, if open { p.raise2 } else { p.raise1 });
        }
        ui.painter().galley(rect.center() - text.size() / 2.0, text, if open || resp.hovered() { p.text } else { p.text2 });
    }
    resp.widget_info(|| WidgetInfo::labeled(Role::Button, true, label));
    resp
}

/// A tab of the drawer: its name and how many things it holds.
pub fn tab(ui: &mut Ui, label: &str, count: Option<usize>, selected: bool, alert: bool) -> Response {
    let p = theme::p();
    let font = if selected { theme::semibold(12.5) } else { theme::body() };
    let text = ui.painter().layout_no_wrap(label.to_string(), font, Color32::PLACEHOLDER);
    let count = count.map(|n| ui.painter().layout_no_wrap(n.to_string(), theme::mono(10.5), Color32::PLACEHOLDER));
    let width = 20.0 + text.size().x + count.as_ref().map_or(0.0, |c| c.size().x + 6.0);
    let (rect, resp) = ui.allocate_exact_size(Vec2::new(width, 28.0), Sense::click());
    if ui.is_rect_visible(rect) {
        if selected || resp.hovered() {
            ui.painter().rect_filled(rect, 8.0, if selected { p.raise2 } else { p.raise1 });
        }
        let fg = if selected || resp.hovered() { p.text } else { p.text2 };
        let mut x = rect.left() + 10.0;
        ui.painter().galley(egui::pos2(x, rect.center().y - text.size().y / 2.0), text.clone(), fg);
        x += text.size().x + 6.0;
        if let Some(c) = count {
            ui.painter().galley(egui::pos2(x, rect.center().y - c.size().y / 2.0), c, if alert { p.warn } else { p.text3 });
        }
    }
    resp.widget_info(|| WidgetInfo::selected(Role::Tab, true, selected, label));
    resp
}

/// Where something is, as names with chevrons between them; the last one is the strongest.
pub fn crumbs(ui: &mut Ui, parts: &[String]) {
    let p = theme::p();
    ui.spacing_mut().item_spacing.x = 4.0;
    for (i, part) in parts.iter().enumerate() {
        if i > 0 {
            ui.add(icon("chevron-right", 12.0, p.text3));
        }
        let last = i + 1 == parts.len();
        ui.add(egui::Label::new(RichText::new(part).color(if last { p.text } else { p.text3 })).selectable(false).truncate());
    }
}

/// The square switch. Returns the new value when it was clicked.
pub fn switch(ui: &mut Ui, on: bool, label: &str) -> Option<bool> {
    let p = theme::p();
    let (rect, resp) = ui.allocate_exact_size(Vec2::new(30.0, 18.0), Sense::click());
    if ui.is_rect_visible(rect) {
        let t = ui.ctx().animate_bool_with_time(resp.id, on, 0.1);
        ui.painter().rect_filled(rect, 7.0, if on { p.prim } else { p.raise2 });
        let knob = egui::Rect::from_min_size(egui::pos2(rect.left() + 3.0 + 12.0 * t, rect.top() + 3.0), Vec2::splat(12.0));
        ui.painter().rect_filled(knob, 4.0, if on { p.on_prim } else { p.text3 });
    }
    resp.widget_info(|| WidgetInfo::selected(Role::Switch, true, on, label));
    resp.on_hover_text(label).clicked().then_some(!on)
}

/// A switch with its label at the left, in a row.
pub fn check(ui: &mut Ui, value: bool, label: &str) -> Option<bool> {
    if !label.is_empty() {
        ui.label(RichText::new(label).color(theme::p().text2));
    }
    switch(ui, value, if label.is_empty() { "On" } else { label })
}

// ---- Sections and rows ----

/// A foldable section of a panel: a hairline, then a micro-label header with what it holds when it is
/// closed. The fold state is kept per `id`.
pub fn section<R>(ui: &mut Ui, id: &str, title: &str, summary: Option<&str>, default_open: bool, body: impl FnOnce(&mut Ui) -> R) -> Option<R> {
    let p = theme::p();
    let id = ui.make_persistent_id(("section", id));
    let mut open = ui.data_mut(|d| *d.get_persisted_mut_or(id, default_open));
    hairline(ui);
    let (rect, resp) = ui.allocate_exact_size(Vec2::new(ui.available_width(), 32.0), Sense::click());
    if ui.is_rect_visible(rect) {
        let galley = ui.painter().layout_job(micro_job(title, if open { p.text2 } else { p.text3 }));
        ui.painter().galley(egui::pos2(rect.left() + 14.0, rect.center().y - galley.size().y / 2.0), galley.clone(), p.text2);
        let chevron = egui::Rect::from_center_size(egui::pos2(rect.right() - 17.0, rect.center().y), Vec2::splat(14.0));
        icon(if open { "chevron-down" } else { "chevron-right" }, 14.0, if resp.hovered() { p.text } else { p.text3 }).paint_at(ui, chevron);
        if let (false, Some(s)) = (open, summary) {
            let room = rect.width() - 14.0 - galley.size().x - 16.0 - 30.0;
            let s = ui.painter().layout_job(one_line(s, egui::FontId::proportional(12.0), p.text2, room));
            ui.painter().galley(egui::pos2(chevron.left() - 6.0 - s.size().x, rect.center().y - s.size().y / 2.0), s, p.text2);
        }
    }
    resp.widget_info(|| WidgetInfo::selected(Role::Button, true, open, title));
    if resp.clicked() {
        open = !open;
        ui.data_mut(|d| d.insert_persisted(id, open));
    }
    open.then(|| {
        egui::Frame::new()
            .inner_margin(egui::Margin { left: 14, right: 12, top: 0, bottom: 10 })
            .show(ui, |ui| {
                ui.spacing_mut().item_spacing.y = 5.0;
                body(ui)
            })
            .inner
    })
}

/// A label + field row.
pub fn row<R>(ui: &mut Ui, label: &str, tip: Option<&str>, field: impl FnOnce(&mut Ui) -> R) -> R {
    row_sized(ui, label, tip, LABEL_WIDTH, field)
}

pub fn row_sized<R>(ui: &mut Ui, label: &str, tip: Option<&str>, label_width: f32, field: impl FnOnce(&mut Ui) -> R) -> R {
    ui.horizontal(|ui| {
        ui.spacing_mut().item_spacing.x = 5.0;
        let (rect, resp) = ui.allocate_exact_size(Vec2::new(label_width, FIELD), Sense::hover());
        let p = theme::p();
        let galley = ui.painter().layout_job(one_line(label, theme::body(), p.text2, label_width - 4.0));
        ui.painter().galley(egui::pos2(rect.left(), rect.center().y - galley.size().y / 2.0), galley, p.text2);
        resp.widget_info(|| WidgetInfo::labeled(Role::Label, true, label));
        if let Some(tip) = tip {
            resp.on_hover_text(tip);
        }
        field(ui)
    })
    .inner
}

// ---- Fields ----

/// Makes egui's drag values and buttons in `ui` look like fields.
fn field_look(ui: &mut Ui) {
    let p = theme::p();
    let w = &mut ui.visuals_mut().widgets;
    for state in [&mut w.inactive, &mut w.hovered, &mut w.active] {
        state.weak_bg_fill = p.field;
        state.bg_fill = p.field;
    }
    w.hovered.bg_stroke = Stroke::new(1.0, p.hair);
    w.active.bg_stroke = Stroke::new(1.0, p.lav);
}

/// What frames a number: its axis letter and its unit.
#[derive(Default, Clone, Copy)]
pub struct Tag<'a> {
    pub letter: Option<(&'a str, Color32)>,
    pub unit: Option<&'a str>,
}

/// A number field of `width`; returns the new value when it changed.
pub fn number_with(ui: &mut Ui, value: f64, integer: bool, width: f32, tag: Tag) -> Option<f64> {
    let p = theme::p();
    let mut v = value;
    let mut changed = false;
    ui.allocate_ui_with_layout(Vec2::new(width, FIELD), Layout::left_to_right(Align::Center).with_main_align(Align::Min), |ui| {
        field_look(ui);
        // DragValue is at least interact_size.x wide; let narrow rows shrink it.
        ui.spacing_mut().interact_size.x = 24.0;
        let mut drag = egui::DragValue::new(&mut v).speed(if integer { 0.1 } else { 1.0 }).min_size(Vec2::new(width, FIELD));
        drag = if integer { drag.fixed_decimals(0) } else { drag.max_decimals(4) };
        if let Some((letter, color)) = tag.letter {
            drag = drag.prefix(RichText::new(format!("{letter}  ")).font(theme::semibold(11.0)).color(color));
        }
        let resp = ui.add(drag);
        changed = resp.changed();
        // The unit sits at the end of the field, out of the number's way.
        if let Some(unit) = tag.unit {
            ui.painter().text(
                egui::pos2(resp.rect.right() - 8.0, resp.rect.center().y),
                egui::Align2::RIGHT_CENTER,
                unit,
                egui::FontId::proportional(11.0),
                p.text3,
            );
        }
    });
    let v = if integer { v.round() } else { v };
    (changed && v != value).then_some(v)
}

/// A number field; returns the new value when it changed.
pub fn number(ui: &mut Ui, value: f64, integer: bool) -> Option<f64> {
    let width = ui.available_width().min(96.0);
    number_with(ui, value, integer, width, Tag::default())
}

/// Two to four numbers that share the row; returns the new values when one changed.
pub fn vector(ui: &mut Ui, value: &[f64], labels: &[&str]) -> Option<Vec<f64>> {
    let p = theme::p();
    let mut out = value.to_vec();
    let mut changed = false;
    let gap = 5.0;
    let n = value.len().max(1) as f32;
    let width = ((ui.available_width() - gap * (n - 1.0)) / n).clamp(34.0, 150.0);
    ui.spacing_mut().item_spacing.x = gap;
    for (i, x) in out.iter_mut().enumerate() {
        let letter = labels.get(i).map(|l| {
            let color = match *l {
                "X" => p.axis_x,
                "Y" => p.axis_y,
                "Z" => p.axis_z,
                _ => p.text3,
            };
            (*l, color)
        });
        if let Some(v) = number_with(ui, *x, false, width, Tag { letter, unit: None }) {
            *x = v;
            changed = true;
        }
    }
    (changed && out != value).then(|| out.into_iter().map(round).collect())
}

fn edit<'t>(s: &'t mut String, hint: &str, mono: bool) -> egui::TextEdit<'t> {
    let p = theme::p();
    egui::TextEdit::singleline(s)
        .hint_text(RichText::new(hint).color(p.text3))
        .font(if mono { theme::mono(12.0) } else { theme::body() })
        .margin(egui::Margin::symmetric(8, 0))
        .align(egui::Align2::LEFT_CENTER)
}

/// A one-line text field that fills the row; returns the new text when it changed.
pub fn text(ui: &mut Ui, value: &str, hint: &str, mono: bool) -> Option<String> {
    let width = ui.available_width();
    text_sized(ui, value, hint, mono, width)
}

pub fn text_sized(ui: &mut Ui, value: &str, hint: &str, mono: bool, width: f32) -> Option<String> {
    let mut s = value.to_string();
    // add_sized keeps the frame inside the row; desired_width would add the frame's margins to it.
    let changed = ui.add_sized([width, FIELD], edit(&mut s, hint, mono)).changed();
    (changed && s != value).then_some(s)
}

/// A one-line text field that keeps what is typed to itself and returns it when the field is left (for
/// names that are keys: every keystroke would be a rename).
pub fn text_commit(ui: &mut Ui, salt: impl std::hash::Hash + std::fmt::Debug, value: &str, hint: &str, mono: bool, width: f32) -> Option<String> {
    let id = ui.make_persistent_id(("commit", salt));
    let mut s = ui.data(|d| d.get_temp::<String>(id)).unwrap_or_else(|| value.to_string());
    let r = ui.add_sized([width, FIELD], edit(&mut s, hint, mono));
    if r.has_focus() {
        ui.data_mut(|d| d.insert_temp(id, s));
        return None;
    }
    ui.data_mut(|d| d.remove::<String>(id));
    let s = s.trim().to_string();
    (r.lost_focus() && s != value).then_some(s)
}

/// A text area; returns the new text when it changed.
pub fn multiline(ui: &mut Ui, value: &str, rows: usize, hint: &str) -> Option<String> {
    let mut s = value.to_string();
    let edit = egui::TextEdit::multiline(&mut s)
        .hint_text(RichText::new(hint).color(theme::p().text3))
        .desired_rows(rows)
        .desired_width(f32::INFINITY)
        .margin(egui::Margin::symmetric(8, 5));
    let changed = ui.add(edit).changed();
    (changed && s != value).then_some(s)
}

/// A square color swatch with a thin edge.
pub fn swatch(ui: &Ui, rect: egui::Rect, color: Color32, radius: f32) {
    ui.painter().rect_filled(rect, radius, color);
    ui.painter().rect_stroke(rect, radius, Stroke::new(1.0, theme::p().edge), StrokeKind::Inside);
}

/// `#RRGGBB[AA]` as a swatch (click it for the picker) and its text; returns the new color text when it
/// changed.
pub fn color(ui: &mut Ui, value: &str) -> Option<String> {
    let p = theme::p();
    let mut out = None;
    let width = ui.available_width().min(190.0);
    let (rect, _) = ui.allocate_exact_size(Vec2::new(width, FIELD), Sense::hover());
    ui.painter().rect_filled(rect, theme::R_ROW, p.field);
    let chip = egui::Rect::from_center_size(egui::pos2(rect.left() + 15.0, rect.center().y), Vec2::splat(14.0));
    let pick = ui.interact(chip.expand(4.0), ui.scope_id().with(("swatch", rect.min.x as i32, rect.min.y as i32)), Sense::click());
    swatch(ui, chip, theme::color(value), 4.0);
    pick.widget_info(|| WidgetInfo::labeled(Role::Button, true, "Pick a color"));
    let mut c = theme::color(value);
    egui::Popup::menu(&pick).close_behavior(egui::PopupCloseBehavior::CloseOnClickOutside).show(|ui| {
        ui.spacing_mut().slider_width = 200.0;
        if egui::color_picker::color_picker_color32(ui, &mut c, egui::color_picker::Alpha::OnlyBlend) {
            out = Some(hex(c));
        }
    });
    let mut s = value.to_string();
    let text_rect = egui::Rect::from_min_max(egui::pos2(chip.right() + 7.0, rect.top()), rect.max);
    let edit = egui::TextEdit::singleline(&mut s).font(theme::mono(12.0)).frame(egui::Frame::NONE).margin(egui::Margin::ZERO).align(egui::Align2::LEFT_CENTER);
    if ui.put(text_rect, edit).changed() {
        let t = s.trim();
        let t = if t.starts_with('#') { t.to_string() } else { format!("#{t}") };
        if strand_model::validate::is_color(Some(&serde_json::Value::from(t.clone()))) {
            out = Some(t.to_uppercase());
        }
    }
    out
}

/// A color as `#RRGGBB`, or `#RRGGBBAA` when it is not opaque.
pub fn hex(c: Color32) -> String {
    let [r, g, b, a] = c.to_srgba_unmultiplied();
    if a == 255 {
        format!("#{r:02X}{g:02X}{b:02X}")
    } else {
        format!("#{r:02X}{g:02X}{b:02X}{a:02X}")
    }
}

/// The closed face of a dropdown: what is chosen and a chevron. Open its menu with `egui::Popup::menu`.
pub fn dropdown_face(ui: &mut Ui, shown: &str, width: f32, mono: bool, label: &str) -> Response {
    let p = theme::p();
    let (rect, resp) = ui.allocate_exact_size(Vec2::new(width, FIELD), Sense::click());
    if ui.is_rect_visible(rect) {
        ui.painter().rect_filled(rect, theme::R_ROW, if resp.hovered() { p.raise2 } else { p.raise1 });
        let font = if mono { theme::mono(12.0) } else { theme::body() };
        let galley = ui.painter().layout_job(one_line(shown, font, p.text, rect.width() - 30.0));
        ui.painter().galley(egui::pos2(rect.left() + 8.0, rect.center().y - galley.size().y / 2.0), galley, p.text);
        icon("chevron-down", 14.0, p.text3).paint_at(ui, egui::Rect::from_center_size(egui::pos2(rect.right() - 13.0, rect.center().y), Vec2::splat(14.0)));
    }
    let name = if label.is_empty() { shown.to_string() } else { format!("{label}: {shown}") };
    resp.widget_info(|| WidgetInfo::labeled(Role::ComboBox, true, &name));
    resp
}

/// A dropdown of `width` whose options show as `label(option)`.
pub fn choice_with(ui: &mut Ui, value: &str, options: &[&str], width: f32, label: impl Fn(&str) -> String) -> Option<String> {
    let mut out = None;
    let face = dropdown_face(ui, &label(value), width, false, "");
    egui::Popup::menu(&face).show(|ui| {
        menu_width(ui, width.max(140.0));
        ui.spacing_mut().item_spacing.y = 1.0;
        for o in options {
            if menu_choice(ui, *o == value, &label(o), false).clicked() {
                if *o != value {
                    out = Some(o.to_string());
                }
                ui.close();
            }
        }
    });
    out
}

/// Two or three choices side by side; returns the choice when it changed.
pub fn segmented(ui: &mut Ui, value: &str, options: &[&str], width: f32, label: impl Fn(&str) -> String) -> Option<String> {
    let p = theme::p();
    let mut out = None;
    let (rect, _) = ui.allocate_exact_size(Vec2::new(width, FIELD), Sense::hover());
    ui.painter().rect_filled(rect, theme::R_ROW, p.field);
    let inner = rect.shrink(3.0);
    let each = (inner.width() - 2.0 * (options.len() as f32 - 1.0)) / options.len().max(1) as f32;
    for (i, o) in options.iter().enumerate() {
        let r = egui::Rect::from_min_size(egui::pos2(inner.left() + i as f32 * (each + 2.0), inner.top()), Vec2::new(each, inner.height()));
        let resp = ui.interact(r, ui.scope_id().with(("segment", rect.min.x as i32, rect.min.y as i32, i)), Sense::click());
        let on = *o == value;
        if on || resp.hovered() {
            ui.painter().rect_filled(r, 5.0, if on { p.raise2 } else { p.raise1 });
        }
        let text = label(o);
        let font = if on { theme::semibold(12.5) } else { theme::body() };
        let galley = ui.painter().layout_job(one_line(&text, font, if on { p.text } else { p.text2 }, each - 6.0));
        ui.painter().galley(r.center() - galley.size() / 2.0, galley, p.text);
        resp.widget_info(|| WidgetInfo::selected(Role::RadioButton, true, on, &text));
        if resp.clicked() && !on {
            out = Some(o.to_string());
        }
    }
    out
}
