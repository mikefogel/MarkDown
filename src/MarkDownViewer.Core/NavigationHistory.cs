namespace MarkDownViewer.Core;

public enum ViewMode { Normal, PrintSingle, PrintTree, Graph }

public sealed record HistoryEntry(string Path, ViewMode Mode = ViewMode.Normal, string? Fragment = null, double ScrollY = 0, string? From = null);

/// <summary>Browser-artiger Verlauf mit gemerkter Scroll-Position je Eintrag.</summary>
public sealed class NavigationHistory
{
    private readonly List<HistoryEntry> _back = [];
    private readonly List<HistoryEntry> _forward = [];

    public HistoryEntry? Current { get; private set; }
    public bool CanGoBack => _back.Count > 0;
    public bool CanGoForward => _forward.Count > 0;

    /// <summary>Alle Einträge in zeitlicher Reihenfolge (älteste zuerst) mit dem Index des aktuellen – für die Verlaufsliste.</summary>
    public (IReadOnlyList<HistoryEntry> Entries, int Index) Snapshot()
    {
        var all = new List<HistoryEntry>(_back);
        if (Current is not null) all.Add(Current);
        var idx = all.Count - 1;
        for (var i = _forward.Count - 1; i >= 0; i--) all.Add(_forward[i]);
        return (all, idx);
    }

    /// <summary>Springt zum Eintrag mit dem Index aus <see cref="Snapshot"/>.</summary>
    public HistoryEntry? JumpTo(int index)
    {
        var (all, cur) = Snapshot();
        if (index < 0 || index >= all.Count || Current is null) return null;
        if (index == cur) return Current;
        var back = all.Take(index).ToList();
        var fwd = all.Skip(index + 1).Reverse().ToList();
        _back.Clear(); _back.AddRange(back);
        _forward.Clear(); _forward.AddRange(fwd);
        Current = all[index];
        return Current;
    }

    public void Clear() { _back.Clear(); _forward.Clear(); Current = null; }

    public void Navigate(HistoryEntry entry)
    {
        if (Current is not null) _back.Add(Current);
        _forward.Clear();
        Current = entry;
    }

    public HistoryEntry? Back()
    {
        if (!CanGoBack) return null;
        if (Current is not null) _forward.Add(Current);
        Current = _back[^1];
        _back.RemoveAt(_back.Count - 1);
        return Current;
    }

    public HistoryEntry? Forward()
    {
        if (!CanGoForward) return null;
        if (Current is not null) _back.Add(Current);
        Current = _forward[^1];
        _forward.RemoveAt(_forward.Count - 1);
        return Current;
    }

    public void UpdateScroll(double y)
    {
        if (Current is not null) Current = Current with { ScrollY = y };
    }
}
