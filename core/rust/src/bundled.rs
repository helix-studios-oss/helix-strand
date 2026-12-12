//! The node catalogs of the repository and the Basics demo scene, compiled in.

use crate::catalog::{Catalog, CatalogFile};
use crate::JsonObject;

/// Catalog files: (repository path, JSON text).
type Files = &'static [(&'static str, &'static str)];

include!(concat!(env!("OUT_DIR"), "/bundled.rs"));

/// One engine's catalog files, by repository path.
pub struct EngineFiles {
    pub id: &'static str,
    pub title: &'static str,
    pub note: &'static str,
    pub files: &'static [(&'static str, &'static str)],
}

/// The engines the editor edits Event documents for: stage, unity (with the modules), godot, unreal.
pub fn engines() -> impl Iterator<Item = EngineFiles> {
    ENGINES.iter().map(|&(id, title, note, files)| EngineFiles { id, title, note, files })
}

/// Every engine's catalog, in the order of [`engines`].
pub fn catalogs() -> Vec<Catalog> {
    engines()
        .map(|e| {
            let files = e.files.iter().map(|(path, text)| serde_json::from_str::<CatalogFile>(text).unwrap_or_else(|err| panic!("{path}: {err}")));
            let mut c = Catalog::new(e.id, e.title, files);
            c.note = e.note.into();
            c
        })
        .collect()
}

/// The catalog of one engine.
pub fn catalog(engine: &str) -> Option<Catalog> {
    catalogs().into_iter().find(|c| c.engine == engine)
}

/// The Basics demo scene (engines/stage/demo/basics.scene.json).
pub fn sample_scene() -> JsonObject {
    serde_json::from_str(SAMPLE_SCENE).expect("the sample scene")
}
