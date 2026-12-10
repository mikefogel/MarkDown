# Hilfe zum MarkDown Viewer

Der MarkDown Viewer zeigt Markdown-Dokumentationen aus mehreren verlinkten Dateien an: Du folgst Links in die Tiefe und kommst mit **Zurück** wieder heraus. Diese Seite öffnest du jederzeit mit **F1**.

## Dateien öffnen

- Eine `.md`- oder `.pdf`-Datei oder einen **Ordner** auf das Fenster ziehen, oder **Datei → Datei öffnen …** (`Strg+O`).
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

- Ein Klick auf einen Link zu einer Markdown-Datei öffnet sie im Viewer, auch mit `#anker`. **PDF-Dateien** (auch `datei.pdf#page=5`) öffnen ebenfalls im Viewer (abschaltbar im Menü Ansicht → „PDFs im Viewer öffnen“). **Bilder** (PNG, JPG, BMP, SVG, GIF, WebP) öffnen ebenfalls direkt im Viewer (Tasten siehe Abschnitt „Bilder“). Andere Ziele (Webseiten, sonstige Dateien) öffnen im Standardprogramm.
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

## PDF-Dateien

PDFs lassen sich wie Markdown-Dokumente öffnen: im Tab, mit Zurück/Vor, Lesezeichen und gemerkter Leseposition. Die PDF-Datei selbst wird **nie verändert**.

- **Ansicht:** Zoom (Seitenbreite, ganze Seite, Originalgröße, Prozent), Drehen, Seitenanordnung (untereinander, Doppelseiten, nebeneinander, Umbruch), Seitenzahl-Feld. **Werkzeuge** wie im Acrobat: **Auswahl** (↖, Text markieren und kopieren, Markierungen setzen) und **Hand** (✋, ziehen verschiebt den Sichtbereich in alle Richtungen, nützlich beim Hineinzoomen; Links bleiben klickbar). Hell, Dunkel und Sepia gelten auch für PDFs.
- **Seitenleiste:** **Gliederung** zeigt die Lesezeichen der PDF; im **Baum** steht die PDF unter dem Markdown-Dokument, das sie verlinkt.
- **Suchen:** das Suchfeld sucht in der PDF (alle Treffer markiert); mit Haken **Baum** auch in allen PDFs und Dokumenten des Baums (Treffer mit Seitenzahl).
- **Markieren und Notizen:** Text markieren, Farbe wählen oder 📝 für eine Notiz. Ein Klick auf eine Markierung bearbeitet oder löscht sie. Die Liste steht links im Reiter **Markierungen** (`m`) und im Menü **Markierungen**. Gespeichert wird neben dem Programm, nicht in der PDF.
- **Miniaturen:** `t` oder ☰ links oben.
- **Eigenschaften:** `i` (Titel, Autor, Seiten, Größe …).
- **Exportieren** (Knopf oben rechts oder Menü **Datei**): Text als `.txt` oder `.md`, aktuelle Seite als PNG, Kopie der PDF (mit ausgefüllten Formularfeldern).
- **Verschlüsselte PDFs** fragen nach dem Passwort; es wird nicht gespeichert.
- **Drucken:** `Strg+P` druckt die PDF in Originalgröße.

| Taste | Wirkung (nur in PDFs) |
|---|---|
| `←` / `→` | Vorherige / nächste Seite |
| `Bild↓` / `Bild↑`, `Leertaste` | Seitenweise scrollen |
| `g` oder `Strg+G` | Seitenzahl eingeben |
| `Pos1` / `Ende`, `G` | Erste / letzte Seite |
| `j` / `k` | Ein Stück scrollen |
| `r` / `Umschalt+r` | Drehen |
| `v` / `h` | Auswahl-Werkzeug / Hand-Werkzeug |
| `t` / `m` / `i` | Miniaturen / Markierungen / Eigenschaften |
| `Strg +`/`−`/`0` | Zoom |

## Bilder

Verlinkte Bilder (PNG, JPG, BMP, SVG, GIF, WebP) öffnen im Viewer, eingepasst ins Fenster. Die Bilddatei wird nie verändert; SVG läuft ohne Skripte.

| Bedienung | Wirkung (nur bei Bildern) |
|---|---|
| Mausrad | Zoomen (zum Mauszeiger hin) |
| Ziehen mit der Maus | Verschieben (Hand-Werkzeug, Standard) |
| `v` / `h` | Auswahl-Werkzeug (Rahmen aufziehen und hineinzoomen, `Esc` verwirft) / Hand-Werkzeug |
| Doppelklick oder `0` | Eingepasst ↔ Originalgröße |
| `+` / `-` | Zoom |
| `r` / `Umschalt+r` | 90° drehen (im / gegen den Uhrzeigersinn) |
| `←` / `→`, `Bild↑` / `Bild↓` | Vorheriges / nächstes Bild im selben Ordner (Fußzeile „3 / 12“) |

Im Menü **Ansicht** schaltet **Bilder im Baum und in Ordner-Übersichten** (Standard aus) verlinkte Bilder als Blätter in den Baum und fügt der Ordner-Übersicht eine Bilder-Galerie hinzu.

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
