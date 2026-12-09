using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using MarkDownViewer.Core;

namespace MarkDownViewer;

// Tabs, Menüs, Aufgaben, Textmarker, Lesezeichen-Notizen, Verlaufsliste, Ordnerüberwachung, Befehlszeile.
public partial class MainWindow
{
    // ---------- Anzeigeoptionen für den Server ----------

    private static string UserCssPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MarkDownViewer", "viewer.css");

    private void ApplyViewSettings()
    {
        if (_server is null) return;
        var v = _server.View;
        v.EditCheckboxes = _settings.EditCheckboxes;
        v.Rail = _settings.Rail;
        v.FontFamily = _settings.FontFamily;
        v.FontSize = _settings.FontSize;
        v.UserCssPath = UserCssPath;
        _engine.ImagesInTree = _settings.ImagesInTree;
    }

    /// <summary>Nach Umschalten der Bilder-Option: Ordner-Übersicht neu schreiben, sonst Dokument und Seitenleiste neu laden.</summary>
    private async Task ReloadAfterImagesOptionAsync()
    {
        var cur = _history.Current;
        if (cur is null) return;
        var folder = _folderOfIndex.TryGetValue(cur.Path, out var f) ? f : null;
        if (folder is not null) { try { await Task.Run(() => FolderIndex.Write(folder, _engine)); } catch { } }
        await ReloadCurrentAsync();
        _ = RefreshSidebarAsync(cur.Path);
    }

    private async Task ReloadCurrentAsync()
    {
        if (_history.Current is null) return;
        await CaptureScrollAsync();
        Load(_history.Current);
    }

    // ---------- Tabs ----------

    private sealed class DocTab
    {
        public NavigationHistory History { get; } = new();
        public string Title { get; set; } = "Neuer Tab";
    }

    private void RebuildTabs()
    {
        TabBar.IsVisible = _tabs.Count > 1;
        TabStrip.Children.Clear();
        foreach (var t in _tabs.ToList())
        {
            var cur = t == _tab;
            var label = t.Title.Length > 26 ? t.Title[..25] + "…" : t.Title;
            var title = new Button { Content = label, Padding = new Thickness(10, 4, 4, 4), Background = Brushes.Transparent, BorderThickness = new Thickness(0), FontWeight = cur ? FontWeight.SemiBold : FontWeight.Normal, Opacity = cur ? 1 : 0.7 };
            title.Click += async (_, _) => await SwitchTabAsync(t);
            var close = new Button { Content = "✕", Padding = new Thickness(5, 4), Background = Brushes.Transparent, BorderThickness = new Thickness(0), FontSize = 11, Opacity = 0.6 };
            close.Click += async (_, _) => await CloseTabAsync(t);
            TabStrip.Children.Add(new Border
            {
                BorderThickness = new Thickness(0, 0, 0, cur ? 2 : 0),
                BorderBrush = Brushes.DodgerBlue,
                Child = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Children = { title, close } }
            });
        }
    }

    private async Task NewTabAsync()
    {
        var t = new DocTab();
        _tabs.Add(t);
        await SwitchTabAsync(t);
    }

    private async Task SwitchTabAsync(DocTab t)
    {
        if (t == _tab) { RebuildTabs(); return; }
        await CaptureScrollAsync();
        _tab = t;
        RebuildTabs();
        if (_history.Current is { } cur) Load(cur); else ShowStart();
    }

    private async Task CycleTabAsync(int dir)
    {
        if (_tabs.Count < 2) return;
        var i = (_tabs.IndexOf(_tab) + dir + _tabs.Count) % _tabs.Count;
        await SwitchTabAsync(_tabs[i]);
    }

    private async Task CloseTabAsync(DocTab t)
    {
        if (_tabs.Count == 1) { CloseDocument(); return; }
        var idx = _tabs.IndexOf(t);
        if (t.History.Current is { Mode: ViewMode.Normal } c) PushClosed(c.Path);
        _tabs.Remove(t);
        if (t == _tab)
        {
            _tab = _tabs[Math.Min(idx, _tabs.Count - 1)];
            RebuildTabs();
            if (_history.Current is { } cur) Load(cur); else ShowStart();
        }
        else RebuildTabs();
    }

    /// <summary>Öffnet im neuen Tab (Strg+Klick auf einen Link).</summary>
    private async Task OpenInNewTabAsync(string path, string? fragment)
    {
        await NewTabAsync();
        await NavigateToAsync(new HistoryEntry(path, ViewMode.Normal, fragment));
    }

    // ---------- Zuletzt geschlossen ----------

    private void PushClosed(string path)
    {
        if (IsHelp(path)) return;
        if (_folderOfIndex.TryGetValue(path, out var folder)) path = folder;
        _settings.Closed.RemoveAll(p => string.Equals(p, path, StringComparison.Ordinal));
        _settings.Closed.Add(path);
        if (_settings.Closed.Count > 15) _settings.Closed.RemoveRange(0, _settings.Closed.Count - 15);
        _settings.Save();
    }

    private async Task ReopenClosedAsync()
    {
        while (_settings.Closed.Count > 0)
        {
            var p = _settings.Closed[^1];
            _settings.Closed.RemoveAt(_settings.Closed.Count - 1);
            if (!File.Exists(p) && !Directory.Exists(p)) continue;
            _settings.Save();
            if (_history.Current is not null) await NewTabAsync();
            await OpenFileAsync(p, restore: true);
            return;
        }
        _settings.Save();
        ShowStatus("Keine geschlossenen Dokumente.");
    }

    // ---------- Menüs ----------

    private MenuItem _miSidebar = null!, _miRail = null!, _miWide = null!, _miEdit = null!, _miPdf = null!, _miImgTree = null!;
    private readonly List<(MenuItem Item, string Theme)> _miThemes = [];
    private readonly List<(MenuItem Item, string? Value)> _miFonts = [];
    private readonly List<(MenuItem Item, int Value)> _miSizes = [];

    private static MenuItem Item(string header, Action action, string? gesture = null)
    {
        var m = new MenuItem { Header = header };
        if (gesture is not null) m.InputGesture = KeyGesture.Parse(gesture);
        m.Click += (_, _) => action();
        return m;
    }

    private static MenuItem Check(string header, Action action, string? gesture = null)
    {
        var m = Item(header, action, gesture);
        m.ToggleType = MenuItemToggleType.CheckBox;
        return m;
    }

    private void BuildMenus()
    {
        FileMenu.Items.Add(Item("Datei öffnen …", async () => await PickFileAsync(), "Ctrl+O"));
        FileMenu.Items.Add(Item("Neuer Tab", async () => await NewTabAsync(), "Ctrl+T"));
        FileMenu.Items.Add(Item("Neues Fenster", OpenNewWindow, "Ctrl+N"));
        FileMenu.Items.Add(Item("Zuletzt geschlossenes wieder öffnen", async () => await ReopenClosedAsync(), "Ctrl+Shift+T"));
        FileMenu.Items.Add(new Separator());
        FileMenu.Items.Add(Item("Als HTML exportieren …", async () => await ExportHtmlAsync()));
        FileMenu.Items.Add(Item("PDF: Text exportieren (.txt) …", async () => await PdfScriptAsync("window.__exportText('txt')")));
        FileMenu.Items.Add(Item("PDF: Text als Markdown exportieren …", async () => await PdfScriptAsync("window.__exportText('md')")));
        FileMenu.Items.Add(Item("PDF: aktuelle Seite als PNG …", async () => await PdfScriptAsync("window.__exportPng()")));
        FileMenu.Items.Add(Item("PDF: Kopie speichern (mit Formularwerten) …", async () => await PdfScriptAsync("window.__exportCopy()")));
        FileMenu.Items.Add(Item("Drucken …", async () => await PrintAsync(), "Ctrl+P"));
        FileMenu.Items.Add(new Separator());
        FileMenu.Items.Add(Item("Tab / Dokument schließen", async () => await CloseTabAsync(_tab), "Ctrl+W"));

        _miSidebar = Check("Seitenleiste", () => OnToggleSidebar(null, new RoutedEventArgs()), "Ctrl+B");
        _miRail = Check("Gliederung am Rand", () => SetRail(!_settings.Rail, reload: false));
        _miWide = Check("Volle Lesebreite", () => { WideButton.IsChecked = !(WideButton.IsChecked == true); OnToggleWide(null, new RoutedEventArgs()); });
        ViewMenu.Items.Add(_miSidebar);
        ViewMenu.Items.Add(_miRail);
        ViewMenu.Items.Add(_miWide);
        ViewMenu.Items.Add(Item("Fokusmodus", async () => await ToggleFocusModeAsync(), "F11"));
        ViewMenu.Items.Add(Item("Dokumentgraph", async () => await ShowGraphAsync()));
        ViewMenu.Items.Add(new Separator());
        foreach (var (name, theme) in new[] { ("Hell", "light"), ("Dunkel", "dark"), ("Sepia", "sepia") })
        {
            var m = Check(name, async () => await SetThemeAsync(theme));
            _miThemes.Add((m, theme));
            ViewMenu.Items.Add(m);
        }
        ViewMenu.Items.Add(new Separator());
        var fonts = new MenuItem { Header = "Schriftart" };
        foreach (var (name, css) in new (string, string?)[] { ("Standard", null), ("Serif", "Georgia, 'Noto Serif', serif"), ("Sans", "Helvetica, Arial, sans-serif"), ("Mono", "Consolas, 'DejaVu Sans Mono', monospace") })
        {
            var m = Check(name, async () => { _settings.FontFamily = css; _settings.Save(); ApplyViewSettings(); await ReloadCurrentAsync(); });
            _miFonts.Add((m, css));
            fonts.Items.Add(m);
        }
        ViewMenu.Items.Add(fonts);
        var sizes = new MenuItem { Header = "Schriftgröße" };
        foreach (var px in new[] { 0, 14, 15, 17, 18, 20, 22 })
        {
            var m = Check(px == 0 ? "Standard" : px + " px", async () => { _settings.FontSize = px; _settings.Save(); ApplyViewSettings(); await ReloadCurrentAsync(); });
            _miSizes.Add((m, px));
            sizes.Items.Add(m);
        }
        ViewMenu.Items.Add(sizes);
        ViewMenu.Items.Add(new Separator());
        _miEdit = Check("Kästchen abhaken und speichern", async () => { _settings.EditCheckboxes = !_settings.EditCheckboxes; _settings.Save(); ApplyViewSettings(); await ReloadCurrentAsync(); });
        ViewMenu.Items.Add(_miEdit);
        _miPdf = Check("PDFs im Viewer öffnen", () => { _settings.PdfInViewer = !_settings.PdfInViewer; _settings.Save(); });
        ViewMenu.Items.Add(_miPdf);
        _miImgTree = Check("Bilder im Baum und in Ordner-Übersichten", async () => { _settings.ImagesInTree = !_settings.ImagesInTree; _settings.Save(); ApplyViewSettings(); await ReloadAfterImagesOptionAsync(); });
        ViewMenu.Items.Add(_miImgTree);
        ViewMenu.Items.Add(Item("Eigenes Stylesheet (viewer.css) anzeigen", () => ShowStatus("Datei: " + UserCssPath + "   (oder viewer.css im Ordner des Dokuments)")));

        ViewMenu.SubmenuOpened += (_, _) => SyncViewMenu();
        HighlightMenu.SubmenuOpened += async (_, _) => await FillHighlightMenuAsync();
        RebuildBookmarks();
        SyncViewMenu();
    }

    private void SyncViewMenu()
    {
        _miSidebar.IsChecked = Sidebar.IsVisible;
        _miRail.IsChecked = _settings.Rail;
        _miWide.IsChecked = _settings.Wide;
        _miEdit.IsChecked = _settings.EditCheckboxes;
        _miPdf.IsChecked = _settings.PdfInViewer;
        _miImgTree.IsChecked = _settings.ImagesInTree;
        foreach (var (m, t) in _miThemes) m.IsChecked = _theme == t;
        foreach (var (m, v) in _miFonts) m.IsChecked = _settings.FontFamily == v;
        foreach (var (m, v) in _miSizes) m.IsChecked = _settings.FontSize == v;
    }

    private async Task SetThemeAsync(string theme)
    {
        _theme = theme;
        _settings.Theme = theme;
        _settings.Save();
        ApplyAppTheme();
        SyncViewMenu();
        await ReloadCurrentAsync();
    }

    private void SetRail(bool on, bool reload)
    {
        _settings.Rail = on;
        _settings.Save();
        ApplyViewSettings();
        SyncViewMenu();
        if (!reload && Web.IsVisible && _history.Current is { Mode: ViewMode.Normal })
            _ = Web.InvokeScript(on ? "document.body.dataset.rail='1'" : "delete document.body.dataset.rail");
    }

    private async Task ShowGraphAsync()
    {
        if (_history.Current is not { Mode: ViewMode.Normal } cur) return;
        if (IsHelp(cur.Path)) return;
        await NavigateToAsync(new HistoryEntry(cur.Path, ViewMode.Graph));
    }

    private async Task ExportHtmlAsync()
    {
        if (_history.Current is not { Mode: ViewMode.Normal } || !Web.IsVisible) return;
        try { await Web.InvokeScript("window.__exportHtml && window.__exportHtml()"); }
        catch (Exception ex) { ShowStatus("HTML-Export fehlgeschlagen: " + ex.Message); }
    }

    // ---------- Aktionen der Seite: Kästchen, Textmarker, Ziele ----------

    private async Task HandleMoreActionAsync(string action)
    {
        if (action.StartsWith("toggle/", StringComparison.Ordinal)) { await OnTaskToggleAsync(action); return; }
        if (action.StartsWith("rail/", StringComparison.Ordinal)) { SetRail(action.EndsWith('1'), reload: true); return; }
        switch (action)
        {
            case "hl": await OnHighlightActionAsync(); break;
            case "goto": await GotoHeadingAsync(); break;
            case "open": await PickFileAsync(); break;
            case "newtab": await NewTabAsync(); break;
            case "reopen": await ReopenClosedAsync(); break;
            case "nexttab": await CycleTabAsync(1); break;
            case "prevtab": await CycleTabAsync(-1); break;
        }
    }

    private async Task OnTaskToggleAsync(string action)
    {
        var parts = action.Split('/');
        if (_history.Current is not { Mode: ViewMode.Normal } cur || parts.Length < 3 || !int.TryParse(parts[1], out var line)) return;
        var check = parts[2] == "1";
        long.TryParse(parts.Length > 3 ? parts[3] : "0", out var ticks);
        if (!_settings.EditCheckboxes || IsHelp(cur.Path) || _folderOfIndex.ContainsKey(cur.Path)) { await ReloadCurrentAsync(); return; }
        switch (TaskItems.Toggle(cur.Path, line, check, ticks))
        {
            case ToggleResult.Changed:
                ShowStatus(check ? "Aufgabe abgehakt – in der Datei gespeichert" : "Haken entfernt – in der Datei gespeichert");
                if (_watcher is null) await ReloadCurrentAsync();
                break;
            case ToggleResult.Unchanged: break;
            case ToggleResult.Stale: ShowStatus("Die Datei hat sich geändert, neu geladen. Bitte noch einmal klicken."); await ReloadCurrentAsync(); break;
            case ToggleResult.ReadOnly: ShowStatus("Die Datei ist schreibgeschützt."); await ReloadCurrentAsync(); break;
            default: ShowStatus("Speichern nicht möglich."); await ReloadCurrentAsync(); break;
        }
        _ = RefreshTasksAsync();
    }

    private async Task OnHighlightActionAsync()
    {
        if (_server is null || _history.Current is not { Mode: ViewMode.Normal } cur || IsHelp(cur.Path)) return;
        try
        {
            var json = UnwrapScriptResult(await Web.InvokeScript("window.__export ? JSON.stringify(window.__export) : ''"));
            if (string.IsNullOrEmpty(json)) return;
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("pdf", out _))
            {
                switch (root.GetProperty("op").GetString())
                {
                    case "add":
                        var mark = root.GetProperty("mark").Deserialize<PdfMark>();
                        if (mark is not null) _server.View.PdfMarks.Upsert(cur.Path, mark with { Note = mark.Note ?? "", Quote = mark.Quote ?? "" });
                        break;
                    case "del": _server.View.PdfMarks.Remove(cur.Path, root.GetProperty("id").GetString() ?? ""); break;
                }
                return;
            }
            switch (root.GetProperty("op").GetString())
            {
                case "add":
                    var h = root.GetProperty("hl");
                    string S(string n) => h.GetProperty(n).GetString() ?? "";
                    _server.View.Highlights.Add(cur.Path, new Highlight(S("id"), S("quote"), S("prefix"), S("suffix"), S("color")));
                    break;
                case "del":
                    _server.View.Highlights.Remove(cur.Path, root.GetProperty("id").GetString() ?? "");
                    break;
            }
        }
        catch (Exception ex) { ShowStatus("Markierung nicht gespeichert: " + ex.Message); }
    }

    private async Task FillHighlightMenuAsync()
    {
        HighlightMenu.Items.Clear();
        if (!Web.IsVisible || _history.Current is not { Mode: ViewMode.Normal })
        { HighlightMenu.Items.Add(new MenuItem { Header = "(kein Dokument geöffnet)", IsEnabled = false }); return; }
        HighlightMenu.Items.Add(new MenuItem { Header = "Text markieren: Text auswählen, Farbe wählen", IsEnabled = false });
        try
        {
            var json = UnwrapScriptResult(await Web.InvokeScript("window.__hlList ? window.__hlList() : '[]'")) ?? "[]";
            using var doc = JsonDocument.Parse(json);
            var any = false;
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                if (!any) { HighlightMenu.Items.Add(new Separator()); any = true; }
                var id = e.GetProperty("id").GetString() ?? "";
                var q = (e.GetProperty("quote").GetString() ?? "").Replace("_", "__");
                HighlightMenu.Items.Add(Item("🖍 " + q, async () => { try { await Web.InvokeScript($"window.__gotoHl({JsonSerializer.Serialize(id)})"); } catch { } }));
            }
        }
        catch { /* Seite nicht bereit */ }
    }

    // ---------- Überschriften-Sprung (Strg+G) ----------

    private async Task GotoHeadingAsync()
    {
        if (IsPdfDoc) { try { await Web.InvokeScript("document.querySelector('.pageno')?.focus()"); } catch { } return; }
        if (_history.Current is not { Mode: ViewMode.Normal } cur || !Web.IsVisible) return;
        var heads = await Task.Run(() => QuickIndex.Build([cur.Path], _engine).Where(i => i.Kind == QuickKind.Heading)
            .Select(i => new QuickItem(QuickKind.Document, i.Path, i.Fragment, i.Title, i.Detail)).ToList());
        if (heads.Count == 0) { ShowStatus("Keine Überschriften in diesem Dokument."); return; }
        var chosen = await new QuickOpenWindow(heads, "Zu Überschrift springen").ShowDialog<QuickItem?>(this);
        if (chosen?.Fragment is null) return;
        await Web.InvokeScript($"(function(){{var e=document.getElementById({JsonSerializer.Serialize(chosen.Fragment)});if(e)e.scrollIntoView();}})()");
    }

    // ---------- Lesezeichen mit Notiz ----------

    private async Task ToggleBookmarkWithNoteAsync()
    {
        var cur = _history.Current;
        if (cur is null || cur.Mode != ViewMode.Normal || !Web.IsVisible) return;
        if (IsHelp(cur.Path) || _folderOfIndex.ContainsKey(cur.Path)) { ShowStatus("Für die Hilfe und Ordner-Übersichten gibt es keine Lesezeichen."); return; }
        await CaptureScrollAsync();
        var y = _history.Current!.ScrollY;
        var existing = _settings.Bookmarks.FirstOrDefault(b => LinkResolver.PathComparer.Equals(b.Path, cur.Path) && Math.Abs(b.ScrollY - y) < 300);
        string label;
        if (existing is not null) label = existing.Label;
        else
        {
            var heading = "";
            try { heading = UnwrapScriptResult(await Web.InvokeScript("window.__nearestHeading ? window.__nearestHeading() : ''")) ?? ""; } catch { }
            var title = _engine.GetTitle(cur.Path);
            label = string.IsNullOrWhiteSpace(heading) || heading == title ? title : title + " › " + heading;
        }
        var dlg = new BookmarkDialog(label, existing?.Note ?? "", existing is not null);
        await dlg.ShowDialog(this);
        switch (dlg.Result)
        {
            case BookmarkDialog.Choice.Remove when existing is not null:
                _settings.Bookmarks.Remove(existing);
                ShowStatus("Lesezeichen entfernt: " + existing.Label);
                break;
            case BookmarkDialog.Choice.Save:
                if (existing is not null) existing.Note = dlg.Note;
                else
                {
                    if (_settings.Bookmarks.Count >= 100) _settings.Bookmarks.RemoveAt(0);
                    _settings.Bookmarks.Add(new Bookmark { Path = cur.Path, Label = label, ScrollY = Math.Round(y), Note = dlg.Note });
                }
                ShowStatus("Lesezeichen gespeichert: " + label);
                break;
            default: return;
        }
        _settings.Save();
        RebuildBookmarks();
    }

    // ---------- Verlaufsliste (Rechtsklick auf Zurück/Vor) ----------

    private void InitHistoryMenus()
    {
        foreach (var b in new[] { BackButton, ForwardButton })
        {
            var cm = new ContextMenu();
            cm.Opening += (_, _) =>
            {
                cm.Items.Clear();
                var (all, idx) = _history.Snapshot();
                if (all.Count == 0) { cm.Items.Add(new MenuItem { Header = "(Verlauf leer)", IsEnabled = false }); return; }
                for (var i = all.Count - 1; i >= Math.Max(0, all.Count - 25); i--)
                {
                    var n = i;
                    var item = new MenuItem { Header = (i == idx ? "● " : "    ") + HistoryLabel(all[i]).Replace("_", "__") };
                    item.Click += async (_, _) => { await CaptureScrollAsync(); if (_history.JumpTo(n) is { } e) Load(e); };
                    cm.Items.Add(item);
                }
            };
            b.ContextMenu = cm;
        }
    }

    private string HistoryLabel(HistoryEntry e) =>
        (_folderOfIndex.TryGetValue(e.Path, out var f) ? "Ordner: " + Path.GetFileName(f.TrimEnd(Path.DirectorySeparatorChar)) : IsHelp(e.Path) ? "Hilfe" : _engine.GetTitle(e.Path))
        + e.Mode switch { ViewMode.PrintSingle => " (Druckansicht)", ViewMode.PrintTree => " (Druck, Baum)", ViewMode.Graph => " (Graph)", _ => "" };

    // ---------- Sidebar: Aufgaben, Zuletzt geändert, Verwaiste ----------

    private int _tasksRefresh;

    private async Task RefreshTasksAsync()
    {
        var token = ++_tasksRefresh;
        var files = _treeDocs.Select(d => d.Path).ToList();
        if (files.Count == 0 && _history.Current is { } c) files.Add(c.Path);
        var items = await Task.Run(() => files.SelectMany(f => TaskItems.Scan(f)).ToList());
        if (token != _tasksRefresh) return;
        var open = items.Where(i => !i.Checked).ToList();
        var baseDir = files.Count > 0 ? Path.GetDirectoryName(files[0])! : "";
        TasksHeader.Text = items.Count == 0 ? "Keine Aufgaben im Baum" : $"{open.Count} offen von {items.Count}";
        TasksTab.Header = open.Count > 0 ? $"Aufgaben {open.Count}" : "Aufgaben";
        TasksList.ItemsSource = open.Take(300).Select(t =>
        {
            var cb = new CheckBox { MinWidth = 0, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top };
            cb.Click += async (_, e) => { e.Handled = true; await CompleteTaskAsync(t); };
            var text = new TextBlock
            {
                Text = t.Text + "\n" + Path.GetRelativePath(baseDir, t.Path).Replace('\\', '/') + ":" + t.Line,
                TextWrapping = TextWrapping.Wrap, FontSize = 12
            };
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Children = { cb, text } };
            Grid.SetColumn(text, 1);
            ToolTip.SetTip(row, t.Path + ":" + t.Line);
            return new ListBoxItem { Tag = t, Content = row };
        }).ToList();
    }

    private async Task CompleteTaskAsync(TaskItem t)
    {
        if (!_settings.EditCheckboxes) { ShowStatus("Abhaken ist in den Ansichts-Einstellungen ausgeschaltet."); await RefreshTasksAsync(); return; }
        switch (TaskItems.Toggle(t.Path, t.Line, true))
        {
            case ToggleResult.Changed or ToggleResult.Unchanged: ShowStatus("Aufgabe abgehakt – in der Datei gespeichert"); break;
            case ToggleResult.ReadOnly: ShowStatus("Die Datei ist schreibgeschützt."); break;
            default: ShowStatus("Die Datei hat sich geändert, Liste neu geladen."); break;
        }
        if (_history.Current is { } cur && LinkResolver.PathComparer.Equals(cur.Path, t.Path)) await ReloadCurrentAsync();
        await RefreshTasksAsync();
    }

    private async void OnTaskSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (TasksList.SelectedItem is not ListBoxItem { Tag: TaskItem t }) return;
        TasksList.SelectedItem = null;
        var script = $"(function(){{var e=document.querySelector('input[data-line=\"{t.Line}\"]');if(e)e.scrollIntoView({{block:'center'}});}})()";
        if (_history.Current is { Mode: ViewMode.Normal } cur && LinkResolver.PathComparer.Equals(cur.Path, t.Path)) { await Web.InvokeScript(script); return; }
        _pendingScript = script;
        await OpenFileAsync(t.Path);
    }

    private string? _pendingScript;

    private async Task RunPendingScriptAsync()
    {
        var script = _pendingScript;
        if (script is null) return;
        _pendingScript = null;
        for (var i = 0; i < 40; i++)
        {
            try { if ((await Web.InvokeScript("String(window.__ready === true)"))?.Contains("true") == true) break; } catch { }
            await Task.Delay(150);
        }
        try { await Web.InvokeScript(script); } catch { }
    }

    private void RefreshChanged()
    {
        var items = _treeDocs
            .Select(d => (d.Path, d.Title, Time: SafeWriteTime(d.Path)))
            .OrderByDescending(x => x.Time).Take(50).ToList();
        var baseDir = _treeDocs.Count > 0 ? Path.GetDirectoryName(_treeDocs[0].Path)! : "";
        ChangedList.ItemsSource = items.Select(x =>
        {
            var item = new ListBoxItem
            {
                Tag = x.Path,
                Content = new TextBlock { Text = x.Title + "\n" + Ago(x.Time) + " · " + Path.GetRelativePath(baseDir, x.Path).Replace('\\', '/'), FontSize = 12, TextWrapping = TextWrapping.Wrap }
            };
            ToolTip.SetTip(item, x.Path + "\n" + x.Time.ToString("g", CultureInfo.GetCultureInfo("de-DE")));
            return item;
        }).ToList();
    }

    private static DateTime SafeWriteTime(string p) { try { return File.GetLastWriteTime(p); } catch { return DateTime.MinValue; } }

    private static string Ago(DateTime t)
    {
        var d = DateTime.Now - t;
        if (t == DateTime.MinValue) return "unbekannt";
        if (d.TotalMinutes < 1) return "gerade eben";
        if (d.TotalHours < 1) return $"vor {(int)d.TotalMinutes} Min.";
        if (d.TotalDays < 1) return $"vor {(int)d.TotalHours} Std.";
        if (d.TotalDays < 30) return $"vor {(int)d.TotalDays} Tag(en)";
        return t.ToString("d", CultureInfo.GetCultureInfo("de-DE"));
    }

    private async void OnChangedSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (ChangedList.SelectedItem is not ListBoxItem { Tag: string path }) return;
        ChangedList.SelectedItem = null;
        await OpenFileAsync(path);
    }

    private async void OnOrphanSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (OrphanList.SelectedItem is not ListBoxItem { Tag: string path }) return;
        OrphanList.SelectedItem = null;
        await OpenFileAsync(path);
    }

    // ---------- Ordner beobachten ----------

    private readonly List<FileSystemWatcher> _dirWatchers = [];
    private CancellationTokenSource? _dirCts;

    /// <summary>Beobachtet die Ordner der Baum-Dokumente (höchstens 30): neue, gelöschte und umbenannte Markdown-Dateien aktualisieren die Seitenleiste.</summary>
    private void RewatchFolders()
    {
        foreach (var w in _dirWatchers) w.Dispose();
        _dirWatchers.Clear();
        if (_treeDocs.Count == 0) return;
        foreach (var dir in _treeDocs.Select(d => Path.GetDirectoryName(d.Path)!).Distinct(LinkResolver.PathComparer).Take(30))
        {
            try
            {
                var w = new FileSystemWatcher(dir, "*.md") { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName, EnableRaisingEvents = true };
                FileSystemEventHandler h = (_, _) => ScheduleSidebarRefresh();
                w.Created += h; w.Deleted += h;
                w.Renamed += (_, _) => ScheduleSidebarRefresh();
                _dirWatchers.Add(w);
            }
            catch { /* Ordner nicht überwachbar */ }
        }
    }

    private void ScheduleSidebarRefresh()
    {
        _dirCts?.Cancel();
        var cts = _dirCts = new CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            try { await Task.Delay(900, cts.Token); } catch (OperationCanceledException) { return; }
            Dispatcher.UIThread.Post(() =>
            {
                if (_history.Current is { Mode: ViewMode.Normal } cur && File.Exists(cur.Path))
                {
                    BackLinks.ClearCache();
                    _ = RefreshSidebarAsync(cur.Path);
                }
            });
        });
    }

    // ---------- Linux-Verknüpfung ----------

    private void InitLinuxIntegration()
    {
        if (!OperatingSystem.IsLinux() || LinuxIntegration.IsPackaged) return;
        LinuxBox.IsVisible = true;
        RefreshLinuxStatus();
    }

    private void RefreshLinuxStatus()
    {
        var reg = LinuxIntegration.IsRegistered;
        LinuxStatus.Text = reg ? "Eingetragen: .md-Dateien öffnen sich mit diesem Programm („Öffnen mit“ und Doppelklick)." : "Noch nicht eingetragen.";
        LinuxRegisterButton.Content = reg ? "Erneut eintragen" : "Als Standard für .md eintragen";
        LinuxUnregisterButton.IsVisible = reg;
    }

    private void OnLinuxRegister(object? sender, RoutedEventArgs e)
    {
        try { LinuxIntegration.Register(); RefreshLinuxStatus(); }
        catch (Exception ex) { LinuxStatus.Text = "Eintragen fehlgeschlagen: " + ex.Message; }
    }

    private void OnLinuxUnregister(object? sender, RoutedEventArgs e)
    {
        try { LinuxIntegration.Unregister(); RefreshLinuxStatus(); }
        catch (Exception ex) { LinuxStatus.Text = "Entfernen fehlgeschlagen: " + ex.Message; }
    }

    // ---------- PDF ----------

    private bool IsPdfDoc => _history.Current is { } c && LinkResolver.IsPdf(c.Path);

    /// <summary>Datei-Dialog: Markdown- und PDF-Dateien.</summary>
    private async Task PickFileAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
        {
            Title = "Datei öffnen",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new Avalonia.Platform.Storage.FilePickerFileType("Markdown, PDF und Bilder") { Patterns = ["*.md", "*.markdown", "*.mdown", "*.mkd", "*.pdf", "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.svg", "*.gif", "*.webp"] },
                new Avalonia.Platform.Storage.FilePickerFileType("Markdown") { Patterns = ["*.md", "*.markdown", "*.mdown", "*.mkd"] },
                new Avalonia.Platform.Storage.FilePickerFileType("PDF") { Patterns = ["*.pdf"] }
            ]
        });
        var path = files.FirstOrDefault()?.Path.LocalPath;
        if (path is not null) await OpenFileAsync(path, remember: true, restore: true);
    }

    private async Task PdfScriptAsync(string script)
    {
        if (!IsPdfDoc || !Web.IsVisible) { ShowStatus("Das geht nur bei einer geöffneten PDF."); return; }
        try { await Web.InvokeScript(script); } catch { }
    }

    /// <summary>Gliederung (Lesezeichen) der PDF aus der Seite holen, sobald pdf.js sie gelesen hat.</summary>
    private async Task RefreshImageSidebarAsync(string path)
    {
        var token = ++_sidebarRefresh;
        var root = new DocNode { Path = path, Title = Path.GetFileName(path) };
        _filling = true;
        try
        {
            _treeDocs = []; _treePdfs = [];
            OutlineTree.ItemsSource = null;
            DocTree.ItemsSource = new[] { BuildTreeItem(root) };
        }
        finally { _filling = false; }
        if (token != _sidebarRefresh) return;
        _tab.Title = root.Title;
        Title = _tab.Title + " – MarkDown Viewer";
        RebuildTabs();
        _linksRefresh++; _tasksRefresh++;
        BrokenList.ItemsSource = null; BackList.ItemsSource = null; OrphanList.ItemsSource = null; TasksList.ItemsSource = null; ChangedList.ItemsSource = null;
        TasksTab.Header = "Aufgaben";
        LinksTab.Header = "Links";
    }

    private async Task RefreshPdfSidebarAsync(string path)
    {
        var token = ++_sidebarRefresh;
        DocNode root;
        try { root = await Task.Run(() => DocumentTree.Build(path, _engine)); }
        catch { return; }
        if (token != _sidebarRefresh) return;
        _filling = true;
        try
        {
            _treeDocs = [];
            _treePdfs = [];
            DocTree.ItemsSource = new[] { BuildTreeItem(root) };
        }
        finally { _filling = false; }
        _tab.Title = root.Title;
        Title = _tab.Title + " – MarkDown Viewer";
        RebuildTabs();
        _linksRefresh++; _tasksRefresh++;
        BrokenList.ItemsSource = null; BackList.ItemsSource = null; OrphanList.ItemsSource = null; TasksList.ItemsSource = null; ChangedList.ItemsSource = null;
        TasksTab.Header = "Aufgaben";
        LinksTab.Header = "Links";

        for (var i = 0; i < 80 && token == _sidebarRefresh; i++)
        {
            try
            {
                var json = UnwrapScriptResult(await Web.InvokeScript("window.__pdfInfo ? window.__pdfInfo() : ''"));
                if (!string.IsNullOrEmpty(json))
                {
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.GetProperty("ready").GetBoolean())
                    {
                        var items = doc.RootElement.GetProperty("outline").EnumerateArray()
                            .Select(o => new OutlineItem(o.GetProperty("level").GetInt32(), o.GetProperty("text").GetString() ?? "", "pdf:" + o.GetProperty("id").GetInt32()))
                            .ToList();
                        if (token != _sidebarRefresh) return;
                        _filling = true;
                        try { OutlineTree.ItemsSource = BuildOutline(items); } finally { _filling = false; }
                        return;
                    }
                }
            }
            catch { }
            await Task.Delay(250);
        }
    }

    /// <summary>Druckt die PDF: Seiten werden in der Seite als Bilder vorbereitet, dann öffnet sich der Druckdialog des Systems.</summary>
    private async Task PrintPdfAsync()
    {
        try
        {
            await Web.InvokeScript("window.__preparePrint()");
            for (var i = 0; i < 2400; i++)
            {
                var ready = await Web.InvokeScript("String(window.__printReady === true)");
                if (ready?.Contains("true") == true) break;
                await Task.Delay(250);
            }
            Web.ShowPrintUI();
        }
        catch (Exception ex) { ShowStatus("Drucken nicht möglich: " + ex.Message); }
    }

    // ---------- Befehlszeile: --print datei.md --pdf aus.pdf ----------

    private async Task RunCliAsync()
    {
        _ = Task.Delay(90_000).ContinueWith(_ => { Console.Error.WriteLine("Zeitüberschreitung."); Environment.Exit(2); });
        var file = Cli.File is null ? null : Path.GetFullPath(Cli.File);
        if (file is null || !File.Exists(file)) { Console.Error.WriteLine("Datei nicht gefunden: " + Cli.File); Environment.Exit(1); return; }
        PdfTestPath = Path.GetFullPath(Cli.Pdf!);
        _pendingPdf = true;
        await NavigateToAsync(new HistoryEntry(file, Cli.Tree ? ViewMode.PrintTree : ViewMode.PrintSingle));
    }
}
