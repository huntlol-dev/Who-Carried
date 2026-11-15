using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using WhoCarried.Core;
using WhoCarried.Game;
using MegaCrit.Sts2.Core.Localization;
using WhoCarried.Localization;

namespace WhoCarried.UI;

/// <summary>
/// Developer-only visual check. If preview.flag exists in the mod's data folder (<see cref="Tracker.DataDir"/>), opens
/// the panel with sample data shortly after start-up, saves a screenshot of each tab plus the exported card beside it,
/// then closes. Inert otherwise.
/// </summary>
internal static class DevPreview
{
    private static readonly string[] TabNames = { "scoreboard", "awards", "sources", "debuffs", "support", "timeline", "defense", "decks" };

    /// <summary>A Steam name near the 32-character limit, for the copy check: it must trim beside the gold.</summary>
    private const string LongName = "Ashenvale_the_Unyielding_1987";

    public static void StartIfFlagged(string dataDir)
    {
        if (!File.Exists(Path.Combine(dataDir, "preview.flag"))) return;
        Later.Run(10, () => Run(dataDir));
    }

    /// <param name="Advance">Adds a new fight to the sample run (an Act 4 heart fight) and returns the updated view.</param>
    private sealed record Sample(RecapView View, Func<string?, Texture2D?> Icons, Func<ulong, string, CardModel?> CardFor,
                                 Func<RecapView> Advance);

    private static void Run(string dataDir)
    {
        // The flag can hold a party size (1–4) to check the hand's other layouts, "m1", "m2"… for the installed
        // modded characters four at a time (to check their art), or a comma-separated list of up to five character
        // ids ("IRONCLAD,IRONCLAD,REGENT") to check players who share a character; four base characters otherwise.
        string wanted = "";
        try { wanted = File.ReadAllText(Path.Combine(dataDir, "preview.flag")).Trim(); }
        catch (Exception) { }
        string[] options = wanted.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        wanted = options.FirstOrDefault() ?? "";
        // The history check puts the language back afterwards; read only when the flag changes it.
        string startLanguage = options.Length > 1 ? LocManager.Instance.Language : "";
        if (options.Length > 1 && LocManager.Languages.Contains(options[1]))
            LocManager.Instance.SetLanguage(options[1]);
        CharacterModel[] all = ModelDb.AllCharacters.ToArray();
        CharacterModel[] characters;
        if (wanted.StartsWith('m') && int.TryParse(wanted[1..], out int page))
        {
            string[] vanilla = { "IRONCLAD", "SILENT", "REGENT", "NECROBINDER", "DEFECT" };
            CharacterModel[] modded = all.Where(c => !vanilla.Contains(c.Id.Entry)).ToArray();
            characters = modded.Skip((Math.Max(1, page) - 1) * 4).Take(4).ToArray();
            Tracker.Note($"preview: modded characters {string.Join(", ", characters.Select(c => c.Id.Entry))} (of {modded.Length})");
        }
        else if (wanted.Contains(','))
        {
            characters = wanted.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(id => GameReader.CharacterById(id.ToUpperInvariant()))
                .OfType<CharacterModel>()
                .Take(5)
                .ToArray();
            Tracker.Note($"preview: characters {string.Join(", ", characters.Select(c => c.Id.Entry))}");
        }
        else
        {
            characters = all.Take(int.TryParse(wanted, out int count) ? Math.Clamp(count, 1, 4) : 4).ToArray();
        }
        if (characters.Length == 0) characters = all.Take(4).ToArray();
        // The copy check's first player has a long name, to see it trimmed beside their gold.
        Sample sample = BuildSample(characters, wanted == "copy" ? LongName : null);
        string? giftsCase = options.FirstOrDefault(o => o.StartsWith("gifts-", StringComparison.Ordinal));
        if (giftsCase != null)
        {
            Sample original = sample;
            sample = original with
            {
                View = CardGiftPreview.Apply(original.View, giftsCase),
                Advance = () => CardGiftPreview.Apply(original.Advance(), giftsCase, advanced: true),
            };
        }
        if (wanted == "timer")
        {
            CheckTimer(dataDir, sample);
            return;
        }
        if (wanted == "close")
        {
            CheckCloseKey(dataDir, sample);
            return;
        }
        if (wanted == "steam")
        {
            CheckSteam(dataDir, sample);
            return;
        }
        if (wanted == "copy")
        {
            CheckCopy(dataDir, sample);
            return;
        }
        if (wanted == "history")
        {
            // "history eng 2560x1080": the page in a borderless window of that size, scaled the way the game's "Auto"
            // aspect setting would (NGlobalUi.OnWindowChange). Nothing is saved: the game writes its window size only
            // when it quits normally, and the preview run is killed.
            if (options.Skip(1).Select(WindowSize).FirstOrDefault(s => s != null) is Vector2I size)
            {
                Window gameWindow = ((SceneTree)Engine.GetMainLoop()).Root;
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
                DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, true);
                DisplayServer.WindowSetSize(size);
                DisplayServer.WindowSetPosition(Vector2I.Zero);
                float ratio = (float)size.X / size.Y;
                (gameWindow.ContentScaleAspect, gameWindow.ContentScaleSize) = ratio > 2.3888888f
                    ? (Window.ContentScaleAspectEnum.KeepWidth, new Vector2I(2580, 1080))
                    : ratio < 1.3333334f
                        ? (Window.ContentScaleAspectEnum.KeepHeight, new Vector2I(1680, 1260))
                        : (Window.ContentScaleAspectEnum.Expand, new Vector2I(1680, 1080));
                Later.Run(2, () =>
                {
                    Tracker.Note($"history preview: window {DisplayServer.WindowGetSize()}, canvas {gameWindow.GetVisibleRect().Size}, {gameWindow.ContentScaleAspect}");
                    if (options.Contains("pad")) CheckHistoryPad(dataDir, sample, characters, startLanguage);
                    else CheckHistory(dataDir, sample, characters, startLanguage);
                });
                return;
            }
            if (options.Contains("pad")) CheckHistoryPad(dataDir, sample, characters, startLanguage);
            else CheckHistory(dataDir, sample, characters, startLanguage);
            return;
        }
        // The game's canvas for this display setup (the aspect ratio setting picks the content size and how it fits).
        Window window = ((SceneTree)Engine.GetMainLoop()).Root;
        Tracker.Note($"preview screen: canvas {window.GetVisibleRect().Size}, window {window.Size}, " +
                     $"content {window.ContentScaleSize} {window.ContentScaleAspect}");
        TimelineTab.PreviewDiagnostics = true;
        Climb.IgnoreHover = true;
        // With the Run history stone, as the recap of a live run has it.
        RecapUi.ShowView(sample.View, sample.Icons, new CardVisuals(sample.CardFor),
            new RecapChrome(OnHistory: () => Tracker.Note("preview: Run history pressed")));
        CaptureTab(0);

        // Live check: push a newer view into the open recap and capture the scoreboard after the transitions settle.
        void CaptureLive()
        {
            if (RecapUi.Open is not PanelHandle handle) return;
            RecapView later = sample.Advance();
            handle.Tabs.CurrentTab = giftsCase != null ? 4 : 0;
            RecapUi.Apply(later);
            Later.Run(1.2, () =>
            {
                Image screen = ((SceneTree)Engine.GetMainLoop()).Root.GetTexture().GetImage();
                screen.SavePng(Path.Combine(dataDir, $"preview-{TabNames.Length + 1}-live.png"));
                PngExporter.Save(SummaryCard.Create(later, sample.Icons), SummaryCard.Width,
                    Path.Combine(dataDir, $"preview-{TabNames.Length + 2}-export.png"), error =>
                    {
                        if (error != null) Tracker.Note($"preview export failed: {error}");
                        SaveShare(dataDir, "preview-share.png", later, sample.Icons, () =>
                        {
                            RecapUi.Hide();
                            CaptureTopBar(dataDir, () => CapturePad(dataDir, sample, () => Tracker.Note("preview done")));
                        });
                    });
            });
        }

        void CaptureTab(int index)
        {
            // A resize replaces the recap, so look it up each time.
            if (RecapUi.Open is not PanelHandle handle) return; // someone closed the preview: stop quietly
            if (index >= TabNames.Length)
            {
                CaptureLive();
                return;
            }
            handle.Tabs.CurrentTab = index;
            if (TabNames[index] == "timeline")
            {
                Later.Run(0.5, () =>
                {
                    if (RecapUi.Open is PanelHandle open) SimulateHover(open.Tabs);
                });
                // The idle real cursor can take hover back a frame later; open the readout directly for the screenshot.
                Later.Run(0.75, () => TimelineTab.PreviewShowFight?.Invoke(sample.View.FightPoints.Count * 2 / 3));
            }
            Later.Run(0.9, () =>
            {
                Image screen = ((SceneTree)Engine.GetMainLoop()).Root.GetTexture().GetImage();
                screen.SavePng(Path.Combine(dataDir, $"preview-{index + 1}-{TabNames[index]}.png"));
                CaptureTab(index + 1);
            });
        }
    }

    /// <summary>Checks timer text and neighboring geometry in the real recap, only for the timer preview flag.</summary>
    private static async void CheckTimer(string dataDir, Sample sample)
    {
        PanelHandle? handle = null;
        try
        {
            RunFacts facts = sample.View.Facts
                ?? throw new InvalidOperationException("timer preview needs run facts");
            RecapView At(long seconds) => sample.View with
            {
                Facts = facts with { Seconds = seconds }
            };
            handle = RecapUi.ShowView(At(60), sample.Icons, new CardVisuals(sample.CardFor));
            Label label = (Label)handle.Root.FindChild("RecapTimerText", true, false);
            Control team = (Control)handle.Root.FindChild("RecapTeamStat", true, false);
            Control timer = (Control)handle.Root.FindChild("RecapTimerStat", true, false);
            if (label == null || team == null || timer == null)
                throw new InvalidOperationException("timer preview controls missing");

            async Task<Vector2> Read(long seconds)
            {
                if (RecapUi.Open != handle)
                    throw new InvalidOperationException("timer preview closed or resized; rerun at the new size");
                RecapUi.Apply(At(seconds));
                Vector2 geometry = await SettleTimer(handle.Root, label, team);
                string expected = RecapTexts.Duration(seconds);
                if (label.Text != expected || timer.Visible != (expected.Length > 0))
                    throw new InvalidOperationException("timer preview text/visibility mismatch");
                if (expected.Length > 0 && label.Size.X + 0.5f < Kit.Measure(label))
                    throw new InvalidOperationException("timer text exceeds its label");
                Tracker.Note($"timer preview: {seconds}s text={label.Text} width={geometry.X} teamX={geometry.Y}");
                return geometry;
            }

            Vector2 baseline = await Read(60);
            long[] boundaries = { 61, 60, 599, 600, 3599, 3600, 35999, 36000, 359999, 1 };
            long[] sweep = Enumerable.Range(0, 60).Select(i => 60L + i)
                .Concat(Enumerable.Range(0, 60).Select(i => 35940L + i)).ToArray();
            foreach (long seconds in boundaries.Concat(sweep).Concat(sweep.Reverse()))
                RequireTimerStable(baseline, await Read(seconds), seconds);

            await Read(36000);
            ((SceneTree)Engine.GetMainLoop()).Root.GetTexture().GetImage()
                .SavePng(Path.Combine(dataDir, "preview-timer-normal.png"));

            Vector2 expanded = await Read(360000); // 100:00:00: one growth is allowed
            if (expanded.X + 0.5f < baseline.X)
                throw new InvalidOperationException("timer width shrank on hour expansion");
            foreach (long seconds in new long[] { 360001, 360008, 360059, 360060, 60, 61 })
                RequireTimerStable(expanded, await Read(seconds), seconds);

            await Read(0); // visibility transitions are deliberately outside the stability assertion
            RecapUi.Apply(sample.View with { Facts = null });
            await SettleTimer(handle.Root, label, team);
            if (timer.Visible) throw new InvalidOperationException("missing facts must hide timer");
            RequireTimerStable(expanded, await Read(61), 61);
            ((SceneTree)Engine.GetMainLoop()).Root.GetTexture().GetImage()
                .SavePng(Path.Combine(dataDir, "preview-timer.png"));
            Tracker.Note("timer preview PASS");
        }
        catch (Exception e)
        {
            Tracker.LogError("timer preview FAIL", e);
        }
        finally
        {
            if (handle != null && RecapUi.Open == handle) RecapUi.Hide();
        }
    }

    private static void RequireTimerStable(Vector2 expected, Vector2 actual, long seconds)
    {
        if (Math.Abs(expected.X - actual.X) > 0.5f || Math.Abs(expected.Y - actual.Y) > 0.5f)
            throw new InvalidOperationException($"timer moved at {seconds}s: {expected} -> {actual}");
    }

    private static async Task<Vector2> SettleTimer(Control root, Label label, Control team)
    {
        // ShowView attaches its first CanvasLayer deferred, so the panel may not have a tree until the next frame.
        var tree = (SceneTree)Engine.GetMainLoop();
        Vector2 previous = new(float.NaN, float.NaN);
        int stable = 0;
        for (int frame = 0; frame < 30; frame++)
        {
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            if (!GodotObject.IsInstanceValid(root) || !root.IsInsideTree())
                throw new InvalidOperationException("timer preview panel closed");
            Vector2 current = new(label.Size.X, team.GlobalPosition.X);
            stable = current == previous ? stable + 1 : 0;
            if (stable >= 3) return current;
            previous = current;
        }
        throw new InvalidOperationException("timer layout did not settle within 30 frames");
    }

    /// <summary>
    /// The game's real top bar with the recap button added the way a run adds it, at rest and hovered. The bar isn't set
    /// up for a run here, so its labels show placeholders, and its own start-up logs an error when it can't find the
    /// run's screens (the buttons are ready before that).
    /// </summary>
    private static void CaptureTopBar(string dataDir, Action done)
    {
        Window root = ((SceneTree)Engine.GetMainLoop()).Root;
        var layer = new CanvasLayer { Layer = 101, Name = "WhoCarriedPreviewTopBar" };
        root.AddChild(layer);
        NTopBar bar = ResourceLoader.Load<PackedScene>("res://scenes/ui/top_bar.tscn").Instantiate<NTopBar>();
        layer.AddChild(bar);
        Control? button = TopBarButton.AddTo(bar);
        if (button == null)
        {
            Tracker.Note("top bar preview: no button (icon failed, see the log)");
            layer.QueueFree();
            done();
            return;
        }
        Later.Run(0.8, () =>
        {
            Control podium = button.GetChild<Control>(0);
            Control mapIcon = bar.Map.GetNode<Control>("Control/Icon");
            Tracker.Note($"top bar preview: podium box {podium.GetGlobalRect()}, map icon box {mapIcon.GetGlobalRect()}");
            (((TextureRect)podium).Texture as ImageTexture)?.GetImage().SavePng(Path.Combine(dataDir, "preview-topbar-icon.png"));
            root.GetTexture().GetImage().SavePng(Path.Combine(dataDir, "preview-10-topbar.png"));
            button.EmitSignal(Control.SignalName.MouseEntered);
            Later.Run(0.8, () =>
            {
                root.GetTexture().GetImage().SavePng(Path.Combine(dataDir, "preview-11-topbar-hover.png"));
                button.EmitSignal(Control.SignalName.MouseExited);
                layer.QueueFree();
                done();
            });
        });
    }

    /// <summary>
    /// Presses controller buttons the way a pad would (raw joypad events, through the game's bindings): RB to the next
    /// tab, the d-pad on the scoreboard's cards, a held left on the Timeline, B to close, then the podium selected on
    /// the top bar. Logs what each press did and whether the game is in controller mode (it only switches while the
    /// game window has focus).
    /// </summary>
    private static void CapturePad(string dataDir, Sample sample, Action done)
    {
        Window root = ((SceneTree)Engine.GetMainLoop()).Root;
        PadInput.Diagnostics = true;
        PanelHandle handle = RecapUi.ShowView(sample.View, sample.Icons, new CardVisuals(sample.CardFor));
        void Press(JoyButton button, bool down = true) => Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = button, Pressed = down });
        void Tap(JoyButton button)
        {
            Press(button);
            Press(button, down: false);
        }
        void Shot(string name) => root.GetTexture().GetImage().SavePng(Path.Combine(dataDir, name));

        // Injected presses are handled on the next frame, so each step reports the previous one's result.
        Later.Run(1.0, () =>
        {
            Tap(JoyButton.DpadDown); // the first press after the mouse switches the game to controller mode
            Tap(JoyButton.RightShoulder); // in the same frame: must still reach the recap
        });
        Later.Run(2.0, () =>
        {
            Tracker.Note($"preview pad: controller mode {PadInput.ControllerMode}, focus on {root.GuiGetFocusOwner()?.Name}, " +
                         $"after RB tab {handle.Tabs.CurrentTab} (1 expected)");
            Shot("preview-12-pad-tab.png");
            Tap(JoyButton.LeftShoulder);
            Tap(JoyButton.DpadRight);
            Tap(JoyButton.DpadRight);
        });
        Later.Run(3.0, () =>
        {
            Tracker.Note($"preview pad: after LB tab {handle.Tabs.CurrentTab} (0 expected), last {PadInput.LastCommand}");
            Shot("preview-13-pad-card.png");
            handle.Tabs.CurrentTab = 5; // Timeline (Support now sits at 4)
            // Timed from here, not from the start: saving a screenshot takes a noticeable part of a second.
            Later.Run(0.3, () =>
            {
                Press(JoyButton.DpadLeft); // held: the press selects the latest fight, then repeats from 400 ms
                Later.Run(0.7, () => Press(JoyButton.DpadLeft, down: false));
                Later.Run(1.3, () =>
                {
                    Shot("preview-14-pad-fight.png");
                    Tap(JoyButton.B);
                    Later.Run(0.4, () =>
                    {
                        Tracker.Note($"preview pad: after B, last {PadInput.LastCommand}, recap open {GodotObject.IsInstanceValid(handle.Root) && handle.Root.IsInsideTree()}");
                        CapturePodiumFocus(dataDir, done);
                    });
                });
            });
        });
    }

    /// <summary>The podium selected with the controller: grown, brightened, with its tooltip.</summary>
    private static void CapturePodiumFocus(string dataDir, Action done)
    {
        Window root = ((SceneTree)Engine.GetMainLoop()).Root;
        var layer = new CanvasLayer { Layer = 101, Name = "WhoCarriedPreviewTopBarFocus" };
        root.AddChild(layer);
        NTopBar bar = ResourceLoader.Load<PackedScene>("res://scenes/ui/top_bar.tscn").Instantiate<NTopBar>();
        layer.AddChild(bar);
        Control? button = TopBarButton.AddTo(bar);
        Later.Run(0.8, () =>
        {
            button?.GrabFocus();
            Tracker.Note($"preview pad: podium focused {button?.HasFocus()}, controller mode {PadInput.ControllerMode}, " +
                         $"left neighbour {button?.FocusNeighborLeft}");
            Later.Run(0.8, () =>
            {
                root.GetTexture().GetImage().SavePng(Path.Combine(dataDir, "preview-15-podium-focus.png"));
                layer.QueueFree();
                PadInput.Diagnostics = false;
                done();
            });
        });
    }

    /// <summary>
    /// "close" in the flag: in English and then Chinese, hovers the hotkey cap and the close key's cap with a pushed
    /// mouse, requires both to light gold the same way, then clicks the close key's cap and requires the recap to close.
    /// Saves preview-close-{language}.png with the Esc cap hovered. The game's language is put back afterwards.
    /// </summary>
    private static async void CheckCloseKey(string dataDir, Sample sample)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        string original = LocManager.Instance.Language;
        async Task Frames(int count)
        {
            for (int i = 0; i < count; i++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
        void Push(Viewport viewport, InputEvent input) => viewport.PushInput(input, inLocalCoords: true);
        void Move(Viewport viewport, Vector2 at) =>
            Push(viewport, new InputEventMouseMotion { Position = at, GlobalPosition = at });
        // Gold text pixels inside the cap: its idle text is pale or faint, never gold.
        int GoldPixels(Control cap)
        {
            Image screen = tree.Root.GetTexture().GetImage();
            // The screenshot is in window pixels; the cap's rect is in the scaled canvas.
            Transform2D toScreen = tree.Root.GetFinalTransform() * cap.GetGlobalTransformWithCanvas();
            Vector2 from = toScreen * Vector2.Zero, to = toScreen * cap.Size;
            int gold = 0;
            for (int y = Math.Max(0, (int)from.Y); y < Math.Min(screen.GetHeight(), (int)to.Y); y++)
                for (int x = Math.Max(0, (int)from.X); x < Math.Min(screen.GetWidth(), (int)to.X); x++)
                {
                    Color c = screen.GetPixel(x, y);
                    if (Math.Abs(c.R - RecapTheme.Gold.R) < 0.12f && Math.Abs(c.G - RecapTheme.Gold.G) < 0.12f
                        && Math.Abs(c.B - RecapTheme.Gold.B) < 0.15f) gold++;
                }
            return gold;
        }
        async Task<(bool Hovered, int Idle, int Lit)> Hover(Control cap, Vector2 away)
        {
            Viewport viewport = cap.GetViewport();
            Move(viewport, away);
            await Frames(3);
            int idle = GoldPixels(cap);
            Move(viewport, cap.GetGlobalRect().GetCenter());
            await Frames(3);
            bool hovered = viewport.GuiGetHoveredControl() == cap && ((BaseButton)cap).GetDrawMode() == BaseButton.DrawMode.Hover;
            return (hovered, idle, GoldPixels(cap));
        }

        bool passed = true;
        try
        {
            foreach (string language in new[] { "eng", "zhs" })
            {
                LocManager.Instance.SetLanguage(language);
                PanelHandle handle = RecapUi.ShowView(sample.View, sample.Icons, new CardVisuals(sample.CardFor));
                await Frames(10);
                if (handle.Root.FindChild("RecapCloseKey", true, false) is not Button closeKey)
                    throw new InvalidOperationException($"{language}: no close key cap (the game's cancel key couldn't be read)");
                Vector2 away = handle.Tabs.GetGlobalRect().GetCenter();
                (bool hotkeyHovered, int hotkeyIdle, int hotkeyLit) = await Hover(handle.Hotkey.Cap, away);
                (bool closeHovered, int closeIdle, int closeLit) = await Hover(closeKey, away);
                tree.Root.GetTexture().GetImage().SavePng(Path.Combine(dataDir, $"preview-close-{language}.png"));
                bool lit = closeHovered && closeLit > closeIdle + 20;
                Tracker.Note($"close preview {language}: hotkey cap '{handle.Hotkey.Cap.Text}' hovered {hotkeyHovered} gold {hotkeyIdle}->{hotkeyLit}; " +
                             $"close cap '{closeKey.Text}' at {closeKey.GetGlobalRect()} hovered {closeHovered} gold {closeIdle}->{closeLit}");

                Vector2 at = closeKey.GetGlobalRect().GetCenter();
                Push(closeKey.GetViewport(), new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = true });
                Push(closeKey.GetViewport(), new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = MouseButton.Left, Pressed = false });
                await Frames(5);
                bool closed = RecapUi.Open == null;
                Tracker.Note($"close preview {language}: lights on hover {lit}, click closes {closed}");
                passed &= lit && closed;
                if (RecapUi.Open != null) RecapUi.Hide();
                await Frames(5);
            }
        }
        catch (Exception e)
        {
            passed = false;
            Tracker.LogError("close preview", e);
        }
        finally
        {
            LocManager.Instance.SetLanguage(original);
            if (RecapUi.Open != null) RecapUi.Hide();
        }
        Tracker.Note($"close preview {(passed ? "PASS" : "FAIL")}");
    }

    /// <summary>
    /// "steam" in the flag: keeps the rendered card as steam-reference.png (to compare with Steam's copy), then
    /// presses the recap's own Save and screenshots its status. Adds one screenshot to the Steam library per run.
    /// </summary>
    private static void CheckSteam(string dataDir, Sample sample)
    {
        Tracker.Note($"preview steam: available {SteamScreenshot.Available}");
        PngExporter.Save(SummaryCard.Create(sample.View, sample.Icons), SummaryCard.Width,
            Path.Combine(dataDir, "steam-reference.png"), error =>
            {
                Tracker.Note($"preview steam: reference {error ?? "saved"}");
                PanelHandle handle = RecapUi.ShowView(sample.View, sample.Icons, new CardVisuals(sample.CardFor));
                handle.Save();
                // Two shots: the message while it is up, and the bar once it has reverted. The message clears after
                // four seconds, so a single shot at six only ever caught the empty bar — and the message's own
                // placement, clear of Close, is the thing worth looking at.
                Later.Run(2, () =>
                {
                    ((SceneTree)Engine.GetMainLoop()).Root.GetTexture().GetImage().SavePng(Path.Combine(dataDir, "preview-steam-message.png"));
                    Tracker.Note($"preview steam: message '{handle.Status.Text}'");
                });
                Later.Run(6, () =>
                {
                    ((SceneTree)Engine.GetMainLoop()).Root.GetTexture().GetImage().SavePng(Path.Combine(dataDir, "preview-steam-status.png"));
                    Tracker.Note($"preview steam: status '{handle.Status.Text}'");
                    RecapUi.Hide();
                    Tracker.Note("preview done");
                });
            });
    }

    /// <summary>Renders the Copy to clipboard picture into the data folder and logs its size, then carries on.</summary>
    private static void SaveShare(string dataDir, string file, RecapView view, Func<string?, Texture2D?> icons, Action then)
    {
        try
        {
            PngExporter.Render(ShareCard.Create(view, icons), ShareCard.PixelWidth, (image, error) =>
            {
                if (image == null)
                {
                    Tracker.Note($"preview share: {file} failed: {error}");
                }
                else
                {
                    string? saveError = PngExporter.SavePng(image, Path.Combine(dataDir, file));
                    Tracker.Note($"preview share: {file} {image.GetWidth()}×{image.GetHeight()} {saveError ?? "saved"}");
                    image.Dispose();
                }
                then();
            }, logAs: "preview share");
        }
        catch (Exception e)
        {
            // Never lets a broken picture stop the rest of the preview: log it and carry on.
            Tracker.LogError("preview share", e);
            Tracker.Note($"preview share: {file} failed: {e.Message}");
            then();
        }
    }

    /// <summary>
    /// "copy" in the flag: Copy to clipboard for real, on a sample whose first player has a long name. Saves the picture
    /// (preview-copy-share.png, and a mid-run one as preview-share-midrun.png). Clicks the button and closes the recap
    /// straight away, which must not throw; then opens it again and double-clicks, which must copy once. Screenshots the
    /// Copied button and the status line (preview-copy.png), and reads the clipboard back. Then puts a failed copy's
    /// message in the status line and screenshots the bar again (preview-copy-failed.png). Overwrites the clipboard.
    /// </summary>
    private static void CheckCopy(string dataDir, Sample sample)
    {
        SaveShare(dataDir, "preview-share-midrun.png", sample.View with { Victory = null }, sample.Icons, () =>
            SaveShare(dataDir, "preview-copy-share.png", sample.View, sample.Icons, () =>
            {
                RecapUi.ShowView(sample.View, sample.Icons, new CardVisuals(sample.CardFor)).Copy();
                RecapUi.Hide();
                Later.Run(2.5, () =>
                {
                    PanelHandle handle = RecapUi.ShowView(sample.View, sample.Icons, new CardVisuals(sample.CardFor));
                    handle.Copy();
                    handle.Copy(); // a double-click: mod.log gains one copy line for the two
                    // A copy takes about half a second; "Copied" then shows for two, the status line for four.
                    Later.Run(1.5, () =>
                    {
                        Window root = ((SceneTree)Engine.GetMainLoop()).Root;
                        root.GetTexture().GetImage().SavePng(Path.Combine(dataDir, "preview-copy.png"));
                        Tracker.Note($"preview copy: status '{handle.Status.Text}'");
                        ReadBack();
                        // The failure message, as a failed copy shows it: the longest thing the status line says, and
                        // the one a working clipboard never shows. Laid out, it must read whole, clear of the bar's
                        // other words.
                        handle.Status.Text = RecapUi.CopyFailedMessage();
                        Later.Run(0.3, () =>
                        {
                            root.GetTexture().GetImage().SavePng(Path.Combine(dataDir, "preview-copy-failed.png"));
                            RecapUi.Hide();
                            Tracker.Note("preview done");
                        });
                    });
                });
            }));
    }

    /// <summary>What's on the clipboard now: its formats (on Windows), and the size of the picture Godot reads from it.</summary>
    private static void ReadBack()
    {
        Tracker.Note($"preview copy: formats {ImageClipboard.Describe()}");
        using Image? back = DisplayServer.ClipboardHasImage() ? DisplayServer.ClipboardGetImage() : null;
        Tracker.Note($"preview copy: read back {(back == null ? "nothing" : $"{back.GetWidth()}×{back.GetHeight()}")}");
    }

    // ------------------------------------------------------------------ run history ("history", or "history zhs")

    /// <summary>
    /// "history" in the flag: the run history page on about 46 made-up runs held in memory (nothing is read or written
    /// but the screenshots), driven the way a click or the controller would. Saves preview-history-1-list.png to
    /// preview-history-10-old-run.png and logs the filter counts, each filter's x before and after a change (PASS when
    /// none moved) and the older run's top row. The game's language is put back afterwards.
    /// </summary>
    /// <summary>
    /// "history pad": the controller pass, with raw joypad presses through the player's bindings, as a pad sends them.
    /// On the page: down twice, RB onto the filters and along them, Y on Co-op, RB to More and Y to open it, down and
    /// Y to pick, B to put the mark away, then Y to open the chosen run and B to go back. Then an older run's recap:
    /// X for Run history and View for Back to latest run. Saves preview-pad-1 … 6 and logs each step with PASS/FAIL.
    /// </summary>
    private static async void CheckHistoryPad(string dataDir, Sample sample, CharacterModel[] characters, string startLanguage)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        Window root = tree.Root;
        CanvasLayer? layer = null;
        async Task Wait(double seconds) =>
            await tree.ToSignal(tree.CreateTimer(seconds, true, false, true), SceneTreeTimer.SignalName.Timeout);
        void Shot(string file)
        {
            root.GetTexture().GetImage().SavePng(Path.Combine(dataDir, file));
            Tracker.Note($"pad preview: saved {file}");
        }
        void Press(JoyButton button, bool down) => Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = button, Pressed = down });
        async Task Tap(JoyButton button)
        {
            Press(button, true);
            Press(button, false);
            await Wait(0.35);
        }
        void Check(string what, bool ok, string detail) => Tracker.Note($"pad preview: {what}: {detail} {(ok ? "PASS" : "FAIL")}");
        var said = new List<string>();

        try
        {
            RecapUi.Hide();
            PadInput.Diagnostics = true;
            DateTime today = DateTime.Today;
            IReadOnlyList<RunEntry> runs = HistoryRuns(characters, today);
            var view = new HistoryView { Runs = runs, Latest = runs[0].Name, Selected = runs[0].Name };
            var actions = new HistoryActions(run => said.Add("open " + run.Name), () => said.Add("back"), BackIsClose: false);
            Func<string?, Texture2D?> icons = GameReader.WithPowerIcons(id =>
                GameReader.CharacterById(id) is CharacterModel c ? GameReader.CharacterIcon(c) : null);
            HistoryHandle page = HistoryPage.Create(view, icons, actions, today);
            layer = new CanvasLayer { Layer = 100, Name = "WhoCarriedPreviewHistoryPad" };
            root.AddChild(layer);
            layer.AddChild(page.Root);
            await Wait(1.0);
            IReadOnlyList<RunEntry> Order() => HistoryList.Sort(HistoryList.Filter(view.Runs, view.Filter), view.Sort, view.Descending);

            // Rows: the first press only switches the game to controller mode (the game swallows it); two more move twice.
            await Tap(JoyButton.DpadDown);
            int start = Order().ToList().FindIndex(r => r.Name == view.Selected);
            await Tap(JoyButton.DpadDown);
            await Tap(JoyButton.DpadDown);
            int at = Order().ToList().FindIndex(r => r.Name == view.Selected);
            Check("down twice", at == start + 2, $"controller mode {PadInput.ControllerMode}, focus on {root.GuiGetFocusOwner()?.Name}, selected row {at}");
            Shot("preview-pad-1-rows.png");

            // Filters: RB puts the mark on the first, RB again steps to Co-op, Y presses it.
            await Tap(JoyButton.RightShoulder);
            await Tap(JoyButton.RightShoulder);
            Shot("preview-pad-2-filter-mark.png");
            await Tap(JoyButton.Y);
            await Wait(0.4);
            Check("Y on the second filter", view.Filter.Who == WhoFilter.Coop, $"filter [{view.Filter}]");

            // More: RB along to it (All, Co-op, Solo, Victories, Defeats, three teammates, More), Y opens it.
            for (int i = 0; i < 7; i++) await Tap(JoyButton.RightShoulder);
            await Tap(JoyButton.Y);
            await Wait(0.4);
            Check("Y on More", HistoryFilters.MenuOpen, $"menu open {HistoryFilters.MenuOpen}, {HistoryFilters.MenuEntries.Count} entries");
            await Tap(JoyButton.DpadDown);
            await Tap(JoyButton.DpadDown);
            Shot("preview-pad-3-more.png");
            await Tap(JoyButton.Y);
            await Wait(0.4);
            Check("Y in the menu", !HistoryFilters.MenuOpen && view.Filter.MateId != null, $"menu open {HistoryFilters.MenuOpen}, filter [{view.Filter}]");
            Shot("preview-pad-4-picked.png");

            // B puts the mark away; Y then opens the chosen run; B again goes back.
            await Tap(JoyButton.B);
            await Tap(JoyButton.DpadDown);
            string? chosen = view.Selected;
            await Tap(JoyButton.Y);
            Check("Y on a row", said.Contains("open " + chosen), $"chosen {chosen}, heard [{string.Join(", ", said)}]");
            await Tap(JoyButton.B);
            Check("B with no mark", said.LastOrDefault() == "back", $"heard [{string.Join(", ", said)}]");
            layer.QueueFree();
            layer = null;
            await Wait(0.3);

            // An older run's recap: the two stones show their buttons; X and View press them.
            DateTime started = today.AddDays(-5).AddHours(22).AddMinutes(5);
            string title = Loc.Text("WHO_CARRIED.history.title_old", RecapTexts.Result(sample.View).Text,
                HistoryText.Day(started, today), HistoryText.Time(started));
            PanelHandle recap = RecapUi.ShowView(sample.View, sample.Icons, new CardVisuals(sample.CardFor),
                new RecapChrome(() => said.Add("history"), () => said.Add("latest"), title, Loc.Text("WHO_CARRIED.history.note.no_summary")), started);
            await Wait(1.5);
            await Tap(JoyButton.DpadDown); // controller mode, if the mouse took it back
            await Wait(0.3);
            Tracker.Note($"pad preview: recap in controller mode {PadInput.ControllerMode}");
            Shot("preview-pad-5-recap-buttons.png");
            foreach (string name in new[] { "RecapLatestRun", "RecapRunHistory" })
                Tracker.Note($"pad preview: stone {name} {(recap.Root.FindChild(name, true, false) as Button)?.GetGlobalRect()}, " +
                             $"glyph {(recap.Root.FindChild(name, true, false) as Button)?.Icon != null}");
            await Tap(JoyButton.Back);
            Check("View on an older run", said.LastOrDefault() == "latest", $"heard [{string.Join(", ", said)}]");
            await Tap(JoyButton.X);
            Check("X on the recap", said.LastOrDefault() == "history", $"heard [{string.Join(", ", said)}]");
            Shot("preview-pad-6-after.png");
        }
        catch (Exception e)
        {
            Tracker.LogError("pad preview FAIL", e);
        }
        finally
        {
            PadInput.Diagnostics = false;
            HistoryFilters.CloseMenu();
            if (layer != null && GodotObject.IsInstanceValid(layer)) layer.QueueFree();
            RecapUi.Hide();
            if (startLanguage.Length > 0 && LocManager.Instance.Language != startLanguage) LocManager.Instance.SetLanguage(startLanguage);
            Tracker.Note("history preview done");
        }
    }

    /// <summary>"1920x1080" → that size; anything else → null.</summary>
    private static Vector2I? WindowSize(string option)
    {
        string[] parts = option.Split('x');
        return parts.Length == 2 && int.TryParse(parts[0], out int w) && int.TryParse(parts[1], out int h) && w > 0 && h > 0
            ? new Vector2I(w, h) : null;
    }

    private static async void CheckHistory(string dataDir, Sample sample, CharacterModel[] characters, string startLanguage)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        Window root = tree.Root;
        CanvasLayer? layer = null;
        async Task Frames(int count)
        {
            for (int i = 0; i < count; i++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
        async Task Wait(double seconds) =>
            await tree.ToSignal(tree.CreateTimer(seconds, true, false, true), SceneTreeTimer.SignalName.Timeout);
        void Shot(string file)
        {
            root.GetTexture().GetImage().SavePng(Path.Combine(dataDir, file));
            Tracker.Note($"history preview: saved {file}");
        }

        try
        {
            RecapUi.Hide();
            DateTime today = DateTime.Today;
            IReadOnlyList<RunEntry> runs = HistoryRuns(characters, today);
            IReadOnlyList<Mate> mates = HistoryList.Mates(runs);
            Tracker.Note($"history preview: language {LocManager.Instance.Language}, {runs.Count} runs, {mates.Count} teammate ids " +
                         $"({mates.Count(m => m.Name.Length > 0)} named), top three {string.Join(", ", mates.Take(3).Select(m => $"{m.Name} ({m.Runs})"))}");
            var view = new HistoryView { Runs = runs, Latest = runs[0].Name, Selected = runs[0].Name };
            var actions = new HistoryActions(run => Tracker.Note($"history preview: open pressed on {run.Name}"),
                () => Tracker.Note("history preview: back pressed"), BackIsClose: false);
            Func<string?, Texture2D?> icons = GameReader.WithPowerIcons(id =>
                GameReader.CharacterById(id) is CharacterModel c ? GameReader.CharacterIcon(c) : null);
            HistoryHandle page = HistoryPage.Create(view, icons, actions, today);
            layer = new CanvasLayer { Layer = 100, Name = "WhoCarriedPreviewHistory" };
            root.AddChild(layer);
            layer.AddChild(page.Root);
            await Wait(1.0);

            List<Button> FilterButtons() =>
                page.Root.FindChild("FilterEntries", true, false) is Node row ? Descendants<Button>(row).ToList() : new List<Button>();
            static string Word(Button b) => b.GetChildren().OfType<Label>().FirstOrDefault()?.Text ?? "";
            static float X(Button b) => b.GetGlobalRect().Position.X;
            void LogFilters(string when)
            {
                IEnumerable<string> entries = FilterButtons().Select(b =>
                    $"{string.Join(" ", b.GetChildren().OfType<Label>().Select(l => l.Text))}{(b.Disabled ? " (dimmed)" : "")} x={X(b):0.#}");
                Tracker.Note($"history preview: filters {when} [{view.Filter}] showing {HistoryList.Count(view.Runs, view.Filter)} " +
                             $"of {view.Runs.Count}: {string.Join(" | ", entries)}");
            }
            // A click on a filter (its Pressed signal, as the mouse sends it), then each entry's x before and after.
            async Task<bool> PressFilter(string word, string what)
            {
                List<Button> before = FilterButtons();
                if (before.FirstOrDefault(b => Word(b) == word && !b.Disabled) is not Button target)
                {
                    Tracker.Note($"history preview: no enabled filter '{word}' for {what} FAIL");
                    return false;
                }
                float[] xs = before.Select(X).ToArray();
                target.EmitSignal(BaseButton.SignalName.Pressed);
                await Frames(3); // the row is rebuilt after the click
                await Wait(0.5);
                CompareX(what, xs, FilterButtons().Select(X).ToArray());
                LogFilters("after " + what);
                return true;
            }

            LogFilters("at the start");
            Shot("preview-history-1-list.png");
            CheckHistoryRows(page.Root, "at the start");
            CheckSixPlayers(page.Root);

            // 2: Co-op, Victories and the top teammate.
            await PressFilter(Loc.Text("WHO_CARRIED.history.who.coop"), "Co-op");
            await PressFilter(Loc.Text("WHO_CARRIED.history.result.victories"), "Victories");
            List<Mate> top = mates.Take(HistoryList.TopMates).ToList();
            string topWord = HistoryText.Name(top[0].Name);
            if (FilterButtons().Any(b => Word(b) == topWord && !b.Disabled)) await PressFilter(topWord, "the top teammate");
            else if (top.Skip(1).FirstOrDefault(m => FilterButtons().Any(b => Word(b) == HistoryText.Name(m.Name) && !b.Disabled)) is Mate next)
            {
                Tracker.Note($"history preview: the top teammate {topWord} is dimmed under Co-op + Victories; pressing {next.Name}");
                await PressFilter(HistoryText.Name(next.Name), "a top-three teammate");
            }
            else Tracker.Note("history preview: every top-three teammate is dimmed under Co-op + Victories FAIL");
            Shot("preview-history-2-filtered.png");

            // 3: filters cleared, a teammate chosen from "More", then the menu opened again on them.
            string clear = Loc.Text("WHO_CARRIED.history.clear");
            await PressFilter(clear, "Clear filters");
            string moreWord = Loc.Text("WHO_CARRIED.history.more");
            List<Button> beforeMenu = FilterButtons();
            float[] menuXs = beforeMenu.Select(X).ToArray();
            beforeMenu.FirstOrDefault(b => Word(b) == moreWord)?.EmitSignal(BaseButton.SignalName.Pressed);
            await Frames(2);
            Tracker.Note($"history preview: More menu open {HistoryFilters.MenuOpen}, {HistoryFilters.MenuEntries.Count} teammates can be picked " +
                         $"of {Math.Max(0, mates.Count - HistoryList.TopMates)}");
            IReadOnlyList<FilterEntry> menu = HistoryFilters.MenuEntries;
            string? pickedKey = menu.Count == 0 ? null : menu[Math.Min(2, menu.Count - 1)].Key;
            for (int i = 0; i < 3; i++) page.Command(PadCommand.Down); // the controller's way: the third teammate marked
            page.Command(PadCommand.Save);
            await Frames(3);
            await Wait(0.5);
            Mate? picked = mates.FirstOrDefault(m => "mate:" + m.Id == pickedKey);
            Tracker.Note($"history preview: picked {picked?.Name ?? "nobody"} from More, filter now [{view.Filter}], menu open {HistoryFilters.MenuOpen}");
            CompareX("a teammate from More", menuXs, FilterButtons().Select(X).ToArray());
            LogFilters("after a teammate from More");
            if (picked != null)
                FilterButtons().FirstOrDefault(b => Word(b) == HistoryText.Name(picked.Name))?.EmitSignal(BaseButton.SignalName.Pressed);
            await Wait(0.5);
            Tracker.Note($"history preview: More menu open again {HistoryFilters.MenuOpen}");
            Shot("preview-history-3-more.png");
            HistoryFilters.CloseMenu();
            await Frames(2);

            // 4: sorted by Floor, then back to Started with two date groups collapsed.
            await PressFilter(clear, "Clear filters again");
            Click(HeadingCell(page.Root, Loc.Text("WHO_CARRIED.history.col.floor")), "the Floor heading");
            await Wait(0.5);
            CheckHistoryRows(page.Root, "sorted by Floor");
            Tracker.Note($"history preview: sorted by {view.Sort}, descending {view.Descending}");
            Click(HeadingCell(page.Root, Loc.Text("WHO_CARRIED.history.col.started")), "the Started heading");
            await Wait(0.5);
            Tracker.Note($"history preview: sorted by {view.Sort}, descending {view.Descending}");
            foreach (DateGroupKind kind in new[] { DateGroupKind.Yesterday, DateGroupKind.Last7Days })
            {
                string group = HistoryText.Group(new DateGroup(kind), today);
                Label? word = Descendants<Label>(page.Root).FirstOrDefault(l => string.Equals(l.Text, group, StringComparison.OrdinalIgnoreCase));
                Click(word == null ? null : Ancestor<Panel>(word), $"the {group} heading");
                await Wait(0.4);
            }
            Tracker.Note($"history preview: collapsed {string.Join(", ", view.Collapsed.Select(g => g.Kind))}");
            Shot("preview-history-4-collapsed.png");

            // 5: hovering the long name (the tooltip shows when a name is cut).
            view.Collapsed.Clear();
            page.Refresh();
            await Wait(0.4);
            Label? longName = Descendants<Label>(page.Root)
                .Where(l => l.Text == LongName && l.IsVisibleInTree() && Ancestor<ScrollContainer>(l) != null)
                .OrderByDescending(l => Kit.Measure(l) > l.Size.X + 1)
                .FirstOrDefault();
            if (longName == null)
            {
                Tracker.Note("history preview: the long name isn't in the list FAIL");
            }
            else
            {
                Ancestor<ScrollContainer>(longName)!.EnsureControlVisible(longName);
                await Wait(0.4);
                longName.EmitSignal(Control.SignalName.MouseEntered);
                await Frames(2);
                // The idle real cursor can take hover back a frame later: say it again just before the screenshot.
                longName.EmitSignal(Control.SignalName.MouseEntered);
                await Frames(2);
                PanelContainer? tipBox = page.Root.GetChildren().OfType<PanelContainer>().FirstOrDefault(p => p.ZIndex == 10);
                Tracker.Note($"history preview: long name at {longName.GetGlobalRect()}, text {Kit.Measure(longName):0.#} wide in {longName.Size.X:0.#} " +
                             $"(cut {Kit.Measure(longName) > longName.Size.X + 1}); tooltip shown {tipBox?.Visible} at {tipBox?.GetGlobalRect()}");
            }
            Shot("preview-history-5-tooltip.png");
            longName?.EmitSignal(Control.SignalName.MouseExited);

            // 5b: hovering a crowned player's label (the share shows under the name).
            Label? crowned = Descendants<Control>(page.Root)
                .Where(c => c.Name.ToString() == "Crown" && c.IsVisibleInTree() && Ancestor<ScrollContainer>(c) != null)
                .Select(c => c.GetParent().GetParent().GetChildren().OfType<Label>().FirstOrDefault())
                .FirstOrDefault(l => l != null);
            if (crowned == null)
            {
                Tracker.Note("history preview: no crowned label in the list FAIL");
            }
            else
            {
                Ancestor<ScrollContainer>(crowned)!.EnsureControlVisible(crowned);
                await Wait(0.4);
                crowned.EmitSignal(Control.SignalName.MouseEntered);
                await Frames(2);
                crowned.EmitSignal(Control.SignalName.MouseEntered);
                await Frames(2);
                PanelContainer? crownTip = page.Root.GetChildren().OfType<PanelContainer>().FirstOrDefault(p => p.ZIndex == 10);
                Tracker.Note($"history preview: crown tooltip on '{crowned.Text}' shown {crownTip?.Visible} ({(crownTip?.Visible == true ? "PASS" : "FAIL")})");
            }
            Shot("preview-history-5b-crown.png");
            crowned?.EmitSignal(Control.SignalName.MouseExited);

            // 6 and 7: the run with no run.json, and the one that can't be read, chosen as the controller would.
            async Task Choose(Func<RunEntry, bool> which, string what, string file)
            {
                IReadOnlyList<RunEntry> order = HistoryList.Sort(HistoryList.Filter(view.Runs, view.Filter), view.Sort, view.Descending);
                int to = order.ToList().FindIndex(r => which(r));
                int from = order.ToList().FindIndex(r => r.Name == view.Selected);
                if (to < 0)
                {
                    Tracker.Note($"history preview: no {what} run in the list FAIL");
                    return;
                }
                for (int i = from; i != to; i += Math.Sign(to - from))
                    page.Command(to > from ? PadCommand.Down : PadCommand.Up);
                await Wait(0.5);
                Tracker.Note($"history preview: chose the {what} run {view.Selected} ({(view.Selected == order[to].Name ? "PASS" : "FAIL")})");
                Shot(file);
            }
            await Choose(r => !r.HasInfo && r.Result != RunResult.Unreadable, "no-details", "preview-history-6-nodetails.png");
            await Choose(r => r.Result == RunResult.Unreadable, "unreadable", "preview-history-7-unreadable.png");

            // 8 and 9: one run kept, and none.
            view.Runs = new[] { runs[0] };
            view.Filter = new HistoryFilter();
            view.Selected = null;
            view.Scroll = 0;
            page.Refresh();
            await Wait(0.6);
            LogFilters("with one run");
            Shot("preview-history-8-one.png");
            view.Runs = Array.Empty<RunEntry>();
            view.Selected = null;
            view.Reading = false;
            page.Refresh();
            await Wait(0.6);
            Shot("preview-history-9-none.png");
            layer.QueueFree();
            layer = null;
            await Frames(3);

            // 10: the sample recap opened as an older run is (both buttons, the older run's title, the no-details note).
            DateTime started = today.AddDays(-5).AddHours(22).AddMinutes(5);
            string title = Loc.Text("WHO_CARRIED.history.title_old", RecapTexts.Result(sample.View).Text,
                HistoryText.Day(started, today), HistoryText.Time(started));
            string note = Loc.Text("WHO_CARRIED.history.note.no_summary");
            PanelHandle recap = RecapUi.ShowView(sample.View, sample.Icons, new CardVisuals(sample.CardFor),
                new RecapChrome(() => Tracker.Note("history preview: Run history pressed"),
                    () => Tracker.Note("history preview: Back to latest run pressed"), title, note), started);
            await Wait(1.5);
            LogOlderRunTop(recap, note);
            Shot("preview-history-10-old-run.png");
        }
        catch (Exception e)
        {
            Tracker.LogError("history preview FAIL", e);
        }
        finally
        {
            HistoryFilters.CloseMenu();
            if (layer != null && GodotObject.IsInstanceValid(layer)) layer.QueueFree();
            RecapUi.Hide();
            if (startLanguage.Length > 0 && LocManager.Instance.Language != startLanguage) LocManager.Instance.SetLanguage(startLanguage);
            Tracker.Note("history preview done");
        }
    }

    /// <summary>Logs each filter's x before and after a change, and PASS when none of the entries there before moved.</summary>
    private static void CompareX(string what, float[] before, float[] after)
    {
        int shared = Math.Min(before.Length, after.Length);
        bool same = Enumerable.Range(0, shared).All(i => Math.Abs(before[i] - after[i]) <= 0.5f);
        string Xs(float[] xs) => string.Join(", ", xs.Select(x => x.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)));
        Tracker.Note($"history preview: filter x for {what}: before [{Xs(before)}] after [{Xs(after)}] " +
                     $"({before.Length} -> {after.Length} entries) {(same ? "PASS" : "FAIL")}");
    }

    /// <summary>A click on a heading or a date group, as the mouse sends it to the control's own input.</summary>
    private static void Click(Control? control, string what)
    {
        if (control == null)
        {
            Tracker.Note($"history preview: {what} not found FAIL");
            return;
        }
        control.EmitSignal(Control.SignalName.GuiInput, new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true });
    }

    /// <summary>
    /// The rows' grid, on every row that shows: portraits one size on one centre line, equal gaps between slots, labels
    /// on one line, the first portrait under the "Who played" heading, and at most one crown, always on a portrait.
    /// </summary>
    private static void CheckHistoryRows(Control page, string when)
    {
        int rows = 0, failed = 0;
        void Fail(string what)
        {
            failed++;
            Tracker.Note($"history preview: rows {when}: {what} FAIL");
        }
        Label? heading = Descendants<Label>(page)
            .FirstOrDefault(l => string.Equals(l.Text, Loc.Text("WHO_CARRIED.history.col.who"), StringComparison.OrdinalIgnoreCase));
        foreach (HBoxContainer who in Descendants<HBoxContainer>(page).Where(h => h.Name.ToString() == "Who" && h.IsVisibleInTree()))
        {
            List<Control> slots = who.GetChildren().OfType<Control>().ToList();
            List<Control> faces = Descendants<Control>(who).Where(c => c.Name.ToString() is "Face" or "More").ToList();
            if (faces.Count == 0) continue;
            rows++;
            float centre = faces[0].GetGlobalRect().GetCenter().Y;
            if (faces.Any(f => Math.Abs(f.GetGlobalRect().GetCenter().Y - centre) > 0.5f)) Fail("portraits aren't on one centre line");
            if (faces.Any(f => Math.Abs(f.Size.X - faces[0].Size.X) > 0.5f)) Fail("portraits aren't one size");
            for (int i = 2; i < slots.Count; i++)
            {
                float first = slots[1].GlobalPosition.X - slots[0].GetGlobalRect().End.X;
                float gap = slots[i].GlobalPosition.X - slots[i - 1].GetGlobalRect().End.X;
                if (Math.Abs(gap - first) > 0.5f) Fail($"gap {i} is {gap:0.#}, the first is {first:0.#}");
            }
            List<Label> labels = slots.Select(s => s.GetChildren().OfType<Label>().FirstOrDefault()).Where(l => l != null).Select(l => l!).ToList();
            if (labels.Any(l => Math.Abs(l.GlobalPosition.Y - labels[0].GlobalPosition.Y) > 0.5f)) Fail("labels aren't on one line");
            if (heading != null && Math.Abs(faces[0].GlobalPosition.X - heading.GlobalPosition.X) > 1f)
                Fail($"the first portrait is at {faces[0].GlobalPosition.X:0.#}, the heading at {heading.GlobalPosition.X:0.#}");
            List<Control> crowns = Descendants<Control>(who).Where(c => c.Name.ToString() == "Crown").ToList();
            if (crowns.Count > 1) Fail($"{crowns.Count} crowns in one row");
            if (crowns.Any(c => c.GetParent().Name.ToString() != "Face")) Fail("a crown that isn't on a portrait");
        }
        Tracker.Note($"history preview: rows {when}: {rows} rows checked, {failed} problems {(rows > 0 && failed == 0 ? "PASS" : "FAIL")}");
    }

    /// <summary>The six-player sample row: its top dealer (Ash, fifth) has a slot and the crown; Sam gave up the slot.</summary>
    private static void CheckSixPlayers(Control page)
    {
        HBoxContainer? crowded = Descendants<HBoxContainer>(page)
            .FirstOrDefault(h => h.Name.ToString() == "Who" && Descendants<Control>(h).Any(c => c.Name.ToString() == "More"));
        List<string> shown = crowded == null ? new List<string>() : Descendants<Label>(crowded).Select(l => l.Text).ToList();
        Control? crown = crowded == null ? null : Descendants<Control>(crowded).FirstOrDefault(c => c.Name.ToString() == "Crown");
        string? crownedName = crown?.GetParent().GetParent().GetChildren().OfType<Label>().FirstOrDefault()?.Text;
        Tracker.Note($"history preview: six players: shown [{string.Join(", ", shown)}], crown on {crownedName ?? "nobody"} " +
                     $"({(crownedName == "Ash" && !shown.Contains("Sam") ? "PASS" : "FAIL")})");
    }

    /// <summary>A sorting heading's clickable cell, found by its word (the headings are in capitals).</summary>
    private static Control? HeadingCell(Control page, string word)
    {
        Label? label = Descendants<Label>(page).FirstOrDefault(l => string.Equals(l.Text, word, StringComparison.OrdinalIgnoreCase));
        for (Node? n = label?.GetParent(); n != null; n = n.GetParent())
            if (n is Control { MouseFilter: Control.MouseFilterEnum.Stop } cell) return cell;
        return null;
    }

    /// <summary>The older run's top row: where each stone sits against the stage, the note, and where the tab's content begins.</summary>
    private static void LogOlderRunTop(PanelHandle recap, string note)
    {
        if (recap.Root.FindChild("RecapLatestRun", true, false) is not Button latest || latest.GetParent() is not Control nav
            || nav.GetParent() is not Control stage)
        {
            Tracker.Note("history preview: older run's Back to latest run button not found FAIL");
            return;
        }
        Rect2 stageRect = stage.GetGlobalRect();
        var stones = new List<(string Word, Button? Button)>();
        foreach (string key in new[] { "WHO_CARRIED.action.copy_image", "WHO_CARRIED.action.save_image", "WHO_CARRIED.history.latest", "WHO_CARRIED.history.open" })
        {
            string word = Loc.Text(key);
            stones.Add((word, nav.GetChildren().OfType<Button>().FirstOrDefault(b => b.Text == word && !b.Flat)));
        }
        foreach ((string word, Button? button) in stones)
            Tracker.Note($"history preview: older run stone '{word}' {(button == null ? "not found" : button.GetGlobalRect().ToString())}");
        Button? right = stones.Select(s => s.Button).OfType<Button>().MaxBy(b => b.GetGlobalRect().End.X);
        float end = right?.GetGlobalRect().End.X ?? float.NaN;
        bool inside = right != null && end <= stageRect.End.X + 0.5f;
        Tracker.Note($"history preview: stage {stageRect} width {stage.Size.X:0.#}; right-most stone '{right?.Text}' ends at {end:0.#}, " +
                     $"stage ends at {stageRect.End.X:0.#}: inside {(inside ? "PASS" : "FAIL")}");
        Label? noteLabel = Descendants<Label>(recap.Root).FirstOrDefault(l => l.Text.Contains(note));
        Control? tab = recap.Tabs.GetCurrentTabControl();
        Control? highest = tab == null ? null : Descendants<Control>(tab)
            .Where(c => c.IsVisibleInTree() && c.Size.Y > 1 && c.Size.Y < tab.Size.Y * 0.9f)
            .MinBy(c => c.GetGlobalRect().Position.Y);
        float noteBottom = noteLabel?.GetGlobalRect().End.Y ?? float.NaN;
        float contentTop = highest?.GetGlobalRect().Position.Y ?? float.NaN;
        Tracker.Note($"history preview: note {(noteLabel == null ? "not found" : noteLabel.GetGlobalRect().ToString())}; tab {tab?.Name} at " +
                     $"{tab?.GetGlobalRect()}, its content's top {contentTop:0.#} ({highest?.GetType().Name} {highest?.Name}); " +
                     $"on one line {noteLabel?.Size.Y < 30}");
    }

    /// <summary>Every descendant of a type, in tree order (controls made in code have no owner, so FindChildren misses them).</summary>
    private static IEnumerable<T> Descendants<T>(Node node) where T : Node
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is T match) yield return match;
            foreach (T deeper in Descendants<T>(child)) yield return deeper;
        }
    }

    private static T? Ancestor<T>(Node node) where T : Node
    {
        for (Node? n = node.GetParent(); n != null; n = n.GetParent())
            if (n is T match) return match;
        return null;
    }

    /// <summary>
    /// About 46 made-up runs, newest first, as the mockup has them: the four base characters, a long name, a teammate
    /// renamed (Sammich, now Sam), a character whose mod is off, a run with no run.json, one that can't be read, a six-player lobby, and
    /// thirty older runs with 36 more teammates (40 named teammates in all). Ids and names are made up.
    /// </summary>
    private static IReadOnlyList<RunEntry> HistoryRuns(CharacterModel[] characters, DateTime today)
    {
        var looks = new Dictionary<char, (string Id, string Name, string Hex)>();
        for (int i = 0; i < 4; i++)
        {
            CharacterModel c = characters[i % characters.Length];
            looks["gpor"[i]] = (c.Id.Entry, GameReader.CharacterName(c), GameReader.CharacterHex(c, i));
        }
        looks['?'] = ("WHOCARRIED_PREVIEW_MISSING", "Missing Hero", "8d99a9"); // a modded character whose mod is off
        looks['-'] = ("", "", "");                                             // no run.json: characters not saved

        // One made-up Steam id per person; Sammich is Sam's old name, so they share one.
        var ids = new Dictionary<string, string>();
        string IdOf(string who)
        {
            string person = who == "Sammich" ? "Sam" : who;
            if (!ids.TryGetValue(person, out string? id))
                ids[person] = id = (76561190000000000UL + (ulong)ids.Count).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return id;
        }
        const string Unknown = "";
        var runs = new List<RunEntry>();
        void Add(int daysAgo, string time, char result, int floor, string length, int? ascension,
                 (string Who, char Look)[] party, int[] damage, bool noInfo = false)
        {
            DateTime started = today.AddDays(-daysAgo) + TimeSpan.Parse(time, System.Globalization.CultureInfo.InvariantCulture);
            string seed = $"PREVIEW{runs.Count:D2}";
            string name = started.ToString("yyyy-MM-dd_HHmm", System.Globalization.CultureInfo.InvariantCulture) + "_" + seed;
            string folder = Path.Combine("preview", name); // never read: the page only shows its name
            if (result == 'X')
            {
                runs.Add(new RunEntry(folder, name, started, started, RunResult.Unreadable, new List<RunPlayer>(), 0, null, null,
                    false, false, seed, "", "", 0));
                return;
            }
            long seconds = (long)TimeSpan.Parse(length, System.Globalization.CultureInfo.InvariantCulture).TotalSeconds;
            var players = new List<RunPlayer>();
            for (int i = 0; i < party.Length; i++)
            {
                (string who, char look) = party[i];
                string id = who == Unknown ? "76561199999999999" : IdOf(who);
                (string characterId, string characterName, string hex) = looks[look];
                players.Add(new RunPlayer(id, who, characterId, characterName, hex, damage[i]));
            }
            RunResult outcome = result switch { 'V' => RunResult.Victory, 'D' => RunResult.Defeat, _ => RunResult.Unfinished };
            runs.Add(new RunEntry(folder, name, started, started.AddSeconds(seconds), outcome, players, floor, ascension, seconds,
                !noInfo, true, seed, noInfo ? "" : ModEntry.GameVersion(), noInfo ? "" : ModEntry.Version, noInfo ? 0 : 2));
        }

        IdOf("Mika"); // you, first in every party
        // The latest run is the recap sample's run: the same characters as there (Ash has the first, Mika the second).
        Add(0, "20:14", 'V', 43, "1:21:39", 6, new[] { ("Mika", 'p'), ("Jo", 'r'), ("Sam", 'o'), ("Ash", 'g') }, new[] { 3578, 3185, 3145, 2462 });
        Add(0, "18:02", 'D', 17, "0:34:10", 6, new[] { ("Mika", 'o') }, new[] { 2104 });
        Add(1, "21:40", 'D', 31, "0:58:02", 5, new[] { ("Mika", 'p'), ("Jo", 'g') }, new[] { 3902, 3510 });
        Add(2, "22:05", 'V', 43, "1:30:12", 5, new[] { ("Mika", 'r'), ("Sam", 'g'), ("Ash", 'o'), ("Jo", 'p') }, new[] { 2877, 4120, 3301, 2790 });
        // A six-player lobby whose top dealer (Ash) is fifth: they take a slot, and "+N" never wears the crown.
        Add(3, "21:17", 'D', 8, "0:19:26", 10, new[] { ("Mika", 'g'), ("Centurion_X", 'r'), ("Jo", 'p'), ("Sam", 'o'), ("Ash", 'r'), ("Pim", 'g') },
            new[] { 610, 940, 702, 655, 1188, 590 });
        Add(4, "15:48", 'D', 9, "0:12:40", 0, new[] { ("Mika", 'g') }, new[] { 612 });
        Add(8, "23:10", 'U', 22, "0:44:51", 4, new[] { ("Mika", 'g'), ("Jo", '?'), ("Sam", 'o') }, new[] { 2210, 1675, 1345 });
        Add(24, "17:14", 'V', 43, "1:26:03", 4, new[] { ("Mika", 'o'), ("Jo", 'p'), ("Sam", 'g'), ("Ash", 'r') }, new[] { 3804, 3012, 3350, 2735 });
        Add(25, "23:13", 'D', 38, "1:09:47", 4, new[] { ("Mika", 'g'), (LongName, 'r'), ("Jo", 'p'), ("Sam", 'o') }, new[] { 2120, 3644, 2190, 2000 });
        Add(25, "23:05", 'U', 4, "0:05:12", 4, new[] { ("Mika", 'g') }, new[] { 240 });
        Add(27, "18:53", 'V', 43, "1:28:40", 3, new[] { ("Mika", 'r'), ("Jo", 'g'), ("Sammich", 'o'), ("Ash", 'p') }, new[] { 3962, 3958, 3565, 3185 });
        Add(27, "18:36", 'D', 12, "0:17:55", 3, new[] { ("Mika", 'p'), ("Sammich", 'o') }, new[] { 1012, 878 });
        Add(29, "18:37", 'D', 26, "0:49:30", 3, new[] { ("Mika", 'r'), ("Jo", 'g') }, new[] { 2790, 3315 });
        Add(30, "21:02", 'V', 43, "1:19:08", 2, new[] { ("Mika", 'g'), ("Sammich", 'r') }, new[] { 6480, 5122 });
        // No run.json: the numbers are there, the characters aren't, and a name shows only if that id is in another run.
        Add(31, "20:41", 'D', 29, "0:52:16", null, new[] { ("Mika", '-'), ("Jo", '-'), (Unknown, '-') }, new[] { 2644, 2380, 2105 }, noInfo: true);
        Add(33, "19:22", 'X', 0, "0:00:00", null, Array.Empty<(string, char)>(), Array.Empty<int>());
        Add(36, "10:32", 'D', 20, "0:38:44", 2, new[] { ("Mika", 'o') }, new[] { 2933 });

        // Thirty older runs with 36 more teammates, for a long list and a long "More" menu.
        string[] pool =
        {
            "Pim", "Dax", "Noodle", "Quill", "Vex", "Tamsin", "Orrin", "Bex", "Kito", "Lune", "Marrow", "Fenn", "Zuzu", "Ibis", "Corvo", "Wren",
            "Hobbes", "Sable", "Juno", "Pax", "Gideon_K", "Nyx", "Tovi", "Rook", "Elio", "Mossy", "Brann", "Sika", "Yara", "Odo", "Pip", "Calyx",
            "Thistle", "Drum", "Ansel", "Vesper",
        };
        var rng = new Random(4242);
        int daysBack = 37, next = 0;
        for (int k = 0; k < 30; k++)
        {
            daysBack += 1 + rng.Next(2);
            int mateCount = k % 5 == 4 ? 0 : 1 + rng.Next(3);
            var party = new List<(string, char)> { ("Mika", "gpor"[rng.Next(4)]) };
            for (int m = 0; m < mateCount; m++) party.Add((pool[next++ % pool.Length], "gpor"[rng.Next(4)]));
            bool won = rng.NextDouble() < 0.3;
            int floor = won ? 43 : 4 + rng.Next(37);
            int minutes = (int)Math.Round(floor * (1.6 + rng.NextDouble() * 0.6));
            string time = $"{17 + rng.Next(7):D2}:{rng.Next(60):D2}";
            char result = won ? 'V' : rng.NextDouble() < 0.15 ? 'U' : 'D';
            int ascension = rng.Next(3);
            int[] damage = party.Select(_ => (int)Math.Round(floor * (55 + rng.NextDouble() * 45))).ToArray();
            Add(daysBack, time, result, floor, $"{minutes / 60}:{minutes % 60:D2}:{rng.Next(60):D2}", ascension, party.ToArray(), damage);
        }
        return runs.OrderByDescending(r => r.Started).ThenByDescending(r => r.Name, StringComparer.Ordinal).ToList();
    }

    /// <summary>Moves a virtual mouse over the chart so the screenshot shows the hover readout.</summary>
    private static void SimulateHover(Node tabs)
    {
        if (tabs.FindChild(TimelineTab.HoverLayerName, recursive: true, owned: false) is not Control layer)
        {
            Tracker.Note("preview hover: chart hover layer not found");
            return;
        }
        var motion = new InputEventMouseMotion { Position = layer.GlobalPosition + layer.Size * new Vector2(0.62f, 0.5f) };
        motion.GlobalPosition = motion.Position;
        Control? under = layer.GetViewport().GuiGetHoveredControl();
        layer.GetViewport().PushInput(motion, inLocalCoords: true);
        Tracker.Note($"preview hover: layer at {layer.GlobalPosition} size {layer.Size} visible {layer.IsVisibleInTree()}, " +
                     $"pushed {motion.Position}, hovered before {under?.Name}, after {layer.GetViewport().GuiGetHoveredControl()?.Name}");
    }

    /// <summary>A sample debuff named the way the game names it (falls back to the given label).</summary>
    private static SourceRef Debuff(string id, string fallback)
    {
        string label = fallback;
        try
        {
            if (ModelDb.AllPowers.FirstOrDefault(p => p.Id.Entry == id) is PowerModel power)
                label = GameText.Title(power.Title, fallback);
        }
        catch (Exception)
        {
            // keep the fallback
        }
        return new SourceRef(SourceKind.Power, id, label);
    }

    private static Sample BuildSample(CharacterModel[] characters, string? firstName = null)
    {
        string[] names = { firstName ?? "Ash", "Mika", "Sam", "Jo", "Wren" };
        var players = new List<PlayerInfo>();
        var deckModels = new Dictionary<ulong, List<CardModel>>();
        for (int i = 0; i < characters.Length; i++)
        {
            CharacterModel character = characters[i];
            ulong id = (ulong)(i + 1);
            players.Add(new PlayerInfo(id, names[i], GameReader.CharacterName(character),
                GameReader.CharacterHex(character, i), character.Id.Entry));
            deckModels[id] = character.StartingDeck
                .Concat(character.CardPool.AllCards.Where(card => card.Rarity != CardRarity.Basic).Take(10))
                .ToList();
        }

        // Sample roles wrap round a smaller party (a lone player gets everyone's debuffs).
        PlayerInfo P(int i) => players[i % players.Count];
        var stats = new RunStats();
        var rng = new Random(7);
        var help = new Random(11); // its own stream, so the other sample numbers don't change
        var given = new Random(13); // 1.4.0's kinds of help: their own stream, so the older ones keep their numbers
        var gifted = new Random(17); // Strength given: its own stream too, so nothing above changes
        SourceRef vulnerable = Debuff("VULNERABLE_POWER", GameText.Native("powers", "VULNERABLE_POWER.title", "VULNERABLE_POWER"));
        SourceRef weak = Debuff("WEAK_POWER", GameText.Native("powers", "WEAK_POWER.title", "WEAK_POWER"));
        SourceRef poison = Debuff("POISON_POWER", GameText.Native("powers", "POISON_POWER.title", "POISON_POWER"));
        SourceRef doom = Debuff("DOOM_POWER", GameText.Native("powers", "DOOM_POWER.title", "DOOM_POWER"));
        SourceRef frail = Debuff("FRAIL_POWER", GameText.Native("powers", "FRAIL_POWER.title", "FRAIL_POWER"));
        SourceRef piercingWail = Debuff("PIERCING_WAIL_POWER", GameText.Native("powers", "PIERCING_WAIL_POWER.title", "PIERCING_WAIL_POWER"));
        var shiv = new SourceRef(SourceKind.Card, "SHIV", GameText.Native("cards", "SHIV.title", "SHIV"));
        int floor = 1;
        for (int act = 1; act <= 3; act++)
        {
            for (int fight = 0; fight < 5; fight++, floor += 3)
            {
                string room = fight == 4 ? "boss" : fight == 2 ? "elite" : fight == 1 && act == 2 ? "unknown" : "monster";
                stats.BeginFight(act, floor, fight == 4 ? Loc.Text("WHO_CARRIED.preview.boss") : fight == 2 ? Loc.Text("WHO_CARRIED.preview.elite") : Loc.Text("WHO_CARRIED.preview.normal"), room);
                foreach (PlayerInfo p in players)
                {
                    List<CardModel> attacks = deckModels[p.NetId].Where(card => card.Type == CardType.Attack).ToList();
                    for (int hit = 0; hit < 4 && attacks.Count > 0; hit++)
                    {
                        CardModel card = attacks[rng.Next(attacks.Count)];
                        int amount = rng.Next(8, 30) * act * (fight == 4 ? 2 : 1);
                        stats.RecordDamage(p.NetId, new SourceRef(SourceKind.Card, card.Id.Entry,
                            GameText.Title(card.TitleLocString, card.Id.Entry)), amount, blocked: rng.Next(0, 3) == 0 ? rng.Next(3, 12) : 0);
                    }
                    stats.RecordBlocked(p.NetId, rng.Next(10, 40) * act);
                }
                stats.RecordDamage(P(1).NetId, new SourceRef(SourceKind.Power, "POISON_POWER", GameText.Native("powers", "POISON_POWER.title", "POISON_POWER")),
                    rng.Next(10, 40) * act);
                if (fight % 2 == 1)
                    stats.RecordDamage(P(2).NetId, new SourceRef(SourceKind.Power, "DOOM_POWER", GameText.Native("powers", "DOOM_POWER.title", "DOOM_POWER")),
                        rng.Next(20, 60) * act);
                stats.RecordPetTanked(P(2).NetId, rng.Next(0, 12) * act); // Osty soaking hits
                stats.RecordDamage(P(3).NetId, new SourceRef(SourceKind.Orb, "LIGHTNING_ORB", GameText.Native("orbs", "LIGHTNING_ORB.title", "LIGHTNING_ORB")), rng.Next(6, 24) * act);

                stats.RecordDebuffApplied(P(0).NetId, vulnerable, rng.Next(2, 5));
                stats.RecordDebuffApplied(P(0).NetId, weak, rng.Next(0, 2));
                stats.RecordDebuffApplied(P(1).NetId, poison, rng.Next(6, 14) * act);
                stats.RecordDebuffApplied(P(1).NetId, weak, rng.Next(1, 4));
                stats.RecordDebuffApplied(P(1).NetId, vulnerable, rng.Next(0, 2));
                stats.RecordDebuffApplied(P(2).NetId, doom, rng.Next(10, 30) * act);
                stats.RecordDebuffApplied(P(2).NetId, vulnerable, rng.Next(0, 3));
                if (fight == 4) stats.RecordDebuffApplied(P(0).NetId, frail, 2);
                stats.RecordDebuffBonus(P(0).NetId, vulnerable, rng.Next(5, 20) * act);
                if (fight % 2 == 0) stats.RecordDebuffBonus(P(2).NetId, vulnerable, rng.Next(2, 8) * act);
                if (fight % 3 == 0) stats.RecordBuffBonus(P(1).NetId, new SourceRef(SourceKind.Power, "STRENGTH_POWER", GameText.Native("powers", "STRENGTH_POWER.title", "Strength")), gifted.Next(2, 9) * act);
                stats.RecordDebuffPrevented(P(1).NetId, weak, rng.Next(4, 12) * act);
                stats.RecordDebuffPrevented(P(0).NetId, weak, rng.Next(0, 4) * act);
                foreach (PlayerInfo p in players)
                {
                    stats.RecordDebuffReceived(p.NetId, weak, rng.Next(0, 3));
                    stats.RecordDebuffReceived(p.NetId, frail, rng.Next(0, 2));
                    stats.RecordDebuffReceived(p.NetId, vulnerable, rng.Next(0, 3));
                    stats.RecordDebuffCost(p.NetId, vulnerable, RunStats.CostTaken, rng.Next(0, 9) * act);
                    stats.RecordDebuffCost(p.NetId, weak, RunStats.CostDealt, rng.Next(0, 12) * act);
                    stats.RecordDebuffCost(p.NetId, frail, RunStats.CostBlock, rng.Next(0, 6) * act);
                }
                if (players.Count > 3)
                {
                    stats.RecordDebuffApplied(P(3).NetId, weak, rng.Next(1, 4));
                    stats.RecordDebuffPrevented(P(3).NetId, weak, rng.Next(2, 9) * act);
                    stats.RecordDebuffBonus(P(3).NetId, vulnerable, rng.Next(0, 6) * act);
                }
                stats.RecordDebuffApplied(P(1).NetId, piercingWail, 6);
                stats.RecordDebuffPrevented(P(1).NetId, piercingWail, rng.Next(4, 14) * act);
                stats.RecordCardGeneration(P(1).NetId, P(1).NetId, shiv, rng.Next(2, 6));
                var soul = new SourceRef(SourceKind.Card, "SOUL", GameText.Native("cards", "SOUL.title", "SOUL"));
                stats.RecordCardGeneration(P(2).NetId, P(2).NetId, soul, 2);
                stats.RecordCardGeneration(P(2).NetId, P(3).NetId, soul, 2);
                if (fight % 2 == 0) stats.RecordCardCreated(P(2).NetId, new SourceRef(SourceKind.Card, "SOVEREIGN_BLADE", GameText.Native("cards", "SOVEREIGN_BLADE.title", "SOVEREIGN_BLADE")));
                // Co-op help: everyone gives the next player round a bit of everything, each leaning on one kind so
                // every support award has a clear winner. Cards are made for the teammate, as in the game, so Cards
                // given adds up to each player's Cards. In a solo preview these are gifts to yourself, which don't
                // count, so Support says what it's for instead.
                for (int i = 0; i < 4; i++)
                {
                    ulong from = P(i).NetId, to = P(i + 1).NetId;
                    stats.RecordSupport(from, to, SupportKind.Buffs, help.Next(0, i == 0 ? 4 : 2));
                    stats.RecordSupport(from, to, SupportKind.Energy, help.Next(0, i == 1 ? 3 : 2));
                    stats.RecordSupport(from, to, SupportKind.Block, help.Next(0, i == 2 ? 12 : 4) * act);
                    stats.RecordSupport(from, to, SupportKind.Protection, given.Next(0, i == 1 ? 14 : 5) * act);
                    stats.RecordSupport(from, to, SupportKind.Healing, given.Next(0, i == 2 ? 12 : 4) * act);
                    stats.RecordCardGeneration(from, to, i % 2 == 0 ? shiv : soul, i == 2 ? fight % 2 + help.Next(0, 2) : help.Next(0, 5) / 4);
                    stats.RecordSupport(from, to, SupportKind.Draws, help.Next(0, i == 3 ? 3 : 2));
                }
                stats.EndFight();
            }
        }

        // A close call for "Clutch", and the game's badges as a finished run would have them.
        stats.RecordHp(P(2).NetId, 6, 72);
        // Co-op deaths: two for one player, one for another, none for the rest (so both card layouts show).
        if (players.Count > 1) stats.RecordDeath(P(1).NetId, 2);
        if (players.Count > 3) stats.RecordDeath(P(3).NetId);
        stats.RecordHpCut(P(0).NetId, new SourceRef(SourceKind.Relic, "FUR_COAT", "Fur Coat"), 312);
        stats.Finished = true;
        stats.Victory = true;
        static EarnedBadge B(string id, string rarity) => new() { Id = id, Rarity = rarity };
        stats.SetBadges(P(0).NetId, new[] { B("PERFECT", "gold"), B("ELITE", "silver"), B("TEAM_PLAYER", "silver"), B("KACHING", "bronze") });
        if (players.Count > 1) stats.SetBadges(P(1).NetId, new[] { B("DEBUFFER", "silver"), B("SPEEDY", "bronze") });
        if (players.Count > 2) stats.SetBadges(P(2).NetId, Array.Empty<EarnedBadge>());
        if (players.Count > 3) stats.SetBadges(P(3).NetId, new[] { B("ELITE", "bronze"), B("SPEEDY", "silver") });

        // Gold has its own random stream, so the other sample numbers don't change.
        var purse = new Random(13);
        Dictionary<ulong, DefenseTotals> defense = players.ToDictionary(
            p => p.NetId, _ => new DefenseTotals(rng.Next(150, 400), rng.Next(60, 200), Gold: purse.Next(450, 1100)));
        Dictionary<ulong, IReadOnlyList<DeckCard>> decks = deckModels.ToDictionary(
            kv => kv.Key, kv => GameReader.DeckFacts(kv.Value));
        RecapView view = RecapBuilder.Build(stats, players, defense, Loc.Text("WHO_CARRIED.result.victory_floor", 43), victory: true, decks: decks,
            badgeText: GameReader.BadgeText, facts: new RunFacts(43, 6, 4899, "3YKUYH5798ZF"));

        Func<string?, Texture2D?> icons = GameReader.WithPowerIcons(id =>
            characters.FirstOrDefault(c => c.Id.Entry == id) is CharacterModel c ? GameReader.CharacterIcon(c) : null);
        Func<ulong, string, CardModel?> cardFor = (playerId, cardId) =>
            deckModels.TryGetValue(playerId, out List<CardModel>? inDeck) ? inDeck.FirstOrDefault(card => card.Id.Entry == cardId) : null;

        RecapView Advance()
        {
            stats.BeginFight(4, 50, Loc.Text("WHO_CARRIED.preview.final"), "boss");
            CardModel? attack = deckModels[P(0).NetId].FirstOrDefault(card => card.Type == CardType.Attack);
            if (attack != null)
                stats.RecordDamage(P(0).NetId, new SourceRef(SourceKind.Card, attack.Id.Entry,
                    GameText.Title(attack.TitleLocString, attack.Id.Entry)), 1500);
            stats.RecordDamage(P(1).NetId, new SourceRef(SourceKind.Power, "POISON_POWER", GameText.Native("powers", "POISON_POWER.title", "POISON_POWER")), 380);
            stats.RecordDamage(P(2).NetId, new SourceRef(SourceKind.Power, "DOOM_POWER", GameText.Native("powers", "DOOM_POWER.title", "DOOM_POWER")), 420);
            stats.RecordDebuffApplied(P(2).NetId, weak, 6);
            stats.RecordDebuffPrevented(P(2).NetId, weak, 90);
            stats.RecordDebuffBonus(P(0).NetId, vulnerable, 120);
            stats.EndFight();
            return RecapBuilder.Build(stats, players, defense, Loc.Text("WHO_CARRIED.result.victory_floor", 50), victory: true, decks: decks,
                badgeText: GameReader.BadgeText, facts: new RunFacts(50, 6, 5320, "3YKUYH5798ZF"));
        }

        return new Sample(view, icons, cardFor, Advance);
    }
}
