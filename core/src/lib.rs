//! AutoSwitch core: SI-1452 ↔ QWERTY mapping, detection, and typing session.

pub mod detect;
pub mod dictionary;
pub mod engine;
pub mod ffi;
pub mod layout;

pub use detect::{detect, convert_selection, DetectConfig, Detection, Trigger};
pub use engine::{Action, Engine};
pub use layout::{convert_text, Layout};
