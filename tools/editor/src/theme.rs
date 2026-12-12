//! Strand Editor's look, "Lienzo": the game world fills the window and takes the scene's own color; neutral
//! panels float on it. Two themes with the same roles: Night (the main one) and Day.
//!
//! The only strong colors are the game's and the small icons of node kinds and modules.

use egui::{Color32, CornerRadius, FontData, FontDefinitions, FontFamily, FontId, Stroke, TextStyle, Visuals};
use serde::Deserialize;
use std::collections::HashMap;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, OnceLock};
use strand_model::{Kind, NodeDesc};

/// Space between the window's edge and the floating panels, and between panels.
pub const GAP: f32 = 12.0;
/// Height of the bars at the top.
pub const BAR: f32 = 44.0;
/// Corner radius of panels, pills, buttons, rows and fields, and keys.
pub const R_PANEL: u8 = 14;
pub const R_PILL: u8 = 11;
pub const R_BUTTON: u8 = 9;
pub const R_ROW: u8 = 7;
pub const R_KEY: u8 = 5;
/// Height of a tree row, of an Event row and of a field.
pub const ROW: f32 = 26.0;
pub const STEP: f32 = 28.0;
pub const FIELD: f32 = 26.0;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Mode {
    Night,
    Day,
}

/// The colors of one theme, by role.
pub struct Palette {
    /// Panels, bars, the drawer and dialogs (almost opaque), and the same color fully opaque for menus.
    pub glass: Color32,
    pub glass_solid: Color32,
    pub glass_line: Color32,
    /// Dropdowns and hovered rows; the selected row and the active tab.
    pub raise1: Color32,
    pub raise2: Color32,
    /// Where a value is typed.
    pub field: Color32,
    /// 1 px separators.
    pub hair: Color32,
    pub text: Color32,
    pub text2: Color32,
    pub text3: Color32,
    /// Play and switches that are on.
    pub prim: Color32,
    pub on_prim: Color32,
    pub kbd: Color32,
    /// Focus, unsaved changes, what is running.
    pub lav: Color32,
    /// The outline of the stage, and the name tag of the selected object.
    pub frame: Color32,
    pub tag: Color32,
    pub on_tag: Color32,
    pub trigger: Color32,
    pub condition: Color32,
    pub instruction: Color32,
    pub signal: Color32,
    pub good: Color32,
    pub warn: Color32,
    pub danger: Color32,
    pub danger_soft: Color32,
    pub axis_x: Color32,
    pub axis_y: Color32,
    pub axis_z: Color32,
    /// The thin edge of color swatches.
    pub edge: Color32,
    /// Behind dialogs.
    pub scrim: Color32,
    pub shadow: Color32,
    // Core categories and Strand Stage's modules.
    pub control: Color32,
    pub lifecycle: Color32,
    pub variables: Color32,
    pub logic: Color32,
    pub math: Color32,
    pub debug: Color32,
    pub stage: Color32,
    pub audio: Color32,
    pub input: Color32,
    pub save: Color32,
}

const fn rgb(v: u32) -> Color32 {
    Color32::from_rgb((v >> 16) as u8, (v >> 8) as u8, v as u8)
}

fn rgba(v: u32, alpha: f32) -> Color32 {
    Color32::from_rgba_unmultiplied((v >> 16) as u8, (v >> 8) as u8, v as u8, (alpha * 255.0).round() as u8)
}

fn night() -> Palette {
    Palette {
        glass: rgba(0x151518, 0.96),
        glass_solid: rgb(0x17171A),
        glass_line: rgba(0xFFFFFF, 0.10),
        raise1: rgba(0xFFFFFF, 0.07),
        raise2: rgba(0xFFFFFF, 0.13),
        field: rgba(0x000000, 0.34),
        hair: rgba(0xFFFFFF, 0.09),
        text: rgb(0xF5F5F6),
        text2: rgb(0xBEBEC4),
        text3: rgb(0x9B9BA3),
        prim: rgb(0xFFFFFF),
        on_prim: rgb(0x0B0B0C),
        kbd: rgba(0x000000, 0.10),
        lav: rgb(0xC9BBFF),
        frame: rgba(0xFFFFFF, 0.55),
        tag: rgb(0xFFFFFF),
        on_tag: rgb(0x0B0B0C),
        trigger: rgb(0xF5B84A),
        condition: rgb(0x5FE08F),
        instruction: rgb(0xBFAEFF),
        signal: rgb(0x8CC2FF),
        good: rgb(0x5FE08F),
        warn: rgb(0xFFB877),
        danger: rgb(0xFF9B9B),
        danger_soft: rgba(0xF87171, 0.17),
        axis_x: rgb(0xF5959C),
        axis_y: rgb(0x86DB94),
        axis_z: rgb(0x8CC2FF),
        edge: rgba(0xFFFFFF, 0.30),
        scrim: rgba(0x040507, 0.58),
        shadow: rgba(0x000000, 0.45),
        control: rgb(0xBFAEFF),
        lifecycle: rgb(0xF5B84A),
        variables: rgb(0x8CC2FF),
        logic: rgb(0x5FE08F),
        math: rgb(0x56D8EA),
        debug: rgb(0xAEB6C2),
        stage: rgb(0xC9BBFF),
        audio: rgb(0xF58BC1),
        input: rgb(0xFFA366),
        save: rgb(0x4FD9C4),
    }
}

fn day() -> Palette {
    Palette {
        glass: rgba(0xFFFFFF, 0.97),
        glass_solid: rgb(0xFFFFFF),
        glass_line: rgba(0x0F141E, 0.10),
        raise1: rgba(0x0F141E, 0.05),
        raise2: rgba(0x0F141E, 0.10),
        field: rgba(0x0F141E, 0.055),
        hair: rgba(0x0F141E, 0.10),
        text: rgb(0x101114),
        text2: rgb(0x40434B),
        text3: rgb(0x5A5E68),
        prim: rgb(0x101114),
        on_prim: rgb(0xFFFFFF),
        kbd: rgba(0xFFFFFF, 0.18),
        lav: rgb(0x5B3FB0),
        frame: rgba(0x101114, 0.55),
        tag: rgb(0x101114),
        on_tag: rgb(0xFFFFFF),
        trigger: rgb(0x874A00),
        condition: rgb(0x0E5E2E),
        instruction: rgb(0x4A2FA0),
        signal: rgb(0x17479E),
        good: rgb(0x0E5E2E),
        warn: rgb(0x8A4A00),
        danger: rgb(0xA8232F),
        danger_soft: rgba(0xA8232F, 0.10),
        axis_x: rgb(0xA8232F),
        axis_y: rgb(0x0B6A2E),
        axis_z: rgb(0x17479E),
        edge: rgba(0x000000, 0.30),
        scrim: rgba(0x141A26, 0.38),
        shadow: rgba(0x141E32, 0.18),
        control: rgb(0x4A2FA0),
        lifecycle: rgb(0x874A00),
        variables: rgb(0x17479E),
        logic: rgb(0x0E5E2E),
        math: rgb(0x075E6B),
        debug: rgb(0x444C5A),
        stage: rgb(0x4A2FA0),
        audio: rgb(0x9A1F60),
        input: rgb(0x8F4409),
        save: rgb(0x0B655C),
    }
}

static DAY: AtomicBool = AtomicBool::new(false);

pub fn mode() -> Mode {
    if DAY.load(Ordering::Relaxed) {
        Mode::Day
    } else {
        Mode::Night
    }
}

/// The current theme's colors.
pub fn p() -> &'static Palette {
    static NIGHT: OnceLock<Palette> = OnceLock::new();
    static DAYP: OnceLock<Palette> = OnceLock::new();
    match mode() {
        Mode::Night => NIGHT.get_or_init(night),
        Mode::Day => DAYP.get_or_init(day),
    }
}

/// `a` mixed with `b`: 0 is all `a`, 1 is all `b`.
pub fn mix(a: Color32, b: Color32, t: f32) -> Color32 {
    let m = |x: u8, y: u8| (x as f32 * (1.0 - t) + y as f32 * t).round() as u8;
    Color32::from_rgb(m(a.r(), b.r()), m(a.g(), b.g()), m(a.b(), b.b()))
}

/// The world around the stage: the scene's background, dimmed.
pub fn world(scene_background: Color32) -> Color32 {
    match mode() {
        Mode::Night => mix(scene_background, rgb(0x07080A), 0.70),
        Mode::Day => mix(scene_background, rgb(0xFFFFFF), 0.45),
    }
}

/// The dots of the world's 40 px grid.
pub fn world_dots(scene_background: Color32) -> Color32 {
    match mode() {
        Mode::Night => mix(scene_background, rgb(0x07080A), 0.58),
        Mode::Day => mix(scene_background, rgb(0x2A3340), 0.22),
    }
}

/// Text on the world itself (the caption above the stage): light or dark, whichever reads on it.
pub fn on_world(world: Color32, strong: bool) -> Color32 {
    let lum = 0.2126 * world.r() as f32 + 0.7152 * world.g() as f32 + 0.0722 * world.b() as f32;
    match (lum < 140.0, strong) {
        (true, true) => rgb(0xF5F5F6),
        (true, false) => rgb(0xC9CBD1),
        (false, true) => rgb(0x101114),
        (false, false) => rgb(0x33363D),
    }
}

// ---- Fonts ----

pub const SEMIBOLD: &str = "semibold";
pub const MONO_MEDIUM: &str = "mono-medium";

/// Interface text.
pub fn body() -> FontId {
    FontId::new(12.5, FontFamily::Proportional)
}

/// Names, the selected row, values inside a sentence.
pub fn semibold(size: f32) -> FontId {
    FontId::new(size, FontFamily::Name(SEMIBOLD.into()))
}

/// Values.
pub fn mono(size: f32) -> FontId {
    FontId::new(size, FontFamily::Name(MONO_MEDIUM.into()))
}

/// Step numbers and ids.
pub fn mono_regular(size: f32) -> FontId {
    FontId::new(size, FontFamily::Monospace)
}

fn fonts() -> FontDefinitions {
    let mut defs = FontDefinitions::default();
    for (name, bytes) in [
        ("inter", include_bytes!("../assets/fonts/Inter-Regular.otf").as_slice()),
        ("inter-semibold", include_bytes!("../assets/fonts/Inter-SemiBold.otf").as_slice()),
        ("jetbrains-mono", include_bytes!("../assets/fonts/JetBrainsMono-Regular.ttf").as_slice()),
        ("jetbrains-mono-medium", include_bytes!("../assets/fonts/JetBrainsMono-Medium.ttf").as_slice()),
    ] {
        defs.font_data.insert(name.into(), Arc::new(FontData::from_static(bytes)));
    }
    // The fonts egui comes with stay as fallbacks, for glyphs Inter and JetBrains Mono do not have.
    let proportional = defs.families.get(&FontFamily::Proportional).cloned().unwrap_or_default();
    let monospace = defs.families.get(&FontFamily::Monospace).cloned().unwrap_or_default();
    let with = |first: &str, rest: &[String]| std::iter::once(first.to_string()).chain(rest.iter().cloned()).collect::<Vec<_>>();
    defs.families.insert(FontFamily::Proportional, with("inter", &proportional));
    defs.families.insert(FontFamily::Name(SEMIBOLD.into()), with("inter-semibold", &proportional));
    defs.families.insert(FontFamily::Monospace, with("jetbrains-mono", &monospace));
    defs.families.insert(FontFamily::Name(MONO_MEDIUM.into()), with("jetbrains-mono-medium", &monospace));
    defs
}

// ---- egui's own widgets ----

/// Sets the fonts (once) and the theme.
pub fn install(ctx: &egui::Context, mode: Mode) {
    ctx.set_fonts(fonts());
    apply(ctx, mode);
}

pub fn apply(ctx: &egui::Context, mode: Mode) {
    DAY.store(mode == Mode::Day, Ordering::Relaxed);
    let p = p();
    // Debug builds only: egui has no debug options in release builds.
    #[cfg(debug_assertions)]
    if std::env::var_os("STRAND_DEBUG_LAYOUT").is_some() {
        ctx.global_style_mut(|s| {
            s.debug.show_expand_width = true;
            s.debug.show_expand_height = false;
        });
    }
    ctx.set_theme(if mode == Mode::Day { egui::Theme::Light } else { egui::Theme::Dark });
    let mut v = if mode == Mode::Day { Visuals::light() } else { Visuals::dark() };
    v.panel_fill = p.glass_solid;
    v.window_fill = p.glass_solid;
    v.window_stroke = Stroke::new(1.0, p.glass_line);
    v.window_corner_radius = CornerRadius::same(R_PANEL);
    v.menu_corner_radius = CornerRadius::same(10);
    v.window_shadow = egui::Shadow { offset: [0, 18], blur: 60, spread: 0, color: p.shadow };
    v.popup_shadow = egui::Shadow { offset: [0, 10], blur: 30, spread: 0, color: p.shadow };
    v.extreme_bg_color = p.field;
    v.text_edit_bg_color = Some(p.field);
    v.faint_bg_color = p.raise1;
    v.hyperlink_color = p.lav;
    v.selection.bg_fill = p.lav.gamma_multiply(if mode == Mode::Day { 0.22 } else { 0.30 });
    v.selection.stroke = Stroke::new(1.0, p.lav);
    v.warn_fg_color = p.warn;
    v.error_fg_color = p.danger;
    v.override_text_color = None;
    v.weak_text_color = Some(p.text3);
    let radius = CornerRadius::same(R_ROW);
    let w = &mut v.widgets;
    for (state, fill, text) in [
        (&mut w.noninteractive, Color32::TRANSPARENT, p.text),
        (&mut w.inactive, p.raise1, p.text),
        (&mut w.hovered, p.raise2, p.text),
        (&mut w.active, p.raise2, p.text),
        (&mut w.open, p.raise2, p.text),
    ] {
        state.corner_radius = radius;
        state.bg_fill = fill;
        state.weak_bg_fill = fill;
        state.bg_stroke = Stroke::NONE;
        state.fg_stroke = Stroke::new(1.0, text);
        state.expansion = 0.0;
    }
    w.noninteractive.bg_stroke = Stroke::new(1.0, p.hair);
    ctx.set_visuals(v);
    ctx.all_styles_mut(|style| {
        style.spacing.item_spacing = egui::vec2(6.0, 4.0);
        style.spacing.button_padding = egui::vec2(8.0, 4.0);
        style.spacing.interact_size = egui::vec2(32.0, FIELD);
        style.spacing.menu_margin = egui::Margin::same(5);
        style.spacing.window_margin = egui::Margin::same(16);
        style.spacing.icon_width = 16.0;
        style.spacing.scroll = egui::style::ScrollStyle { bar_width: 6.0, floating_allocated_width: 0.0, ..egui::style::ScrollStyle::floating() };
        style.drag_value_text_style = TextStyle::Monospace;
        style.text_styles.insert(TextStyle::Body, body());
        style.text_styles.insert(TextStyle::Button, body());
        style.text_styles.insert(TextStyle::Small, FontId::new(11.5, FontFamily::Proportional));
        style.text_styles.insert(TextStyle::Heading, semibold(15.0));
        style.text_styles.insert(TextStyle::Monospace, mono(12.0));
    });
}

// ---- Colors of things ----

/// `#RRGGBB[AA]` as a color (white when it is not one).
pub fn color(hex: &str) -> Color32 {
    let [r, g, b, a] = strand_model::scene::rgba(hex);
    Color32::from_rgba_unmultiplied(r, g, b, a)
}

/// The same color without its alpha.
pub fn opaque(c: Color32) -> Color32 {
    Color32::from_rgb(c.r(), c.g(), c.b())
}

pub fn kind_color(kind: Kind) -> Color32 {
    let p = p();
    match kind {
        Kind::Trigger => p.trigger,
        Kind::Instruction => p.instruction,
        Kind::Condition => p.condition,
        Kind::Signal => p.signal,
    }
}

/// A module's name, color and icon, from the module registry.
#[derive(Debug, Clone, Deserialize)]
pub struct ModuleInfo {
    pub name: String,
    pub color: String,
    pub icon: String,
}

#[derive(Deserialize)]
struct Registry {
    modules: Vec<RegistryModule>,
}

#[derive(Deserialize)]
struct RegistryModule {
    id: String,
    name: String,
    #[serde(default)]
    color: String,
    #[serde(default)]
    icon: String,
}

fn registry() -> &'static HashMap<String, ModuleInfo> {
    static R: OnceLock<HashMap<String, ModuleInfo>> = OnceLock::new();
    R.get_or_init(|| {
        let mut map: HashMap<String, ModuleInfo> = serde_json::from_str::<Registry>(crate::assets::REGISTRY)
            .map(|r| r.modules.into_iter().map(|m| (m.id, ModuleInfo { name: m.name, color: m.color, icon: m.icon })).collect())
            .unwrap_or_default();
        for (id, name, color, icon) in [
            ("core", "Core", "#BFAEFF", "sparkles"),
            ("stage", "Stage", "#C9BBFF", "clapperboard"),
            ("tween", "Tween", "#56D8EA", "spline"),
            ("audio", "Audio", "#F58BC1", "volume-2"),
            ("input", "Input", "#FFA366", "gamepad-2"),
            ("save", "Save", "#4FD9C4", "save"),
            ("unity", "Unity", "#CBD5E1", "box"),
            ("godot", "Godot", "#478CBF", "box"),
            ("unreal", "Unreal", "#CBD5E1", "box"),
        ] {
            map.entry(id.into()).or_insert_with(|| ModuleInfo { name: name.into(), color: color.into(), icon: icon.into() });
        }
        map
    })
}

const PALETTE: [&str; 7] = ["#F472B6", "#22D3EE", "#FB923C", "#4ADE80", "#FACC15", "#818CF8", "#2DD4BF"];

pub fn module_info(id: &str) -> ModuleInfo {
    registry().get(id).cloned().unwrap_or_else(|| {
        let h = id.chars().fold(0i32, |h, c| h.wrapping_mul(31).wrapping_add(c as i32));
        let mut name = id.to_string();
        if let Some(f) = name.get_mut(0..1) {
            f.make_ascii_uppercase();
        }
        ModuleInfo { name, color: PALETTE[(h.unsigned_abs() as usize) % PALETTE.len()].into(), icon: "box".into() }
    })
}

/// A bright color made dark enough to read on the Day theme's white panels (unchanged at Night).
pub fn readable(c: Color32) -> Color32 {
    if mode() == Mode::Night {
        return c;
    }
    let lum = (0.2126 * c.r() as f32 + 0.7152 * c.g() as f32 + 0.0722 * c.b() as f32) / 255.0;
    let k = if lum > 0.22 { 0.22 / lum } else { 1.0 };
    Color32::from_rgb((c.r() as f32 * k) as u8, (c.g() as f32 * k) as u8, (c.b() as f32 * k) as u8)
}

/// A module's color: Strand Stage's own modules have one per theme, the others come from the registry.
pub fn module_color(module: &str) -> Color32 {
    let p = p();
    match module {
        "core" => p.control,
        "stage" => p.stage,
        "tween" => p.math,
        "audio" => p.audio,
        "input" => p.input,
        "save" => p.save,
        _ => readable(color(&module_info(module).color)),
    }
}

/// The color of a node: its module's, or for core nodes its category's.
pub fn node_color(d: Option<&NodeDesc>, id: &str) -> Color32 {
    let id = d.map_or(id, |d| d.id.as_str());
    let module = strand_model::catalog::module_of(id);
    if module == "core" {
        let p = p();
        return match strand_model::catalog::category_of(id) {
            "lifecycle" | "event" => p.lifecycle,
            "variables" => p.variables,
            "debug" => p.debug,
            "logic" | "compare" => p.logic,
            "math" | "text" | "args" | "time" => p.math,
            _ => p.control,
        };
    }
    module_color(module)
}
