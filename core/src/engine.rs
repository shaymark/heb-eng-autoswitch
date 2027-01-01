//! Typing session: buffer keys, auto-convert, manual convert, and undo.

use serde::Serialize;

use crate::detect::{convert_selection, DetectConfig, Trigger};
use crate::layout::{is_hard_boundary, is_token_char, Layout};

#[derive(Clone, Debug, Serialize, PartialEq)]
#[serde(tag = "type")]
pub enum Action {
    #[serde(rename = "none")]
    None,
    #[serde(rename = "replace")]
    Replace {
        delete: usize,
        insert: String,
        layout: String,
        original: String,
    },
    #[serde(rename = "undo")]
    Undo {
        delete: usize,
        insert: String,
        layout: String,
    },
}

impl Action {
    pub fn none() -> Self {
        Action::None
    }

    pub fn to_json(&self) -> String {
        serde_json::to_string(self).unwrap_or_else(|_| "{\"type\":\"none\"}".to_string())
    }
}

#[derive(Clone, Debug)]
struct LastFix {
    original: String,
    converted: String,
    layout_before: Layout,
    boundary: Option<char>,
}

#[derive(Clone, Debug)]
struct Committed {
    text: String,
    boundary: Option<char>,
}

pub struct Engine {
    enabled: bool,
    layout: Layout,
    config: DetectConfig,
    current: String,
    committed: Option<Committed>,
    last_fix: Option<LastFix>,
    undo_armed: bool,
    prev_converted: bool,
    /// Unconverted words typed since the last layout change, reset, or hard stop.
    run: Vec<String>,
}

impl Engine {
    pub fn new() -> Self {
        Self {
            enabled: true,
            layout: Layout::English,
            config: DetectConfig::default(),
            current: String::new(),
            committed: None,
            last_fix: None,
            undo_armed: false,
            prev_converted: false,
            run: Vec::new(),
        }
    }

    pub fn set_enabled(&mut self, enabled: bool) {
        self.enabled = enabled;
        if !enabled {
            self.reset();
        }
    }

    pub fn set_sensitivity(&mut self, sensitivity: u8) {
        self.config.sensitivity = sensitivity.clamp(1, 5);
    }

    pub fn set_layout(&mut self, layout: Layout) {
        // Keep the current buffer and undo arming: the platform calls this
        // after we ourselves switch the OS layout following a conversion.
        self.layout = layout;
    }

    pub fn layout(&self) -> Layout {
        self.layout
    }

    pub fn reset(&mut self) {
        self.current.clear();
        self.committed = None;
        self.last_fix = None;
        self.undo_armed = false;
        self.prev_converted = false;
        self.run.clear();
    }

    pub fn on_char(&mut self, ch: char) -> Action {
        if !self.enabled {
            return Action::None;
        }

        if self.undo_armed {
            self.undo_armed = false;
        }

        if is_hard_boundary(ch) {
            return self.on_boundary(ch);
        }

        if !is_token_char(ch, self.layout) {
            // Other punctuation ends the token without being part of it.
            let action = self.evaluate(Trigger::Boundary, Some(ch), false);
            self.current.clear();
            self.run.clear();
            return action;
        }

        self.current.push(ch);
        self.evaluate(Trigger::MidWord, None, false)
    }

    fn on_boundary(&mut self, ch: char) -> Action {
        if ch == ' ' && !self.current.is_empty() && !self.run.is_empty() {
            let mut words = self.run.clone();
            words.push(self.current.clone());
            if words.len() > 4 {
                words.remove(0);
            }
            if let Some(converted) = crate::detect::convert_run(
                &words,
                self.layout,
                &self.config,
                true,
            ) {
                self.current = words.join(" ");
                let action = self.apply_replace(converted, self.layout.other(), Some(ch), true);
                self.prev_converted = true;
                self.run.clear();
                return action;
            }
        }

        let action = self.evaluate(Trigger::Boundary, Some(ch), true);
        if !matches!(action, Action::None) {
            self.run.clear();
            return action;
        }
        if ch == ' ' && !self.current.is_empty() {
            self.run.push(self.current.clone());
            if self.run.len() > 4 {
                self.run.remove(0);
            }
            let chars: usize = self.run.iter().map(|w| w.chars().count()).sum::<usize>() + self.run.len().saturating_sub(1);
            if chars <= 48 {
                if let Some(converted) = crate::detect::convert_run(
                    &self.run,
                    self.layout,
                    &self.config,
                    self.other_language_context(),
                ) {
                    let original = self.run.join(" ");
                    self.current = original;
                    let action = self.apply_replace(converted, self.layout.other(), Some(ch), true);
                    self.prev_converted = true;
                    self.run.clear();
                    return action;
                }
            }
        } else {
            self.run.clear();
        }
        if !self.current.is_empty() {
            self.committed = Some(Committed {
                text: self.current.clone(),
                boundary: Some(ch),
            });
        }
        self.current.clear();
        Action::None
    }

    pub fn disarm_undo(&mut self) {
        self.undo_armed = false;
    }

    pub fn on_backspace(&mut self) -> Action {
        if !self.enabled {
            return Action::None;
        }
        if self.undo_armed {
            return self.undo();
        }
        self.current.pop();
        Action::None
    }

    pub fn convert_last(&mut self) -> Action {
        if !self.enabled {
            return Action::None;
        }
        if !self.current.is_empty() {
            return self.force_replace(&self.current.clone(), None);
        }
        if let Some(committed) = self.committed.clone() {
            return self.force_replace(&committed.text, committed.boundary);
        }
        Action::None
    }

    pub fn convert_selected(text: &str, layout: Layout) -> Action {
        if text.is_empty() {
            return Action::None;
        }
        let (converted, target) = convert_selection(text, layout);
        if converted == text {
            return Action::None;
        }
        Action::Replace {
            delete: text.chars().count(),
            insert: converted.clone(),
            layout: target.as_str().to_string(),
            original: text.to_string(),
        }
    }

    fn other_language_context(&self) -> bool {
        let Some(prev) = self.committed.as_ref() else {
            return false;
        };
        // A just-converted word, or a previous word whose letters belong to the
        // other language, lowers the short-word threshold.
        if self.prev_converted {
            return true;
        }
        match crate::layout::infer_layout(&prev.text) {
            Some(layout) => layout != self.layout,
            None => false,
        }
    }

    fn evaluate(&mut self, trigger: Trigger, boundary: Option<char>, consume_boundary: bool) -> Action {
        if self.current.is_empty() {
            return Action::None;
        }
        let detection = crate::detect::detect_with_context(
            &self.current,
            self.layout,
            trigger,
            &self.config,
            self.other_language_context(),
        );
        if !detection.should_switch {
            self.prev_converted = false;
            return Action::None;
        }
        self.prev_converted = true;
        self.apply_replace(detection.converted, detection.target, boundary, consume_boundary)
    }

    fn force_replace(&mut self, original: &str, boundary: Option<char>) -> Action {
        let converted = crate::layout::convert_text(original, self.layout, self.layout.other());
        if converted == original {
            return Action::None;
        }
        let target = self.layout.other();
        self.current = original.to_string();
        self.apply_replace(converted, target, boundary, boundary.is_some())
    }

    fn apply_replace(
        &mut self,
        converted: String,
        target: Layout,
        boundary: Option<char>,
        consume_boundary: bool,
    ) -> Action {
        let original = self.current.clone();
        let mut insert = converted.clone();
        let mut delete = original.chars().count();
        let used_boundary = if consume_boundary { boundary } else { None };
        if let Some(b) = used_boundary {
            insert.push(b);
            delete += 1;
        }

        self.last_fix = Some(LastFix {
            original: original.clone(),
            converted: converted.clone(),
            layout_before: self.layout,
            boundary: used_boundary,
        });
        self.undo_armed = true;
        self.layout = target;
        self.committed = Some(Committed {
            text: converted.clone(),
            boundary: used_boundary,
        });
        if consume_boundary {
            self.current.clear();
        } else {
            self.current = converted;
        }

        Action::Replace {
            delete,
            insert,
            layout: target.as_str().to_string(),
            original,
        }
    }

    fn undo(&mut self) -> Action {
        let Some(fix) = self.last_fix.take() else {
            self.undo_armed = false;
            return Action::None;
        };
        self.undo_armed = false;
        let mut insert = fix.original.clone();
        let mut delete = fix.converted.chars().count();
        if let Some(b) = fix.boundary {
            insert.push(b);
            delete += 1;
        }
        self.layout = fix.layout_before;
        self.current = if fix.boundary.is_some() {
            String::new()
        } else {
            fix.original.clone()
        };
        self.committed = Some(Committed {
            text: fix.original,
            boundary: fix.boundary,
        });
        Action::Undo {
            delete,
            insert,
            layout: fix.layout_before.as_str().to_string(),
        }
    }
}

impl Default for Engine {
    fn default() -> Self {
        Self::new()
    }
}
