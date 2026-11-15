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
4. From the uploader folder, do a dry run first:
   `ModUploader.exe upload -w ..\WhoCarried --dry-run`
   It reads the live item and prints what would happen to each gallery image, without changing
   anything. For a release that doesn't touch the gallery it should say
   `9 unchanged image(s) left as they are, 0 to replace`. Then upload for real by dropping `--dry-run`.
   (Steam must be running and signed in; the item ID comes from `mod_id.txt`.)
5. Check the live page: file size, visibility, the gallery's image count and the change note. Check
   the gallery again the next day.

### The gallery vanishing after uploads

The public gallery lost some or all of its images within hours to a day of five uploads
(2026-09-18, 09-25, 11-02, 11-09, 11-14). The cause, worked out on 2026-11-14:

- The official uploader re-sent every image in `previews\` on every upload
  (`UpdateItemPreviewFile`), changed or not.
- Steam stores each re-sent image under a **new** handle, even when the bytes are identical. Image
  URLs are `ugc/<handle>/<SHA-1>/`, so the old and new copies share a SHA-1. The old handle starts
  returning 404.
- Hours to a day later, Steam's delete of the old copy takes the new one with it, and the public
  page drops the image. Steam still lists it to the owner.
- Every vanish followed an upload made while the old copies were still live. Every repair upload
  made after they had already died held until the next release. The banner (`image.png`, also sent
  on every upload) never vanishes: Steam skips an unchanged banner, and its handle hasn't changed
  since September.

Valve doesn't document this, so it's an inference from the evidence, not a confirmed bug.

**The fix:** the workspace's `uploader\ModUploader.exe` is a patched build of Mega Crit's uploader
(branch `skip-unchanged-previews` in `uploader\source\`). It compares each local image's SHA-1 with the
one in its live URL and leaves unchanged images alone. An unchanged image whose live URL returns 404 is
re-sent, so a plain upload also repairs a vanished gallery, and `--dry-run` shows which images it
would re-send. The official build is kept as `uploader\ModUploader.official.exe`. **Don't swap the
official build back in**: it has no `--dry-run`, so the dry run in step 4 fails loudly if it ever is.

Rebuilding the patched uploader needs the .NET 9 SDK and the standard NuGet feed as well as the
repo's local `steam\` package source. Its `nuget.config` lists only the local one, so restore
with a config that lists both.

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

**Every upload pushes the whole item**: content, description, title, tags and visibility. The
patched uploader only re-sends gallery images that changed or died, and leaving out `previews\` still
leaves the gallery alone. Whatever else is in the workspace becomes what is live, so anything stale in
there is a regression waiting to happen.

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
