# 15. Language

- Status: Accepted
- Date: 2026-11-21

## Context

The recap follows the game's language, and Simplified Chinese is kept complete by Claude.

## Decision

New English text comes with its Chinese in the same change (a test enforces it). The tables are registered lazily, and again after a language switch. Names inside sentences are kept on one line.

## Consequences

See also docs/localization.md.

## Recorded decisions

Moved here from code comments on 2026-11-21 (see [ADR 1](0001-no-code-comments.md)). Each entry names the declaration the comment sat on, so it can be found with a search; line numbers would go stale.

- **`public static string KeepTogether(string text)`** (`src/WhoCarried/Core/LineBreaks.cs`)

  The same text, but a line can't wrap inside it: spaces become no-break spaces, and an invisible word joiner goes wherever an East Asian character meets another, since those scripts may wrap between any two characters. For a name set inside a sentence, like the Export as image button's in the copy failure message.

- **`if (!ReferenceEquals(table, _registered))`** (`src/WhoCarried/Game/ModLocalization.cs`)

  SetLanguage replaces tables. Register lazily, including after a language switch.

- **`Check.Equal("", string.Join(", ", english.Keys.Except(chinese.Keys).Order()), "in eng.json but not zhs.json");`** (`tests/WhoCarried.Tests/LocalizationTests.cs`)

  Simplified Chinese is kept complete: new English text comes with its Chinese in the same change.

