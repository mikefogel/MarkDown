using Avalonia;

namespace MarkDownViewer;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        Cli.Parse(args);
        if (!SingleInstance.Disabled && !Cli.Active)
        {
            // läuft schon eine Instanz, bekommt sie die Datei (oder wird nur nach vorn geholt) und dieser Start endet
            if (SingleInstance.TrySend(args.FirstOrDefault(a => !a.StartsWith("--")))) return;
            SingleInstance.StartServer(path => MainWindow.HandleExternalRequest(path));
        }
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect();
}

/// <summary>
/// Befehlszeile ohne Fenster: <c>MarkDownViewer --print datei.md --pdf aus.pdf [--tree]</c> erzeugt ein PDF und beendet sich
/// (Rückgabewert 0 = Erfolg, 1 = Datei fehlt, 2 = Zeitüberschreitung, 3 = Fehler beim PDF).
/// </summary>
internal static class Cli
{
    public static string? File { get; private set; }
    public static string? Pdf { get; private set; }
    public static bool Tree { get; private set; }
    public static bool Active => Pdf is not null;

    public static void Parse(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--print" when i + 1 < args.Length: File = args[++i]; break;
                case "--pdf" when i + 1 < args.Length: Pdf = args[++i]; break;
                case "--tree": Tree = true; break;
            }
        }
        if (Pdf is not null && File is null) File = args.FirstOrDefault(a => !a.StartsWith("--") && !string.Equals(a, Pdf, StringComparison.Ordinal));
    }
}
