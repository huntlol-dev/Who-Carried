# 14. Copy to clipboard, export and Steam screenshots

- Status: Accepted
- Date: 2026-11-21

## Context

Players share the recap in Discord. Godot can't write images to the clipboard, and Steam, Proton and macOS each behave differently.

## Decision

Copy puts a PNG and a DIB on the Windows clipboard (Proton passes both on) and uses osascript on a Mac. Export goes to Steam screenshots when Steam runs, otherwise to a PNG in the data folder. Status messages are versioned so a late one can't overwrite a newer one.

## Consequences

Each path reports back exactly once and never throws.

## Recorded decisions

Moved here from code comments on 2026-11-21 (see [ADR 1](0001-no-code-comments.md)). Each entry names the declaration the comment sat on, so it can be found with a search; line numbers would go stale.

- **`internal static class ImageClipboard`** (`src/WhoCarried/UI/ImageClipboard.cs`)

  Puts a picture on the system clipboard, for pasting into Discord and the like. Godot can read an image from the clipboard but can't write one, so each system gets its own path: the Windows clipboard, which Proton passes on to the Linux desktop, or osascript on a Mac. Reports back exactly once; never throws.

- **`private static class Win32`** (`src/WhoCarried/UI/ImageClipboard.cs`)

  The Windows clipboard: the PNG, which Chromium apps (Discord, Slack, Chrome) read first, and a DIB for everything else. Under Proton, Wine hands both to the Linux desktop (image/png, image/bmp).

- **`var owner = new IntPtr(DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle));`** (`src/WhoCarried/UI/ImageClipboard.cs`) · also a comment in the code

  The clipboard belongs to a window: SetClipboardData can fail without one.

- **`private static class Mac`** (`src/WhoCarried/UI/ImageClipboard.cs`)

  A Mac: osascript reads the PNG from a temporary file onto the pasteboard, off the main thread. It never calls the system's libraries by hand, so the worst it can do is fail with an exit code or a timeout.

- **`Later.Run(0.15, ()`** (`src/WhoCarried/UI/PngExporter.cs`)

  Let layout settle, then render bounded slices. The CPU image keeps the full page even when it exceeds the GPU viewport size; otherwise a long creation list silently cuts off the page's end.

- **`private static void Export(RecapView view, Func<string?, Texture2D?> icons, PanelHandle handle, DateTime? d...`** (`src/WhoCarried/UI/RecapUi.cs`)

  Saves the summary card: into the player's Steam screenshots when the game runs on Steam, the same on every OS; otherwise as a PNG in the game's data folder. An older run's card and file name carry its `date`.

- **`private static void CopyToClipboard(RecapView view, Func<string?, Texture2D?> icons, PanelHandle handle, Da...`** (`src/WhoCarried/UI/RecapUi.cs`)

  Copy to clipboard: renders the picture players paste into Discord (`ShareCard`) and puts it on the clipboard. A click while a copy is under way is ignored. The recap may close before it's done; nothing here then touches it, and the next copy still works. An older run's picture carries its `date`.

- **`private static int? SetStatus(PanelHandle handle, string text)`** (`src/WhoCarried/UI/RecapUi.cs`)

  Sets the status line and bumps its version, so a stale clear — or a stale write racing in behind a newer one — can never stomp a message that came after it. A panel that has closed is left alone, version and all: a late message for it (a copy that outlived it) mustn't cancel the clear of a panel opened since. Returns the new version, or null when nothing was written.

- **`internal static class ShareCard`** (`src/WhoCarried/UI/ShareCard.cs`)

  The picture Copy to clipboard puts on the clipboard, for pasting into Discord: the scoreboard as players already screenshot it, without the recap's controls. The bar with the date, the hand and its note, Top sources with each player's gold earned, then what players gave their teammates (the climb when nobody gave anything), and the footer. Laid out in the recap's design pixels (`ShareLayout`) and drawn at its scale; taller when the bottom row needs it, never cut off.

- **`page.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = RecapTheme.TableDark });`** (`src/WhoCarried/UI/ShareCard.cs`)

  Solid all over: a see-through corner would show the chat's own background.

- **`internal static class SteamScreenshot`** (`src/WhoCarried/UI/SteamScreenshot.cs`)

  Puts exported images in the player's Steam screenshot library, the way the game's own map Share button does. Works the same on every OS, and on a Steam Deck the image shows up in Game Mode's screenshots.

- **`public static void Write(Image image, string caption, Action<string?> onDone)`** (`src/WhoCarried/UI/SteamScreenshot.cs`)

  Hands Steam the raw pixels, as the game's map Share button does. Steam stores its own JPEG (it re-encodes a PNG given as a file too, to the byte, so there's nothing to gain from writing one first). 
  - `caption`: Shown with the screenshot in Steam. 
  - `onDone`: Called with null once Steam has it, or an error message.

