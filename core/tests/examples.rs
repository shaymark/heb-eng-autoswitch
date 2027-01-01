//! Real-world Hebrew/English wrong-layout examples and non-trigger cases.

use autoswitch_core::detect::{detect, DetectConfig, Trigger};
use autoswitch_core::engine::{Action, Engine};
use autoswitch_core::layout::{convert_text, Layout};

fn cfg() -> DetectConfig {
    DetectConfig { sensitivity: 3 }
}

fn assert_switch_en_to_he(typed: &str, expected_he: &str) {
    let mapped = convert_text(typed, Layout::English, Layout::Hebrew);
    assert_eq!(mapped, expected_he, "mapping for {typed}");
    let d = detect(typed, Layout::English, Trigger::Boundary, &cfg());
    assert!(
        d.should_switch,
        "expected switch for {typed} -> {expected_he}, got {d:?}"
    );
    assert_eq!(d.converted, expected_he);
}

fn assert_switch_he_to_en(typed_he: &str, expected_en: &str) {
    let mapped = convert_text(typed_he, Layout::Hebrew, Layout::English);
    assert_eq!(mapped, expected_en, "mapping for {typed_he}");
    let d = detect(typed_he, Layout::Hebrew, Trigger::Boundary, &cfg());
    assert!(
        d.should_switch,
        "expected switch for {typed_he} -> {expected_en}, got {d:?}"
    );
    assert_eq!(d.converted, expected_en);
}

fn assert_keep(token: &str, layout: Layout) {
    let d = detect(token, layout, Trigger::Boundary, &cfg());
    assert!(
        !d.should_switch,
        "did not expect switch for {token:?} on {layout:?}, got {d:?}"
    );
}

fn hebrew_typed_on_english(hebrew: &str) -> String {
    convert_text(hebrew, Layout::Hebrew, Layout::English)
}

fn english_typed_on_hebrew(english: &str) -> String {
    convert_text(english, Layout::English, Layout::Hebrew)
}

#[test]
fn mapping_table_canonical_examples() {
    assert_eq!(convert_text("akuo", Layout::English, Layout::Hebrew), "שלום");
    assert_eq!(convert_text("שלום", Layout::Hebrew, Layout::English), "akuo");
    assert_eq!(convert_text("hello", Layout::English, Layout::Hebrew), "יקךךם");
    assert_eq!(convert_text("יקךךם", Layout::Hebrew, Layout::English), "hello");
    assert_eq!(convert_text("tbh", Layout::English, Layout::Hebrew), "אני");
    assert_eq!(convert_text("אני", Layout::Hebrew, Layout::English), "tbh");
    assert_eq!(convert_text("vhh", Layout::English, Layout::Hebrew), "היי");
    assert_eq!(convert_text(",usv", Layout::English, Layout::Hebrew), "תודה");
    assert_eq!(convert_text("תודה", Layout::Hebrew, Layout::English), ",usv");
    assert_eq!(convert_text("cuer", Layout::English, Layout::Hebrew), "בוקר");
    assert_eq!(convert_text("hartk", Layout::English, Layout::Hebrew), "ישראל");
    assert_eq!(convert_text("thanks", Layout::English, Layout::Hebrew), "אישמלד");
    assert_eq!(convert_text("good", Layout::English, Layout::Hebrew), "עםםג");
    assert_eq!(convert_text("world", Layout::English, Layout::Hebrew), "'םרךג");
    assert_eq!(convert_text("please", Layout::English, Layout::Hebrew), "פךקשדק");
    assert_eq!(convert_text("computer", Layout::English, Layout::Hebrew), "בםצפואקר");
}

#[test]
fn hebrew_intended_typed_on_english_layout() {
    let words = [
        "שלום", "אני", "תודה", "היי", "בוקר", "ישראל", "רוצה", "בבקשה", "עכשיו",
        "מחשב", "משפחה", "עבודה", "חברים", "ילדים", "מדינה", "עולם", "אהבה",
        "שמחה", "לימוד", "ערב", "טוב", "יותר", "אנחנו", "בסדר", "יודע",
    ];
    for he in words {
        let typed = hebrew_typed_on_english(he);
        assert_switch_en_to_he(&typed, he);
    }
}

#[test]
fn english_intended_typed_on_hebrew_layout() {
    let words = [
        "hello", "thanks", "world", "please", "computer", "people", "this", "more",
        "about", "after", "again", "being", "could", "every", "first", "great",
        "house", "never", "other", "right", "small", "still", "their", "there",
        "these", "thing", "think", "those", "three", "under", "where", "which",
        "while", "would", "write", "good",
    ];
    for en in words {
        let typed = english_typed_on_hebrew(en);
        assert_switch_he_to_en(&typed, en);
    }
}

#[test]
fn user_examples_from_request() {
    // שלום typed while English is active.
    assert_switch_en_to_he("akuo", "שלום");
    // hello typed while Hebrew is active.
    assert_switch_he_to_en("יקךךם", "hello");
}

#[test]
fn hebrew_layout_what_maps_and_converts() {
    assert_eq!(
        convert_text("'ישא", Layout::Hebrew, Layout::English),
        "what"
    );
    assert_switch_he_to_en("'ישא", "what");
}

#[test]
fn hebrew_to_english_common_words() {
    for en in ["hello", "the", "google", "what"] {
        let typed = english_typed_on_hebrew(en);
        assert_switch_he_to_en(&typed, en);
    }
    // "and" typed on the Hebrew layout is שמג, which is also a Hebrew token
    // the detector treats cautiously. Mapping must still recover "and".
    assert_eq!(english_typed_on_hebrew("and"), "שמג");
    assert_eq!(convert_text("שמג", Layout::Hebrew, Layout::English), "and");
}

#[test]
fn english_to_hebrew_common_words() {
    for he in ["שלום", "מה", "אני", "תודה", "בוקר"] {
        if he.chars().count() < 3 {
            continue;
        }
        let typed = hebrew_typed_on_english(he);
        assert_switch_en_to_he(&typed, he);
    }
}

#[test]
fn replacement_of_what_does_not_repeat_last_letter() {
    let mut e = Engine::new();
    e.set_layout(Layout::Hebrew);
    let mut document = String::new();
    for ch in "'ישא".chars() {
        document.push(ch);
        if let Action::Replace { delete, insert, layout, .. } = e.on_char(ch) {
            assert_eq!(insert, "what");
            assert_eq!(delete, 4);
            assert_eq!(layout, "en");
            document = apply_replace(&document, delete, &insert);
        }
    }
    if document != "what" {
        if let Action::Replace { delete, insert, .. } = e.on_char(' ') {
            document.push(' ');
            document = apply_replace(&document, delete, &insert);
        }
    }
    assert!(document.starts_with("what"), "{document}");
    assert!(!document.contains("tttt"));
}

#[test]
fn non_triggers_real_words_and_noise() {
    for w in [
        "hello", "world", "thanks", "please", "computer", "people", "this", "more", "good",
        "the", "and", "with", "from", "have", "what", "when", "your",
    ] {
        assert_keep(w, Layout::English);
    }
    for w in [
        "שלום", "תודה", "בוקר", "ישראל", "היי", "אני", "רוצה", "בבקשה", "עכשיו", "מחשב",
        "אנשים", "טוב", "יותר",
    ] {
        assert_keep(w, Layout::Hebrew);
    }
    assert_keep("https://example.com", Layout::English);
    assert_keep("www.google.com", Layout::English);
    assert_keep("name@example.com", Layout::English);
    assert_keep("abc123", Layout::English);
    assert_keep("foo_bar", Layout::English);
    assert_keep("camelCase", Layout::English);
    assert_keep("NASA", Layout::English);
    assert_keep("to", Layout::English);
    assert_keep("אם", Layout::Hebrew);
    assert_keep("12345", Layout::English);
}

#[test]
fn engine_midword_converts_akuo() {
    let mut e = Engine::new();
    e.set_layout(Layout::English);
    assert_eq!(e.on_char('a'), Action::None);
    assert_eq!(e.on_char('k'), Action::None);
    assert_eq!(e.on_char('u'), Action::None);
    match e.on_char('o') {
        Action::Replace { insert, layout, delete, .. } => {
            assert_eq!(insert, "שלום");
            assert_eq!(layout, "he");
            assert_eq!(delete, 4);
        }
        other => panic!("expected replace, got {other:?}"),
    }
}

#[test]
fn engine_boundary_converts_short_word() {
    let mut e = Engine::new();
    e.set_layout(Layout::English);
    e.set_sensitivity(3);
    assert_eq!(e.on_char('t'), Action::None);
    assert_eq!(e.on_char('b'), Action::None);
    assert_eq!(e.on_char('h'), Action::None);
    match e.on_char(' ') {
        Action::Replace { insert, layout, delete, .. } => {
            assert_eq!(insert, "אני ");
            assert_eq!(layout, "he");
            assert_eq!(delete, 4);
        }
        other => panic!("expected replace at boundary, got {other:?}"),
    }
}

#[test]
fn engine_does_not_convert_hello_on_english() {
    let mut e = Engine::new();
    e.set_layout(Layout::English);
    for ch in "hello".chars() {
        assert_eq!(e.on_char(ch), Action::None, "char {ch}");
    }
    assert_eq!(e.on_char(' '), Action::None);
}

#[test]
fn engine_undo_after_autofix() {
    let mut e = Engine::new();
    e.set_layout(Layout::English);
    for ch in "aku".chars() {
        e.on_char(ch);
    }
    match e.on_char('o') {
        Action::Replace { .. } => {}
        other => panic!("expected replace, got {other:?}"),
    }
    match e.on_backspace() {
        Action::Undo { insert, layout, delete } => {
            assert_eq!(insert, "akuo");
            assert_eq!(layout, "en");
            assert_eq!(delete, 4);
        }
        other => panic!("expected undo, got {other:?}"),
    }
}

#[test]
fn engine_manual_convert_current_word() {
    let mut e = Engine::new();
    e.set_layout(Layout::English);
    e.set_sensitivity(1);
    // Type a real English word, then force-convert with the hotkey.
    for ch in "hello".chars() {
        assert_eq!(e.on_char(ch), Action::None);
    }
    match e.convert_last() {
        Action::Replace { insert, layout, delete, .. } => {
            assert_eq!(insert, "יקךךם");
            assert_eq!(layout, "he");
            assert_eq!(delete, 5);
        }
        other => panic!("expected manual replace, got {other:?}"),
    }
}

#[test]
fn engine_mid_sentence_both_directions() {
    let mut e = Engine::new();
    e.set_layout(Layout::English);

    let mut switched = false;
    for ch in "akuo".chars() {
        if let Action::Replace { insert, layout, .. } = e.on_char(ch) {
            assert_eq!(insert, "שלום");
            assert_eq!(layout, "he");
            switched = true;
        }
    }
    assert!(switched, "expected akuo to convert to שלום");
    e.set_layout(Layout::Hebrew);
    assert_eq!(e.on_char(' '), Action::None);

    switched = false;
    let mut converted = String::new();
    for ch in "יקךךם".chars() {
        if let Action::Replace { insert, layout, .. } = e.on_char(ch) {
            converted = insert;
            assert_eq!(layout, "en");
            switched = true;
            break;
        }
    }
    if !switched {
        match e.on_char(' ') {
            Action::Replace { insert, layout, .. } => {
                converted = insert;
                assert_eq!(layout, "en");
                switched = true;
            }
            other => panic!("expected hello conversion, got {other:?}"),
        }
    }
    assert!(switched);
    assert!(
        converted.starts_with("hell"),
        "expected conversion toward hello, got {converted}"
    );
}

#[test]
fn selection_conversion_picks_script() {
    match Engine::convert_selected("akuo", Layout::English) {
        Action::Replace { insert, layout, .. } => {
            assert_eq!(insert, "שלום");
            assert_eq!(layout, "he");
        }
        other => panic!("{other:?}"),
    }
    match Engine::convert_selected("יקךךם", Layout::Hebrew) {
        Action::Replace { insert, layout, .. } => {
            assert_eq!(insert, "hello");
            assert_eq!(layout, "en");
        }
        other => panic!("{other:?}"),
    }
}

#[test]
fn two_letter_words_are_not_auto_switched() {
    let d = detect("kz", Layout::English, Trigger::Boundary, &cfg());
    assert!(!d.should_switch, "{d:?}");
}

#[test]
fn mixed_sentence_converts_short_hebrew_words() {
    let mut e = Engine::new();
    let mut document = String::new();
    // Each short word is typed on the English layout. After a conversion the
    // engine switches language, so the test puts the layout back to English
    // before the next word, matching a user who keeps typing on English.
    for word in ["yuc", "nv", "fi", "kt"] {
        e.set_layout(Layout::English);
        for ch in word.chars().chain(std::iter::once(' ')) {
            document.push(ch);
            if let Action::Replace { delete, insert, .. } = e.on_char(ch) {
                document = apply_replace(&document, delete, &insert);
            }
        }
    }
    assert_eq!(document, "טוב מה כן לא ");
}

#[test]
fn letter_key_punctuation_stays_inside_the_word() {
    let how = convert_text("how", Layout::English, Layout::Hebrew);
    assert_eq!(how, "ים'");
    let d = detect(&how, Layout::Hebrew, Trigger::Boundary, &cfg());
    assert!(d.should_switch, "{d:?}");
    assert_eq!(d.converted, "how");

    let what = convert_text("what", Layout::English, Layout::Hebrew);
    let d = detect(&what, Layout::Hebrew, Trigger::Boundary, &cfg());
    assert!(d.should_switch, "{what}: {d:?}");
    assert_eq!(d.converted, "what");

    // ת, ץ, ף are the comma, period, and semicolon keys on the English layout.
    for hebrew in ["בית", "ארץ", "סוף"] {
        let typed = convert_text(hebrew, Layout::Hebrew, Layout::English);
        let d = detect(&typed, Layout::English, Trigger::Boundary, &cfg());
        assert!(d.should_switch, "{hebrew} typed as {typed}: {d:?}");
        assert_eq!(d.converted, hebrew);
    }
}

#[test]
fn first_word_after_correct_typing_still_converts() {
    let intended = "שלום מה שלומך היום hello how are you today";
    let mut e = Engine::new();
    let mut layout = Layout::Hebrew;
    e.set_layout(layout);
    let mut doc = String::new();
    for ch in intended.chars() {
        let produced = if ch == ' ' {
            ' '
        } else if ch.is_ascii_alphabetic() {
            if layout == Layout::English {
                ch
            } else {
                convert_text(&ch.to_string(), Layout::English, Layout::Hebrew)
                    .chars()
                    .next()
                    .unwrap()
            }
        } else if layout == Layout::Hebrew {
            ch
        } else {
            convert_text(&ch.to_string(), Layout::Hebrew, Layout::English)
                .chars()
                .next()
                .unwrap()
        };
        doc.push(produced);
        if let Action::Replace { delete, insert, layout: next, .. } = e.on_char(produced) {
            doc = apply_replace(&doc, delete, &insert);
            layout = if next == "he" { Layout::Hebrew } else { Layout::English };
            e.set_layout(layout);
        }
    }
    assert_eq!(doc, intended);
}

#[test]
fn multi_word_run_converts_together() {
    let mut e = Engine::new();
    e.set_layout(Layout::Hebrew);
    let typed = convert_text("how are you", Layout::English, Layout::Hebrew);
    let mut document = String::new();
    for ch in typed.chars().chain(std::iter::once(' ')) {
        // Keep the Hebrew layout for the whole phrase, as if the words were
        // typed before a layout switch. "are" is ambiguous on its own.
        e.set_layout(Layout::Hebrew);
        document.push(ch);
        if let Action::Replace { delete, insert, .. } = e.on_char(ch) {
            document = apply_replace(&document, delete, &insert);
        }
    }
    assert_eq!(document, "how are you ");

    let mut e = Engine::new();
    e.set_layout(Layout::English);
    let typed = convert_text("מה שלומך", Layout::Hebrew, Layout::English);
    let mut document = String::new();
    for ch in typed.chars().chain(std::iter::once(' ')) {
        e.set_layout(Layout::English);
        document.push(ch);
        if let Action::Replace { delete, insert, .. } = e.on_char(ch) {
            document = apply_replace(&document, delete, &insert);
        }
    }
    assert_eq!(document, "מה שלומך ");
}

#[test]
fn short_english_words_stay_in_a_sentence() {
    let mut e = Engine::new();
    e.set_layout(Layout::English);
    let mut document = String::new();
    for ch in "is ok hi ".chars() {
        document.push(ch);
        if let Action::Replace { delete, insert, .. } = e.on_char(ch) {
            document = apply_replace(&document, delete, &insert);
        }
    }
    assert_eq!(document, "is ok hi ");
}

fn apply_replace(document: &str, delete: usize, insert: &str) -> String {
    let mut chars: Vec<char> = document.chars().collect();
    let keep = chars.len().saturating_sub(delete);
    chars.truncate(keep);
    chars.extend(insert.chars());
    chars.into_iter().collect()
}

#[test]
fn replacement_rewrites_the_already_typed_wrong_word() {
    let mut e = Engine::new();
    e.set_layout(Layout::English);
    let mut document = String::new();
    for ch in "akuo".chars() {
        document.push(ch);
        if let Action::Replace { delete, insert, layout, original } = e.on_char(ch) {
            assert_eq!(original, "akuo");
            assert_eq!(delete, 4);
            assert_eq!(insert, "שלום");
            assert_eq!(layout, "he");
            document = apply_replace(&document, delete, &insert);
        }
    }
    assert_eq!(document, "שלום");
}

#[test]
fn replacement_at_space_rewrites_short_word_and_keeps_the_space() {
    let mut e = Engine::new();
    e.set_layout(Layout::English);
    let mut document = String::new();
    for ch in "tbh ".chars() {
        document.push(ch);
        if let Action::Replace { delete, insert, .. } = e.on_char(ch) {
            document = apply_replace(&document, delete, &insert);
        }
    }
    assert_eq!(document, "אני ");
}

#[test]
fn undo_restores_the_original_wrong_layout_text() {
    let mut e = Engine::new();
    e.set_layout(Layout::English);
    let mut document = String::new();
    for ch in "akuo".chars() {
        document.push(ch);
        if let Action::Replace { delete, insert, .. } = e.on_char(ch) {
            document = apply_replace(&document, delete, &insert);
        }
    }
    match e.on_backspace() {
        Action::Undo { delete, insert, layout } => {
            document = apply_replace(&document, delete, &insert);
            assert_eq!(layout, "en");
        }
        other => panic!("expected undo, got {other:?}"),
    }
    assert_eq!(document, "akuo");
}
