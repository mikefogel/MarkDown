using System.Globalization;
using System.Text;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using MarkDownViewer.Core;

namespace MarkDownViewer;

public partial class MainWindow : Window
{
    private readonly MarkdownEngine _engine = new();
    private readonly List<DocTab> _tabs = [new DocTab()];
    private DocTab _tab = null!;
    private NavigationHistory _history => _tab.History;
    private readonly AppSettings _settings = AppSettings.Shared;
    private static bool s_resumeDone;
    private readonly string? _startupPath;
    private static readonly List<MainWindow> s_windows = [];
    private static MainWindow? s_active;

    private LocalServer? _server;
    private string _theme;
    private string? _allowedUrl;
    private double _zoom = 1.0;
    private bool _pendingPrint;
    private bool _pendingPdf;
    internal string? PdfTestPath;
    private string? _pendingFind;
    private bool _filling;
    private IReadOnlyList<DocNode> _treeDocs = [];
    private IReadOnlyList<DocNode> _treePdfs = [];
    private FileSystemWatcher? _watcher;
    private CancellationTokenSource? _reloadCts;
    private int _sidebarRefresh;

    public MainWindow() : this(null) { }

    partial void StartDebugHooks();

    public MainWindow(string? startupPath)
    {
        InitializeComponent();
        _tab = _tabs[0];
        _startupPath = startupPath;
        if (Cli.Active)
        {
            Opacity = 0; ShowInTaskbar = false; ShowActivated = false;
            WindowStartupLocation = WindowStartupLocation.Manual; Position = new PixelPoint(-5000, -5000);
        }
        s_windows.Add(this);
        s_active = this;
        Activated += (_, _) => s_active = this;
        InitWindowsIntegration();
        InitLinuxIntegration();
        BuildMenus();
        InitHistoryMenus();
        WideButton.IsChecked = _settings.Wide;

        _theme = _settings.Theme ?? (ActualThemeVariant == ThemeVariant.Dark ? "dark" : "light");
        ApplyAppTheme();

        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, OnPointerPressed, RoutingStrategies.Tunnel);

        Web.NavigationStarted += OnNavigationStarted;
        Web.NavigationCompleted += (_, _) => Dispatcher.UIThread.Post(async () => await OnNavigationCompletedAsync());
        Web.NewWindowRequested += OnNewWindowRequested;

        RefreshRecent();
        var posTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        posTimer.Tick += async (_, _) => { await CaptureScrollAsync(); if (_positionsDirty) { _positionsDirty = false; _settings.Save(); } };
        posTimer.Start();
        Opened += async (_, _) =>
        {
            _server = await LocalServer.StartAsync(_engine);
            ApplyViewSettings();
            StartDebugHooks();
            if (Cli.Active) { await RunCliAsync(); return; }
            if (_startupPath is not null && (File.Exists(_startupPath) || Directory.Exists(_startupPath)))
                await OpenFileAsync(_startupPath, remember: true, restore: true);
            else if (!s_resumeDone && !Cli.Active && _settings.ResumeFile is { } resume && (File.Exists(resume) || Directory.Exists(resume)))
                await OpenFileAsync(resume, restore: true); // zuletzt offene Datei wieder aufnehmen (nur im ersten Fenster)
            s_resumeDone = true;
            _ = CheckForUpdateAsync();
        };
        Closed += async (_, _) =>
        {
            s_windows.Remove(this);
            if (s_active == this) s_active = s_windows.LastOrDefault();
            foreach (var t in _tabs)
                if (t.History.Current is { Mode: ViewMode.Normal } tc && (t != _tab || !IsHelp(tc.Path))) PushClosed(tc.Path);
            if (_history.Current is { Mode: ViewMode.Normal } c && !IsHelp(c.Path))
            {
                _settings.ResumeFile = _folderOfIndex.TryGetValue(c.Path, out var resumeFolder) ? resumeFolder : c.Path;
                _settings.Save();
            }
            _watcher?.Dispose();
            foreach (var w in _dirWatchers) w.Dispose();
            if (_server is not null) await _server.DisposeAsync();
        };
    }

    // ---------- Update-Hinweis ----------

    private static bool s_updateChecked;
    private string? _updateUrl;

    /// <summary>Fragt (höchstens alle 12 Stunden, nur im ersten Fenster) die neueste Release ab und zeigt bei einer neueren Version einen Hinweis in der Leiste.</summary>
    private async Task CheckForUpdateAsync()
    {
        if (s_updateChecked || !_settings.CheckUpdates) return;
        s_updateChecked = true;
        var testUrl = Environment.GetEnvironmentVariable("MDV_UPDATE_URL"); // nur für Tests
        if (testUrl is null && DateTime.UtcNow - _settings.LastUpdateCheck < TimeSpan.FromHours(12)) return;
        try
        {
            var latest = await UpdateCheck.FetchLatestAsync(testUrl);
            if (testUrl is null) { _settings.LastUpdateCheck = DateTime.UtcNow; _settings.Save(); }
            var current = typeof(MainWindow).Assembly.GetName().Version ?? new Version(1, 0, 0);
            if (latest is null || !UpdateCheck.IsNewer(latest.Tag, current)) return;
            _updateUrl = latest.Url;
            UpdateButton.Content = "⬆ " + latest.Tag;
            ToolTip.SetTip(UpdateButton, $"Neue Version {latest.Tag} verfügbar – öffnet die Download-Seite im Browser");
            UpdateButton.IsVisible = true;
        }
        catch { /* offline oder GitHub nicht erreichbar: kein Hinweis, kein Fehler */ }
    }

    private void OnUpdateClicked(object? sender, RoutedEventArgs e)
    {
        if (_updateUrl is not null) ExternalOpener.Open(_updateUrl);
    }

    // ---------- Zweiter Start / Windows-Integration ----------

    /// <summary>Wird aufgerufen, wenn ein weiterer Start eine Datei übergibt (Doppelklick im Explorer): im zuletzt aktiven Fenster öffnen.</summary>
    public static void HandleExternalRequest(string? path) => Dispatcher.UIThread.Post(async () =>
    {
        var w = s_active ?? s_windows.LastOrDefault();
        if (w is null) return;
        if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
        w.Activate();
        if (path is not null && (File.Exists(path) || Directory.Exists(path))) await w.OpenFileAsync(path, remember: true);
    });

    private void InitWindowsIntegration()
    {
        if (!OperatingSystem.IsWindows()) return;
        WindowsBox.IsVisible = true;
        RefreshWindowsStatus();
    }

    private void RefreshWindowsStatus()
    {
        if (!OperatingSystem.IsWindows()) return;
        var reg = WindowsIntegration.IsRegistered();
        WindowsStatus.Text = reg
            ? "Eingetragen. Wähle in den Windows-Einstellungen unter „Standard-Apps“ für .md den MarkDown Viewer."
            : "Noch nicht eingetragen.";
        RegisterButton.Content = reg ? "Erneut eintragen / Öffnen-mit-Einstellungen" : "Mit .md-Dateien verknüpfen";
        UnregisterButton.IsVisible = reg;
    }

    private void OnRegisterAssociation(object? sender, RoutedEventArgs e)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            WindowsIntegration.Register();
            RefreshWindowsStatus();
            WindowsIntegration.OpenDefaultAppsSettings();
        }
        catch (Exception ex) { WindowsStatus.Text = "Eintragen fehlgeschlagen: " + ex.Message; }
    }

    private void OnUnregisterAssociation(object? sender, RoutedEventArgs e)
    {
        if (!OperatingSystem.IsWindows()) return;
        try { WindowsIntegration.Unregister(); RefreshWindowsStatus(); }
        catch (Exception ex) { WindowsStatus.Text = "Entfernen fehlgeschlagen: " + ex.Message; }
    }

    // ---------- Öffnen & Navigation ----------

    /// <param name="remember">true nur für Dateien, die der Anwender selbst öffnet (Drag &amp; Drop, Startargument, Liste) – nicht für Links, Baum oder Suche.</param>
    private async Task OpenFileAsync(string path, string? fragment = null, bool remember = false, bool restore = false)
    {
        path = Path.GetFullPath(path);
        if (Directory.Exists(path)) { await OpenFolderAsync(path, remember); return; }
        if (!File.Exists(path)) return;
        if (LinkResolver.IsPdf(path)) { if (!_settings.PdfInViewer) { ExternalOpener.Open(path); return; } }
        else if (!LinkResolver.IsMarkdown(path) && !LinkResolver.IsImage(path)) { ExternalOpener.Open(path); return; }
        if (remember) { _settings.AddRecent(path); RefreshRecent(); }
        var y = restore && fragment is null && _settings.Positions.TryGetValue(path, out var saved) ? saved : 0;
        await NavigateToAsync(new HistoryEntry(path, ViewMode.Normal, fragment, y));
    }

    private async Task NavigateToAsync(HistoryEntry entry)
    {
        if (_server is null) return;
        await CaptureScrollAsync();
        if (entry.Mode == ViewMode.Normal && entry.From is null && _history.Current is { Mode: ViewMode.Normal } cur)
        {
            // Kapitel-Zugehörigkeit: von welchem Dokument aus ist dieses ein Unterkapitel? (für „Vorheriges/Nächstes Kapitel“)
            string? parent = null;
            if (LinkResolver.PathComparer.Equals(cur.Path, entry.Path)) parent = cur.From;
            else if (cur.From is not null && _engine.GetLinkedMarkdownFiles(cur.From).Contains(entry.Path, LinkResolver.PathComparer)) parent = cur.From;
            else if (_engine.GetLinkedMarkdownFiles(cur.Path).Contains(entry.Path, LinkResolver.PathComparer)) parent = cur.Path;
            entry = entry with { From = parent };
        }
        _history.Navigate(entry);
        Load(_history.Current!);
    }

    // ---------- Ordner öffnen ----------

    private readonly Dictionary<string, string> _folderOfIndex = new(StringComparer.Ordinal);

    /// <summary>Öffnet einen ganzen Ordner: erzeugt eine Übersichtsseite aller Markdown-Dateien und zeigt sie als Wurzel des Baums.</summary>
    private async Task OpenFolderAsync(string folder, bool remember)
    {
        string index;
        try { index = await Task.Run(() => FolderIndex.Write(folder, _engine)); }
        catch (Exception ex) { ShowStatus("Ordner konnte nicht gelesen werden: " + ex.Message); return; }
        _folderOfIndex[index] = folder;
        if (remember) { _settings.AddRecent(folder); RefreshRecent(); }
        await NavigateToAsync(new HistoryEntry(index, ViewMode.Normal));
    }

    /// <summary>Anzeigepfad: bei der Ordner-Übersicht der Ordner selbst.</summary>
    private string DisplayPath(string path) => _folderOfIndex.TryGetValue(path, out var f) ? "Ordner: " + f : path;

    private async void OnBack(object? sender, RoutedEventArgs e) => await GoAsync(back: true);
    private async void OnForward(object? sender, RoutedEventArgs e) => await GoAsync(back: false);

    private async Task GoAsync(bool back)
    {
        if (_server is null) return;
        if (!(back ? _history.CanGoBack : _history.CanGoForward)) return;
        await CaptureScrollAsync();
        var entry = back ? _history.Back() : _history.Forward();
        if (entry is not null) Load(entry);
    }

    private void Load(HistoryEntry entry)
    {
        if (_server is null) return;
        if (!File.Exists(entry.Path))
        {
            PathText.Text = "Datei nicht gefunden: " + entry.Path;
            return;
        }

        ResetFind();
        var url = _server.DocUrl(entry.Path, entry.Mode, _theme, entry.ScrollY, entry.Fragment, entry.From, _settings.Wide);
        _zoom = entry.Mode == ViewMode.Normal && _settings.Zoom.TryGetValue(entry.Path, out var zz) ? zz : 1.0;
        _allowedUrl = url;
        StartScreen.IsVisible = false;
        CloseButton.IsEnabled = true;
        Web.IsVisible = true;
        Web.Navigate(new Uri(url));

        PathText.Text = DisplayPath(entry.Path) + (entry.Mode switch
        {
            ViewMode.PrintSingle => "   —   Druckansicht",
            ViewMode.PrintTree => "   —   Druckansicht (ganzer Baum)",
            ViewMode.Graph => "   —   Dokumentgraph",
            _ => ""
        });
        _tab.Title = IsHelp(entry.Path) ? "Hilfe" : _folderOfIndex.TryGetValue(entry.Path, out var folderTitle) ? FolderIndex.Title(folderTitle) : Path.GetFileNameWithoutExtension(entry.Path);
        Title = _tab.Title + " – MarkDown Viewer";
        RebuildTabs();
        BackButton.IsEnabled = _history.CanGoBack;
        ForwardButton.IsEnabled = _history.CanGoForward;

        WatchFile(entry.Path);
        if (entry.Mode == ViewMode.Normal)
        {
            _ = RefreshSidebarAsync(entry.Path);
        }
    }

    /// <summary>Dokument schließen und zur Startseite zurückkehren (die Wiederaufnahme beim nächsten Start entfällt dann).</summary>
    private void OnNewWindow(object? sender, RoutedEventArgs e) => OpenNewWindow();

    /// <summary>Weiteres, unabhängiges Fenster (eigener Verlauf, eigener lokaler Server).</summary>
    private static void OpenNewWindow() => new MainWindow(null).Show();

    private void OnCloseDocument(object? sender, RoutedEventArgs e) => CloseDocument();

    private void CloseDocument()
    {
        if (_history.Current is { Mode: ViewMode.Normal } closing) PushClosed(closing.Path);
        _history.Clear();
        _tab.Title = "Neuer Tab";
        ShowStart();
        RebuildTabs();
        if (_tabs.All(t => t.History.Current is null)) { _settings.ResumeFile = null; _settings.Save(); }
        RefreshRecent();
    }

    /// <summary>Zeigt die Startseite (leerer Tab) und räumt die Seitenleiste.</summary>
    private void ShowStart()
    {
        _watcher?.Dispose();
        _watcher = null;
        foreach (var w in _dirWatchers) w.Dispose();
        _dirWatchers.Clear();
        _treeDocs = [];
        _treePdfs = [];
        _allowedUrl = null;
        _sidebarRefresh++;
        OutlineTree.ItemsSource = null;
        DocTree.ItemsSource = null;
        SearchResults.ItemsSource = null;
        TreeSearchStatus.Text = "";
        _linksRefresh++;
        _tasksRefresh++;
        BrokenList.ItemsSource = null;
        BackList.ItemsSource = null;
        OrphanList.ItemsSource = null;
        TasksList.ItemsSource = null;
        ChangedList.ItemsSource = null;
        TasksTab.Header = "Aufgaben";
        BrokenHeader.Text = "Defekte Links im Baum";
        BackHeader.Text = "Verlinkt von";
        OrphanHeader.Text = "Verwaiste Dokumente";
        LinksTab.Header = "Links";
        Web.IsVisible = false;
        StartScreen.IsVisible = true;
        CloseButton.IsEnabled = false;
        BackButton.IsEnabled = ForwardButton.IsEnabled = false;
        PathText.Text = "";
        Title = "MarkDown Viewer";
        RefreshRecent();
    }

    private async Task CaptureScrollAsync()
    {
        if (!Web.IsVisible || _history.Current is null) return;
        try
        {
            var raw = await Web.InvokeScript("String(window.scrollY)");
            if (double.TryParse(raw?.Trim('"'), NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
            {
                _history.UpdateScroll(y);
                RememberPosition(_history.Current!.Path, y);
            }
        }
        catch { /* Seite evtl. noch nicht geladen */ }
    }

    // ---------- WebView-Ereignisse ----------

    private void OnNavigationStarted(object? sender, WebViewNavigationStartingEventArgs e)
    {
        var uri = e.Request;
        if (uri is null || _server is null) return;
        if (uri.Scheme is "about" or "data" or "blob") return;
        if (_allowedUrl is not null && uri.AbsoluteUri == new Uri(_allowedUrl).AbsoluteUri) return;

        if (_server.TryParseAction(uri, out var action))
        {
            e.Cancel = true;
            Dispatcher.UIThread.Post(async () => await HandlePageActionAsync(action));
            return;
        }

        if (_server.TryParse(uri, out var path, out var mode, out var fragment))
        {
            var cur = _history.Current;
            // Anker im selben Dokument oder Neuladen: im Seitenkontext belassen
            if (!LocalServer.WantsNewTab(uri) && cur is not null && cur.Mode == mode &&
                string.Equals(cur.Path, path, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                return;
            e.Cancel = true;
            var newTab = LocalServer.WantsNewTab(uri);
            Dispatcher.UIThread.Post(async () => await RouteLocalAsync(path, fragment, newTab));
            return;
        }

        e.Cancel = true;
        if (uri.Host == "127.0.0.1" && uri.Port == _server.Port) return; // eigener Server, aber kein gültiges Ziel
        if (uri.Scheme == "file")
        {
            // Wird eine Datei auf das WebView gezogen, navigiert es zu file:// – wir öffnen sie im Viewer.
            var local = uri.LocalPath;
            var frag = uri.Fragment.Length > 1 ? Uri.UnescapeDataString(uri.Fragment[1..]) : null;
            Dispatcher.UIThread.Post(async () =>
            {
                if ((LinkResolver.IsMarkdown(local) || LinkResolver.IsPdf(local) || LinkResolver.IsImage(local)) && File.Exists(local)) { _settings.AddRecent(Path.GetFullPath(local)); RefreshRecent(); }
                await RouteLocalAsync(local, frag);
            });
        }
        else if (uri.Scheme is "http" or "https" or "mailto" or "tel")
        {
            ExternalOpener.Open(uri.AbsoluteUri);
        }
    }

    // ---------- Aktionen der Seite (Diagramm speichern) ----------

    /// <summary>Nur für automatisierte Tests: Zielpfad statt Speichern-Dialog.</summary>
    internal string? ExportTestPath = null;

    private async Task HandlePageActionAsync(string action)
    {
        switch (action)
        {
            case "back": await GoAsync(true); return;
            case "find": SearchBox.Focus(); SearchBox.SelectAll(); return;
            case "quick": await QuickOpenAsync(); return;
            case "print": await PrintAsync(); return;
            case "close": await CloseTabAsync(_tab); return;
            case "newwindow": OpenNewWindow(); return;
            case "sidebar": OnToggleSidebar(null, new RoutedEventArgs()); return;
            case "bookmark": await ToggleBookmarkWithNoteAsync(); return;
            case "help": await OpenHelpAsync(); return;
            case "fullscreen": await ToggleFocusModeAsync(); return;
            default:
                if (action != "export") { await HandleMoreActionAsync(action); return; }
                break;
        }
        try
        {
            var raw = await Web.InvokeScript("window.__export ? JSON.stringify(window.__export) : ''");
            var json = UnwrapScriptResult(raw);
            if (string.IsNullOrEmpty(json)) return;
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("error", out var err)) { ShowStatus(err.GetString() ?? "Export fehlgeschlagen."); return; }
            var name = root.GetProperty("name").GetString() ?? "diagramm";
            var bytes = root.GetProperty("encoding").GetString() == "base64"
                ? Convert.FromBase64String(root.GetProperty("data").GetString() ?? "")
                : new System.Text.UTF8Encoding(false).GetBytes(root.GetProperty("data").GetString() ?? "");
            var ext = Path.GetExtension(name).TrimStart('.');

            string? target = ExportTestPath;
            if (target is null)
            {
                var file = await StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
                {
                    Title = "Diagramm speichern",
                    SuggestedFileName = name,
                    DefaultExtension = ext,
                    FileTypeChoices = [new Avalonia.Platform.Storage.FilePickerFileType(ext.ToUpperInvariant()) { Patterns = [$"*.{ext}"] }]
                });
                target = file?.Path.LocalPath;
            }
            if (target is null) return;
            await File.WriteAllBytesAsync(target, bytes);
            ShowStatus($"Gespeichert: {target}");
        }
        catch (Exception ex) { ShowStatus("Speichern fehlgeschlagen: " + ex.Message); }
    }

    /// <summary>Druckansicht direkt als PDF speichern (ohne Systemdialog). Wo die Plattform es nicht kann, bleibt der Systemdruck.</summary>
    private async Task SavePdfAsync()
    {
        var cur = _history.Current;
        try
        {
            string? target = PdfTestPath;
            if (target is null)
            {
                var file = await StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
                {
                    Title = "Als PDF speichern",
                    SuggestedFileName = (cur is null ? "dokument" : Path.GetFileNameWithoutExtension(cur.Path)) + ".pdf",
                    DefaultExtension = "pdf",
                    FileTypeChoices = [new Avalonia.Platform.Storage.FilePickerFileType("PDF") { Patterns = ["*.pdf"] }]
                });
                target = file?.Path.LocalPath;
                if (target is null) return;
            }
            var printing = Web.PrintToPdfStreamAsync();
            if (await Task.WhenAny(printing, Task.Delay(30000)) != printing)
                throw new TimeoutException("Zeitüberschreitung – die WebView hat kein PDF geliefert");
            await using var pdf = await printing;
            await using var fs = File.Create(target);
            await pdf.CopyToAsync(fs);
            ShowStatus($"PDF gespeichert: {target}");
            if (Cli.Active) Environment.Exit(0);
        }
        catch (Exception ex)
        {
            if (Cli.Active) { Console.Error.WriteLine("PDF-Fehler: " + ex.Message); Environment.Exit(3); }
            ShowStatus("PDF-Export hier nicht möglich (" + ex.Message + "). Bitte „Drucken“ wählen und im Systemdialog als PDF speichern.");
        }
    }

    /// <summary>WebView2 liefert Skriptergebnisse JSON-kodiert (in Anführungszeichen), andere Engines unverändert.</summary>
    private static string? UnwrapScriptResult(string? raw)
    {
        if (raw is null) return null;
        raw = raw.Trim();
        if (raw.Length >= 2 && raw[0] == '"' && raw[^1] == '"')
        {
            try { return JsonSerializer.Deserialize<string>(raw); } catch { }
        }
        return raw;
    }

    private async void ShowStatus(string text)
    {
        var shown = PathText.Text;
        PathText.Text = text;
        await Task.Delay(5000);
        if (PathText.Text == text) PathText.Text = shown;
    }

    private void OnNewWindowRequested(object? sender, WebViewNewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        var uri = e.Request;
        if (uri is null) return;
        if (_server is not null && _server.TryParse(uri, out var path, out _, out var frag))
            Dispatcher.UIThread.Post(async () => await RouteLocalAsync(path, frag));
        else if (uri.Scheme is "http" or "https" or "mailto")
            ExternalOpener.Open(uri.AbsoluteUri);
    }

    private async Task RouteLocalAsync(string path, string? fragment, bool newTab = false)
    {
        if (Directory.Exists(path)) { ExternalOpener.Open(path); return; }
        if (!File.Exists(path)) return;
        if (LinkResolver.IsMarkdown(path) || LinkResolver.IsImage(path) || (LinkResolver.IsPdf(path) && _settings.PdfInViewer)) { if (newTab) await OpenInNewTabAsync(path, fragment); else await NavigateToAsync(new HistoryEntry(path, ViewMode.Normal, fragment)); }
        else ExternalOpener.Open(path);
    }

    private async Task OnNavigationCompletedAsync()
    {
        await ApplyZoomAsync();
        if (_focusMode) { try { await Web.InvokeScript("document.documentElement.dataset.focus='1'"); } catch { } }
        if (_pendingPrint || _pendingPdf)
        {
            var toPdf = _pendingPdf;
            _pendingPrint = _pendingPdf = false;
            for (var i = 0; i < 120; i++)
            {
                try
                {
                    var ready = await Web.InvokeScript("String(window.__ready === true)");
                    if (ready?.Contains("true") == true) break;
                }
                catch { }
                await Task.Delay(250);
            }
            if (toPdf) await SavePdfAsync(); else Web.ShowPrintUI();
        }
        if (_pendingScript is not null) await RunPendingScriptAsync();
        if (_pendingFind is not null)
        {
            var q = _pendingFind;
            _pendingFind = null;
            await Task.Delay(300);
            await FindAsync(q, backwards: false);
        }
    }

    // ---------- Drag & Drop ----------

    private void OnDragOver(object? sender, DragEventArgs e) => e.DragEffects = DragDropEffects.Copy;

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        var path = e.DataTransfer.TryGetFiles()?.FirstOrDefault()?.Path.LocalPath;
        if (path is null) return;
        await OpenFileAsync(path, remember: true, restore: true); // Datei oder Ordner
    }

    // ---------- Sidebar ----------

    private async Task RefreshSidebarAsync(string path)
    {
        if (LinkResolver.IsPdf(path)) { await RefreshPdfSidebarAsync(path); return; }
        if (LinkResolver.IsImage(path)) { await RefreshImageSidebarAsync(path); return; }
        var token = ++_sidebarRefresh;
        DocumentInfo info;
        DocNode root;
        try { (info, root) = await Task.Run(() => (_engine.Analyze(path), DocumentTree.Build(path, _engine))); }
        catch { return; }
        if (token != _sidebarRefresh) return;

        _filling = true;
        try
        {
            OutlineTree.ItemsSource = BuildOutline(info.Outline);
            _treeDocs = DocumentTree.Flatten(root);
            _treePdfs = DocumentTree.FlattenPdfs(root);
            DocTree.ItemsSource = new[] { BuildTreeItem(root) };
            if (DocTree.Items.FirstOrDefault() is TreeViewItem rootItem) rootItem.IsExpanded = true;
        }
        finally { _filling = false; }
        if (!IsHelp(path) && !_folderOfIndex.ContainsKey(path)) _tab.Title = info.Title;
        Title = _tab.Title + " – MarkDown Viewer";
        RebuildTabs();
        _ = RefreshLinksAsync(path, _treeDocs);
        _ = RefreshTasksAsync();
        RefreshChanged();
        RewatchFolders();
    }

    // ---------- Tab „Links“: defekte Links im Baum, Rückverweise ----------

    private int _linksRefresh;

    private async Task RefreshLinksAsync(string current, IReadOnlyList<DocNode> docs)
    {
        var token = ++_linksRefresh;
        BrokenHeader.Text = "Defekte Links im Baum …";
        BackHeader.Text = "Verlinkt von …";
        var files = docs.Select(d => d.Path).ToList();
        if (files.Count == 0) files.Add(current);
        var baseDir = Path.GetDirectoryName(files[0])!;

        IReadOnlyList<BrokenLink> broken;
        try { broken = await Task.Run(() => LinkChecker.Check(files, _engine)); } catch { return; }
        if (token != _linksRefresh) return;
        BrokenList.ItemsSource = broken.Select(b =>
        {
            var rel = Path.GetRelativePath(baseDir, b.File).Replace('\\', '/');
            var item = new ListBoxItem
            {
                Tag = b,
                Content = new TextBlock { Text = $"{rel}:{b.Line}\n{Truncate(b.Url, 60)}  ({b.Reason})", TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = 12 }
            };
            ToolTip.SetTip(item, $"{b.File}:{b.Line}\n{b.Url}\n{b.Reason}");
            return item;
        }).ToList();
        BrokenHeader.Text = broken.Count == 0 ? $"Keine defekten Links ({files.Count} Dokument(e) geprüft)" : $"{broken.Count} defekte(r) Link(s) in {files.Count} Dokument(en)";
        LinksTab.Header = broken.Count == 0 ? "Links ✓" : $"Links ⚠ {broken.Count}";

        BackLinkResult back;
        try { back = await Task.Run(() => BackLinks.Find(current, _engine)); } catch { return; }
        if (token != _linksRefresh) return;
        BackList.ItemsSource = back.Links.Select(l =>
        {
            var item = new ListBoxItem { Tag = l.Path, Content = new TextBlock { Text = l.Title + "\n" + Path.GetRelativePath(back.Root, l.Path).Replace('\\', '/'), FontSize = 12, TextWrapping = Avalonia.Media.TextWrapping.Wrap } };
            ToolTip.SetTip(item, l.Path);
            return item;
        }).ToList();
        BackHeader.Text = back.Links.Count == 0
            ? "Nirgends verlinkt" + (back.Complete ? "" : " (Suche unvollständig)")
            : $"Verlinkt von {back.Links.Count} Dokument(en)" + (back.Complete ? "" : " (Suche unvollständig)");
        ToolTip.SetTip(BackHeader, "Suchbereich: " + back.Root);

        OrphanHeader.Text = "Verwaiste Dokumente …";
        (string Root, IReadOnlyList<BackLink> Orphans, bool Complete) orphans;
        try { orphans = await Task.Run(() => BackLinks.FindOrphans(current, _engine)); } catch { return; }
        if (token != _linksRefresh) return;
        OrphanList.ItemsSource = orphans.Orphans.Select(l =>
        {
            var item = new ListBoxItem { Tag = l.Path, Content = new TextBlock { Text = l.Title + "\n" + Path.GetRelativePath(orphans.Root, l.Path).Replace('\\', '/'), FontSize = 12, TextWrapping = Avalonia.Media.TextWrapping.Wrap } };
            ToolTip.SetTip(item, l.Path);
            return item;
        }).ToList();
        OrphanHeader.Text = orphans.Orphans.Count == 0
            ? "Keine verwaisten Dokumente" + (orphans.Complete ? "" : " (Suche unvollständig)")
            : $"{orphans.Orphans.Count} verwaiste(s) Dokument(e): nichts verlinkt darauf" + (orphans.Complete ? "" : " (unvollständig)");
        ToolTip.SetTip(OrphanHeader, "Suchbereich: " + orphans.Root + " (ohne README/index)");
    }

    private async void OnBrokenSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (BrokenList.SelectedItem is not ListBoxItem { Tag: BrokenLink b }) return;
        BrokenList.SelectedItem = null;
        var q = string.IsNullOrWhiteSpace(b.Text) ? b.Url : b.Text;
        if (LinkResolver.PathComparer.Equals(_history.Current?.Path ?? "", b.File) && _history.Current?.Mode == ViewMode.Normal)
        { await FindAsync(q, false); return; }
        _pendingFind = q;
        await OpenFileAsync(b.File);
    }

    private async void OnBackSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (BackList.SelectedItem is not ListBoxItem { Tag: string path }) return;
        BackList.SelectedItem = null;
        await OpenFileAsync(path);
    }

    private static List<TreeViewItem> BuildOutline(IReadOnlyList<OutlineItem> items)
    {
        var roots = new List<TreeViewItem>();
        var stack = new Stack<(int Level, TreeViewItem Item)>();
        foreach (var o in items)
        {
            var item = new TreeViewItem { Header = o.Text, Tag = o.Id, IsExpanded = true };
            while (stack.Count > 0 && stack.Peek().Level >= o.Level) stack.Pop();
            if (stack.Count == 0) roots.Add(item);
            else ((List<TreeViewItem>)stack.Peek().Item.ItemsSource!).Add(item);
            item.ItemsSource = new List<TreeViewItem>();
            stack.Push((o.Level, item));
        }
        return roots;
    }

    private static TreeViewItem BuildTreeItem(DocNode node)
    {
        var item = new TreeViewItem
        {
            Header = node.IsPdf ? "📄 " + node.Title : node.IsImage ? "🖼 " + node.Title : node.Title,
            Tag = node.Path,
            IsExpanded = node.Depth < 2
        };
        ToolTip.SetTip(item, node.Path);
        if (node.Children.Count > 0) item.ItemsSource = node.Children.Select(BuildTreeItem).ToList();
        return item;
    }

    private async void OnOutlineSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_filling || OutlineTree.SelectedItem is not TreeViewItem { Tag: string id } || id.Length == 0) return;
        if (_history.Current?.Mode != ViewMode.Normal) return;
        if (id.StartsWith("pdf:", StringComparison.Ordinal)) { try { await Web.InvokeScript($"window.__pdfGoOutline({id[4..]})"); } catch { } return; }
        await Web.InvokeScript($"(function(){{var e=document.getElementById({JsonSerializer.Serialize(id)});if(e)e.scrollIntoView();}})()");
    }

    private async void OnDocTreeSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_filling || DocTree.SelectedItem is not TreeViewItem { Tag: string path }) return;
        if (string.Equals(_history.Current?.Path, path, StringComparison.Ordinal) && _history.Current?.Mode == ViewMode.Normal) return;
        await OpenFileAsync(path);
    }

    private void OnToggleSidebar(object? sender, RoutedEventArgs e)
    {
        var show = !Sidebar.IsVisible;
        Sidebar.IsVisible = show;
        Splitter.IsVisible = show;
        BodyGrid.ColumnDefinitions[0].Width = show ? new GridLength(300) : new GridLength(0);
    }

    // ---------- Suche ----------

    private async void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await SearchAsync(backwards: e.KeyModifiers.HasFlag(KeyModifiers.Shift));
    }

    private async void OnFindNext(object? sender, RoutedEventArgs e) => await SearchAsync(false);
    private async void OnFindPrev(object? sender, RoutedEventArgs e) => await SearchAsync(true);

    private async Task SearchAsync(bool backwards)
    {
        var q = SearchBox.Text?.Trim();
        if (string.IsNullOrEmpty(q)) return;
        if (TreeSearchBox.IsChecked == true)
        {
            TreeQueryBox.Text = q;
            await TreeSearchAsync(q);
            Sidebar.SelectedItem = SearchTab;
            if (!Sidebar.IsVisible) OnToggleSidebar(null, new RoutedEventArgs());
        }
        else
        {
            await FindAsync(q, backwards);
        }
    }

    private async void OnTreeQueryKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await TreeSearchAsync(TreeQueryBox.Text?.Trim());
    }

    private async Task TreeSearchAsync(string? q)
    {
        SearchResults.ItemsSource = null;
        if (string.IsNullOrEmpty(q)) { TreeSearchStatus.Text = ""; return; }
        var files = _treeDocs.Select(d => d.Path).Concat(_treePdfs.Select(d => d.Path)).ToList();
        if (files.Count == 0 && _history.Current is not null) files.Add(_history.Current.Path);
        if (files.Count == 0) { TreeSearchStatus.Text = "Kein Dokument geöffnet."; return; }
        var hits = await Task.Run(() => TreeSearch.Search(files, q));
        SearchResults.ItemsSource = hits.Select(h => new ListBoxItem
        {
            Content = LinkResolver.IsPdf(h.Path)
                ? $"{Path.GetFileName(h.Path)}, S. {h.Line}  {Truncate(h.Snippet, 90)}"
                : $"{Path.GetFileName(h.Path)}:{h.Line}  {Truncate(h.Snippet, 90)}",
            Tag = h.Path,
            DataContext = LinkResolver.IsPdf(h.Path) ? h.Line : (int?)null
        }).ToList();
        TreeSearchStatus.Text = hits.Count == 0
            ? $"Keine Treffer in {files.Count} Dokument(en)."
            : $"{hits.Count} Treffer in {files.Count} Dokument(en).";
    }

    private string? _findQuery;
    private CancellationTokenSource? _findDebounce;

    /// <summary>Alle Treffer hervorheben; neue Suche springt zum ersten Treffer ab dem sichtbaren Bereich, dieselbe Suche zum nächsten/vorherigen.</summary>
    private async Task FindAsync(string q, bool backwards)
    {
        if (!Web.IsVisible) return;
        var step = q == _findQuery ? (backwards ? -1 : 1) : 0;
        if (IsPdfDoc)
            for (var i = 0; i < 40; i++)
            {
                try { if ((await Web.InvokeScript("String(window.__ready === true)"))?.Contains("true") == true) break; } catch { }
                await Task.Delay(150);
            }
        try
        {
            var res = UnwrapScriptResult(await Web.InvokeScript($"window.__find({JsonSerializer.Serialize(q)}, {step})"));
            if (IsPdfDoc)
            {
                await Task.Delay(300); // pdf.js zählt die Treffer asynchron
                res = UnwrapScriptResult(await Web.InvokeScript("window.__findCount()"));
            }
            _findQuery = q;
            FindCount.Text = res?.Replace("/", " / ") ?? "";
        }
        catch { FindCount.Text = ""; }
    }

    private void ResetFind() { _findQuery = null; FindCount.Text = ""; }

    /// <summary>Während des Tippens suchen und hervorheben (leicht verzögert); bei leerem Feld Markierungen entfernen.</summary>
    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        _findDebounce?.Cancel();
        if (!Web.IsVisible || _history.Current?.Mode != ViewMode.Normal) return;
        var cts = _findDebounce = new CancellationTokenSource();
        var q = SearchBox.Text?.Trim() ?? "";
        _ = Task.Run(async () =>
        {
            try { await Task.Delay(250, cts.Token); } catch (OperationCanceledException) { return; }
            Dispatcher.UIThread.Post(async () =>
            {
                if (cts.IsCancellationRequested || TreeSearchBox.IsChecked == true) return;
                if (q.Length == 0) { try { await Web.InvokeScript("window.__findClear()"); } catch { } ResetFind(); }
                else { _findQuery = null; await FindAsync(q, false); }
            });
        });
    }

    private async void OnSearchResultSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (SearchResults.SelectedItem is not ListBoxItem { Tag: string path } resultItem) return;
        var q = TreeQueryBox.Text?.Trim();
        if (string.IsNullOrEmpty(q)) q = SearchBox.Text?.Trim();
        var page = resultItem.DataContext as int?;
        if (string.Equals(_history.Current?.Path, path, StringComparison.Ordinal) && _history.Current?.Mode == ViewMode.Normal)
        {
            if (page is not null) { try { await Web.InvokeScript($"window.__pdfGoPage({page})"); } catch { } }
            if (!string.IsNullOrEmpty(q)) await FindAsync(q, false);
            return;
        }
        _pendingFind = q;
        await OpenFileAsync(path, page is null ? null : $"page={page}");
    }

    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";

    // ---------- Drucken ----------

    // ---------- Schnellwahl (Strg+K) ----------

    private async Task QuickOpenAsync()
    {
        if (_history.Current is null || _server is null) return;
        var files = _treeDocs.Select(d => d.Path).Concat(_treePdfs.Select(d => d.Path)).ToList();
        if (files.Count == 0) files.Add(_history.Current.Path);
        var items = await Task.Run(() => QuickIndex.Build(files, _engine));
        var chosen = await new QuickOpenWindow(items).ShowDialog<QuickItem?>(this);
        if (chosen is null) return;
        if (LinkResolver.PathComparer.Equals(_history.Current?.Path ?? "", chosen.Path) && _history.Current?.Mode == ViewMode.Normal)
        {
            if (chosen.Fragment is not null)
                await Web.InvokeScript($"(function(){{var e=document.getElementById({JsonSerializer.Serialize(chosen.Fragment)});if(e)e.scrollIntoView();}})()");
            return;
        }
        await OpenFileAsync(chosen.Path, chosen.Fragment);
    }

    private async void OnPrint(object? sender, RoutedEventArgs e) => await PrintAsync();

    private async Task PrintAsync()
    {
        var cur = _history.Current;
        if (cur is null || _server is null) return;
        if (IsPdfDoc) { await PrintPdfAsync(); return; }
        var choice = await new PrintDialog(Math.Max(1, _treeDocs.Count)).ShowDialog<PrintChoice?>(this);
        if (choice is null) return;
        _pendingPrint = !choice.Pdf;
        _pendingPdf = choice.Pdf;
        await NavigateToAsync(new HistoryEntry(cur.Path, choice.Mode));
    }

    // ---------- Theme, Zoom, Live-Reload ----------

    private void ApplyAppTheme() =>
        Application.Current!.RequestedThemeVariant = _theme == "dark" ? ThemeVariant.Dark : ThemeVariant.Light; // Sepia läuft auf dem hellen Grundthema

    private async void OnToggleTheme(object? sender, RoutedEventArgs e)
    {
        await SetThemeAsync(_theme switch { "light" => "dark", "dark" => "sepia", _ => "light" });
    }

    private async void OnToggleWide(object? sender, RoutedEventArgs e)
    {
        _settings.Wide = WideButton.IsChecked == true;
        _settings.Save();
        if (_history.Current is { Mode: ViewMode.Normal })
        {
            await CaptureScrollAsync();
            Load(_history.Current);
        }
    }

    private async void OnZoomIn(object? sender, RoutedEventArgs e) => await SetZoomAsync(_zoom + 0.1);
    private async void OnZoomOut(object? sender, RoutedEventArgs e) => await SetZoomAsync(_zoom - 0.1);

    private async Task SetZoomAsync(double z)
    {
        _zoom = Math.Clamp(Math.Round(z, 1), 0.5, 3.0);
        if (_history.Current is { Mode: ViewMode.Normal } cur)
        {
            if (Math.Abs(_zoom - 1.0) < 0.05) _settings.Zoom.Remove(cur.Path);
            else
            {
                if (_settings.Zoom.Count > 300) _settings.Zoom.Clear();
                _settings.Zoom[cur.Path] = _zoom;
            }
            _settings.Save();
        }
        await ApplyZoomAsync(force: true);
    }

    private async Task ApplyZoomAsync(bool force = false)
    {
        if (!Web.IsVisible) return;
        if (IsPdfDoc)
        {
            if (force || Math.Abs(_zoom - 1.0) >= 0.05)
                try { await Web.InvokeScript($"window.__pdfZoom({_zoom.ToString("0.0", CultureInfo.InvariantCulture)})"); } catch { }
            return;
        }
        try { await Web.InvokeScript($"document.documentElement.style.zoom='{_zoom.ToString("0.0", CultureInfo.InvariantCulture)}'"); }
        catch { }
    }

    private void WatchFile(string path)
    {
        _watcher?.Dispose();
        try
        {
            _watcher = new FileSystemWatcher(Path.GetDirectoryName(path)!, Path.GetFileName(path))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName | NotifyFilters.CreationTime,
                EnableRaisingEvents = true
            };
            // Atomares Speichern (Temp-Datei + Umbenennen) löst Created/Renamed aus – daher alle Ereignisse.
            FileSystemEventHandler h = (_, _) => ScheduleReload(path);
            _watcher.Changed += h;
            _watcher.Created += h;
            _watcher.Renamed += (_, _) => ScheduleReload(path);
        }
        catch { _watcher = null; }
    }

    private void ScheduleReload(string path)
    {
        _reloadCts?.Cancel();
        var cts = _reloadCts = new CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            try { await Task.Delay(300, cts.Token); } catch (OperationCanceledException) { return; }
            Dispatcher.UIThread.Post(async () =>
            {
                var cur = _history.Current;
                if (cur is null || !string.Equals(cur.Path, path, StringComparison.Ordinal) || !File.Exists(path)) return;
                await CaptureScrollAsync();
                Load(_history.Current!);
            });
        });
    }

    // ---------- Gemerkte Position, Lesezeichen, Fokusmodus, Hilfe ----------

    private bool _positionsDirty;

    private bool IsHelp(string path) => string.Equals(path, HelpPath, StringComparison.Ordinal);

    /// <summary>Merkt, wo man in einem Dokument zuletzt war (nicht für Hilfe und Ordner-Übersichten).</summary>
    private void RememberPosition(string path, double y)
    {
        if (IsHelp(path) || _folderOfIndex.ContainsKey(path)) return;
        _settings.Positions.TryGetValue(path, out var old);
        var had = _settings.Positions.ContainsKey(path);
        if (y < 200) { if (had) { _settings.Positions.Remove(path); _positionsDirty = true; } return; }
        if (had && Math.Abs(old - y) < 50) return;
        if (_settings.Positions.Count > 300) _settings.Positions.Clear();
        _settings.Positions[path] = Math.Round(y);
        _positionsDirty = true;
    }

    private void RebuildBookmarks()
    {
        BookmarkMenu.Items.Clear();
        var set = new MenuItem { Header = "Lesezeichen setzen / entfernen", InputGesture = new KeyGesture(Key.D, KeyModifiers.Control) };
        set.Click += async (_, _) => await ToggleBookmarkWithNoteAsync();
        BookmarkMenu.Items.Add(set);
        if (_settings.Bookmarks.Count > 0)
        {
            BookmarkMenu.Items.Add(new Separator());
            foreach (var b in _settings.Bookmarks.ToList())
            {
                var item = new MenuItem { Header = (b.Label + (b.Note.Length > 0 ? "  –  " + b.Note : "")).Replace("_", "__") };
                item.Click += async (_, _) => await OpenBookmarkAsync(b);
                BookmarkMenu.Items.Add(item);
            }
            BookmarkMenu.Items.Add(new Separator());
            var clear = new MenuItem { Header = "Alle Lesezeichen entfernen" };
            clear.Click += (_, _) => { _settings.Bookmarks.Clear(); _settings.Save(); RebuildBookmarks(); ShowStatus("Alle Lesezeichen entfernt"); };
            BookmarkMenu.Items.Add(clear);
        }
        BookmarkList.ItemsSource = _settings.Bookmarks.Select(b => new ListBoxItem { Content = "🔖 " + b.Label + (b.Note.Length > 0 ? "\n      " + b.Note : ""), Tag = b }).ToList();
        BookmarkLabel.IsVisible = BookmarkList.IsVisible = _settings.Bookmarks.Count > 0;
    }

    private async Task OpenBookmarkAsync(Bookmark b)
    {
        if (!File.Exists(b.Path)) { ShowStatus("Datei nicht gefunden: " + b.Path); return; }
        await NavigateToAsync(new HistoryEntry(b.Path, ViewMode.Normal, null, b.ScrollY));
    }

    private async void OnBookmarkListSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (BookmarkList.SelectedItem is ListBoxItem { Tag: Bookmark b })
        {
            BookmarkList.SelectedItem = null;
            await OpenBookmarkAsync(b);
        }
    }

    /// <summary>Strg+D: Lesezeichen an der aktuellen Stelle setzen – oder entfernen, wenn dort schon eines ist.</summary>
    private async Task ToggleBookmarkAsync()
    {
        var cur = _history.Current;
        if (cur is null || cur.Mode != ViewMode.Normal || !Web.IsVisible) return;
        if (IsHelp(cur.Path) || _folderOfIndex.ContainsKey(cur.Path)) { ShowStatus("Für die Hilfe und Ordner-Übersichten gibt es keine Lesezeichen."); return; }
        await CaptureScrollAsync();
        var y = _history.Current!.ScrollY;
        var existing = _settings.Bookmarks.FirstOrDefault(b => LinkResolver.PathComparer.Equals(b.Path, cur.Path) && Math.Abs(b.ScrollY - y) < 300);
        if (existing is not null)
        {
            _settings.Bookmarks.Remove(existing);
            ShowStatus("Lesezeichen entfernt: " + existing.Label);
        }
        else
        {
            var heading = "";
            try { heading = UnwrapScriptResult(await Web.InvokeScript("window.__nearestHeading ? window.__nearestHeading() : ''")) ?? ""; } catch { }
            var title = _engine.GetTitle(cur.Path);
            var label = string.IsNullOrWhiteSpace(heading) || heading == title ? title : title + " › " + heading;
            if (_settings.Bookmarks.Count >= 100) _settings.Bookmarks.RemoveAt(0);
            _settings.Bookmarks.Add(new Bookmark { Path = cur.Path, Label = label, ScrollY = Math.Round(y) });
            ShowStatus("Lesezeichen gesetzt: " + label);
        }
        _settings.Save();
        RebuildBookmarks();
    }

    private bool _focusMode;
    private bool _sidebarWasVisible;

    /// <summary>F11: Vollbild ohne Leisten und Seitenleiste, nur der Text. F11 oder Esc beendet den Modus.</summary>
    private async Task ToggleFocusModeAsync()
    {
        _focusMode = !_focusMode;
        if (_focusMode)
        {
            _sidebarWasVisible = Sidebar.IsVisible;
            if (_sidebarWasVisible) OnToggleSidebar(null, new RoutedEventArgs());
        }
        else if (_sidebarWasVisible && !Sidebar.IsVisible) OnToggleSidebar(null, new RoutedEventArgs());
        MenuBar.IsVisible = Toolbar.IsVisible = !_focusMode;
        WindowState = _focusMode ? WindowState.FullScreen : WindowState.Normal;
        try { await Web.InvokeScript(_focusMode ? "document.documentElement.dataset.focus='1'" : "delete document.documentElement.dataset.focus"); } catch { }
    }

    private static string HelpPath => Path.Combine(Path.GetTempPath(), "MarkDownViewer", "hilfe.md");

    /// <summary>Öffnet die eingebaute Hilfe (ein Markdown-Dokument, im Viewer selbst dargestellt).</summary>
    private async Task OpenHelpAsync(string? fragment = null)
    {
        try
        {
            using var stream = typeof(MainWindow).Assembly.GetManifestResourceStream("hilfe.md")
                ?? throw new FileNotFoundException("Hilfe nicht im Programm enthalten");
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var v = typeof(MainWindow).Assembly.GetName().Version ?? new Version(1, 0, 0);
            var text = reader.ReadToEnd().Replace("{{VERSION}}", $"{v.Major}.{v.Minor}.{v.Build}");
            Directory.CreateDirectory(Path.GetDirectoryName(HelpPath)!);
            File.WriteAllText(HelpPath, text, new UTF8Encoding(false));
        }
        catch (Exception ex) { ShowStatus("Hilfe konnte nicht geöffnet werden: " + ex.Message); return; }
        await NavigateToAsync(new HistoryEntry(HelpPath, ViewMode.Normal, fragment));
    }

    private async void OnHelp(object? sender, RoutedEventArgs e) => await OpenHelpAsync();
    private async void OnHelpKeys(object? sender, RoutedEventArgs e) => await OpenHelpAsync("tastatur");
    private async void OnHelpInfo(object? sender, RoutedEventArgs e) => await OpenHelpAsync("info");

    // ---------- Tastatur / Maus / Start ----------

    private async void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        var ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        var alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        if (alt && e.Key == Key.Left) { e.Handled = true; await GoAsync(true); }
        else if (alt && e.Key == Key.Right) { e.Handled = true; await GoAsync(false); }
        else if (ctrl && e.Key == Key.N) { e.Handled = true; OpenNewWindow(); }
        else if (ctrl && e.Key == Key.W) { e.Handled = true; await CloseTabAsync(_tab); }
        else if (ctrl && e.Key == Key.T && e.KeyModifiers.HasFlag(KeyModifiers.Shift)) { e.Handled = true; await ReopenClosedAsync(); }
        else if (ctrl && e.Key == Key.T) { e.Handled = true; await NewTabAsync(); }
        else if (ctrl && e.Key == Key.Tab) { e.Handled = true; await CycleTabAsync(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1); }
        else if (ctrl && e.Key == Key.O) { e.Handled = true; await PickFileAsync(); }
        else if (ctrl && e.Key == Key.G) { e.Handled = true; await GotoHeadingAsync(); }
        else if (ctrl && e.Key == Key.F) { e.Handled = true; SearchBox.Focus(); SearchBox.SelectAll(); }
        else if (e.Key == Key.Escape && SearchBox.IsFocused) { e.Handled = true; SearchBox.Text = ""; }
        else if (ctrl && e.Key == Key.K) { e.Handled = true; await QuickOpenAsync(); }
        else if (ctrl && e.Key == Key.P) { e.Handled = true; await PrintAsync(); }
        else if (ctrl && (e.Key is Key.OemPlus or Key.Add)) { e.Handled = true; await SetZoomAsync(_zoom + 0.1); }
        else if (ctrl && (e.Key is Key.OemMinus or Key.Subtract)) { e.Handled = true; await SetZoomAsync(_zoom - 0.1); }
        else if (ctrl && (e.Key is Key.D0 or Key.NumPad0)) { e.Handled = true; await SetZoomAsync(1.0); }
        else if (ctrl && e.Key == Key.B) { e.Handled = true; OnToggleSidebar(null, new RoutedEventArgs()); }
        else if (ctrl && e.Key == Key.D) { e.Handled = true; await ToggleBookmarkWithNoteAsync(); }
        else if (e.Key == Key.F1) { e.Handled = true; await OpenHelpAsync(); }
        else if (e.Key == Key.F11) { e.Handled = true; await ToggleFocusModeAsync(); }
        else if (e.Key == Key.Escape && _focusMode) { e.Handled = true; await ToggleFocusModeAsync(); }
        else if (e.Key == Key.F3) { e.Handled = true; await SearchAsync(e.KeyModifiers.HasFlag(KeyModifiers.Shift)); }
    }

    private async void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var p = e.GetCurrentPoint(this).Properties;
        if (p.IsXButton1Pressed) { e.Handled = true; await GoAsync(true); }
        else if (p.IsXButton2Pressed) { e.Handled = true; await GoAsync(false); }
    }

    private void RefreshRecent()
    {
        var existing = _settings.Recent.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
        RecentList.ItemsSource = existing.Select(p => new ListBoxItem { Content = (Directory.Exists(p) ? "📁 " : "") + p, Tag = p }).ToList();
        RecentLabel.IsVisible = RecentList.IsVisible = existing.Count > 0;
    }

    private async void OnRecentSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (RecentList.SelectedItem is ListBoxItem { Tag: string path })
        {
            RecentList.SelectedItem = null;
            await OpenFileAsync(path, remember: true, restore: true);
        }
    }
}
