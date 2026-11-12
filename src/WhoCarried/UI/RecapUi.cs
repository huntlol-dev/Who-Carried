using System.Globalization;
using Godot;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Runs;
using WhoCarried.Core;
using WhoCarried.Game;
using WhoCarried.Localization;

namespace WhoCarried.UI;

/// <summary>
/// Owns the overlay: F8 polling, the canvas layer, opening on the end-of-run screen, image export, and keeping the
/// open recap live (refreshed in place when the stats change, and every couple of seconds for floor, deck and HP).
/// Also the run history page (<see cref="ShowHistory"/>) and the older runs opened from it (<see cref="OpenRun"/>).
/// </summary>
internal static class RecapUi
{
    private const double RefreshDelay = 0.25;
    private const double IdleRefresh = 1.5;
    private const double ResizeDelay = 0.3;

    private static CanvasLayer? _layer;
    private static Control? _panel;
    private static CardVisuals? _cards;
    private static bool _hotkeyWasDown;

    private static Live? _live;
    private static IRunState? _liveRun;
    private static RecapView? _currentView;
    private static bool _refreshPending;
    private static int _generation;

    private static PanelHandle? _handle;
    private static Func<string?, Texture2D?>? _icons;
    private static RecapChrome? _chrome;
    private static DateTime? _date;
    private static Vector2 _laidOutFor;
    private static bool _resizePending;
    private static bool _copying;
    private static int _statusVersion;
    private static int _copiedVersion;

    /// <summary>The history page's state for the game session: the runs read, the filter, sort and selection.</summary>
    private static readonly HistoryView _history = new();
    /// <summary>The older run on screen in the recap (its Name is what the page selects); null for the latest.</summary>
    private static RunEntry? _openRun;
    /// <summary>The history page while it's open, what it was opened with, and the older run it goes back to (or null).</summary>
    private static HistoryHandle? _page;
    private static HistoryActions? _pageActions;
    private static RunEntry? _pageCameFrom;
    /// <summary>Set once opening the page has failed: "Run history" then does nothing for the rest of the session.</summary>
    private static bool _historyBroken;
    private static int _readVersion;
    private static bool _readDone;
    private static bool _selectLatestOnRead;
    /// <summary>What had key focus before any of ours opened; it gets focus back when the last of them closes.</summary>
    private static Control? _gameFocus;

    /// <summary>The open recap, or null. A resize replaces it, so hold on to this only for the moment.</summary>
    public static PanelHandle? Open => _handle != null && GodotObject.IsInstanceValid(_handle.Root) ? _handle : null;

    /// <summary>The open history page, or null. A resize replaces it, so hold on to this only for the moment.</summary>
    public static HistoryHandle? Page => _page != null && GodotObject.IsInstanceValid(_page.Root) ? _page : null;

    public static void Install()
    {
        HotkeyBinding.Load(Tracker.DataDir);
        if (Engine.GetMainLoop() is SceneTree tree)
        {
            tree.ProcessFrame += OnFrame;
            tree.Root.SizeChanged += OnScreenResized;
            Tracker.Changed += OnStatsChanged;
            DevPreview.StartIfFlagged(Tracker.DataDir);
            Replay.StartIfFlagged(Tracker.DataDir);
        }
        else
        {
            Log.Warn("[WhoCarried] no SceneTree at init; F8 toggle unavailable");
        }
    }

    /// <summary>Closes whatever of ours is open (the recap or the history page), or opens the recap.</summary>
    public static void Toggle()
    {
        if (AnythingOpen) Hide();
        else Show();
    }

    /// <summary>
    /// Opens the recap for the current (or just-finished) run and keeps it live, with the "Run history" button. With no
    /// run loaded, opens the history page instead. If the recap can't be drawn with the button, it opens without it.
    /// </summary>
    public static void Show()
    {
        IRunState? run = Tracker.CurrentRun;
        if (run == null)
        {
            ShowHistory();
            return;
        }
        try
        {
            ShowLive(run, new RecapChrome(OnHistory: ShowHistory));
        }
        catch (Exception e)
        {
            Tracker.LogError("opening the recap with run history", e);
            Recover();
        }
    }

    /// <summary>
    /// After something failed (perhaps with what was open already freed): the recap as it was before run history, the
    /// live run with no extra buttons; with no run loaded, the history page; if that's broken too, nothing, and key focus
    /// goes back to the game. Never throws, and can't loop: a failing page sets <see cref="_historyBroken"/> before it
    /// comes back here.
    /// </summary>
    private static void Recover()
    {
        try
        {
            if (Tracker.CurrentRun is IRunState run)
            {
                ShowLive(run, null);
                return;
            }
            if (!_historyBroken)
            {
                ShowHistory(); // never throws; if it fails it comes back here with _historyBroken set
                return;
            }
        }
        catch (Exception e)
        {
            Tracker.LogError("opening the recap", e);
        }
        Hide();
    }

    private static void ShowLive(IRunState run, RecapChrome? chrome)
    {
        ShowView(BuildView(run), GameReader.WithPowerIcons(id => GameReader.CharacterIcon(run, id)),
            new CardVisuals((playerId, cardId) => GameReader.DeckCardModel(run, playerId, cardId)), chrome);
        _liveRun = run;
        int generation = _generation;
        IdleTick(generation);
    }

    /// <summary>Draws a recap from a view, not live. Closes whatever of ours was open first.</summary>
    /// <param name="chrome">The buttons, title and note beyond the view; none when null.</param>
    /// <param name="date">An older run's start: the exported and copied pictures carry it. Today when null.</param>
    public static PanelHandle ShowView(RecapView view, Func<string?, Texture2D?> icons, CardVisuals? cards,
                                       RecapChrome? chrome = null, DateTime? date = null)
    {
        RememberGameFocus();
        Clear();
        _cards = cards;
        _currentView = view;
        _chrome = chrome;
        _date = date;
        PanelHandle handle = RecapPanel.Create(view, icons, cards, Hide, h => Export(_currentView ?? view, icons, h, date),
            h => CopyToClipboard(_currentView ?? view, icons, h, date), chrome);
        _panel = handle.Root;
        _handle = handle;
        _icons = icons;
        _laidOutFor = RecapPanel.ScreenSize();
        _live = handle.Live;
        EnsureLayer().AddChild(handle.Root);
        HotkeyRebind.Attach(handle);
        PadInput.Attach(handle);
        return handle;
    }

    /// <summary>Pushes a newer view into the open recap (used by the dev preview's live check).</summary>
    public static void Apply(RecapView view)
    {
        if (_live == null || _panel == null || !GodotObject.IsInstanceValid(_panel)) return;
        _currentView = view;
        _live.Apply(view);
    }

    /// <summary>
    /// Closes the recap and the history page; the next open shows the latest run. Key focus goes back to what had it
    /// before the first of them opened, unless something else has taken it.
    /// </summary>
    public static void Hide()
    {
        try
        {
            Clear();
            GiveGameFocusBack();
        }
        catch (Exception e)
        {
            Tracker.LogError("closing the recap", e);
        }
    }

    /// <summary>
    /// Frees the recap and the history page. Cards go back to the game's pool first, before their slots are freed. Each
    /// root is hidden as it's freed: hidden, it lets go of key focus, and its key reader can't take focus back from what
    /// opens next in the same frame.
    /// </summary>
    private static void Clear()
    {
        _generation++;
        _live = null;
        _liveRun = null;
        _currentView = null;
        _cards?.ReleaseAll();
        _cards = null;
        if (_panel != null && GodotObject.IsInstanceValid(_panel))
        {
            _panel.Visible = false;
            _panel.QueueFree();
        }
        _panel = null;
        _handle = null;
        _icons = null;
        _chrome = null;
        _date = null;
        _openRun = null;
        if (_page != null && GodotObject.IsInstanceValid(_page.Root))
        {
            _page.Root.Visible = false;
            _page.Root.QueueFree();
        }
        _page = null;
    }

    private static bool AnythingOpen => (_panel != null && GodotObject.IsInstanceValid(_panel)) || Page != null;

    private static void RememberGameFocus()
    {
        if (AnythingOpen) return;
        try { _gameFocus = ((SceneTree)Engine.GetMainLoop()).Root.GuiGetFocusOwner(); }
        catch (Exception) { _gameFocus = null; }
    }

    /// <summary>
    /// The recap and the page each give focus back to what had it when they opened; once one has opened the other,
    /// that is a root that's gone. So the game's control gets it back here, if focus is nowhere by then.
    /// </summary>
    private static void GiveGameFocusBack()
    {
        Control? focus = _gameFocus;
        _gameFocus = null;
        if (focus == null) return;
        Callable.From(() =>
        {
            try
            {
                if (AnythingOpen || !GodotObject.IsInstanceValid(focus) || !focus.IsInsideTree() || !focus.IsVisibleInTree()) return;
                if (focus.GetViewport()?.GuiGetFocusOwner() == null) focus.GrabFocus();
            }
            catch (Exception e)
            {
                Tracker.LogError("giving key focus back to the game", e);
            }
        }).CallDeferred();
    }

    /// <summary>
    /// The game rescales its canvas whenever the window changes (resizing, fullscreen, and with the Auto aspect ratio
    /// on its own as screens load), and the recap is laid out for one size. Rebuild the open recap once it settles.
    /// </summary>
    private static void OnScreenResized()
    {
        if (_resizePending || (Open == null && Page == null)) return;
        _resizePending = true;
        Later.Run(ResizeDelay, () =>
        {
            _resizePending = false;
            Relayout();
        });
    }

    /// <summary>
    /// Reopens the recap at the new size on the same view, still live if it was, with the same buttons and date; or
    /// builds the history page again from its kept state.
    /// </summary>
    private static void Relayout()
    {
        Vector2 screen = RecapPanel.ScreenSize();
        if (screen == _laidOutFor) return;
        if (Page != null)
        {
            try
            {
                if (_pageActions is HistoryActions actions) BuildPage(actions);
                Tracker.Note($"run history laid out again for {screen}");
            }
            catch (Exception e)
            {
                Tracker.LogError("laying out run history again", e);
            }
            return;
        }
        if (Open is not PanelHandle old || _currentView is not RecapView view || _icons is not { } icons) return;
        IRunState? run = _liveRun;
        RunEntry? openRun = _openRun;
        int tab = old.Tabs.CurrentTab;
        PanelHandle handle = ShowView(view, icons, _cards, _chrome, _date);
        _openRun = openRun;
        handle.Tabs.CurrentTab = tab;
        Tracker.Note($"recap laid out again for {screen}");
        if (run == null) return;
        _liveRun = run;
        IdleTick(_generation);
    }

    // ------------------------------------------------------------------ run history

    /// <summary>
    /// Opens the run history page in the recap's place, the run that was open selected. The kept list shows at once
    /// and a fresh read replaces it. If the page can't be opened, the recap stays as it was and this does nothing more
    /// for the rest of the session.
    /// </summary>
    public static void ShowHistory()
    {
        if (_historyBroken) return;
        try
        {
            RunEntry? cameFrom = _openRun;
            string? live = LiveName();
            if (live != null) _history.Latest = live;
            _history.Selected = cameFrom?.Name ?? _history.Latest;
            // The first open with no run loaded doesn't know the latest yet: the read says.
            _selectLatestOnRead = _history.Selected == null;
            // "Reading your runs…" only until the first read of the session is back; later opens show the kept list.
            if (!_readDone) _history.Reading = true;
            var actions = new HistoryActions(OpenRun, LeaveHistory, BackIsClose: Tracker.CurrentRun == null && cameFrom == null);
            _pageCameFrom = cameFrom;
            BuildPage(actions);
            StartRead();
        }
        catch (Exception e)
        {
            _historyBroken = true;
            Tracker.LogError("opening run history (its button is off for this session)", e);
            if (Page is HistoryHandle page)
            {
                page.Root.Visible = false;
                page.Root.QueueFree();
            }
            _page = null;
            if (!AnythingOpen) Recover();
        }
    }

    /// <summary>
    /// Builds the page, then closes what was open and puts the page on the recap's layer, so the "More" menu's shade
    /// (on the page's root) covers it and goes with it. The page is built first: its key reader remembers what has focus
    /// when it's made, and a page that fails to build leaves the recap as it was.
    /// </summary>
    private static void BuildPage(HistoryActions actions)
    {
        HistoryHandle page = HistoryPage.Create(_history, OlderRunIcons(), actions, DateTime.Today);
        RememberGameFocus();
        Clear();
        _page = page;
        _pageActions = actions;
        _laidOutFor = RecapPanel.ScreenSize();
        EnsureLayer().AddChild(page.Root);
    }

    /// <summary>The page's way back: the older run it was opened from, the live run's recap, or closed.</summary>
    private static void LeaveHistory()
    {
        try
        {
            RunEntry? cameFrom = _pageCameFrom;
            if (cameFrom != null && Directory.Exists(cameFrom.Folder)) OpenRun(cameFrom);
            else if (Tracker.CurrentRun != null) Show();
            else Hide();
        }
        catch (Exception e)
        {
            Tracker.LogError("leaving run history", e);
            Recover();
        }
    }

    /// <summary>
    /// Opens a run from the history page in the recap: the live run as usual; an older one rebuilt from its folder, not
    /// live, with its result and start in the title, "Back to latest run" and "Run history". A run whose folder has gone
    /// says so on the page, and the list is read again.
    /// </summary>
    public static void OpenRun(RunEntry run)
    {
        try
        {
            if (run.Result == RunResult.Unreadable) return;
            string? live = LiveName();
            if (live != null && run.Name == live)
            {
                Show();
                return;
            }
            if (!Directory.Exists(run.Folder))
            {
                Gone(run);
                return;
            }
            // The game's saved run is looked up here, on the main thread: its file list is cached without a lock.
            WhoCarried.Core.RunHistory? gameRun = run.HasSummary ? null : GameSavedRuns.Find(RunKeyOf(run.Folder));
            if (SavedRun.Load(run.Folder, gameRun, GameSavedRuns.Today, GameReader.BadgeText) is not SavedRun saved)
            {
                Tracker.Note($"run history: {run.Name} can't be read any more");
                Page?.Say(Loc.Text("WHO_CARRIED.history.unreadable_row"));
                StartRead();
                return;
            }
            string title = Loc.Text("WHO_CARRIED.history.title_old", RecapTexts.Result(saved.View).Text,
                HistoryText.Day(saved.Started, DateTime.Today), HistoryText.Time(saved.Started));
            string? note = saved.DetailsMissing ? Loc.Text("WHO_CARRIED.history.note.no_summary") : null;
            // With no run loaded, the newest folder is the latest run: open as an older run, it has no way back to itself.
            // The last read says which that is; the folders are scanned here only before any read is back.
            bool latest = live == null && run.Name == (_history.Latest ?? NewestName());
            var chrome = new RecapChrome(ShowHistory, latest ? null : BackToLatest, title, note);
            ShowView(saved.View, OlderRunIcons(), new CardVisuals((_, cardId) => GameSavedRuns.CardModelFor(cardId)), chrome, saved.Started);
            _openRun = run;
        }
        catch (Exception e)
        {
            Tracker.LogError("opening an older run", e);
            Recover();
        }
    }

    /// <summary>"Back to latest run": the live run's recap, or with none loaded, the newest folder as an older run.</summary>
    private static void BackToLatest()
    {
        try
        {
            _openRun = null;
            if (Tracker.CurrentRun != null)
            {
                Show();
                return;
            }
            // The last read says which folder is newest; the folders are scanned here only if it hasn't, or that one's gone.
            string? newest = _history.Latest is string known ? Tracker.Runs?.Named(known) : null;
            newest ??= Tracker.Runs?.Newest();
            if (newest == null)
            {
                Hide();
                return;
            }
            string name = Path.GetFileName(newest);
            OpenRun(_history.Runs.FirstOrDefault(r => r.Name == name) ?? RunLibrary.ReadOne(newest));
        }
        catch (Exception e)
        {
            Tracker.LogError("going back to the latest run", e);
            Recover();
        }
    }

    private static void Gone(RunEntry run)
    {
        Tracker.Note($"run history: {run.Name} is no longer there");
        Page?.Say(Loc.Text("WHO_CARRIED.history.gone"));
        StartRead();
    }

    /// <summary>
    /// Reads runs\ on a background thread and hands the list to the page on the main thread. Only the newest read's
    /// answer is used. A read that fails is logged and the kept list stays.
    /// </summary>
    private static void StartRead()
    {
        int version = ++_readVersion;
        RunFolders? runs = Tracker.Runs;
        if (runs == null)
        {
            ReadBack(version, Array.Empty<RunEntry>(), null, null);
            return;
        }
        // The run being played isn't read from its files: an open read can make its next save fail on Windows, and
        // WithLiveRun adds it from memory.
        string? live = LiveName();
        Task.Run(() => (Runs: RunLibrary.Read(runs, live), Newest: runs.Newest())).ContinueWith(done =>
        {
            bool ok = done.IsCompletedSuccessfully;
            Callable.From(() => ReadBack(version, ok ? done.Result.Runs : null, ok ? done.Result.Newest : null,
                done.Exception?.GetBaseException(), live)).CallDeferred();
        });
    }

    /// <param name="skipped">The live run's folder name when the read began (not read from its files), or null.</param>
    private static void ReadBack(int version, IReadOnlyList<RunEntry>? runs, string? newest, Exception? error, string? skipped = null)
    {
        try
        {
            if (version != _readVersion) return; // a newer read is under way; its answer is the one to show
            if (error != null) Tracker.LogError("reading run history", error);
            else if (runs != null)
            {
                _history.Runs = WithLiveRun(runs);
                _history.Latest = LiveName() ?? (newest == null ? null : Path.GetFileName(newest));
                // The run that was skipped has stopped being the live one meanwhile: read again so it's listed from its files.
                if (skipped != null && skipped != LiveName()) StartRead();
            }
            if (_selectLatestOnRead)
            {
                _history.Selected = _history.Latest;
                _selectLatestOnRead = false;
            }
            _history.Reading = false;
            _readDone = true;
            Page?.Refresh();
        }
        catch (Exception e)
        {
            Tracker.LogError("showing run history", e);
        }
    }

    /// <summary>
    /// The list with the run being played built from memory, not its files: a half-written file must not show it as
    /// unreadable. Left as read if that fails.
    /// </summary>
    private static IReadOnlyList<RunEntry> WithLiveRun(IReadOnlyList<RunEntry> runs)
    {
        if (Tracker.CurrentRun is not IRunState run || Tracker.RunDir is not string folder) return runs;
        try
        {
            RunStats stats = Tracker.Stats;
            RunInfo info = GameReader.ReadRunInfo(run, GameReader.RunKey(run), ModEntry.Version);
            RunSummary summary = RunSummary.From(stats, GameReader.Facts(run), GameReader.Defense(run), GameReader.Decks(run));
            RunEntry live = RunLibrary.Entry(folder, DateTime.Now, stats, info, summary);
            // Names are borrowed again with the live run in: the read skipped its folder, so others can't have borrowed from it.
            return RunLibrary.WithNames(runs.Where(r => r.Name != live.Name).Append(live));
        }
        catch (Exception e)
        {
            Tracker.LogError("run history: the run being played", e);
            return runs;
        }
    }

    /// <summary>The live run's folder name, or null when no run is loaded.</summary>
    private static string? LiveName() =>
        Tracker.CurrentRun != null && Tracker.RunDir is string folder ? Path.GetFileName(folder.TrimEnd('\\', '/')) : null;

    private static string? NewestName() => Tracker.Runs?.Newest() is string newest ? Path.GetFileName(newest) : null;

    /// <summary>The run key in a folder's stats.dat (for the game's saved run), or "" when it can't be read.</summary>
    private static string RunKeyOf(string folder)
    {
        try { return RunStatsStore.Load(Path.Combine(folder, RunFolders.StatsFile))?.RunKey ?? ""; }
        catch (Exception) { return ""; }
    }

    /// <summary>Pictures for runs not loaded: characters by id (modded ones too, while their mod is on).</summary>
    private static Func<string?, Texture2D?> OlderRunIcons() =>
        GameReader.WithPowerIcons(id => GameReader.CharacterById(id) is CharacterModel c ? GameReader.CharacterIcon(c) : null);

    // ------------------------------------------------------------------ the live recap

    /// <summary>Called after the victory/defeat screen is ready: open the recap once its banner has animated in.</summary>
    public static void OnGameOverScreen(NGameOverScreen screen)
    {
        screen.TreeExiting += Hide;
        Later.Run(1.5, () =>
        {
            if (GodotObject.IsInstanceValid(screen) && screen.IsInsideTree()) Show();
        });
    }

    private static RecapView BuildView(IRunState run)
    {
        RunStats stats = Tracker.Stats;
        bool? victory = stats.Finished ? stats.Victory : null;
        return RecapBuilder.Build(stats, GameReader.Players(run), GameReader.Defense(run),
            GameReader.Header(run, victory), victory, GameReader.Decks(run), GameReader.BadgeText, GameReader.Facts(run));
    }

    /// <summary>Stats changed: refresh shortly, at most once per <see cref="RefreshDelay"/>, however many hits land.</summary>
    private static void OnStatsChanged()
    {
        if (_live == null || _liveRun == null || _refreshPending) return;
        _refreshPending = true;
        Later.Run(RefreshDelay, () =>
        {
            _refreshPending = false;
            Refresh();
        });
    }

    /// <summary>Floor, deck and HP changes don't raise events; a slow tick picks them up while the recap is open.</summary>
    private static void IdleTick(int generation)
    {
        Later.Run(IdleRefresh, () =>
        {
            if (generation != _generation) return;
            Refresh();
            IdleTick(generation);
        });
    }

    private static void Refresh()
    {
        if (_liveRun == null) return;
        Apply(BuildView(_liveRun));
    }

    /// <summary>
    /// Saves the summary card: into the player's Steam screenshots when the game runs on Steam, the same on every OS;
    /// otherwise as a PNG in the game's data folder. An older run's card and file name carry its <paramref name="date"/>.
    /// </summary>
    private static void Export(RecapView view, Func<string?, Texture2D?> icons, PanelHandle handle, DateTime? date)
    {
        SetStatus(handle, Loc.Text("WHO_CARRIED.export.saving"));
        PngExporter.Render(SummaryCard.Create(view, icons, date), SummaryCard.Width, (image, error) =>
        {
            if (image == null)
            {
                Tracker.Note($"export failed: {error}");
                Say(handle, Loc.Text("WHO_CARRIED.export.failed"));
                return;
            }
            if (SteamScreenshot.Available)
            {
                SteamScreenshot.Write(image, $"{RecapTexts.ModName} {view.Header}", steamError =>
                {
                    Tracker.Note(steamError == null ? "exported to Steam screenshots" : $"Steam export failed: {steamError}");
                    Say(handle, steamError == null ? Loc.Text("WHO_CARRIED.export.steam") : Loc.Text("WHO_CARRIED.export.failed"));
                });
                return;
            }
            string result = view.Victory switch { true => "victory", false => "defeat", null => "in-progress" };
            string path = Path.Combine(PngExporter.FallbackFolder, $"run-{(date ?? DateTime.Now):yyyy-MM-dd_HHmm}-{result}.png");
            string? saveError = PngExporter.SavePng(image, path);
            Tracker.Note(saveError == null ? $"exported {path}" : $"export failed: {saveError}");
            Say(handle, saveError == null ? Loc.Text("WHO_CARRIED.export.saved", PngExporter.FallbackFolder) : Loc.Text("WHO_CARRIED.export.failed"));
        });
    }

    /// <summary>
    /// What the status line says when a copy fails: try Export as image instead, the button named as it reads on the
    /// button. The name is kept on one line, so the message wraps before it rather than inside it.
    /// </summary>
    internal static string CopyFailedMessage() =>
        Loc.Text("WHO_CARRIED.copy.failed", LineBreaks.KeepTogether(Loc.Text("WHO_CARRIED.action.save_image")));

    /// <summary>
    /// Copy to clipboard: renders the picture players paste into Discord (<see cref="ShareCard"/>) and puts it on the
    /// clipboard. A click while a copy is under way is ignored. The recap may close before it's done; nothing here then
    /// touches it, and the next copy still works. An older run's picture carries its <paramref name="date"/>.
    /// </summary>
    private static void CopyToClipboard(RecapView view, Func<string?, Texture2D?> icons, PanelHandle handle, DateTime? date)
    {
        if (_copying) return;
        _copying = true;
        // The last copy's Copied look ends now, not two seconds after it started: kept, it would sit through this
        // copy's "Copying...", and beside the failure message if this one fails.
        ++_copiedVersion;
        if (GodotObject.IsInstanceValid(handle.Root)) handle.ShowCopied(false);
        SetStatus(handle, Loc.Text("WHO_CARRIED.copy.copying"));
        void Failed(string? reason)
        {
            _copying = false;
            Tracker.Note($"copy failed: {reason}");
            Say(handle, CopyFailedMessage());
        }
        try
        {
            PngExporter.Render(ShareCard.Create(view, icons, date), ShareCard.PixelWidth, (image, error) =>
            {
                if (image == null)
                {
                    Failed(error);
                    return;
                }
                int width = image.GetWidth(), height = image.GetHeight();
                ImageClipboard.Copy(image, (copyError, pngBytes) =>
                {
                    image.Dispose();
                    if (copyError != null)
                    {
                        Failed(copyError);
                        return;
                    }
                    _copying = false;
                    Tracker.Note(string.Create(CultureInfo.InvariantCulture,
                        $"copied summary to clipboard, {width}×{height}, {pngBytes / 1048576.0:0.0} MB"));
                    Say(handle, Loc.Text("WHO_CARRIED.copy.done", OperatingSystem.IsMacOS() ? "Cmd+V" : "Ctrl+V"));
                    if (!GodotObject.IsInstanceValid(handle.Root)) return;
                    int copiedVersion = ++_copiedVersion;
                    handle.ShowCopied(true);
                    Later.Run(2.0, () =>
                    {
                        if (copiedVersion == _copiedVersion && GodotObject.IsInstanceValid(handle.Root)) handle.ShowCopied(false);
                    });
                });
            }, logAs: "copy");
        }
        catch (Exception e)
        {
            Tracker.LogError("copy: building the picture", e);
            Failed(e.Message);
        }
    }

    /// <summary>
    /// Sets the status line and bumps its version, so a stale clear — or a stale write racing in behind a newer one —
    /// can never stomp a message that came after it. A panel that has closed is left alone, version and all: a late
    /// message for it (a copy that outlived it) mustn't cancel the clear of a panel opened since. Returns the new
    /// version, or null when nothing was written.
    /// </summary>
    private static int? SetStatus(PanelHandle handle, string text)
    {
        if (!GodotObject.IsInstanceValid(handle.Status)) return null;
        handle.Status.Text = text;
        return ++_statusVersion;
    }

    /// <summary>A message in the status line, cleared four seconds later — unless something newer has been said since.</summary>
    private static void Say(PanelHandle handle, string text)
    {
        if (SetStatus(handle, text) is not int version) return; // nothing was written, so there's nothing to clear
        Later.Run(4.0, () =>
        {
            if (version == _statusVersion && GodotObject.IsInstanceValid(handle.Status)) handle.Status.Text = "";
        });
    }

    private static void OnFrame()
    {
        try
        {
            bool down = HotkeyBinding.IsDown();
            if (down && !_hotkeyWasDown) Toggle();
            _hotkeyWasDown = down;
        }
        catch (Exception e)
        {
            Tracker.LogError("hotkey", e);
        }
    }

    private static CanvasLayer EnsureLayer()
    {
        if (_layer != null && GodotObject.IsInstanceValid(_layer)) return _layer;
        _layer = new CanvasLayer { Layer = 100, Name = "WhoCarriedLayer" };
        ((SceneTree)Engine.GetMainLoop()).Root.CallDeferred(Node.MethodName.AddChild, _layer);
        return _layer;
    }
}
