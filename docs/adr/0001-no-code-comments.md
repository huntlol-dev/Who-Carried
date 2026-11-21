# 1. No comments in the code

- Status: Accepted
- Date: 2026-11-21

## Context

Who Carried was written by AI coding agents, and by 2.1.0 about one line in ten of its C# was a comment (3,043 comment lines in 178 files). An audit on 2026-11-21 sorted every comment block:

| Kind | Blocks | What happened to them |
|---|---:|---|
| Tautology: says what the code already says | 1,300 | Deleted |
| Stale: about code or history that is gone | 8 | Deleted |
| Excuse: lets a hacky implementation stand | 35 | Deleted, and an issue filed for each hack ([#3](https://github.com/huntlol-dev/Who-Carried/issues/3) to [#15](https://github.com/huntlol-dev/Who-Carried/issues/15)) |
| Decision record: an important, non-obvious decision | 299 | Moved into ADRs 2 to 18 |

Three blocks were both an excuse and a decision, so the rows add up to 1,642 for 1,639 blocks. Most comments repeated the method's name. The excuses were worse than noise: a comment that explains away a shortcut ("harmless", "can come out later", "kept so a cap can come back") lets the shortcut stay and get copied. And the decisions worth keeping were scattered over 99 files, where nobody reading one could find the others.

## Decision

The code has no comments (no `//`, `/* */`, `///` doc comments, XML `<!-- -->` in project files, or `#` comments in scripts), with one exception: a **line warning**.

- A **decision** goes in an ADR in `docs/adr/`: a new one, or a new entry in the one for its area.
- A **hack** gets fixed, or gets an issue. Not a comment.
- Anything else a comment would say goes into a name: of a method, a variable, a test.
- A **line warning** stays in the code: a comment that stops someone making a reasonable-looking change at that exact line that would break something, such as a Harmony quirk, a difference between game versions, a Godot layout trap, a texture the game disposes, or a thread or file-lock hazard. Its decision is also in the ADR, marked "also a comment in the code"; change both together. After the first audit, 73 of the 299 decisions came back as line warnings (158 lines in 36 files); the rest stay ADR-only, because they describe rules (who gets credit, what a number means) that tests cover and that no single line breaks.

A ratchet test enforces it. `CommentRatchetTests` counts comment lines in every `.cs`, `.csproj`, `.props`, `.example` and `.ps1` file under `src/`, `tests/` and `tools/` (and the repo root's `.example` files), and fails when any file has more than `tests/WhoCarried.Tests/Comments/comment-baseline.txt` allows. A second test fails when the baseline allows more than a file has, so the baseline only goes down. The lexer behind it (`CommentLexer`) knows strings, verbatim, interpolated and raw strings, and character literals, so a `//` in a URL is not a comment.

## Consequences

- To delete comments again, run the `/delete-comment` skill (`.claude/skills/delete-comment/SKILL.md`). It sorts them the same way and lowers the baseline.
- `dotnet run --project tests/WhoCarried.Tests -- comments list <file>` lists every comment block with the line of code it sits on; `comments strip <ids-file>` deletes blocks; `comments baseline` lowers the baseline (it refuses to raise one); `comments count` gives the total.
- A new comment fails the tests. A new line warning needs `comments baseline --allow-raise`, and the commit says why; everything else goes in an ADR.
- Decisions now live in one place per area, and they can go stale there too. When code changes a decision, change its ADR in the same commit.
