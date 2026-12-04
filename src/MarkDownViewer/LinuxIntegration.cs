using System.Diagnostics;
using Avalonia.Platform;

namespace MarkDownViewer;

/// <summary>
/// Linux: legt für den aktuellen Benutzer einen Desktop-Eintrag samt Zuordnung für .md an (ohne Administratorrechte).
/// Nicht nötig, wenn das RPM installiert ist – es bringt den Eintrag selbst mit.
/// </summary>
internal static class LinuxIntegration
{
    private static string DataHome => Environment.GetEnvironmentVariable("XDG_DATA_HOME") is { Length: > 0 } x
        ? x : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");

    private static string DesktopFile => Path.Combine(DataHome, "applications", "markdown-viewer.desktop");
    private static string IconFile => Path.Combine(DataHome, "icons", "hicolor", "256x256", "apps", "markdown-viewer.png");

    /// <summary>true, wenn das Paket (RPM) installiert ist.</summary>
    public static bool IsPackaged => File.Exists("/usr/share/applications/markdown-viewer.desktop");
    public static bool IsRegistered => File.Exists(DesktopFile);

    public static void Register()
    {
        var exe = Environment.ProcessPath ?? throw new InvalidOperationException("Programmpfad unbekannt");
        Directory.CreateDirectory(Path.GetDirectoryName(DesktopFile)!);
        Directory.CreateDirectory(Path.GetDirectoryName(IconFile)!);
        using (var icon = AssetLoader.Open(new Uri("avares://MarkDownViewer/Assets/icon.png")))
        using (var fs = File.Create(IconFile)) icon.CopyTo(fs);
        File.WriteAllText(DesktopFile,
            "[Desktop Entry]\nType=Application\nName=MarkDown Viewer\nComment=Markdown-Dokumentationen lesen\n" +
            $"Exec=\"{exe}\" %f\nIcon=markdown-viewer\nTerminal=false\nCategories=Office;Viewer;\nMimeType=text/markdown;text/x-markdown;\n");
        Run("xdg-mime", "default markdown-viewer.desktop text/markdown text/x-markdown");
        Run("update-desktop-database", $"\"{Path.GetDirectoryName(DesktopFile)}\"");
    }

    public static void Unregister()
    {
        try { File.Delete(DesktopFile); } catch { }
        try { File.Delete(IconFile); } catch { }
        Run("update-desktop-database", $"\"{Path.GetDirectoryName(DesktopFile)}\"");
    }

    private static void Run(string tool, string args)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(tool, args) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true });
            p?.WaitForExit(4000);
        }
        catch { /* Werkzeug nicht vorhanden: der Eintrag steht trotzdem, nur die Zuordnung fehlt dann */ }
    }
}
