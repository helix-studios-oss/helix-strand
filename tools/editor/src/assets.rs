//! What the build embeds: Lucide icons (assets/icons, ISC license), the module registry and the app icon.

include!(concat!(env!("OUT_DIR"), "/assets.rs"));

/// The Strand mark, for the toolbar.
pub const MARK: &[u8] = include_bytes!("../assets/app/strand-mark.svg");
