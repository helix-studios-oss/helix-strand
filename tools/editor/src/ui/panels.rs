//! The Problems list and the player's Output.

use crate::editor::Editor;
use crate::icons::icon;
use crate::theme;
use egui::{RichText, Ui};

pub fn problems(ui: &mut Ui, ed: &mut Editor) {
    let list = ed.problems().to_vec();
    if list.is_empty() {
        ui.horizontal(|ui| {
            ui.add(icon("check", 15.0, theme::GOOD));
            ui.label("No problems: the document is valid for its engine.");
        });
        return;
    }
    let mut select = None;
    egui::ScrollArea::vertical().auto_shrink([false, false]).show(ui, |ui| {
        for p in &list {
            ui.horizontal(|ui| {
                ui.add(icon("triangle-alert", 13.0, theme::WARN));
                let path = if p.problem.path.is_empty() { "(document)".to_string() } else { p.problem.path.clone() };
                let r = ui.add(egui::Label::new(RichText::new(path).monospace().color(theme::VALUE)).sense(egui::Sense::click()));
                ui.label(&p.problem.message);
                ui.label(RichText::new(p.problem.code.name()).small().color(theme::MUTED));
                if p.object.is_some() && r.on_hover_text("Select the object").clicked() {
                    select = p.object.clone();
                }
            });
        }
    });
    if select.is_some() {
        ed.selected = select;
    }
}

pub fn output(ui: &mut Ui, ed: &mut Editor) {
    ui.horizontal(|ui| {
        let what = match (ed.playing, ed.output.is_empty()) {
            (Some(_), _) => format!("Playing with {}", ed.player.title()),
            (None, true) => "Play (F5) saves the scene and runs it; what the player prints shows here.".to_string(),
            (None, false) => format!("{} lines", ed.output.len()),
        };
        ui.label(RichText::new(what).small().color(theme::MUTED));
        ui.with_layout(egui::Layout::right_to_left(egui::Align::Center), |ui| {
            if super::widgets::tool(ui, "trash-2", "Clear", !ed.output.is_empty()).clicked() {
                ed.output.clear();
            }
        });
    });
    egui::ScrollArea::vertical().auto_shrink([false, false]).stick_to_bottom(true).show(ui, |ui| {
        for (stream, line) in &ed.output {
            let color = if *stream == "stderr" { theme::MISSING } else { theme::TEXT };
            ui.label(RichText::new(line).monospace().color(color));
        }
    });
}
