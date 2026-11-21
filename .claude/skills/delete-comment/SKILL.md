---
name: delete-comment
description: Use when asked to delete, audit or clean up code comments in Who Carried, or when the comment ratchet test fails. Sorts every comment into tautology, stale, excuse or decision record; deletes them, files an issue for each excuse, moves decisions into docs/adr, and lowers the ratchet baseline.
---

# Delete comments

Who Carried has no code comments apart from a fixed set of line warnings ([ADR 1](../../../docs/adr/0001-no-code-comments.md)). A ratchet test (`tests/WhoCarried.Tests/Comments/CommentRatchetTests.cs`) fails when any file has more comment lines than `tests/WhoCarried.Tests/Comments/comment-baseline.txt` allows, and when the baseline allows more than a file has. This skill takes comments out without losing what mattered in them.

`dotnet` may resolve to an x86 install without an SDK. If `dotnet --version` fails, use `"C:\Program Files\dotnet\dotnet.exe"`.

## 1. Branch and list

Work on a branch (`chore/delete-comments-<date>`), never on `main`.

```
dotnet run --project tests/WhoCarried.Tests -- comments count
dotnet run --project tests/WhoCarried.Tests -- comments list <scratchpad>/comments.txt [path-prefix]
```

The list has one entry per comment block: `### path:first-line` (`[inline]` when it trails code), the comment, then `>> ` and the code line it sits on. The `path:first-line` is the block's id. A run of whole-line comments is one block.

## 2. Sort every block

Read every block, not a sample. Record only the ones that aren't tautologies in a TSV (`id<TAB>kind<TAB>topic-or-issue`); everything unlisted is a tautology.

| Kind | Test | Action |
|---|---|---|
| **Tautology** | Says what the name, signature or next line already says. Most `/// <summary>` lines; section dividers; worked numbers in a test next to the assertion that shows them. | Delete |
| **Stale** | Refers to code, numbers, versions, plans or tasks that are gone ("Task 9", "the old theme", a dated history note, a doubled `<summary>` that belongs to another method). | Delete |
| **Excuse** | Explains away a shortcut so it can stay: an empty `catch` with a reason, "harmless", "kept so X can come back", "can come out later", "legacy callers", a value kept in step with something by hand, a string split to dodge a test. | Delete, and file an issue to fix the hack |
| **Decision record** | A non-obvious reason the code must stay this way: a game or Godot behaviour it works around, a rule players see, a crediting rule, why a fallback exists, an owner's choice. Someone "simplifying" the code without it would break something. | Move into an ADR, then delete, unless it's also a line warning |
| **Line warning** (a decision record that guards one line) | Stops someone making a reasonable-looking change *at that exact line* that would break something: a Harmony quirk, a game-version difference, a Godot layout trap, a texture the game disposes, a thread or file-lock hazard. A rule about how credit works is not one: tests cover rules, and no single line breaks them. | Keep it in the code, and also add it to the ADR marked "· also a comment in the code" |

When a block is both (a decision with an excuse in it), record it as both: the decision goes to the ADR, the excuse gets an issue.

Ask of each comment: *if I delete this, what would a careful reader get wrong?* Nothing: tautology. Something that is no longer true anyway: stale. "That this hack is fine": excuse. "Why it's built this way": decision record.

## 3. Decision records into ADRs

ADRs live in `docs/adr/`, indexed in `docs/adr/README.md`. Each has Context, Decision, Consequences and a **Recorded decisions** list. Add each decision as an entry in the ADR for its area:

```
- **`<the declaration it sat on>`** (`<path>`)

  <the comment's text, as prose: XML doc tags removed, <see cref="X"/> as `X`, params as a sub-list>
```

Name the declaration rather than a line number. If no ADR fits, write a new one with the next number and add it to the index.

**Check each decision before you move it.** Don't copy it blindly: the first audit copied 299 and a check afterwards found several wrong. Check every claim about our code against the code, and every claim about the game against the decompiled game (`E:\Claude\sts2-decompiled-v<version>`, one folder per game version). Version claims go stale fastest ("the public branch", "the beta"): name the version instead. Correct the text, and say in the entry what was checked and when.

## 4. Excuses into issues

One issue per hack (group the blocks that excuse the same hack). Title it as the fix ("Log or remove the silent catch-alls"), and in the body list each place, what the comment said, why it's a hack, and a suggested fix. File them on `huntlol-dev/Who-Carried` with `gh issue create` if `gh` is installed; otherwise ask the owner before using another route. Give the owner the issue links.

## 5. Strip, lower the baseline, verify

Write the ids to delete into a file (one `path:line` per line, or a bare `path` for every block in that file), then:

```
dotnet run --project tests/WhoCarried.Tests -- comments strip <ids-file>
dotnet run --project tests/WhoCarried.Tests -- comments baseline
dotnet build src/WhoCarried -c Release
dotnet run --project tests/WhoCarried.Tests
```

`strip --all` deletes everything, line warnings included, so prefer an ids file. `baseline` refuses to raise any file's allowance: a raised count means a comment was added, and the fix is to delete it. The one exception is a new line warning: then run `comments baseline --allow-raise` and say why in the commit. Check `git diff` for odd blank lines, then commit the code, the ADR changes and the baseline together.

## 6. Report

Tell the owner, in plain words: how many blocks of each kind, which ADRs changed, the issue links, and the lines shed (`git diff --shortstat`).
