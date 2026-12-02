using System.Text.Json;

namespace MarkDownViewer;

public sealed class AppSettings
{
    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MarkDownViewer", "settings.json");

    /// <summary>"light", "dark" oder null (System).</summary>
    public string? Theme { get; set; }
    /// <summary>Datei, die beim Beenden offen war (null, wenn zuletzt „Schließen“ gewählt wurde).</summary>
    public string? ResumeFile { get; set; }
    /// <summary>Zoomfaktor je Dokument (nur Abweichungen von 1,0).</summary>
    public Dictionary<string, double> Zoom { get; set; } = [];
    /// <summary>Breite Lesespalte (volle Fensterbreite) statt der schmalen.</summary>
    public bool Wide { get; set; }
    /// <summary>Beim Start (höchstens alle 12 Stunden) bei GitHub nach einer neueren Version fragen. In settings.json auf false setzen zum Abschalten.</summary>
    public bool CheckUpdates { get; set; } = true;
    public DateTime LastUpdateCheck { get; set; }
    public List<string> Recent { get; set; } = [];

    /// <summary>Eine gemeinsame Instanz für alle Fenster, damit sie sich nicht gegenseitig überschreiben.</summary>
    public static AppSettings Shared { get; } = Load();

    public static AppSettings Load()
    {
        try { return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new(); }
        catch { return new(); }
    }

    public void AddRecent(string path)
    {
        Recent.RemoveAll(p => string.Equals(p, path, StringComparison.Ordinal));
        Recent.Insert(0, path);
        if (Recent.Count > 10) Recent.RemoveRange(10, Recent.Count - 10);
        Save();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch { /* Einstellungen sind optional */ }
    }
}
