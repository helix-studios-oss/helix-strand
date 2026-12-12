//! Lucide icons (https://lucide.dev), drawn white and tinted.

use crate::assets::ICONS;
use egui::{Color32, Image, ImageSource, Vec2};
use std::borrow::Cow;

fn bytes(name: &str) -> Option<&'static [u8]> {
    ICONS.binary_search_by(|(n, _)| n.cmp(&name)).ok().map(|i| ICONS[i].1)
}

/// The icon as an image of `size` points, tinted; "box" when there is no such icon.
pub fn icon(name: &str, size: f32, tint: Color32) -> Image<'static> {
    let (name, data) = match bytes(name) {
        Some(b) => (name, b),
        None => ("box", bytes("box").expect("the box icon")),
    };
    let source = ImageSource::Bytes { uri: Cow::Owned(format!("bytes://icons/{name}.svg")), bytes: egui::load::Bytes::Static(data) };
    Image::new(source).tint(tint).fit_to_exact_size(Vec2::splat(size))
}

/// The Strand mark.
pub fn mark(size: f32) -> Image<'static> {
    let source = ImageSource::Bytes { uri: Cow::Borrowed("bytes://strand-mark.svg"), bytes: egui::load::Bytes::Static(crate::assets::MARK) };
    Image::new(source).fit_to_exact_size(Vec2::splat(size))
}
