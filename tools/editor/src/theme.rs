//! Strand's look: the dark theme, and the colors of node kinds and modules (the same as the Unity and
//! Godot editors).

use egui::{Color32, CornerRadius, FontFamily, FontId, Stroke, TextStyle, Visuals};
use serde::Deserialize;
use std::collections::HashMap;
use std::sync::OnceLock;
use strand_model::{Kind, NodeDesc};

pub const BG: Color32 = Color32::from_rgb(0x18, 0x18, 0x1c);
pub const PANEL: Color32 = Color32::from_rgb(0x20, 0x20, 0x26);
pub const PANEL_2: Color32 = Color32::from_rgb(0x26, 0x26, 0x2d);
pub const CARD: Color32 = Color32::from_rgb(0x2e, 0x2e, 0x34);
pub const CARD_BODY: Color32 = Color32::from_rgb(0x28, 0x28, 0x2d);
pub const NESTED: Color32 = Color32::from_rgb(0x23, 0x23, 0x27);
pub const LINE: Color32 = Color32::from_rgb(0x3a, 0x3a, 0x44);
pub const TEXT: Color32 = Color32::from_rgb(0xe6, 0xe6, 0xec);
pub const MUTED: Color32 = Color32::from_rgb(0x9a, 0x9a, 0xa6);
pub const BRAND: Color32 = Color32::from_rgb(0x5b, 0x3f, 0xb0);
pub const BRAND_2: Color32 = Color32::from_rgb(0xa7, 0x8b, 0xfa);
pub const VALUE: Color32 = Color32::from_rgb(0xc4, 0xb5, 0xfd);
pub const SIGNAL: Color32 = Color32::from_rgb(0x7d, 0xd3, 0xfc);
pub const OBJECT: Color32 = Color32::from_rgb(0xfc, 0xd3, 0x4d);
pub const MISSING: Color32 = Color32::from_rgb(0xf8, 0x71, 0x71);
pub const WARN: Color32 = Color32::from_rgb(0xfb, 0x92, 0x3c);
pub const GOOD: Color32 = Color32::from_rgb(0x4a, 0xde, 0x80);
pub const INPUT: Color32 = Color32::from_rgb(0x17, 0x17, 0x1b);

pub fn apply(ctx: &egui::Context) {
    // Debug builds only: egui has no debug options in release builds.
    #[cfg(debug_assertions)]
    if std::env::var_os("STRAND_DEBUG_LAYOUT").is_some() {
        ctx.global_style_mut(|s| {
            s.debug.show_expand_width = true;
            s.debug.show_expand_height = false;
        });
    }
    let mut v = Visuals::dark();
    v.panel_fill = PANEL;
    v.window_fill = PANEL_2;
    v.extreme_bg_color = INPUT;
    v.faint_bg_color = PANEL_2;
    v.override_text_color = Some(TEXT);
    v.hyperlink_color = BRAND_2;
    v.selection.bg_fill = BRAND;
    v.selection.stroke = Stroke::new(1.0, BRAND_2);
    v.window_stroke = Stroke::new(1.0, LINE);
    v.warn_fg_color = WARN;
    v.error_fg_color = MISSING;
    let r = CornerRadius::same(5);
    v.window_corner_radius = CornerRadius::same(8);
    for w in [&mut v.widgets.noninteractive, &mut v.widgets.inactive, &mut v.widgets.hovered, &mut v.widgets.active, &mut v.widgets.open] {
        w.corner_radius = r;
    }
    v.widgets.noninteractive.bg_fill = PANEL;
    v.widgets.noninteractive.weak_bg_fill = PANEL;
    v.widgets.noninteractive.bg_stroke = Stroke::new(1.0, LINE);
    v.widgets.inactive.bg_fill = CARD;
    v.widgets.inactive.weak_bg_fill = CARD;
    v.widgets.inactive.bg_stroke = Stroke::new(1.0, LINE);
    v.widgets.hovered.bg_fill = Color32::from_rgb(0x3a, 0x3a, 0x44);
    v.widgets.hovered.weak_bg_fill = Color32::from_rgb(0x3a, 0x3a, 0x44);
    v.widgets.hovered.bg_stroke = Stroke::new(1.0, BRAND_2.gamma_multiply(0.6));
    v.widgets.active.bg_fill = BRAND;
    v.widgets.active.weak_bg_fill = BRAND;
    v.widgets.open.weak_bg_fill = CARD;
    ctx.set_visuals(v);
    ctx.all_styles_mut(|style| {
        style.spacing.item_spacing = egui::vec2(6.0, 5.0);
        style.spacing.button_padding = egui::vec2(7.0, 3.0);
        style.spacing.interact_size.y = 22.0;
        style.text_styles.insert(TextStyle::Body, FontId::new(13.5, FontFamily::Proportional));
        style.text_styles.insert(TextStyle::Button, FontId::new(13.5, FontFamily::Proportional));
        style.text_styles.insert(TextStyle::Small, FontId::new(11.5, FontFamily::Proportional));
        style.text_styles.insert(TextStyle::Heading, FontId::new(16.0, FontFamily::Proportional));
        style.text_styles.insert(TextStyle::Monospace, FontId::new(12.5, FontFamily::Monospace));
    });
}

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
    match kind {
        Kind::Trigger => color("#F5B040"),
        Kind::Instruction => color("#A78BFA"),
        Kind::Condition => color("#4ADE80"),
        Kind::Signal => color("#60A5FA"),
    }
}

/// A module's name, color and icon, from the module registry.
#[derive(Debug, Clone, Deserialize)]
#[allow(dead_code)] // name and icon: for the node picker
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
            ("core", "Core", "#A78BFA", "sparkles"),
            ("stage", "Stage", "#C4B5FD", "clapperboard"),
            ("unity", "Unity", "#CBD5E1", "box"),
            ("godot", "Godot", "#478CBF", "box"),
            ("unreal", "Unreal", "#CBD5E1", "box"),
        ] {
            map.insert(id.into(), ModuleInfo { name: name.into(), color: color.into(), icon: icon.into() });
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

/// The color of a node: its module's, or for core nodes its category's.
pub fn node_color(d: Option<&NodeDesc>, id: &str) -> Color32 {
    let id = d.map_or(id, |d| d.id.as_str());
    let module = strand_model::catalog::module_of(id);
    if module == "core" {
        let c = match strand_model::catalog::category_of(id) {
            "lifecycle" | "event" => "#F5B040",
            "variables" => "#60A5FA",
            "debug" => "#94A3B8",
            "logic" | "compare" => "#4ADE80",
            "math" | "text" | "args" | "time" => "#38BDF8",
            _ => "#A78BFA",
        };
        return color(c);
    }
    color(&module_info(module).color)
}
