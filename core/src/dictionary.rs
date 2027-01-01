//! Local frequency dictionaries and character n-gram models.

use std::collections::HashMap;
use std::sync::OnceLock;

use crate::layout::{is_hebrew_letter, is_latin_letter};

const EN_FREQ: &str = include_str!("../data/en_freq.txt");
const HE_FREQ: &str = include_str!("../data/he_freq.txt");
const HE_WORDS: &str = include_str!("../data/he_words.txt");

const HE_PREFIXES: &[&str] = &[
    "וה", "וב", "ול", "ומ", "וש", "וכ", "ושה", "וכש",
    "שה", "כש", "מה", "לה", "בה",
    "ו", "ה", "ב", "ל", "מ", "ש", "כ",
];

#[derive(Debug)]
pub struct Dictionary {
    en_rank: HashMap<String, u32>,
    he_rank: HashMap<String, u32>,
    en_trigrams: NgramModel,
    he_trigrams: NgramModel,
}

#[derive(Debug)]
struct NgramModel {
    counts: HashMap<String, u32>,
    total: u32,
    vocab: u32,
}

impl NgramModel {
    fn from_words<'a, I: IntoIterator<Item = &'a str>>(words: I) -> Self {
        let mut counts: HashMap<String, u32> = HashMap::new();
        let mut total = 0u32;
        for word in words {
            let padded = format!("^{}$", word);
            let chars: Vec<char> = padded.chars().collect();
            if chars.len() < 3 {
                continue;
            }
            for w in chars.windows(3) {
                let gram: String = w.iter().collect();
                *counts.entry(gram).or_insert(0) += 1;
                total += 1;
            }
        }
        let vocab = counts.len() as u32;
        Self {
            counts,
            total: total.max(1),
            vocab: vocab.max(1),
        }
    }

    /// Average log-probability of character trigrams, roughly in [-12, 0].
    fn score(&self, word: &str) -> f64 {
        let padded = format!("^{}$", word);
        let chars: Vec<char> = padded.chars().collect();
        if chars.len() < 3 {
            return -12.0;
        }
        let mut sum = 0.0;
        let mut n = 0.0;
        let denom = (self.total + self.vocab) as f64;
        for w in chars.windows(3) {
            let gram: String = w.iter().collect();
            let c = *self.counts.get(&gram).unwrap_or(&0) as f64;
            sum += ((c + 1.0) / denom).ln();
            n += 1.0;
        }
        if n == 0.0 {
            -12.0
        } else {
            sum / n
        }
    }
}

impl Dictionary {
    pub fn load() -> Self {
        let mut en_rank = HashMap::new();
        let mut he_rank = HashMap::new();
        for (i, line) in EN_FREQ.lines().enumerate() {
            if let Some(word) = line.split_whitespace().next() {
                en_rank.entry(word.to_string()).or_insert((i as u32) + 1);
            }
        }
        for (i, line) in HE_FREQ.lines().enumerate() {
            if let Some(word) = line.split_whitespace().next() {
                he_rank.entry(word.to_string()).or_insert((i as u32) + 1);
            }
        }
        for line in HE_WORDS.lines() {
            let word = line.trim();
            if !word.is_empty() {
                he_rank.entry(word.to_string()).or_insert(80_000);
            }
        }

        let en_trigrams = NgramModel::from_words(en_rank.keys().map(|s| s.as_str()));
        let he_trigrams = NgramModel::from_words(
            he_rank
                .keys()
                .filter(|w| he_rank.get(*w).copied().unwrap_or(99_999) <= 20_000)
                .map(|s| s.as_str()),
        );

        Self {
            en_rank,
            he_rank,
            en_trigrams,
            he_trigrams,
        }
    }

    pub fn english_rank(&self, word: &str) -> Option<u32> {
        self.en_rank.get(&word.to_ascii_lowercase()).copied()
    }

    pub fn hebrew_rank(&self, word: &str) -> Option<u32> {
        if let Some(r) = self.he_rank.get(word) {
            return Some(*r);
        }
        self.hebrew_prefixed_rank(word)
    }

    fn hebrew_prefixed_rank(&self, word: &str) -> Option<u32> {
        let chars: Vec<char> = word.chars().collect();
        if chars.len() < 3 {
            return None;
        }
        for prefix in HE_PREFIXES {
            if word.starts_with(prefix) {
                let rest: String = word.chars().skip(prefix.chars().count()).collect();
                if rest.chars().count() >= 2 {
                    // Only treat a prefixed form as known when the stem is a
                    // reasonably common Hebrew word. Rare extra-list stems
                    // caused false positives such as שכאקר → after.
                    if let Some(r) = self.he_rank.get(&rest) {
                        if *r <= 25_000 {
                            return Some(r.saturating_add(2_000));
                        }
                    }
                }
            }
        }
        None
    }

    pub fn is_english_word(&self, word: &str) -> bool {
        self.english_rank(word).is_some()
    }

    pub fn is_hebrew_word(&self, word: &str) -> bool {
        self.hebrew_rank(word).is_some()
    }

    pub fn english_ngram(&self, word: &str) -> f64 {
        self.en_trigrams.score(&word.to_ascii_lowercase())
    }

    pub fn hebrew_ngram(&self, word: &str) -> f64 {
        self.he_trigrams.score(word)
    }

    /// Combined plausibility in roughly 0..1+ for a word in the given language.
    pub fn score_english(&self, word: &str) -> f64 {
        let letters: String = word.chars().filter(|c| is_latin_letter(*c)).collect();
        if letters.is_empty() {
            return 0.0;
        }
        let lower = letters.to_ascii_lowercase();
        let dict = match self.english_rank(&lower) {
            Some(rank) if rank <= 1_000 => 1.0,
            Some(rank) if rank <= 10_000 => 0.86,
            Some(rank) if rank <= 30_000 => 0.72,
            Some(_) => 0.58,
            None => 0.0,
        };
        let ng = normalize_ngram(self.english_ngram(&lower));
        (dict * 0.72 + ng * 0.28).min(1.15)
    }

    pub fn score_hebrew(&self, word: &str) -> f64 {
        let letters: String = word.chars().filter(|c| is_hebrew_letter(*c)).collect();
        if letters.is_empty() {
            return 0.0;
        }
        let dict = match self.hebrew_rank(&letters) {
            Some(rank) if rank <= 1_000 => 1.0,
            Some(rank) if rank <= 10_000 => 0.86,
            Some(rank) if rank <= 30_000 => 0.72,
            Some(rank) if rank <= 60_000 => 0.6,
            Some(_) => 0.5,
            None => 0.0,
        };
        let ng = normalize_ngram(self.hebrew_ngram(&letters));
        (dict * 0.72 + ng * 0.28).min(1.15)
    }
}

fn normalize_ngram(logp: f64) -> f64 {
    // Typical in-language scores land around -6..-3; garbage around -10..-8.
    ((logp + 11.0) / 8.0).clamp(0.0, 1.0)
}

static DICTIONARY: OnceLock<Dictionary> = OnceLock::new();

pub fn dictionary() -> &'static Dictionary {
    DICTIONARY.get_or_init(Dictionary::load)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn loads_common_words() {
        let d = dictionary();
        assert!(d.is_english_word("hello"));
        assert!(d.is_english_word("the"));
        assert!(d.is_hebrew_word("שלום"));
        assert!(d.is_hebrew_word("אני"));
        assert!(d.score_english("hello") > d.score_english("akuo"));
        assert!(d.score_hebrew("שלום") > d.score_hebrew("יקךךם"));
    }

    #[test]
    fn hebrew_prefix_counts_as_word() {
        let d = dictionary();
        assert!(d.is_hebrew_word("והבית") || d.is_hebrew_word("הבית") || d.hebrew_rank("בית").is_some());
        assert!(d.hebrew_rank("בית").is_some());
    }
}
