# Releasing

How a build gets to players, and the traps that have actually bitten.

The Workshop workspace lives **outside this repo**, in a sibling folder beside it
(`<parent>\Who-Carried-workshop\`). It holds the uploader, the staged `content\`,
`workshop.json`, `description.txt` and the preview images. Nothing in it is tracked here.

## Local install

```
powershell -File tools/deploy.ps1
```

Builds Release and copies `WhoCarried.dll`, `.pdb` and `.json` into `<game>\mods\WhoCarried\`.
It refuses to run while the game is open, because the game locks the DLL.

**Launch the game through Steam**, not by running `SlayTheSpire2.exe`:

```
steam.exe -applaunch 2868840
```

Running the executable directly fails with *"Steam failed to initialize… No appID found"*.

To see the recap without playing a run, put `preview.flag` in the mod's data folder
(`%APPDATA%\SlayTheSpire2\WhoCarried`). About ten seconds after the game loads it opens the
recap with sample data, screenshots every view, exercises controller mode, and closes.
Put `steam` in the flag instead and it also presses Export and screenshots the result.
**Delete the flag afterwards** or it hijacks the next session.

## Workshop update

1. `git` is clean and merged; bump `"version"` in `src/WhoCarried/WhoCarried.json` and move
   the changelog's `[Unreleased]` heading to that version and today's date.
2. Copy the Release `WhoCarried.dll` and `WhoCarried.json` into the workspace's `content\`.
3. Put the change note in `workshop.json`'s `changeNote` — see the BBCode note below.
4. Copy the workspace folder (`WhoCarried\`) to a scratch folder and **delete the copy's `previews\`**,
   unless this release changes the gallery. Then from the uploader folder:
   `ModUploader.exe upload -w <scratch copy>`
   (Steam must be running and signed in; the item ID comes from `mod_id.txt`.)
5. Check the live page: file size, visibility, the gallery's image count and the change note. Check
   the gallery again later the same day and the next day.

### The gallery vanishing after uploads

The public gallery has lost some or all of its images within hours to a day of four uploads
(2026-09-18, 09-25, 11-02, 11-09). Steam still listed all 8 to the owner. Re-uploading the same images
fixed it each time. The cause isn't known. The likely suspect: the uploader re-sends every image in
`previews\` on every upload (`UpdateItemPreviewFile` in `UploadCommand.cs`, with no check for whether
it changed). Steam names images after their content's hash, so each replacement has the same name as
the image it replaces, and Steam's later cleanup of the old one may take the new one with it.

The uploader leaves the gallery alone when the workspace has no `previews\` folder, so releases that
don't change the gallery upload without it (step 4). If that stops the vanishing, it confirms the
suspect. **If the gallery vanishes anyway**, re-upload a scratch copy *with* `previews\` and the
`changeNote` set to `null`, so no new note shows on the changelog page.

### Traps

**`visibility` is applied on every upload.** The uploader calls `SetItemVisibility` whenever
the field is present, so a stale `"private"` left over from setup will *delist a live mod*
on the next update. It must read `"public"`. Omitting the field entirely leaves whatever
Steam currently has, which is the safe option if you are unsure.

**The workspace is not the only source of previews.** Gallery updates have been done from
separate `gallery-update-<date>\` folders that blank `title`, `description`, `visibility` and
`tags` so the uploader touches only images. That means the main workspace's `previews\` can be
older than what is live, and uploading from it **silently reverts the gallery**. Before any
upload, check whether a `gallery-update-*` folder holds newer images and copy them into the
workspace first — same filenames, because the names map to gallery slots.

**`description.txt` is the source of truth for the description**, not the copy embedded in
`workshop.json`. The embedded one goes stale and uploading pushes it over the newer text.
Copy `description.txt` into the field before uploading.

**Every upload pushes the whole item** — content, description, title, tags, visibility and all
previews. The only partial update is leaving out `previews\`, which leaves the gallery alone. Whatever
else is in the workspace becomes what is live, so anything stale in there is a regression waiting
to happen.

### Editing `workshop.json` from PowerShell

Windows PowerShell 5.1's `ConvertTo-Json` writes a string that came from `Get-Content -Raw`
as `{"value": "…", "Length": n}` instead of a plain string, because the value is a wrapped
`PSObject`. That corrupts the field silently. Force it:

```powershell
$j.description = [string]("" + (Get-Content $descPath -Raw))
```

Then re-read the file and confirm each field's type is `String` before uploading.

### Change notes

Steam wraps a bare first line followed by a blank line in a grey panel and pulls the next
heading into it. Open with a real heading instead:

```
[h3]v1.1.0[/h3]

[b]Added[/b]
[list]
[*]…
[/list]
```

## After a release

Keep `CHANGELOG.md` and the manifest version in step — the changelog's newest heading and
`WhoCarried.json`'s `"version"` should always match what is live.

The store description mentions the hotkey and the export button by name. When either changes,
`description.txt` needs the same edit, or the page goes stale.
