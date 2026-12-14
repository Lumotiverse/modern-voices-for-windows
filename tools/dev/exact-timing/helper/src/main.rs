#![allow(dead_code)]
#[path = "../../../../../engine/src/text.rs"]
mod text;
use text::*;
use std::io::BufRead;

fn esc(s: &str) -> String {
    let mut o = String::from("\"");
    for c in s.chars() { match c { '"' => o.push_str("\\\""), '\\' => o.push_str("\\\\"), '\n' => o.push_str("\\n"), c if (c as u32) < 32 => o.push_str(&format!("\\u{:04x}", c as u32)), c => o.push(c) } }
    o.push('"'); o
}
fn s16(t: &[u16]) -> String { String::from_utf16_lossy(t) }

fn main() {
    let dict = Dictionary::read(&std::fs::read_to_string(std::env::args().nth(1).unwrap()).unwrap());
    for line in std::io::stdin().lock().lines() {
        let line = line.unwrap().replace("\\n", "\n");
        let text: Vec<u16> = line.encode_utf16().collect();
        for (from, to) in sentences(&text) {
            let replaced = dict.apply(&s16(&text[from..to]));
            let spoken = money(&replaced);
            let said: Vec<u16> = spoken.encode_utf16().collect();
            let parts = clauses(&said, 0, said.len());
            // breaks: kind of each (what ends part k)
            let mut kinds = Vec::new();
            let mut onego = String::new();
            for (k, &(a, b)) in parts.iter().enumerate() {
                let mut end = b;
                let mut close = String::new();
                // closing quotes/brackets after an ellipsis or dash
                while end > a && matches!(char_of(said[end-1]), '"' | '\'' | '\u{201d}' | '\u{2019}' | ')' | ']' | '}' | '\u{bb}') { close.insert(0, char_of(said[end-1])); end -= 1; }
                let last = k + 1 == parts.len();
                let piece;
                if !last && ends_in_ellipsis(&said, a, end) {
                    let mut e = end; while e > a && matches!(char_of(said[e-1]), '.' | '\u{2026}') { e -= 1; }
                    piece = format!("{},{}", s16(&said[a..e]).trim_end(), close); kinds.push("ellipsis");
                } else if !last && (a..end).rev().take(3).any(|i| dash_at(&said, i, a, said.len()) > 0 && { let j = i + dash_at(&said, i, a, said.len()); j >= end }) {
                    let mut e = end; while e > a && matches!(char_of(said[e-1]), '-' | '\u{2014}' | '\u{2013}' | ' ') { e -= 1; }
                    piece = format!("{},{}", s16(&said[a..e]), close); kinds.push("dash");
                } else {
                    if !last { kinds.push(match char_of(said[end-1]) { ',' => "comma", ';' => "semicolon", ':' => "colon", _ => "other" }); }
                    piece = s16(&said[a..b]);
                }
                if !onego.is_empty() { onego.push(' '); }
                onego.push_str(&piece);
            }
            let whole = if parts.len() == 1 { lone_word_respelling(&onego).unwrap_or(onego.clone()) } else { onego.clone() };
            let onego = with_end_mark(&whole);
            let own = clauses(&text, from, to);
            let own_words: Vec<Vec<String>> = own.iter().map(|&(a,b)| words(&text, a, b).iter().map(|&(x,y)| s16(&text[x..y])).collect()).collect();
            let all_words: Vec<String> = words(&text, from, to).iter().map(|&(x,y)| s16(&text[x..y])).collect();
            let said_parts: Vec<String> = parts.iter().map(|&(a,b)| { let p = s16(&said[a..b]); with_end_mark(&lone_word_respelling(&p).unwrap_or(p)) }).collect();
            let j = |v: &[String]| format!("[{}]", v.iter().map(|s| esc(s)).collect::<Vec<_>>().join(","));
            println!("{{\"text\":{},\"said\":{},\"onego\":{},\"kinds\":[{}],\"parts\":{},\"own_words\":[{}],\"words\":{},\"weights\":[{}]}}",
                esc(&s16(&text[from..to])), esc(&spoken), esc(&onego),
                kinds.iter().map(|k| esc(k)).collect::<Vec<_>>().join(","), j(&said_parts),
                own_words.iter().map(|w| j(w)).collect::<Vec<_>>().join(","), j(&all_words),
                words(&text, from, to).iter().map(|&(x,y)| format!("{}", weight(&text[x..y]))).collect::<Vec<_>>().join(","));
        }
    }
}
