using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace MarkDownViewer;

/// <summary>
/// Windows: trägt den Viewer pro Benutzer (HKCU, keine Administratorrechte) als Programm für .md/.markdown ein,
/// damit er unter „Öffnen mit“ und in den Standard-Apps erscheint. Windows 10/11 erlauben es Programmen nicht,
/// sich selbst zum Standard zu machen – die endgültige Wahl trifft der Anwender in den Einstellungen.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class WindowsIntegration
{
    private const string ProgId = "MarkDownViewer.Markdown";
    private static readonly string[] Extensions = [".md", ".markdown"];

    private static string Exe => Environment.ProcessPath ?? "";
    private static string Command => $"\"{Exe}\" \"%1\"";

    public static bool IsRegistered()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey($@"Software\Classes\{ProgId}\shell\open\command");
            return string.Equals(k?.GetValue("") as string, Command, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    public static void Register()
    {
        using (var k = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ProgId}"))
        {
            k.SetValue("", "Markdown-Dokument");
            using var icon = k.CreateSubKey("DefaultIcon");
            icon.SetValue("", $"\"{Exe}\",0");
            using var cmd = k.CreateSubKey(@"shell\open\command");
            cmd.SetValue("", Command);
        }
        foreach (var ext in Extensions)
        {
            using var k = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ext}\OpenWithProgids");
            k.SetValue(ProgId, Array.Empty<byte>(), RegistryValueKind.None);
        }
        // zusätzlich als „Anwendung“, damit der Viewer in der Liste „Andere App wählen“ mit Namen erscheint
        using (var app = Registry.CurrentUser.CreateSubKey(@"Software\Classes\Applications\MarkDownViewer.exe"))
        {
            app.SetValue("FriendlyAppName", "MarkDown Viewer");
            using var cmd = app.CreateSubKey(@"shell\open\command");
            cmd.SetValue("", Command);
            using var types = app.CreateSubKey("SupportedTypes");
            foreach (var ext in Extensions) types.SetValue(ext, "");
        }
        Notify();
    }

    public static void Unregister()
    {
        foreach (var ext in Extensions)
        {
            using var k = Registry.CurrentUser.OpenSubKey($@"Software\Classes\{ext}\OpenWithProgids", writable: true);
            k?.DeleteValue(ProgId, throwOnMissingValue: false);
        }
        Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\{ProgId}", throwOnMissingSubKey: false);
        Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\Applications\MarkDownViewer.exe", throwOnMissingSubKey: false);
        Notify();
    }

    public static void OpenDefaultAppsSettings()
    {
        try { Process.Start(new ProcessStartInfo("ms-settings:defaultapps") { UseShellExecute = true }); }
        catch { /* ältere Windows-Versionen: Anwender nutzt „Öffnen mit“ */ }
    }

    private static void Notify() => SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0, IntPtr.Zero, IntPtr.Zero);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);
}
