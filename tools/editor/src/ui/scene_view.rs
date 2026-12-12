//! The world: it fills the window behind the floating panels and takes the scene's own color, dimmed.
//! The stage sits in the part no panel covers. Objects are drawn in the runtime's order (layers, children,
//! rotation, scale, fading), selected and dragged; drag the world to pan, wheel to zoom.

use super::widgets::{self, toggle, tool_small};
use crate::editor::Editor;
use crate::theme;
use egui::{Color32, Painter, Pos2, Rect, Sense, Shape, Stroke, Ui, Vec2};
use strand_model::scene::{
    apply, draw_order, flatten, invert, round, scene_background, scene_size, update_object, vec2_json, Flat, Matrix, Vec2 as V2, IDENTITY,
};
use strand_model::JsonObject;

/// Room kept around the stage when it is fitted: its caption above, some air on the sides.
const MARGIN: f32 = 36.0;

struct Drag {
    pan: bool,
    at: Vec<usize>,
    before: JsonObject,
    start: V2,
    start_position: V2,
    parent_inverse: Matrix,
    moved: bool,
    latest: Option<JsonObject>,
}

pub struct SceneViewState {
    pub zoom: f32,
    pub pan: V2,
    pub grid: bool,
    pub show_hidden: bool,
    drag: Option<Drag>,
    cursor: Option<V2>,
    /// Screen points per scene pixel, as last drawn.
    scale: f32,
}

impl Default for SceneViewState {
    fn default() -> Self {
        SceneViewState { zoom: 1.0, pan: [0.0, 0.0], grid: true, show_hidden: true, drag: None, cursor: None, scale: 1.0 }
    }
}

impl SceneViewState {
    pub fn zoom_in(&mut self) {
        self.zoom = (self.zoom * 1.25).min(12.0);
    }
    pub fn zoom_out(&mut self) {
        self.zoom = (self.zoom / 1.25).max(0.2);
    }
    pub fn fit(&mut self) {
        self.zoom = 1.0;
        self.pan = [0.0, 0.0];
    }
}

/// Scene coordinates ↔ screen coordinates for one frame.
struct View {
    center: Pos2,
    /// The scene point at the center of the canvas.
    focus: V2,
    scale: f32,
}

impl View {
    fn to_screen(&self, p: V2) -> Pos2 {
        self.center + Vec2::new((p[0] - self.focus[0]) as f32, (p[1] - self.focus[1]) as f32) * self.scale
    }
    fn to_scene(&self, p: Pos2) -> V2 {
        let d = (p - self.center) / self.scale;
        [self.focus[0] + d.x as f64, self.focus[1] + d.y as f64]
    }
}

fn corners(f: &Flat) -> [V2; 4] {
    let [w, h] = f.view.size;
    [apply(f.matrix, -w / 2.0, -h / 2.0), apply(f.matrix, w / 2.0, -h / 2.0), apply(f.matrix, w / 2.0, h / 2.0), apply(f.matrix, -w / 2.0, h / 2.0)]
}

fn ellipse(f: &Flat) -> Vec<V2> {
    let [w, h] = f.view.size;
    (0..40)
        .map(|i| {
            let a = i as f64 / 40.0 * std::f64::consts::TAU;
            apply(f.matrix, a.cos() * w / 2.0, a.sin() * h / 2.0)
        })
        .collect()
}

/// Whether a scene point is on the object (inside its box, or its ellipse).
fn hits(f: &Flat, p: V2) -> bool {
    let Some(inv) = invert(f.matrix) else { return false };
    let [x, y] = apply(inv, p[0], p[1]);
    let [w, h] = f.view.size;
    let (hw, hh) = (w.abs() / 2.0, h.abs() / 2.0);
    if hw == 0.0 || hh == 0.0 {
        return false;
    }
    if f.view.shape == "ellipse" {
        (x / hw).powi(2) + (y / hh).powi(2) <= 1.0
    } else {
        x.abs() <= hw && y.abs() <= hh
    }
}

fn shown(f: &Flat) -> bool {
    f.active_in_hierarchy && f.visible_in_hierarchy
}

/// The scene's tools, in their pill: grid, hidden objects, zoom and where the pointer is.
pub fn tools(ui: &mut Ui, state: &mut SceneViewState) {
    let p = theme::p();
    ui.spacing_mut().item_spacing.x = 1.0;
    if toggle(ui, "grid-3x3", "Grid (40 px)", state.grid).clicked() {
        state.grid = !state.grid;
    }
    if toggle(ui, if state.show_hidden { "eye" } else { "eye-off" }, "Show inactive and hidden objects (faded)", state.show_hidden).clicked() {
        state.show_hidden = !state.show_hidden;
    }
    widgets::vsep(ui, 14.0);
    if tool_small(ui, "zoom-out", "Zoom out", true).clicked() {
        state.zoom_out();
    }
    let (rect, _) = ui.allocate_exact_size(Vec2::new(40.0, 26.0), Sense::hover());
    ui.painter().text(rect.center(), egui::Align2::CENTER_CENTER, format!("{:.0}%", state.scale * 100.0), theme::mono(11.5), p.text);
    if tool_small(ui, "zoom-in", "Zoom in", true).clicked() {
        state.zoom_in();
    }
    if tool_small(ui, "maximize", "Fit the scene", true).clicked() {
        state.fit();
    }
    if let Some(c) = state.cursor {
        widgets::vsep(ui, 14.0);
        for (letter, color, value) in [("X", p.axis_x, c[0]), ("Y", p.axis_y, c[1])] {
            let (rect, _) = ui.allocate_exact_size(Vec2::new(46.0, 26.0), Sense::hover());
            ui.painter().text(rect.left_center() + Vec2::new(5.0, 0.0), egui::Align2::LEFT_CENTER, letter, theme::semibold(11.0), color);
            ui.painter().text(rect.left_center() + Vec2::new(17.0, 0.0), egui::Align2::LEFT_CENTER, format!("{value:.0}"), theme::mono(11.5), p.text2);
        }
    }
}

/// Dots every 40 scene pixels over `area`, lined up with the stage.
fn dots(painter: &Painter, view: &View, area: Rect, color: Color32) {
    let mut step = 40.0 * view.scale;
    while step < 14.0 {
        step *= 2.0;
    }
    let origin = view.to_screen([0.0, 0.0]);
    let first = |from: f32, o: f32| o + ((from - o) / step).ceil() * step;
    let mut y = first(area.top(), origin.y);
    while y <= area.bottom() {
        let mut x = first(area.left(), origin.x);
        while x <= area.right() {
            painter.circle_filled(Pos2::new(x, y), 1.1, color);
            x += step;
        }
        y += step;
    }
}

/// Draws the world over all of `ui`; the stage is fitted in `free`, the part no panel covers.
pub fn show(ui: &mut Ui, ed: &mut Editor, state: &mut SceneViewState, free: Rect) {
    let Some(scene) = ed.scene().cloned() else { return };
    let p = theme::p();
    let [w, h] = scene_size(&scene);

    let (rect, resp) = ui.allocate_exact_size(ui.available_size(), Sense::click_and_drag());
    let free = if free.width() > 80.0 && free.height() > 80.0 { free } else { rect };
    let fit = ((free.width() - MARGIN * 2.0) / w as f32).min((free.height() - MARGIN * 2.0) / h as f32).max(0.01);
    let view = View { center: free.center() + Vec2::new(0.0, 8.0), focus: [w / 2.0 + state.pan[0], h / 2.0 + state.pan[1]], scale: fit * state.zoom };
    state.scale = view.scale;
    let painter = ui.painter_at(rect);
    let background = theme::opaque(theme::color(&scene_background(&scene)));
    let world = theme::world(background);
    painter.rect_filled(rect, 0.0, world);

    let flat = flatten(&scene);
    let order = draw_order(&flat);
    let selected = ed.selection();

    // The world's dots, the stage with its shadow, objects, the frame, the caption and the selection.
    let scene_rect = Rect::from_two_pos(view.to_screen([0.0, 0.0]), view.to_screen([w, h]));
    if state.grid {
        dots(&painter, &view, rect, theme::world_dots(background));
    }
    painter.add(egui::Shadow { offset: [0, 20], blur: 60, spread: 0, color: Color32::from_black_alpha(90) }.as_shape(scene_rect, 0.0));
    painter.rect_filled(scene_rect, 0.0, background);
    if state.grid {
        let dark = theme::on_world(background, true).r() < 128;
        let tint = theme::mix(background, if dark { Color32::BLACK } else { Color32::WHITE }, 0.16);
        dots(&painter.with_clip_rect(scene_rect.intersect(rect)), &view, scene_rect.shrink(1.0), tint);
    }
    for f in &order {
        let is_shown = shown(f);
        if !is_shown && !state.show_hidden {
            continue;
        }
        draw_object(ui, &painter, &view, f, !is_shown);
    }
    painter.rect_stroke(scene_rect, 0.0, Stroke::new(1.0, p.frame), egui::StrokeKind::Outside);
    let name = scene.get("name").and_then(|n| n.as_str()).unwrap_or("Scene");
    let caption = painter.layout_job(widgets::micro_job(name, theme::on_world(world, true)));
    let at = Pos2::new(scene_rect.left(), scene_rect.top() - 12.0 - caption.size().y);
    let next = at.x + caption.size().x + 9.0;
    painter.galley(at, caption, Color32::PLACEHOLDER);
    let size = painter.layout_job(widgets::micro_job(&format!("{w:.0} × {h:.0}"), theme::on_world(world, false)));
    painter.galley(Pos2::new(next, at.y), size, Color32::PLACEHOLDER);
    if let Some(f) = selected.as_ref().and_then(|s| flat.iter().find(|f| f.at == *s)) {
        let pts: Vec<Pos2> = corners(f).iter().map(|c| view.to_screen(*c)).collect();
        // White with dark rings: it reads on any scene color.
        painter.add(Shape::closed_line(pts.clone(), Stroke::new(4.0, Color32::from_black_alpha(150))));
        painter.add(Shape::closed_line(pts.clone(), Stroke::new(2.0, Color32::WHITE)));
        let bounds = Rect::from_points(&pts);
        let label = if f.view.name.is_empty() { "(no name)".to_string() } else { f.view.name.clone() };
        let text = painter.layout_no_wrap(label, theme::semibold(11.0), p.on_tag);
        let tag = Rect::from_min_size(Pos2::new(bounds.left() - 2.0, bounds.top() - 27.0), Vec2::new(text.size().x + 12.0, 19.0));
        painter.rect_filled(tag.expand(1.0), 6.0, Color32::from_black_alpha(90));
        painter.rect_filled(tag, 5.0, p.tag);
        painter.galley(tag.center() - text.size() / 2.0, text, p.on_tag);
    }

    // Pointer.
    let pointer = resp.hover_pos();
    state.cursor = pointer.map(|p| view.to_scene(p));
    let hit_at = |p: V2| -> Option<Vec<usize>> { order.iter().rev().filter(|f| shown(f) || state.show_hidden).find(|f| hits(f, p)).map(|f| f.at.clone()) };

    if resp.hovered() {
        let scroll = ui.input(|i| i.smooth_scroll_delta.y + (i.zoom_delta() - 1.0) * 200.0);
        if scroll != 0.0 {
            if let Some(p) = pointer {
                let factor = (scroll / 200.0).exp();
                let nz = (state.zoom * factor).clamp(0.2, 12.0);
                // Keep the point under the cursor where it is.
                let pt = view.to_scene(p);
                let k = (state.zoom / nz) as f64;
                let ncx = pt[0] - (pt[0] - view.focus[0]) * k;
                let ncy = pt[1] - (pt[1] - view.focus[1]) * k;
                state.zoom = nz;
                state.pan = [ncx - w / 2.0, ncy - h / 2.0];
            }
        }
    }

    if resp.drag_started() {
        // Where the button went down, not where the pointer is once the drag is noticed: small objects
        // would be missed.
        if let Some(p) = ui.input(|i| i.pointer.press_origin()).or(resp.interact_pointer_pos()) {
            let sp = view.to_scene(p);
            let primary = ui.input(|i| i.pointer.primary_down());
            let hit = if primary { hit_at(sp) } else { None };
            state.drag = Some(match hit {
                Some(at) => {
                    let f = flat.iter().find(|f| f.at == at).unwrap();
                    let parent = flat.iter().find(|p| p.at[..] == at[..at.len() - 1]);
                    ed.selected = Some(at.clone());
                    Drag {
                        pan: false,
                        at,
                        before: scene.clone(),
                        start: sp,
                        start_position: f.view.position,
                        parent_inverse: parent.and_then(|p| invert(p.matrix)).unwrap_or(IDENTITY),
                        moved: false,
                        latest: None,
                    }
                }
                None => Drag {
                    pan: true,
                    at: vec![],
                    before: scene.clone(),
                    start: sp,
                    start_position: [0.0, 0.0],
                    parent_inverse: IDENTITY,
                    moved: false,
                    latest: None,
                },
            });
        }
    }
    if resp.dragged() {
        if let (Some(d), Some(p)) = (state.drag.as_mut(), resp.interact_pointer_pos()) {
            d.moved = true;
            if d.pan {
                let delta = resp.drag_delta() / view.scale;
                state.pan = [state.pan[0] - delta.x as f64, state.pan[1] - delta.y as f64];
            } else {
                let pt = view.to_scene(p);
                let (dx, dy) = (pt[0] - d.start[0], pt[1] - d.start[1]);
                let m = d.parent_inverse;
                let (lx, ly) = (m[0] * dx + m[2] * dy, m[1] * dx + m[3] * dy);
                let (mut nx, mut ny) = (d.start_position[0] + lx, d.start_position[1] + ly);
                if ui.input(|i| i.modifiers.shift) {
                    nx = (nx / 10.0).round() * 10.0;
                    ny = (ny / 10.0).round() * 10.0;
                } else {
                    nx = nx.round();
                    ny = ny.round();
                }
                let next = update_object(&d.before, &d.at, |o| {
                    o.insert("position".into(), vec2_json([round(nx), round(ny)]));
                });
                d.latest = Some(next.clone());
                ed.preview(next);
            }
        }
    }
    if resp.drag_stopped() {
        if let Some(d) = state.drag.take() {
            if !d.pan {
                if let Some(latest) = d.latest {
                    ed.commit_from(d.before, latest);
                }
            } else if !d.moved {
                ed.selected = None;
            }
        }
    }
    if resp.clicked() {
        ed.selected = pointer.and_then(|p| hit_at(view.to_scene(p)));
    }
}

fn draw_object(ui: &Ui, painter: &Painter, view: &View, f: &Flat, ghost: bool) {
    let v = &f.view;
    let base = theme::color(&v.color);
    let alpha = if ghost { 0.25 * f.alpha.max(0.4) } else { f.alpha } as f32;
    let fill = Color32::from_rgb(base.r(), base.g(), base.b()).gamma_multiply(alpha);
    let box_pts: Vec<Pos2> = corners(f).iter().map(|p| view.to_screen(*p)).collect();
    match v.shape.as_str() {
        "rect" => {
            painter.add(Shape::convex_polygon(box_pts.clone(), fill, Stroke::NONE));
        }
        "ellipse" => {
            let pts: Vec<Pos2> = ellipse(f).iter().map(|p| view.to_screen(*p)).collect();
            painter.add(Shape::convex_polygon(pts, fill, Stroke::NONE));
        }
        "sprite" => {
            painter.add(Shape::convex_polygon(box_pts.clone(), fill.gamma_multiply(0.25), Stroke::NONE));
            let mut closed = box_pts.clone();
            closed.push(box_pts[0]);
            painter.add(Shape::dashed_line(&closed, Stroke::new(1.0, fill), 6.0, 4.0));
            let label = v.sprite.clone().unwrap_or_else(|| "(sprite)".into());
            let size = ((v.size[1] / 6.0).clamp(10.0, 16.0) as f32 * view.scale).max(6.0);
            painter.text(
                view.to_screen(apply(f.matrix, 0.0, 0.0)),
                egui::Align2::CENTER_CENTER,
                label,
                egui::FontId::proportional(size),
                Color32::WHITE.gamma_multiply(alpha),
            );
        }
        _ => {}
    }
    if ghost {
        let mut closed = box_pts.clone();
        closed.push(box_pts[0]);
        painter.add(Shape::dashed_line(&closed, Stroke::new(1.0, Color32::WHITE.gamma_multiply(0.6)), 4.0, 4.0));
    }
    if !v.text.is_empty() {
        let tc = theme::color(&v.text_color);
        let text_alpha = alpha * tc.a() as f32 / 255.0;
        let color = Color32::from_rgb(tc.r(), tc.g(), tc.b()).gamma_multiply(text_alpha);
        let m = f.matrix;
        let world_scale = ((m[0] * m[3] - m[1] * m[2]).abs().sqrt()) as f32;
        let size = (v.text_size as f32 * view.scale * world_scale).max(1.0);
        let width = (v.size[0].max(40.0) as f32) * view.scale * world_scale;
        let galley = ui.fonts_mut(|fonts| {
            let mut job = egui::text::LayoutJob::simple(v.text.clone(), egui::FontId::proportional(size), color, width);
            job.halign = egui::Align::Center;
            fonts.layout_job(job)
        });
        let center = view.to_screen(apply(m, 0.0, 0.0));
        let pos = Pos2::new(center.x, center.y - galley.size().y / 2.0);
        painter.galley(pos, galley, color);
    }
}
