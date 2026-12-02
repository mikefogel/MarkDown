using Avalonia;

namespace MarkDownViewer;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (!SingleInstance.Disabled)
        {
            // läuft schon eine Instanz, bekommt sie die Datei (oder wird nur nach vorn geholt) und dieser Start endet
            if (SingleInstance.TrySend(args.FirstOrDefault())) return;
            SingleInstance.StartServer(path => MainWindow.HandleExternalRequest(path));
        }
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect();
}
