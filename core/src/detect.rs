//! Decide whether a typed token was produced on the wrong keyboard layout.

use crate::dictionary::dictionary;
use crate::layout::{
    convert_text, hebrew_letter_count, latin_letter_count, Layout,
};

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Trigger {
    MidWord,
    Boundary,
    Manual,
}

#[derive(Clone, Debug)]
pub struct Detection {
    pub should_switch: bool,
    pub converted: String,
    pub target: Layout,
    pub current_score: f64,
    pub converted_score: f64,
    pub reason: &'static str,
}

#[derive(Clone, Debug)]
pub struct DetectConfig {
    /// 1 = conservative … 5 = aggressive. Default 3.
    pub sensitivity: u8,
}

impl Default for DetectConfig {
    fn default() -> Self {
        Self { sensitivity: 3 }
    }
}

impl DetectConfig {
    pub fn midword_min_len(&self) -> usize {
        match self.sensitivity.clamp(1, 5) {
            1 => 6,
            2 => 5,
            3 => 4,
            4 => 4,
            _ => 3,
        }
    }

    pub fn boundary_min_len(&self) -> usize {
        match self.sensitivity.clamp(1, 5) {
            1 => 4,
            2 => 3,
            _ => 3,
        }
    }

    fn margin(&self) -> f64 {
        match self.sensitivity.clamp(1, 5) {
            1 => 0.38,
            2 => 0.30,
            3 => 0.22,
            4 => 0.16,
            _ => 0.12,
        }
    }
}

pub fn should_ignore(token: &str) -> Option<&'static str> {
    if token.is_empty() {
        return Some("empty");
    }
    if token.chars().any(|c| c.is_ascii_digit()) {
        return Some("number");
    }
    if token.contains('@') {
        return Some("email");
    }
    let lower = token.to_ascii_lowercase();
    if lower.starts_with("http")
        || lower.starts_with("www.")
        || lower.contains("://")
        || lower.contains(".com")
        || lower.contains(".org")
        || lower.contains(".net")
        || lower.contains(".il")
    {
        return Some("url");
    }
    if token.contains('_') || token.contains('\\') {
        return Some("code");
    }
    if looks_like_code(token) {
        return Some("code");
    }
    if token.chars().filter(|c| *c == '.').count() >= 2 {
        return Some("url");
    }
    None
}

fn looks_like_code(token: &str) -> bool {
    let chars: Vec<char> = token.chars().collect();
    if chars.len() >= 2 && chars.iter().all(|c| c.is_ascii_uppercase() || !c.is_ascii_alphabetic())
        && chars.iter().any(|c| c.is_ascii_uppercase())
        && latin_letter_count(token) == chars.iter().filter(|c| c.is_ascii_alphabetic()).count()
        && hebrew_letter_count(token) == 0
    {
        // ALL-CAPS Latin acronyms such as NASA, HTTP.
        if chars.iter().filter(|c| c.is_ascii_uppercase()).count() >= 2
            && chars.iter().all(|c| !c.is_ascii_lowercase())
        {
            return true;
        }
    }
    // camelCase / PascalCase identifiers
    let mut saw_lower = false;
    let mut inner_upper = false;
    for (i, c) in chars.iter().enumerate() {
        if c.is_ascii_lowercase() {
            saw_lower = true;
        }
        if i > 0 && c.is_ascii_uppercase() && saw_lower {
            inner_upper = true;
        }
    }
    inner_upper
}

fn strip_token(token: &str) -> &str {
    // Do not strip apostrophe or brackets: on SI-1452 those keys produce
    // letters or mapped punctuation (w → ', [ / ] swapped).
    token.trim_matches(|c: char| matches!(c, '"' | '(' | ')' | '{' | '}' | '“' | '”'))
}

fn pure_script(token: &str, layout: Layout) -> bool {
    token.chars().all(|c| match layout {
        Layout::English => c.is_ascii_alphabetic(),
        Layout::Hebrew => crate::layout::is_hebrew_letter(c),
    })
}

fn letter_len(token: &str) -> usize {
    token
        .chars()
        .filter(|c| {
            crate::layout::is_token_char(*c, Layout::English)
                || crate::layout::is_token_char(*c, Layout::Hebrew)
        })
        .count()
}

/// Common short words. Short-token conversion uses these lists rather than the
/// full frequency files, which also contain rare tokens such as "fi" and "kt".
const SHORT_EN: &[&str] = &[
    "is", "ok", "hi", "the", "and", "you", "yes", "no", "to", "in", "it", "of", "on", "at",
    "be", "do", "go", "me", "my", "we", "up", "so", "as", "if", "or", "an", "by", "he", "am",
    "us", "oh", "ah",
];

const SHORT_HE: &[&str] = &[
    "טוב", "מה", "כן", "לא", "את", "של", "עם", "זה", "הוא", "היא", "אני", "אתה", "או", "גם",
    "רק", "כל", "יש", "אין", "על", "אל", "מי", "לך", "לי", "כי", "אם", "עד", "פה", "שם",
];

fn curated_english(word: &str) -> bool {
    let lower = word.to_ascii_lowercase();
    SHORT_EN.iter().any(|w| *w == lower)
}

fn curated_hebrew(word: &str) -> bool {
    SHORT_HE.iter().any(|w| *w == word)
}

fn short_known(word: &str, layout: Layout, context: bool) -> bool {
    match layout {
        Layout::English => {
            if curated_english(word) {
                return true;
            }
            // With sentence context, a very common English word also counts.
            context && dictionary().english_rank(&word.to_ascii_lowercase()).is_some_and(|r| r <= 400)
        }
        Layout::Hebrew => {
            if curated_hebrew(word) {
                return true;
            }
            context && dictionary().hebrew_rank(word).is_some_and(|r| r <= 400)
        }
    }
}

pub fn detect(token: &str, current: Layout, trigger: Trigger, config: &DetectConfig) -> Detection {
    detect_with_context(token, current, trigger, config, false)
}

pub fn detect_with_context(
    token: &str,
    current: Layout,
    trigger: Trigger,
    config: &DetectConfig,
    other_language_context: bool,
) -> Detection {
    let converted = convert_text(token, current, current.other());
    let target = current.other();
    let fail = |reason: &'static str, current_score: f64, converted_score: f64| Detection {
        should_switch: false,
        converted: converted.clone(),
        target,
        current_score,
        converted_score,
        reason,
    };

    if trigger != Trigger::Manual {
        if let Some(reason) = should_ignore(token) {
            return fail(reason, 0.0, 0.0);
        }
    }

    let core = strip_token(token);
    if core.is_empty() {
        return fail("empty", 0.0, 0.0);
    }

    let len = letter_len(core);
    // Short words are decided only at a boundary, and only from the curated
    // lists. Mid-word conversion stays off so "is" / "ok" / "hi" are left alone
    // while the user is still typing.
    if trigger == Trigger::Boundary && (2..=3).contains(&len) {
        let converted_core = convert_text(core, current, target);
        let current_short = short_known(core, current, other_language_context);
        let converted_short = short_known(&converted_core, target, other_language_context);
        if current_short {
            return fail("short-current-word", 1.0, 0.0);
        }
        if converted_short {
            return Detection {
                should_switch: true,
                converted,
                target,
                current_score: 0.0,
                converted_score: 1.0,
                reason: if other_language_context { "short-context" } else { "short-word" },
            };
        }
        // Two-letter tokens stay put unless the curated lists decide them.
        // Three-letter tokens that are not on those lists still go through the
        // normal dictionary check, so a word such as היי can still convert.
        if len < 3 {
            return fail("short-unknown", 0.0, 0.0);
        }
    }

    let min_len = match trigger {
        Trigger::Manual => 1,
        Trigger::Boundary => config.boundary_min_len(),
        Trigger::MidWord => config.midword_min_len(),
    };
    if trigger != Trigger::Manual && len < min_len {
        return fail("too-short", 0.0, 0.0);
    }

    let dict = dictionary();
    let (current_score, converted_score, current_known, converted_known) = match current {
        Layout::English => {
            let latin = core.to_ascii_lowercase();
            (
                dict.score_english(&latin),
                dict.score_hebrew(&converted),
                dict.is_english_word(&latin) || dict.is_english_word(core),
                dict.is_hebrew_word(&convert_text(core, current, target)),
            )
        }
        Layout::Hebrew => {
            let converted_latin = convert_text(core, current, target);
            (
                dict.score_hebrew(core),
                dict.score_english(&converted_latin),
                dict.is_hebrew_word(core),
                dict.is_english_word(&converted_latin),
            )
        }
    };
    // A letter key that produced punctuation (w -> ' on Hebrew, comma -> ת on
    // English) is part of the word, but the token is not a word in the current
    // language. Scoring only the Hebrew letters would treat ים' as ים.
    let (current_score, current_known) = if pure_script(core, current) {
        (current_score, current_known)
    } else {
        (0.0, false)
    };

    if trigger == Trigger::Manual {
        // Manual conversion always flips, unless the token is empty.
        return Detection {
            should_switch: true,
            converted,
            target,
            current_score,
            converted_score,
            reason: "manual",
        };
    }

    // Never override a token that is already a real word in the active language.
    if current_known && current_score >= 0.5 {
        return fail("current-is-word", current_score, converted_score);
    }

    // Both look like real words: leave the user's current layout alone.
    if current_known && converted_known {
        return fail("ambiguous", current_score, converted_score);
    }

    if converted_known && !current_known {
        // Converted side is a dictionary word and current is not.
        if converted_score >= current_score + 0.08 {
            return Detection {
                should_switch: true,
                converted,
                target,
                current_score,
                converted_score,
                reason: "dictionary",
            };
        }
    }

    let margin = config.margin();
    if converted_score >= 0.55 && converted_score >= current_score + margin && current_score < 0.5 {
        return Detection {
            should_switch: true,
            converted,
            target,
            current_score,
            converted_score,
            reason: "ngram",
        };
    }

    fail("no-match", current_score, converted_score)
}

/// Score a short run of unconverted words. Returns the converted phrase when
/// the run as a whole is gibberish now and real text in the other layout.
pub fn convert_run(
    words: &[String],
    current: Layout,
    config: &DetectConfig,
    context: bool,
) -> Option<String> {
    if words.len() < 2 || words.len() > 4 {
        return None;
    }
    let mut current_sum = 0.0;
    let mut converted_sum = 0.0;
    let mut converted_words = Vec::new();
    for word in words {
        let detection = detect_with_context(word, current, Trigger::Boundary, config, context);
        // A word that is already real text in the active layout means this run
        // is not a wrong-layout phrase. Converting it would undo a correction,
        // for example turning "hello" back into יקךךם.
        if detection.reason == "current-is-word" && pure_script(word, current) {
            return None;
        }
        current_sum += detection.current_score;
        converted_sum += detection.converted_score;
        converted_words.push(convert_text(word, current, current.other()));
    }
    let n = words.len() as f64;
    if converted_sum / n >= 0.52 && current_sum / n < 0.48 && converted_sum >= current_sum + 0.35 * n {
        Some(converted_words.join(" "))
    } else {
        None
    }
}

/// Pick the conversion direction for a selection when layout is unknown.
pub fn convert_selection(text: &str, current: Layout) -> (String, Layout) {
    let inferred = crate::layout::infer_layout(text).unwrap_or(current);
    let converted = convert_text(text, inferred, inferred.other());
    (converted, inferred.other())
}

#[cfg(test)]
mod tests {
    use super::*;

    fn cfg() -> DetectConfig {
        DetectConfig { sensitivity: 3 }
    }

    #[test]
    fn detects_shalom_typed_on_english() {
        let d = detect("akuo", Layout::English, Trigger::MidWord, &cfg());
        assert!(d.should_switch, "{d:?}");
        assert_eq!(d.converted, "שלום");
    }

    #[test]
    fn detects_hello_typed_on_hebrew() {
        let d = detect("יקךךם", Layout::Hebrew, Trigger::MidWord, &cfg());
        assert!(d.should_switch, "{d:?}");
        assert_eq!(d.converted, "hello");
    }

    #[test]
    fn does_not_switch_real_english() {
        let d = detect("hello", Layout::English, Trigger::Boundary, &cfg());
        assert!(!d.should_switch, "{d:?}");
    }

    #[test]
    fn does_not_switch_real_hebrew() {
        let d = detect("שלום", Layout::Hebrew, Trigger::Boundary, &cfg());
        assert!(!d.should_switch, "{d:?}");
    }

    #[test]
    fn ignores_urls_emails_numbers_code() {
        assert!(!detect("https://example.com", Layout::English, Trigger::Boundary, &cfg()).should_switch);
        assert!(!detect("user@mail.com", Layout::English, Trigger::Boundary, &cfg()).should_switch);
        assert!(!detect("abc123", Layout::English, Trigger::Boundary, &cfg()).should_switch);
        assert!(!detect("foo_bar", Layout::English, Trigger::Boundary, &cfg()).should_switch);
        assert!(!detect("camelCase", Layout::English, Trigger::Boundary, &cfg()).should_switch);
        assert!(!detect("NASA", Layout::English, Trigger::Boundary, &cfg()).should_switch);
    }

    #[test]
    fn short_ambiguous_words_do_not_switch() {
        // "to" is a real English word; even though it maps to אם, keep English.
        let d = detect("to", Layout::English, Trigger::Boundary, &cfg());
        assert!(!d.should_switch, "{d:?}");
        let d = detect("אם", Layout::Hebrew, Trigger::Boundary, &cfg());
        assert!(!d.should_switch, "{d:?}");
    }

    #[test]
    fn short_wrong_layout_words_convert_at_boundary() {
        for (typed, expect) in [("yuc", "טוב"), ("nv", "מה"), ("fi", "כן"), ("kt", "לא")] {
            let d = detect(typed, Layout::English, Trigger::Boundary, &cfg());
            assert!(d.should_switch, "{typed}: {d:?}");
            assert_eq!(d.converted, expect);
        }
    }

    #[test]
    fn short_real_english_words_stay() {
        for word in ["is", "ok", "hi"] {
            let d = detect(word, Layout::English, Trigger::Boundary, &cfg());
            assert!(!d.should_switch, "{word}: {d:?}");
            let mid = detect(word, Layout::English, Trigger::MidWord, &cfg());
            assert!(!mid.should_switch, "{word} mid: {mid:?}");
        }
    }

    #[test]
    fn short_words_do_not_convert_mid_word() {
        let d = detect("yuc", Layout::English, Trigger::MidWord, &cfg());
        assert!(!d.should_switch, "{d:?}");
    }

    #[test]
    fn context_lowers_the_short_word_threshold() {
        // "vhh" -> היי is a real 3-letter conversion that is not on the curated
        // list. Context lets a frequent dictionary word through as well.
        let plain = detect("vhh", Layout::English, Trigger::Boundary, &cfg());
        let with_context = detect_with_context("vhh", Layout::English, Trigger::Boundary, &cfg(), true);
        assert!(plain.should_switch || with_context.should_switch, "{plain:?} {with_context:?}");
        assert!(with_context.should_switch, "{with_context:?}");
    }
}
