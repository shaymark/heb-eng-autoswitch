//! Broader detection quality: common words in both directions, plus non-triggers.

use autoswitch_core::detect::{detect, DetectConfig, Trigger};
use autoswitch_core::dictionary::dictionary;
use autoswitch_core::layout::{convert_text, Layout};

fn cfg() -> DetectConfig {
    DetectConfig { sensitivity: 3 }
}

#[test]
fn top_english_words_typed_on_hebrew_are_recovered() {
    let dict = dictionary();
    let mut checked = 0;
    let mut missed = Vec::new();
    for line in include_str!("../data/en_freq.txt").lines().take(400) {
        let word = line.split_whitespace().next().unwrap();
        if word.len() < 4 {
            continue;
        }
        if !dict.is_english_word(word) {
            continue;
        }
        let typed = convert_text(word, Layout::English, Layout::Hebrew);
        let d = detect(&typed, Layout::Hebrew, Trigger::Boundary, &cfg());
        checked += 1;
        if !d.should_switch || d.converted != word {
            missed.push(format!("{word} typed as {typed} -> {d:?}"));
        }
    }
    let miss_rate = missed.len() as f64 / checked.max(1) as f64;
    assert!(
        miss_rate < 0.08,
        "missed {}/{} ({:.1}%):\n{}",
        missed.len(),
        checked,
        miss_rate * 100.0,
        missed.into_iter().take(20).collect::<Vec<_>>().join("\n")
    );
}

#[test]
fn top_hebrew_words_typed_on_english_are_recovered() {
    let dict = dictionary();
    let mut checked = 0;
    let mut missed = Vec::new();
    for line in include_str!("../data/he_freq.txt").lines().take(400) {
        let word = line.split_whitespace().next().unwrap();
        if word.chars().count() < 3 {
            continue;
        }
        if !dict.is_hebrew_word(word) {
            continue;
        }
        let typed = convert_text(word, Layout::Hebrew, Layout::English);
        let d = detect(&typed, Layout::English, Trigger::Boundary, &cfg());
        checked += 1;
        if !d.should_switch || d.converted != word {
            missed.push(format!("{word} typed as {typed} -> {d:?}"));
        }
    }
    let miss_rate = missed.len() as f64 / checked.max(1) as f64;
    assert!(
        miss_rate < 0.08,
        "missed {}/{} ({:.1}%):\n{}",
        missed.len(),
        checked,
        miss_rate * 100.0,
        missed.into_iter().take(20).collect::<Vec<_>>().join("\n")
    );
}

#[test]
fn top_english_words_on_english_layout_are_kept() {
    let mut checked = 0;
    let mut false_pos = Vec::new();
    for line in include_str!("../data/en_freq.txt").lines().take(400) {
        let word = line.split_whitespace().next().unwrap();
        if word.len() < 3 {
            continue;
        }
        let d = detect(word, Layout::English, Trigger::Boundary, &cfg());
        checked += 1;
        if d.should_switch {
            false_pos.push(format!("{word} -> {d:?}"));
        }
    }
    assert!(
        false_pos.is_empty(),
        "false positives {}/{}:\n{}",
        false_pos.len(),
        checked,
        false_pos.join("\n")
    );
}

#[test]
fn top_hebrew_words_on_hebrew_layout_are_kept() {
    let mut checked = 0;
    let mut false_pos = Vec::new();
    for line in include_str!("../data/he_freq.txt").lines().take(400) {
        let word = line.split_whitespace().next().unwrap();
        if word.chars().count() < 3 {
            continue;
        }
        let d = detect(word, Layout::Hebrew, Trigger::Boundary, &cfg());
        checked += 1;
        if d.should_switch {
            false_pos.push(format!("{word} -> {d:?}"));
        }
    }
    let rate = false_pos.len() as f64 / checked.max(1) as f64;
    assert!(
        rate < 0.03,
        "false positives {}/{} ({:.1}%):\n{}",
        false_pos.len(),
        checked,
        rate * 100.0,
        false_pos.into_iter().take(20).collect::<Vec<_>>().join("\n")
    );
}
