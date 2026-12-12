//! Inspector building blocks in the style of Game Creator's Inspector: foldable sections with an icon,
//! label + field rows, and the value fields.

use crate::icons::icon;
use crate::theme;
use egui::{Color32, CornerRadius, Response, RichText, Sense, Stroke, Ui, Vec2};
use strand_model::scene::round;

pub const LABEL_WIDTH: f32 = 96.0;

/// A small icon button with a tooltip.
pub fn tool(ui: &mut Ui, name: &str, tip: &str, enabled: bool) -> Response {
    let tint = if enabled { theme::TEXT } else { theme::MUTED.gamma_multiply(0.5) };
    ui.add_enabled(enabled, egui::Button::image(icon(name, 15.0, tint)).frame(false).min_size(Vec2::splat(22.0))).on_hover_text(tip)
}

/// A button with an icon and a label.
pub fn button(ui: &mut Ui, name: &str, label: &str, tip: &str) -> Response {
    ui.add(egui::Button::image_and_text(icon(name, 15.0, theme::TEXT), label)).on_hover_text(tip)
}

/// A foldable section with an icon and a title. The fold state is kept per `id`.
pub fn section<R>(ui: &mut Ui, id: &str, name: &str, title: &str, default_open: bool, body: impl FnOnce(&mut Ui) -> R) -> Option<R> {
    section_with(ui, id, name, title, default_open, |_| {}, body)
}

/// A section with extra widgets at the right of its header.
pub fn section_with<R>(
    ui: &mut Ui,
    id: &str,
    name: &str,
    title: &str,
    default_open: bool,
    extra: impl FnOnce(&mut Ui),
    body: impl FnOnce(&mut Ui) -> R,
) -> Option<R> {
    let id = ui.make_persistent_id(("section", id));
    let mut state = egui::collapsing_header::CollapsingState::load_with_default_open(ui.ctx(), id, default_open);
    let open = state.is_open();
    let mut result = None;
    egui::Frame::new().fill(theme::PANEL_2).stroke(Stroke::new(1.0, theme::LINE)).corner_radius(CornerRadius::same(6)).show(ui, |ui| {
        ui.set_width(ui.available_width());
        let header = ui
            .horizontal(|ui| {
                ui.add_space(4.0);
                ui.add(icon(if open { "chevron-down" } else { "chevron-right" }, 13.0, theme::MUTED));
                ui.add(icon(name, 15.0, theme::BRAND_2));
                ui.label(RichText::new(title).strong());
                ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), extra);
            })
            .response;
        let click = ui.interact(header.rect, id.with("head"), Sense::click());
        if click.clicked() {
            state.toggle(ui);
        }
        if open {
            ui.add_space(2.0);
            egui::Frame::new().inner_margin(egui::Margin { left: 8, right: 8, top: 2, bottom: 6 }).show(ui, |ui| {
                result = Some(body(ui));
            });
        }
    });
    state.store(ui.ctx());
    ui.add_space(6.0);
    result
}

/// A label + field row.
pub fn row<R>(ui: &mut Ui, label: &str, tip: Option<&str>, field: impl FnOnce(&mut Ui) -> R) -> R {
    ui.horizontal(|ui| {
        let (rect, resp) =
            ui.allocate_exact_size(Vec2::new((ui.available_width() * 0.3).clamp(64.0, LABEL_WIDTH), ui.spacing().interact_size.y), Sense::hover());
        ui.painter().text(rect.left_center(), egui::Align2::LEFT_CENTER, label, egui::TextStyle::Body.resolve(ui.style()), theme::MUTED);
        if let Some(tip) = tip {
            resp.on_hover_text(tip);
        }
        field(ui)
    })
    .inner
}

/// A number field; returns the new value when it changed.
pub fn number(ui: &mut Ui, value: f64, integer: bool) -> Option<f64> {
    let mut v = value;
    let speed = if integer { 0.1 } else { 1.0 };
    let mut drag = egui::DragValue::new(&mut v).speed(speed);
    if integer {
        drag = drag.fixed_decimals(0);
    } else {
        drag = drag.max_decimals(4);
    }
    let changed = ui.add_sized([ui.available_width().min(90.0), 20.0], drag).changed();
    let v = if integer { v.round() } else { v };
    (changed && v != value).then_some(v)
}

/// Two to four numbers; returns the new values when one changed.
pub fn vector(ui: &mut Ui, value: &[f64], labels: &[&str]) -> Option<Vec<f64>> {
    let mut out = value.to_vec();
    let mut changed = false;
    // DragValue is at least interact_size.x wide; let narrow rows shrink it.
    let min = ui.spacing().interact_size.x;
    ui.spacing_mut().interact_size.x = 24.0;
    let per = 14.0 + 2.0 * ui.spacing().item_spacing.x;
    let width = ((ui.available_width() - per * value.len() as f32) / value.len() as f32).clamp(28.0, 80.0);
    for (i, x) in out.iter_mut().enumerate() {
        if let Some(l) = labels.get(i) {
            ui.label(RichText::new(*l).small().color(theme::MUTED));
        }
        changed |= ui.add_sized([width, 20.0], egui::DragValue::new(x).speed(1.0).max_decimals(4)).changed();
    }
    ui.spacing_mut().interact_size.x = min;
    (changed && out != value).then(|| out.into_iter().map(round).collect())
}

/// A one-line text field; returns the new text when it changed.
pub fn text(ui: &mut Ui, value: &str, hint: &str, mono: bool) -> Option<String> {
    let mut s = value.to_string();
    let mut edit = egui::TextEdit::singleline(&mut s).hint_text(hint);
    if mono {
        edit = edit.font(egui::TextStyle::Monospace);
    }
    // add_sized keeps the frame inside the row; desired_width would add the frame's margins to it.
    let changed = ui.add_sized([ui.available_width(), ui.spacing().interact_size.y], edit).changed();
    (changed && s != value).then_some(s)
}

/// A text area; returns the new text when it changed.
pub fn multiline(ui: &mut Ui, value: &str, rows: usize) -> Option<String> {
    let mut s = value.to_string();
    let changed = ui.add(egui::TextEdit::multiline(&mut s).desired_rows(rows).desired_width(f32::INFINITY)).changed();
    (changed && s != value).then_some(s)
}

/// A checkbox; returns the new value when it changed.
pub fn check(ui: &mut Ui, value: bool, label: &str) -> Option<bool> {
    let mut b = value;
    ui.checkbox(&mut b, label).changed().then_some(b)
}

/// `#RRGGBB[AA]` with a swatch and a text field; returns the new color text when it changed.
pub fn color(ui: &mut Ui, value: &str) -> Option<String> {
    let mut c = theme::color(value);
    let mut out = None;
    if egui::color_picker::color_edit_button_srgba(ui, &mut c, egui::color_picker::Alpha::OnlyBlend).changed() {
        out = Some(hex(c));
    }
    let mut s = value.to_string();
    if ui.add(egui::TextEdit::singleline(&mut s).font(egui::TextStyle::Monospace).desired_width(84.0)).changed() {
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

/// A dropdown of fixed choices; returns the choice when it changed.
pub fn choice(ui: &mut Ui, id: &str, value: &str, options: &[&str]) -> Option<String> {
    let mut out = None;
    egui::ComboBox::from_id_salt(id).selected_text(value).width(ui.available_width().min(160.0)).show_ui(ui, |ui| {
        for o in options {
            if ui.selectable_label(*o == value, *o).clicked() && *o != value {
                out = Some(o.to_string());
            }
        }
    });
    out
}

/// Muted small text.
pub fn hint(ui: &mut Ui, text: &str) {
    ui.label(RichText::new(text).small().color(theme::MUTED));
}
