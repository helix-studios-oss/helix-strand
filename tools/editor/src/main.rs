//! Strand Editor: edit Strand scene files and Event documents, and play scenes with Strand Stage's
//! players. Native, in Rust with egui; no web view.

#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

mod app;
mod assets;
mod editor;
mod files;
mod icons;
mod player;
mod presets;
mod theme;
mod ui;

use std::path::PathBuf;

fn main() -> eframe::Result {
    let start = std::env::args_os().nth(1).map(PathBuf::from);
    let icon = eframe::icon_data::from_png_bytes(assets::APP_ICON).ok();
    let mut viewport = egui::ViewportBuilder::default()
        .with_title("Strand Editor")
        .with_inner_size([1440.0, 880.0])
        .with_min_inner_size([1040.0, 620.0])
        .with_drag_and_drop(true);
    if let Some(icon) = icon {
        viewport = viewport.with_icon(icon);
    }
    let options = eframe::NativeOptions { viewport, persist_window: true, ..Default::default() };
    eframe::run_native("Strand Editor", options, Box::new(move |cc| Ok(Box::new(app::App::new(cc, start)))))
}
