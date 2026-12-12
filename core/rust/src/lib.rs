//! Strand's document model in Rust, for the Strand Editor: Event documents (`strand.event/0`), scene
//! files (`strand.scene/0`), node catalogs, the sentences cards show and validation with the same paths
//! and codes as the C# core. No UI.
//!
//! Documents stay plain JSON ([`Json`]) so that fields the editor does not know survive a round trip.

pub mod catalog;
pub mod edit;
pub mod history;
pub mod io;
pub mod scene;
pub mod summary;
pub mod validate;

#[cfg(feature = "bundled")]
pub mod bundled;

pub use catalog::{Catalog, Kind, NodeDesc, ParamDesc, ParamType};
pub use validate::{Problem, ProblemCode};

/// A JSON value. Objects keep their key order.
pub type Json = serde_json::Value;
/// A JSON object. Keeps its key order.
pub type JsonObject = serde_json::Map<String, Json>;

/// The object inside a value, if it is one.
pub fn as_object(v: Option<&Json>) -> Option<&JsonObject> {
    v.and_then(Json::as_object)
}

/// A JSON number, written as an integer when it is one (as JavaScript writes numbers).
pub fn number(n: f64) -> Json {
    if n.is_finite() && n.fract() == 0.0 && n.abs() < 9.0e15 {
        Json::from(n as i64)
    } else {
        serde_json::Number::from_f64(n).map(Json::Number).unwrap_or(Json::Null)
    }
}
