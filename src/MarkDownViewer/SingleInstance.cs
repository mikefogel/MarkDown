using System.IO.Pipes;
using System.Text;

namespace MarkDownViewer;

/// <summary>
/// Nur eine laufende Anwendung je Benutzer: Ein zweiter Start reicht seine Datei an die erste Instanz weiter und beendet sich.
/// Umsetzung über eine benannte Pipe (ohne Mutex, damit nach einem Absturz nichts „hängen“ bleibt).
/// </summary>
internal static class SingleInstance
{
    private static string PipeName => "MarkDownViewer-" + new string(Environment.UserName.Where(char.IsLetterOrDigit).ToArray());

    /// <summary>Für automatisierte Tests (Debug-Testkanal) und mit MDV_MULTI=1 deaktiviert.</summary>
    public static bool Disabled =>
        Environment.GetEnvironmentVariable("MDV_MULTI") == "1" ||
        !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MDV_CMD_FILE"));

    /// <summary>Versucht, Pfad (oder nur „in den Vordergrund“) an eine laufende Instanz zu schicken. true = übergeben, dieser Start kann enden.</summary>
    public static bool TrySend(string? path)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(400);
            var full = string.IsNullOrWhiteSpace(path) ? "" : Path.GetFullPath(path); // Pfad relativ zum Aufrufer auflösen
            using var w = new StreamWriter(client, new UTF8Encoding(false));
            w.WriteLine(full);
            w.Flush();
            return true;
        }
        catch { return false; }
    }

    /// <summary>Lauscht im Hintergrund auf Übergaben anderer Starts. <paramref name="onMessage"/> bekommt den Pfad oder null („nur aktivieren“).</summary>
    public static void StartServer(Action<string?> onMessage)
    {
        _ = Task.Run(async () =>
        {
            while (true)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                    await server.WaitForConnectionAsync();
                    using var r = new StreamReader(server, Encoding.UTF8);
                    var line = (await r.ReadLineAsync())?.Trim();
                    onMessage(string.IsNullOrEmpty(line) ? null : line);
                }
                catch (IOException) { await Task.Delay(1000); } // z. B. andere Instanz hält die Pipe
                catch (Exception) { await Task.Delay(1000); }
            }
        });
    }
}
