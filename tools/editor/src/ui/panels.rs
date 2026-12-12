//! The drawer's other tabs: the Problems list and the player's Output.

use super::widgets;
use crate::editor::Editor;
use crate::icons::icon;
use crate::theme;
use egui::{Rect, Role, Sense, Ui, Vec2, WidgetInfo};

fn inside(ui: &mut Ui, rect: Rect, body: impl FnOnce(&mut Ui)) {
    ui.scope_builder(egui::UiBuilder::new().max_rect(rect.shrink2(Vec2::new(8.0, 6.0))).layout(egui::Layout::top_down(egui::Align::Min)), |ui| {
        ui.set_clip_rect(rect.intersect(ui.clip_rect()));
        body(ui);
    });
}

/// What is wrong with the document, one row each; a row of a scene object selects it and its Event.
pub fn problems(ui: &mut Ui, ed: &mut Editor, rect: Rect) {
    let p = theme::p();
    let list = ed.problems().to_vec();
    if list.is_empty() {
        let text = ui.painter().layout_no_wrap("No problems: the document is valid for its engine.".into(), theme::body(), p.text2);
        let at = rect.center() - text.size() / 2.0 + Vec2::new(11.0, 0.0);
        icon("check", 15.0, p.good).paint_at(ui, Rect::from_center_size(egui::pos2(at.x - 14.0, rect.center().y), Vec2::splat(15.0)));
        ui.painter().galley(at, text, p.text2);
        return;
    }
    let mut select = None;
    inside(ui, rect, |ui| {
        egui::ScrollArea::vertical().id_salt("problems").auto_shrink([false, false]).show(ui, |ui| {
            ui.spacing_mut().item_spacing.y = 1.0;
            for (i, x) in list.iter().enumerate() {
                let (row, resp) =
                    ui.allocate_exact_size(Vec2::new(ui.available_width(), theme::STEP), if x.object.is_some() { Sense::click() } else { Sense::hover() });
                let path = if x.problem.path.is_empty() { "(document)".to_string() } else { x.problem.path.clone() };
                resp.widget_info(|| WidgetInfo::labeled(Role::ListItem, true, format!("{path}: {}", x.problem.message)));
                if !ui.is_rect_visible(row) {
                    continue;
                }
                if resp.hovered() && x.object.is_some() {
                    ui.painter().rect_filled(row, theme::R_ROW, p.raise1);
                }
                let y = row.center().y;
                icon("triangle-alert", 13.0, p.warn).paint_at(ui, Rect::from_center_size(egui::pos2(row.left() + 14.0, y), Vec2::splat(13.0)));
                let code = ui.painter().layout_no_wrap(x.problem.code.name().to_string(), theme::mono_regular(10.5), p.text3);
                let right = row.right() - 10.0 - code.size().x;
                ui.painter().galley(egui::pos2(right, y - code.size().y / 2.0), code, p.text3);
                let path_width = (row.width() * 0.32).clamp(160.0, 420.0);
                let path = ui.painter().layout_job(widgets::one_line(&path, theme::mono(11.5), p.text2, path_width - 12.0));
                ui.painter().galley(egui::pos2(row.left() + 30.0, y - path.size().y / 2.0), path, p.text2);
                let x0 = row.left() + 30.0 + path_width;
                let message = ui.painter().layout_job(widgets::one_line(&x.problem.message, theme::body(), p.text, right - x0 - 12.0));
                ui.painter().galley(egui::pos2(x0, y - message.size().y / 2.0), message, p.text);
                if x.object.is_some() && resp.on_hover_text("Select the object and show its Event").clicked() {
                    select = Some(i);
                }
            }
        });
    });
    if let Some(x) = select.and_then(|i| list.get(i)) {
        ed.selected = x.object.clone();
        if let (Some(at), Some(event)) = (&x.object, x.event) {
            ed.shared.select_event(at, event);
        }
    }
}

/// What the player printed.
pub fn output(ui: &mut Ui, ed: &mut Editor, rect: Rect) {
    let p = theme::p();
    inside(ui, rect, |ui| {
        ui.allocate_ui_with_layout(Vec2::new(ui.available_width(), 26.0), egui::Layout::left_to_right(egui::Align::Center), |ui| {
            ui.add_space(6.0);
            let what = match (ed.playing, ed.output.is_empty()) {
                (Some(_), _) => format!("Playing with {}", ed.player.title()),
                (None, true) => "Play (F5) saves the scene and runs it; what the player prints shows here.".to_string(),
                (None, false) => format!("{} lines", ed.output.len()),
            };
            if ed.playing.is_some() {
                let (dot, _) = ui.allocate_exact_size(Vec2::splat(6.0), Sense::hover());
                ui.painter().rect_filled(dot, 2.0, p.lav);
            }
            widgets::hint(ui, &what);
            ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
                if widgets::tool_small(ui, "trash-2", "Clear the output", !ed.output.is_empty()).clicked() {
                    ed.output.clear();
                }
            });
        });
        egui::ScrollArea::vertical().id_salt("output").auto_shrink([false, false]).stick_to_bottom(true).show(ui, |ui| {
            ui.spacing_mut().item_spacing.y = 2.0;
            for (stream, line) in &ed.output {
                let color = if *stream == "stderr" { p.danger } else { p.text2 };
                ui.horizontal(|ui| {
                    ui.add_space(6.0);
                    ui.label(egui::RichText::new(line).font(theme::mono_regular(12.0)).color(color));
                });
            }
        });
    });
}
