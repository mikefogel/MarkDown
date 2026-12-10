<p align="center"><img src="src/MarkDownViewer/Assets/icon.png" width="96" alt="Logo"></p>

<h1 align="center">MarkDown Viewer</h1>

<p align="center">
Ein schneller Markdown-Viewer für ganze Dokumentationen – folgt Links von Datei zu Datei,
geht beliebig tief hinein und wieder zurück, zeigt Mermaid, SVG, Formeln und Bilder,
öffnet auch **PDF-Dateien** (suchen, markieren, Notizen, Gliederung, Export)
und druckt auf Wunsch den kompletten Dokumentenbaum.
</p>

<p align="center">
<img src="docs/screenshots/11-fenster-baum.png" alt="MarkDown Viewer mit Menüleiste und Dokumentenbaum" width="860">
</p>

> Gebaut mit **.NET 10** und **Avalonia 12**. Läuft auf **Windows** und **Linux**. Rein für den privaten Gebrauch.

## Download

Fertige Pakete gibt es unter **[Releases](../../releases)** – ohne Anmeldung:

| Plattform | Datei |
|---|---|
| Windows x64 | `markdown-viewer-win-x64.zip` – entpacken, `MarkDownViewer.exe` starten |
| Linux x64 | `markdown-viewer-linux-x64.tar.gz` – entpacken, `./MarkDownViewer` starten |
| Fedora x64 | `markdown-viewer-<Version>-1.x86_64.rpm` – `sudo dnf install ./markdown-viewer-*.rpm`, danach im Anwendungsmenü oder als `markdown-viewer` |

Es ist keine .NET-Installation nötig (self-contained). Voraussetzungen:

- **Windows:** WebView2-Runtime (in Windows 11 enthalten, sonst bei Microsoft kostenlos erhältlich)
- **Linux:** WebKitGTK 4.1 und GTK 3 (Fedora: `webkit2gtk4.1`, Debian/Ubuntu: `libwebkit2gtk-4.1-0`); das **RPM** zieht beides selbst nach, und wo es nicht installiert ist, trägt der Viewer sich auf Wunsch als Standard für `.md` ein
- Die Programme sind nicht signiert – Windows SmartScreen warnt beim ersten Start.

## Bedienung

**Datei öffnen:** einfach eine `.md`- oder `.pdf`-Datei auf das Fenster ziehen. Kein Menü nötig. (Auch per **Datei → Datei öffnen …** `Strg+O`, per Kommandozeile `MarkDownViewer datei.md`, oder „Öffnen mit“.)

| Aktion | Wie |
|---|---|
| Link folgen | Klick auf den Link – Markdown-, PDF- (auch `datei.pdf#page=5`) und Bilddateien (PNG, JPG, BMP, SVG, GIF, WebP) öffnen im Viewer, alles andere (HTML, URLs) mit dem Standardprogramm |
| Zurück / Vor | Buttons, `Alt+←` / `Alt+→` oder Maus-Zurück/Vor-Taste |
| Suchen | `Strg+F`, `Enter` / `F3` = nächster Treffer, `Shift` = rückwärts. Mit Haken **Baum** in allen verlinkten Dokumenten |
| Drucken | Button **Drucken** oder `Strg+P` |
| Zoom | `Strg +` / `Strg −` / `Strg 0` |
| Hilfe | `F1` oder Menü **Hilfe** – die eingebaute Hilfe mit allen Funktionen und Tasten |
| Tastatur | `Rücktaste` zurück · `←` / `→` vorheriges / nächstes Kapitel (wie das Feld am Seitenende) · `Pos1`/`g` oben · `Ende`/`G` unten · `j`/`k` scrollen · `n`/`p` nächste/vorherige Überschrift · `/` suchen |
| Tabs | `Strg+T` neu · `Strg+Tab` wechseln · `Strg+W` schließen · `Strg+Umschalt+T` wieder öffnen · Strg+Klick auf einen Link: neuer Tab |
| Seitenleiste, Lesezeichen, Fokus | `Strg+B` Seitenleiste · `Strg+D` Lesezeichen (mit Notiz) · `Strg+G` Überschrift · `o` Gliederung am Rand · `r` Vorlesen · `F11` Fokusmodus (Vollbild nur mit Text, `Esc` beendet) |
| Schnellwahl | `Strg+K` |
| Theme | Button **Hell/Dunkel** |

## Funktionen

### Links folgen – nach unten und wieder zurück

Von einer `index.md` in ein Kapitel und weiter in ein Unterkapitel. Mit **Zurück** geht es Schritt für Schritt wieder nach oben – genau an die Stelle, an der man weggeklickt hat. Anker (`#abschnitt`) funktionieren innerhalb und zwischen Dateien. Defekte Links werden rot durchgestrichen.

Der **Baum**-Tab zeigt die Dokumentenstruktur **ab der aktuell angezeigten Datei**. Lädt man versehentlich eine Datei mitten im Baum, ist sie eben die neue Wurzel. Zyklen und „zurück zum Index“-Links machen keine Probleme.

### Das Fenster: Menü, Tabs, Seitenleiste

Oben die Menüleiste (**Datei, Ansicht, Lesezeichen, Markierungen, Hilfe**), darunter die Tabs. Die Seitenleiste hat sechs Reiter: Gliederung, Baum, Suche, Links (mit Warnung bei defekten Links und verwaisten Dokumenten), Aufgaben (alle offenen Kästchen im Baum) und Geändert (zuletzt geänderte Dokumente).

<p align="center">
<img src="docs/screenshots/12-fenster-tabs-aufgaben.png" alt="Zwei Tabs und der Reiter Aufgaben in der Seitenleiste" width="860">
</p>

<p align="center">
<img src="docs/screenshots/13-fenster-dunkel.png" alt="Dunkles Theme mit zwei Tabs und Gliederung" width="860">
</p>

### Eingebaute Hilfe

`F1` oder Menü **Hilfe** öffnet die Hilfe mit allen Funktionen und der kompletten Tastenbelegung – als eigener Tab, mit Gliederung links.

<p align="center">
<img src="docs/screenshots/14-fenster-hilfe.png" alt="Die eingebaute Hilfe" width="860">
</p>

### Bilddateien

Verlinkte Bilder (`[Plan](plan.png)`) öffnen direkt im Viewer: **PNG, JPG, BMP, SVG** (außerdem GIF, WebP) – im Tab, mit Zurück, eingepasst ins Fenster. SVG läuft ohne Skripte, die Bilddatei wird nie verändert.

- **Bedienung:** Mausrad = zoomen (zum Mauszeiger hin), Ziehen = verschieben (Hand-Werkzeug; mit dem Auswahl-Werkzeug `v` zieht man stattdessen einen Rahmen auf und zoomt hinein, `h` zurück zur Hand), Doppelklick oder `0` = eingepasst ↔ Originalgröße, `+`/`-` = Zoom, `r` / `Umschalt+r` = drehen, `←`/`→` = vorheriges/nächstes Bild im Ordner
- **Option „Bilder im Baum und in Ordner-Übersichten“** (Menü Ansicht, Standard aus): verlinkte Bilder erscheinen als Blätter im Baum, und die Ordner-Übersicht bekommt eine Galerie mit Vorschaubildern

<p align="center">
<img src="docs/screenshots/17-bildansicht.png" alt="Bildansicht mit Werkzeugen Hand und Auswahl, Zoom-Angabe und Position im Ordner" width="860">
</p>

<p align="center">
<img src="docs/screenshots/19-bilder-im-baum.png" alt="Verlinkte Bilder als Blätter im Baum" width="640">
<img src="docs/screenshots/18-bilder-galerie.png" alt="Galerie der Ordner-Übersicht" width="640">
</p>

### PDF-Dateien

PDFs öffnen wie Markdown-Dokumente: im Tab, mit Zurück/Vor, Lesezeichen und gemerkter Leseposition – aus Drag & Drop, dem Datei-Dialog, der Befehlszeile oder per Link aus einem Markdown-Dokument (`[Anhang](anhang.pdf#page=3)`). Die PDF-Datei wird **nie verändert**.

- **Anzeige** mit pdf.js: fortlaufendes Scrollen, markier- und kopierbarer Text, Links und Formularfelder der PDF, Zoom (Seitenbreite, ganze Seite, Originalgröße, Prozent), Drehen, Doppelseiten, nebeneinander, Umbruch, **Auswahl- und Hand-Werkzeug** (wie im Acrobat: Text markieren oder den Sichtbereich in alle Richtungen verschieben), Miniaturen, Seitenzahl-Feld mit Seitenbeschriftungen. Hell, Dunkel und Sepia
- **Gliederung** der PDF (ihre Lesezeichen) in der Seitenleiste; im **Baum** erscheinen PDFs als Blätter unter dem Markdown-Dokument, das sie verlinkt, auch in der Ordner-Übersicht
- **Suche** in der PDF mit allen Treffern markiert; mit **Baum** über alle PDFs und Markdown-Dokumente des Baums (Trefferliste mit Seitenzahl)
- **Markieren und Notizen:** vier Farben, Notiz je Markierung, Liste mit Sprung – gespeichert im Benutzerordner, nicht in der PDF
- **Export:** Text als `.txt`/`.md`, aktuelle Seite als PNG, Kopie mit ausgefüllten Formularfeldern; **Drucken** in Originalgröße; **Eigenschaften** (Titel, Autor, Seiten, Größe …); **Passwort-Abfrage** für verschlüsselte PDFs
- **Tasten:** `←`/`→` Seite, `g` Seitenzahl, `Pos1`/`Ende`, `t` Miniaturen, `m` Markierungen, `i` Eigenschaften, `r` Drehen – alle in der Hilfe (`F1`)
- Nicht dabei: PDFs bearbeiten oder signieren, OCR; JavaScript in PDFs bleibt aus

<p align="center">
<img src="docs/screenshots/15-pdf-ansicht.png" alt="PDF-Ansicht mit Gliederung und den Werkzeugen Auswahl und Hand (Hand aktiv)" width="860">
</p>

<p align="center">
<img src="docs/screenshots/16-pdf-dunkel.png" alt="PDF im dunklen Theme" width="860">
</p>

### Alles, was Markdown kann

<p align="center">
<img src="docs/screenshots/02-diagramme-hell.png" alt="Mermaid-Diagramme im hellen Theme" width="780">
</p>

- Tabellen, Aufgabenlisten, Fußnoten, Durchgestrichenes, Emoji
- **Mermaid**-Diagramme (Flussdiagramm, Sequenz, …) mit **Vollbild-Zoom** per Klick, **SVG**, Bilder (lokal und aus dem Netz)
- **Formeln** mit KaTeX (`$E=mc^2$`)
- Code mit Syntax-Highlighting und **Kopieren**-Button
- **Hinweisboxen** (`> [!NOTE]`, `TIP`, `WARNING` …), YAML-Front-Matter als aufklappbare Metadaten
- **Wiki-Links** im Obsidian-Stil (`[[Seite]]`, `[[Seite|Text]]`, `![[Bild.png]]`)
- Tab **Links**: defekte Links, Bilder und Anker im ganzen Baum finden und sehen, **wo die aktuelle Seite verlinkt wird**
- Suche hebt **alle Treffer** hervor und zählt („3 / 12“); Diagramme lassen sich als **SVG/PNG speichern**
- **Windows:** Verknüpfung mit `.md` per Knopf; ein Doppelklick öffnet die Datei im schon laufenden Fenster
- **Ordner öffnen:** Ordner auf das Fenster ziehen, dann erscheint eine Übersicht aller Markdown-Dateien als Baum
- **Schnellwahl** mit `Strg+K` (Dokumente und Überschriften), umschaltbare **Lesebreite**, **PDF direkt speichern**
- **Kästchen abhaken:** Aufgabenlisten (`- [ ]`) lassen sich anklicken, der Haken wird **in die Markdown-Datei geschrieben** (abschaltbar). Tab **Aufgaben** mit allen offenen Kästchen im Baum
- **Tabs** (`Strg+T`, Strg+Klick auf Links), zuletzt geschlossene Dokumente (`Strg+Umschalt+T`), Verlaufsliste (Rechtsklick auf Zurück), Sprung zu Überschriften (`Strg+G`)
- **Textmarker** in drei Farben (stehen nie in der Markdown-Datei), Lesezeichen mit Notiz, **Vorlesen** (`r`)
- **Vorschau** beim Überfahren von Links und Fußnoten, **Gliederung am Rand** (`o`), **Dokumentgraph**, verwaiste und zuletzt geänderte Dokumente
- **Sepia-Theme**, Schriftart und -größe, eigenes Stylesheet (`viewer.css`)
- Tabellen **sortieren** und als CSV kopieren, Code mit **Zeilennummern** und **Speichern**, Bildergalerie mit Pfeiltasten
- **Als HTML exportieren**, **PDF per Befehlszeile** (`--print datei.md --pdf aus.pdf`, für Windows), Baum aktualisiert sich bei neuen Dateien
- **Update-Hinweis** für neue Versionen (nur ein Knopf, du lädst selbst; abschaltbar mit `"CheckUpdates": false` in der `settings.json`)
- **Kapitel-Navigation** am Seitenende (Vorheriges · Übergeordnet · Nächstes), **mehrere Fenster** (`Strg+N`), Zoom wird je Dokument gemerkt
- Druck mit Kopfzeile (Titel, Datum) und Seitenzahlen (unter Windows)
- **Lesezeichen** (`Strg+D`) merken eine Stelle mit Titel und Überschrift; Menü **Lesezeichen** und Startseite führen zurück. Beim erneuten Öffnen einer Datei springt der Viewer an die **zuletzt gelesene Stelle**
- **Tastatursteuerung**, **Fokusmodus** (`F11`), **Hilfe** (`F1`, eingebaut als Markdown-Dokument)
- **Schließen** (`Strg+W`) zurück zur Startseite; sonst öffnet der nächste Start die zuletzt offene Datei wieder
- Links auf Ordner öffnen deren `README.md`/`index.md`; Bilder lassen sich per Klick vergrößern
- Gliederung der aktuellen Datei in der Seitenleiste

### Aufgaben, Tabellen, Markierungen

<p align="center">
<img src="docs/screenshots/07-aufgaben-tabellen-markierung.png" alt="Kästchen, sortierbare Tabelle, Textmarker, Zeilennummern und Gliederung am Rand" width="780">
</p>

Kästchen anklicken schreibt den Haken in die Datei. Tabellen sortieren sich per Klick auf die Spaltenüberschrift, Text lässt sich markieren, Code bekommt Zeilennummern. Rechts die **Gliederung am Rand**.

### Sepia, Vorschau und Dokumentgraph

<p align="center">
<img src="docs/screenshots/08-sepia-vorschau.png" alt="Sepia-Theme mit Vorschau-Karte über einem Link" width="780">
</p>

Das **Sepia**-Theme schont beim langen Lesen die Augen; über einem Link erscheint eine **Vorschau** des Ziels.

<p align="center">
<img src="docs/screenshots/09-dokumentgraph.png" alt="Dokumentgraph" width="780">
</p>

Der **Dokumentgraph** zeigt alle Dokumente des Baums als Netz; ein Klick auf einen Knoten öffnet das Dokument.

### Hell und Dunkel

<p align="center">
<img src="docs/screenshots/03-diagramme-dunkel.png" alt="Dunkles Theme" width="780">
</p>

Mermaid und Code-Highlighting passen sich dem Theme an. Die Wahl wird gemerkt.

<p align="center">
<img src="docs/screenshots/10-dunkel-rand-gliederung.png" alt="Dunkles Theme mit Gliederung am Rand" width="780">
</p>

### Suche im ganzen Baum

<p align="center">
<img src="docs/screenshots/04-baumsuche.png" alt="Suche über alle verlinkten Dokumente" width="780">
</p>

### Drucken – aktuelles Dokument oder der ganze Baum

<p align="center">
<img src="docs/screenshots/06-druckdialog.png" alt="Druckdialog" width="460">
</p>

- **Nur das aktuelle Dokument:** Links sind blau und unterstrichen, dahinter steht klein das Ziel in Klammern.
- **Gesamter Baum:** Deckblatt mit Inhaltsverzeichnis, danach alle Dokumente nach unten in Lesereihenfolge – jedes einmal, jedes auf neuer Seite. Interne Links verweisen auf den jeweiligen Abschnitt.

Gedruckt wird **immer auf weißem Grund mit dunklem Text** – auch wenn du im dunklen Theme liest. Es gibt also nie schwarz gefüllte Seiten, die Toner oder Tinte verbrauchen. 

Danach öffnet sich der Druckdialog des Systems, dort geht auch **In Datei drucken (PDF)**.

<p align="center">
<img src="docs/screenshots/05-druckansicht-baum-v2.png" alt="Druckansicht des gesamten Baums" width="780">
</p>

### Weiteres

- **Live-Reload:** Ändert sich die angezeigte Datei, lädt der Viewer neu – die Scroll-Position bleibt.
- **Zuletzt geöffnet** auf der Startseite.
- **Offline:** Mermaid, KaTeX und Highlighting sind eingebaut.

## Sicherheit

Markdown-Dateien können HTML enthalten. Der Viewer rendert über einen lokalen Server (nur `127.0.0.1`, Zufalls-Token) mit strikter Content-Security-Policy: Skripte aus Dokumenten, Event-Handler und Netzwerkzugriffe werden blockiert. Eine fremde `.md` kann also keine lokalen Dateien auslesen oder versenden. Zugriff auf Dateien ist ausschließlich lesend.

## Entwicklung

Der Quellcode liegt in `src/`, die Beispiel-Dokumentation für Tests und Screenshots in [`samples/`](samples/). Details stehen in der [Spezifikation](SPEC.md).

```
src/MarkDownViewer.Core   Engine: Markdig, lokaler Server, Baum, Verlauf, Suche (ohne UI)
src/MarkDownViewer        Avalonia-Oberfläche (Assets/hilfe.md = eingebaute Hilfe)
packaging/                RPM-Spezifikation und Desktop-Datei für Fedora
tests/                    xUnit-Tests
```

Gebaut wird **ausschließlich über GitHub Actions**:

- `CI` – Build und Tests bei jedem Push (Ubuntu + Windows)
- `Release` – bei einem Tag `v*` entstehen die Pakete für Windows und Linux, ein **RPM für Fedora** (gebaut in einem Fedora-Container) samt Prüfsummen als GitHub-Release; manuell gestartet baut der Workflow nur die Artefakte

Zum Ausprobieren der Beispiele: `samples/index.md` auf das Fenster ziehen.
