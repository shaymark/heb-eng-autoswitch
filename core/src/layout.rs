//! Standard Israeli Hebrew (SI-1452 / Hebrew-PC) ↔ US English QWERTY mapping.
//!
//! Letter positions are identical on Windows Hebrew, Windows Hebrew Standard,
//! macOS Hebrew, and macOS Hebrew-PC. Punctuation follows SI-1452 / Hebrew-PC.

/// Physical key identity is the unshifted US QWERTY character for that key.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Layout {
    English = 0,
    Hebrew = 1,
}

impl Layout {
    pub fn from_i32(v: i32) -> Self {
        if v == 1 {
            Layout::Hebrew
        } else {
            Layout::English
        }
    }

    pub fn other(self) -> Self {
        match self {
            Layout::English => Layout::Hebrew,
            Layout::Hebrew => Layout::English,
        }
    }

    pub fn as_str(self) -> &'static str {
        match self {
            Layout::English => "en",
            Layout::Hebrew => "he",
        }
    }

    pub fn parse(s: &str) -> Self {
        match s {
            "he" | "hebrew" | "iw" => Layout::Hebrew,
            _ => Layout::English,
        }
    }
}

/// Unshifted SI-1452: US QWERTY key → Hebrew character.
const EN_TO_HE: &[(char, char)] = &[
    ('`', ';'),
    ('q', '/'),
    ('w', '\''),
    ('e', 'ק'),
    ('r', 'ר'),
    ('t', 'א'),
    ('y', 'ט'),
    ('u', 'ו'),
    ('i', 'ן'),
    ('o', 'ם'),
    ('p', 'פ'),
    ('[', ']'),
    (']', '['),
    ('a', 'ש'),
    ('s', 'ד'),
    ('d', 'ג'),
    ('f', 'כ'),
    ('g', 'ע'),
    ('h', 'י'),
    ('j', 'ח'),
    ('k', 'ל'),
    ('l', 'ך'),
    (';', 'ף'),
    ('\'', ','),
    ('z', 'ז'),
    ('x', 'ס'),
    ('c', 'ב'),
    ('v', 'ה'),
    ('b', 'נ'),
    ('n', 'מ'),
    ('m', 'צ'),
    (',', 'ת'),
    ('.', 'ץ'),
    ('/', '.'),
];

fn en_to_he_char(c: char) -> Option<char> {
    let lower = c.to_ascii_lowercase();
    EN_TO_HE.iter().find(|(en, _)| *en == lower).map(|(_, he)| *he)
}

fn he_to_en_char(c: char) -> Option<char> {
    EN_TO_HE.iter().find(|(_, he)| *he == c).map(|(en, _)| *en)
}

/// Convert text as if the same physical keys were pressed on `to` instead of `from`.
///
/// Latin capitals typed while Hebrew is active (Shift on the classic Windows
/// Hebrew layout produces Latin capitals) are preserved when converting to English.
pub fn convert_text(text: &str, from: Layout, to: Layout) -> String {
    if from == to {
        return text.to_string();
    }
    text.chars()
        .map(|c| convert_char(c, from, to))
        .collect()
}

pub fn convert_char(c: char, from: Layout, to: Layout) -> char {
    if from == to {
        return c;
    }
    match (from, to) {
        (Layout::English, Layout::Hebrew) => {
            if let Some(he) = en_to_he_char(c) {
                he
            } else {
                c
            }
        }
        (Layout::Hebrew, Layout::English) => {
            if let Some(en) = he_to_en_char(c) {
                en
            } else if c.is_ascii_uppercase() {
                // Shift+letter on classic Hebrew layout already produced Latin.
                c
            } else if c.is_ascii_lowercase() {
                c
            } else {
                c
            }
        }
        _ => c,
    }
}

/// Characters that can belong to a typed token on this layout, including
/// punctuation keys that produce letters on the other layout.
pub fn is_token_char(c: char, layout: Layout) -> bool {
    if c.is_ascii_alphabetic() || is_hebrew_letter(c) {
        return true;
    }
    // Physical letter keys can produce punctuation on the active layout
    // (Hebrew w -> ', English comma -> ת). Those characters stay inside the word.
    let mapped = convert_char(c, layout, layout.other());
    if mapped != c && (mapped.is_ascii_alphabetic() || is_hebrew_letter(mapped)) {
        return true;
    }
    match layout {
        Layout::English => matches!(
            c,
            '`' | '[' | ']' | ';' | '\'' | ',' | '.' | '/' | '\\'
        ),
        Layout::Hebrew => matches!(
            c,
            ';' | '/' | '\'' | ',' | '.' | '[' | ']' | '\\' | '׳' | '״'
        ),
    }
}

pub fn is_hard_boundary(c: char) -> bool {
    matches!(
        c,
        ' ' | '\t' | '\n' | '\r' | '!' | '?' | ':' | '"' | '(' | ')' | '{' | '}' | '<' | '>'
    ) || c == '\u{00A0}'
}

pub fn is_hebrew_letter(c: char) -> bool {
    ('\u{05D0}'..='\u{05EA}').contains(&c)
}

pub fn is_latin_letter(c: char) -> bool {
    c.is_ascii_alphabetic()
}

pub fn hebrew_letter_count(text: &str) -> usize {
    text.chars().filter(|c| is_hebrew_letter(*c)).count()
}

pub fn latin_letter_count(text: &str) -> usize {
    text.chars().filter(|c| is_latin_letter(*c)).count()
}

/// Infer which layout most likely produced `text`, based on script.
pub fn infer_layout(text: &str) -> Option<Layout> {
    let he = hebrew_letter_count(text);
    let lat = latin_letter_count(text);
    if he == 0 && lat == 0 {
        None
    } else if he > lat {
        Some(Layout::Hebrew)
    } else {
        Some(Layout::English)
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn shalom_maps_to_akuo() {
        assert_eq!(
            convert_text("שלום", Layout::Hebrew, Layout::English),
            "akuo"
        );
        assert_eq!(
            convert_text("akuo", Layout::English, Layout::Hebrew),
            "שלום"
        );
    }

    #[test]
    fn hello_maps_to_hebrew_gibberish() {
        assert_eq!(
            convert_text("hello", Layout::English, Layout::Hebrew),
            "יקךךם"
        );
        assert_eq!(
            convert_text("יקךךם", Layout::Hebrew, Layout::English),
            "hello"
        );
    }

    #[test]
    fn ani_maps_to_tbh() {
        assert_eq!(convert_text("אני", Layout::Hebrew, Layout::English), "tbh");
        assert_eq!(convert_text("tbh", Layout::English, Layout::Hebrew), "אני");
    }

    #[test]
    fn toda_includes_tav_on_comma_key() {
        // תודה: ת is the comma key, ו=u, ד=s, ה=v
        assert_eq!(
            convert_text("תודה", Layout::Hebrew, Layout::English),
            ",usv"
        );
        assert_eq!(
            convert_text(",usv", Layout::English, Layout::Hebrew),
            "תודה"
        );
    }

    #[test]
    fn final_letters_have_own_keys() {
        assert_eq!(convert_text("ך", Layout::Hebrew, Layout::English), "l");
        assert_eq!(convert_text("ם", Layout::Hebrew, Layout::English), "o");
        assert_eq!(convert_text("ן", Layout::Hebrew, Layout::English), "i");
        assert_eq!(convert_text("ף", Layout::Hebrew, Layout::English), ";");
        assert_eq!(convert_text("ץ", Layout::Hebrew, Layout::English), ".");
        assert_eq!(convert_text("כ", Layout::Hebrew, Layout::English), "f");
        assert_eq!(convert_text("מ", Layout::Hebrew, Layout::English), "n");
        assert_eq!(convert_text("נ", Layout::Hebrew, Layout::English), "b");
        assert_eq!(convert_text("פ", Layout::Hebrew, Layout::English), "p");
        assert_eq!(convert_text("צ", Layout::Hebrew, Layout::English), "m");
    }

    #[test]
    fn roundtrip_letters() {
        let he = "אבגדהוזחטיכךלמםנןסעפףצץקרשת";
        let en = convert_text(he, Layout::Hebrew, Layout::English);
        let back = convert_text(&en, Layout::English, Layout::Hebrew);
        assert_eq!(back, he);
    }

    #[test]
    fn latin_capitals_preserved_from_hebrew_shift() {
        // Classic Windows Hebrew: Shift+H yields Latin H, then ello on Hebrew keys.
        let typed = "Hקךךם";
        assert_eq!(
            convert_text(typed, Layout::Hebrew, Layout::English),
            "Hello"
        );
    }

    #[test]
    fn uppercase_english_converts_to_hebrew() {
        assert_eq!(
            convert_text("AKUO", Layout::English, Layout::Hebrew),
            "שלום"
        );
    }

    #[test]
    fn digits_and_spaces_unchanged() {
        assert_eq!(
            convert_text("abc 123", Layout::English, Layout::Hebrew),
            "שנב 123"
        );
    }
}
