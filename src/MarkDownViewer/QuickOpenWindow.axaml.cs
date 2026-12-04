using Avalonia.Controls;
using Avalonia.Input;
using MarkDownViewer.Core;

namespace MarkDownViewer;

/// <summary>Schnellwahl (Strg+K): Dokumente und Überschriften des Baums per Tippen finden und mit Enter öffnen.</summary>
public partial class QuickOpenWindow : Window
{
    private readonly IReadOnlyList<QuickItem> _items;

    public QuickOpenWindow() : this([]) { }

    public QuickOpenWindow(IReadOnlyList<QuickItem> items, string? title = null)
    {
        InitializeComponent();
        _items = items;
        if (title is not null) Title = title;
        Info.Text = title is not null ? $"{items.Count} Überschriften · ↑↓ wählen · Enter springen · Esc schließen" : $"{items.Count(i => i.Kind == QuickKind.Document)} Dokumente, {items.Count(i => i.Kind == QuickKind.Heading)} Überschriften · ↑↓ wählen · Enter öffnen · Esc schließen";
        Opened += (_, _) => { Query.Focus(); Refresh(); };
    }

    private void OnQueryChanged(object? sender, TextChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        var hits = QuickIndex.Filter(_items, Query.Text ?? "");
        Results.ItemsSource = hits.Select(h =>
        {
            var title = new TextBlock
            {
                Text = (h.Kind == QuickKind.Heading ? "§ " : "") + h.Title,
                FontWeight = h.Kind == QuickKind.Document ? Avalonia.Media.FontWeight.SemiBold : Avalonia.Media.FontWeight.Normal
            };
            var detail = new TextBlock { Text = h.Detail, Opacity = 0.6, FontSize = 12 };
            return new ListBoxItem { Tag = h, Content = new StackPanel { Children = { title, detail } } };
        }).ToList();
        if (hits.Count > 0) Results.SelectedIndex = 0;
    }

    private void OnQueryKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down: Move(1); e.Handled = true; break;
            case Key.Up: Move(-1); e.Handled = true; break;
            case Key.Enter: e.Handled = true; Choose(); break;
            case Key.Escape: e.Handled = true; Close(null); break;
        }
    }

    private void Move(int d)
    {
        var n = Results.ItemCount;
        if (n == 0) return;
        Results.SelectedIndex = Math.Clamp(Results.SelectedIndex + d, 0, n - 1);
        Results.ScrollIntoView(Results.SelectedIndex);
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e) => Choose();

    private void Choose()
    {
        if (Results.SelectedItem is ListBoxItem { Tag: QuickItem item }) Close(item);
    }
}
