# Hilfe zum MarkDown Viewer

Der MarkDown Viewer zeigt Markdown-Dokumentationen aus mehreren verlinkten Dateien an: Du folgst Links in die Tiefe und kommst mit **Zurück** wieder heraus. Diese Seite öffnest du jederzeit mit **F1**.

## Dateien öffnen

- Eine `.md`-Datei oder einen **Ordner** auf das Fenster ziehen.
- Per Kommandozeile: `MarkDownViewer datei.md`, oder „Öffnen mit“ im Dateimanager.
- Auf der Startseite stehen die **zuletzt geöffneten** Dateien (nur solche, die du selbst geöffnet hast) und deine **Lesezeichen**.
- Beim Wiederöffnen einer Datei springt der Viewer an die Stelle, an der du zuletzt gelesen hast.
- **Schließen** (`Strg+W`) führt zur Startseite. Sonst öffnet der nächste Start die zuletzt offene Datei wieder.

## Tastatur

Diese Tasten gelten im Dokument. In Eingabefeldern (Suche) schreiben sie normal.

| Taste | Wirkung |
|---|---|
| `Rücktaste` oder `Alt+←` | Zurück |
| `Alt+→` | Vor |
| `←` / `→` | Vorheriges / nächstes Kapitel (wie ein Klick auf das Feld am Seitenende, falls vorhanden) |
| `Pos1` oder `g` | Ganz nach oben |
| `Ende` oder `G` | Ganz nach unten |
| `j` / `k` | Ein Stück nach unten / oben |
| `n` / `p` | Zur nächsten / vorherigen Überschrift |
| `/` oder `Strg+F` | Suchen |
| `Enter` / `F3`, mit `Shift` rückwärts | Nächster / vorheriger Treffer |
| `Strg+K` | Schnellwahl: Dokumente und Überschriften des Baums |
| `o` | Gliederung am Rand ein- und ausblenden |
| `r` | Vorlesen (Markierung oder ab hier), nochmal `r` beendet |
| `Strg+B` | Seitenleiste ein- und ausblenden |
| `Strg+D` | Lesezeichen mit Notiz setzen (an der Stelle, wo schon eines ist: bearbeiten oder entfernen) |
| `Strg+G` | Zu einer Überschrift im Dokument springen |
| `Strg+T` / `Strg+Tab` | Neuer Tab / zwischen Tabs wechseln |
| `Strg+Umschalt+T` | Zuletzt geschlossenes Dokument wieder öffnen |
| `F11` | Fokusmodus: Vollbild nur mit Text, `F11` oder `Esc` beendet ihn |
| `Strg +` / `Strg −` / `Strg 0` | Größer / kleiner / Standardgröße (wird je Dokument gemerkt) |
| `Strg+P` | Drucken |
| `Strg+N` | Neues Fenster |
| `Strg+W` | Tab bzw. Dokument schließen |
| `F1` | Diese Hilfe |

Maus: Die Zurück- und Vor-Tasten der Maus gehen im Verlauf zurück und vor.

## Links und Navigation

- Ein Klick auf einen Link zu einer Markdown-Datei öffnet sie im Viewer, auch mit `#anker`. Andere Ziele (PDF, Bilder, Webseiten) öffnen im Standardprogramm.
- Fehlende Ziele sind rot durchgestrichen.
- Wiki-Links im Obsidian-Stil funktionieren: `[[Seite]]`, `[[Seite|Text]]`, `[[Seite#Abschnitt]]`, `![[Bild.png]]`.
- Am Seitenende führen Felder zum vorherigen und nächsten Kapitel und zum übergeordneten Dokument.

## Seitenleiste

- **Gliederung:** die Überschriften der aktuellen Datei.
- **Baum:** alle Dokumente, die von der aktuellen Datei aus über Links erreichbar sind.
- **Suche:** Ergebnisse der Suche im ganzen Baum (Haken **Baum** neben dem Suchfeld).
- **Links:** defekte Links, Bilder und Anker im Baum, die Dokumente, die auf die aktuelle Seite verweisen, und verwaiste Dokumente, auf die nichts verlinkt.
- **Aufgaben:** alle offenen Kästchen im Baum.
- **Geändert:** die Dokumente nach Änderungszeit.

## Suchen

Das Suchfeld oben sucht im aktuellen Dokument, hebt alle Treffer hervor und zählt sie („3 / 12“). Mit dem Haken **Baum** wird in allen verlinkten Dokumenten gesucht.

## Lesezeichen und Markierungen

Mit `Strg+D` merkst du dir eine Stelle und kannst eine Notiz dazuschreiben. Das Menü **Lesezeichen** und die Startseite führen dorthin zurück. Die Beschriftung besteht aus Dokumenttitel und der Überschrift, in der du warst.

Mit der Maus Text auswählen und eine Farbe wählen: Der Text wird **markiert**. Ein Klick auf eine Markierung entfernt sie. Das Menü **Markierungen** listet sie auf. Markierungen stehen nie in deiner Markdown-Datei, sondern in einer eigenen Datei im Benutzerordner.

## Aufgaben abhaken

Kästchen in Aufgabenlisten (`- [ ]`) lassen sich anklicken. Der Haken wird **direkt in die Markdown-Datei geschrieben**; sonst bleibt die Datei unverändert. Das ist die einzige Stelle, an der der Viewer deine Dateien ändert. Abschalten im Menü **Ansicht**. Der Tab **Aufgaben** der Seitenleiste zeigt alle offenen Kästchen im Baum.

## Tabs

`Strg+T` öffnet einen neuen Tab. Ein Link mit gedrückter `Strg`-Taste oder der mittleren Maustaste öffnet im neuen Tab. Rechtsklick auf **Zurück** zeigt den Verlauf des Tabs.

## Ansicht

Das Menü **Ansicht** enthält Seitenleiste, Gliederung am Rand, Lesebreite, Fokusmodus, den **Dokumentgraph** (alle Dokumente als Netz), Hell, Dunkel und **Sepia**, Schriftart und Schriftgröße. Ein eigenes Stylesheet `viewer.css` im Benutzerordner oder neben dem Dokument überschreibt das Aussehen.

## Tabellen, Code und Bilder

Ein Klick auf eine Spaltenüberschrift sortiert die Tabelle, **CSV kopieren** übernimmt sie in die Zwischenablage. Codeblöcke haben Knöpfe für **Zeilennummern** und **Speichern**. In der Bildergroßansicht blättern die Pfeiltasten durch die Bilder.

## Exportieren

Im Menü **Datei**: **Als HTML exportieren** erzeugt eine einzelne Datei mit Bildern und Diagrammen. Über der Maus zeigt ein Link auf ein Dokument eine **Vorschau**, eine Fußnote ihren Text.

## Befehlszeile

`MarkDownViewer --print datei.md --pdf aus.pdf` schreibt ein PDF ohne Fenster (`--tree` für den ganzen Baum). Unter Linux liefert die WebView dafür kein PDF; gedacht für Windows.

## Drucken und PDF

Der Knopf **Drucken** bietet das aktuelle Dokument oder den ganzen Baum an, wahlweise über den Systemdialog oder direkt als PDF. Gedruckt wird immer auf weißem Grund, auch im dunklen Theme.

## Diagramme

Ein Klick auf ein Mermaid-Diagramm öffnet das Vollbild mit Zoom, Verschieben und dem Speichern als SVG oder PNG.

## Einstellungen

Die Einstellungen stehen in der Datei `settings.json` im Benutzerordner `MarkDownViewer` (Windows: `%APPDATA%`, Linux: `~/.config`). Dort lässt sich der Update-Hinweis mit `"CheckUpdates": false` abschalten.

## Info

MarkDown Viewer, Version {{VERSION}}. Gebaut mit .NET und Avalonia. Quelltext und Downloads: <https://github.com/mikefogel/MarkDown>
