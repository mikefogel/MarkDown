# MarkDown Viewer – Spezifikation

Status: v1.0 implementiert (Release wird nach Freigabe per Tag `v*` erstellt).

## Ziel
Ein schneller, zuverlässiger Desktop-Viewer für Markdown-Dokumentationen, die aus mehreren verlinkten `.md`-Dateien bestehen (z. B. `index.md` → Kapitel → Unterkapitel). Nur lesen, nicht bearbeiten. Rein private Nutzung.

## Technik
- .NET 10 SDK (Avalonia 12 benötigt einen neueren Compiler), C#, Avalonia UI 12
- Rendering: Markdig → HTML → Avalonia `NativeWebView` (WebKitGTK unter Linux, WebView2 unter Windows)
- Mermaid (12.4.1, MIT; Flussdiagramme mit weichen Kurven über `layout: dagre`), KaTeX und highlight.js werden als lokale Assets in die Anwendung eingebettet (offline, kein CDN)
- Lokaler HTTP-Server (Kestrel, nur `127.0.0.1`, zufälliger Port) liefert Seiten, Assets und Dateien aus. Dadurch lösen sich relative Bilder/Links wie im Browser auf.
- Aufteilung: `MarkDownViewer.Core` (Engine, Server, Baum, Verlauf, Suche – ohne UI, getestet) und `MarkDownViewer` (Avalonia-Oberfläche)
- Plattformen: Windows x64, Linux x64 (Linux benötigt WebKitGTK 4.1 + GTK 3)
- Repo: `mikefogel/MarkDown` (public, ohne Lizenzdatei – bewusst), CI/CD mit GitHub Actions
- **Gebaut wird ausschließlich in der Pipeline**, nie lokal.

## Funktionen

### 1. Dateien öffnen
- **Primär per Drag & Drop** auf das Fenster, kein „Datei öffnen“-Menü. Wird ein **Ordner** abgelegt (oder als Argument übergeben), entsteht eine Übersichtsseite mit allen Markdown-Dateien des Ordners (je Unterordner gegliedert, ohne versteckte Ordner, `node_modules`, `bin`, `obj`; höchstens 2000 Dateien). Sie ist die Wurzel des Baums, daher funktionieren Baum, Suche, Linkprüfung und Baumdruck für den ganzen Ordner
- Wird eine Datei auf die Dokumentansicht gezogen, fängt der Viewer die `file://`-Navigation ab und öffnet sie im Viewer
- „✕ Schließen“ (`Strg+W`) führt zurück zur Startseite. Ohne Schließen öffnet der nächste Start automatisch die zuletzt offene Datei wieder
- **Windows:** Auf der Startseite verknüpft ein Knopf den Viewer pro Benutzer (HKCU, ohne Administratorrechte) mit `.md`/`.markdown`; er erscheint dann unter „Öffnen mit“ und in den Standard-Apps (Windows erlaubt es Programmen nicht, sich selbst zum Standard zu machen), „Eintrag entfernen“ macht es rückgängig
- **Einzelinstanz:** Ein zweiter Start (z. B. Doppelklick im Explorer) öffnet die Datei im schon laufenden Fenster und beendet sich (`MDV_MULTI=1` hebt das auf)
- Zusätzlich Kommandozeilenargument und „Öffnen mit“ des Systems
- Startseite mit Liste der zuletzt geöffneten Dateien: nur Dateien, die der Anwender selbst öffnet (Drag & Drop, Startargument, Auswahl in der Liste) – nicht per Link, Baum oder Suche erreichte Dateien

### 2. Darstellung
- CommonMark + GFM: Tabellen, Task-Listen, Fußnoten, Autolinks, Durchgestrichen, Emoji, Definitionslisten u. a.
- Bilder (lokal relativ/absolut, `http(s)`), SVG, eingebettetes HTML
- Mermaid-Diagramme aus ` ```mermaid `-Blöcken (Hell/Dunkel); jedes Diagramm wird einzeln gerendert, ein fehlerhaftes zeigt eine Fehlerbox mit Quelltext und blockiert die anderen nicht. Klick auf ein Diagramm öffnet es im Vollbild (Zoom per Knöpfen, `+`/`-`/`0`, Strg+Mausrad; Verschieben per Ziehen; `Esc` schließt)
- Mathe (KaTeX), Code mit Syntax-Highlighting (Hell/Dunkel)
- Relative Pfade beziehen sich auf die Datei, in der sie stehen
- Überschriften-Anker im GitHub-Stil (`#mein-abschnitt`)
- Hinweisboxen im GitHub-Stil (`> [!NOTE]`, `TIP`, `IMPORTANT`, `WARNING`, `CAUTION`)
- Wiki-/Obsidian-Links: `[[Seite]]`, `[[Seite|Text]]`, `[[Seite#Abschnitt]]`, `![[Bild.png]]` (Suche im Ordner des Dokuments, dann in bis zu zwei Ordnern darüber); sie zählen im Dokumentenbaum wie normale Links
- YAML-Front-Matter als eingeklappte Metadaten-Tabelle
- Links auf einen Ordner öffnen dessen `README.md`/`index.md`
- Komfort: Kopieren-Button an Codeblöcken, Anker-Symbol an Überschriften, Bilder per Klick vergrößern, Lesefortschrittsbalken (nicht im Druck)

### 3. Navigation (Kernfeature)
- Klick auf Link zu einer `.md`-Datei öffnet sie im Viewer, auch mit `#anker`
- **Zurück/Vor** wie im Browser: Verlaufs-Stack, Scroll-Position je Eintrag wird wiederhergestellt
- Anker-Links innerhalb einer Datei scrollen
- Links auf Nicht-Markdown-Ziele (PDF, HTML, Bilder, sonstige Dateien) und externe URLs öffnen mit dem Standardprogramm des Systems
- Fehlende Zieldateien werden als „defekter Link“ (rot, durchgestrichen) markiert
- Tastatur: `Alt+←` / `Alt+→`, Maus-Zurück/Vor-Tasten
- Tastatur im Dokument: `Rücktaste` = zurück, `←`/`→` = Kapitel-Navigation (Klick auf das Feld Vorheriges/Nächstes, falls vorhanden), `Pos1`/`Ende` = Anfang/Ende (nicht in Eingabefeldern oder bei geöffnetem Diagramm/Bild)

### 4. Seitenleiste
- Tab „Gliederung“: Überschriften der aktuellen Datei, Klick springt dorthin
- Tab „Baum“: Dokumentenbaum **immer ab der aktuell angezeigten Datei** (Links nach unten); die Wurzel ist nicht fest und kann mitten im Dokumentenbaum liegen. Breitensuche: jedes Dokument erscheint einmal unter dem flachsten Dokument, das es verlinkt; Zyklen und Rück-Links erzeugen keine Dubletten
- Tab „Suche“: Ergebnisliste der Baumsuche

### 5. Suche
- In der aktuellen Datei (`Strg+F`, `Enter`/`F3` weiter, `Shift` rückwärts)
- Optional über den gesamten Baum (Checkbox „Baum“); Klick auf Treffer öffnet die Datei und springt zur Stelle

### 6. Drucken / PDF
- Button „Drucken“ (`Strg+P`) öffnet Dialog mit Auswahl:
  - **Nur aktuelles Dokument**: Links blau und unterstrichen (ohne Hintergrundfläche); dahinter steht klein das Linkziel in Klammern, bei Verweisen im Baum „→ Abschnitt N“
  - **Gesamter Baum**: Deckblatt mit Inhaltsverzeichnis, dann alle per Link nach unten erreichbaren Dokumente in Lesereihenfolge, jedes einmal, je Dokument neue Seite; interne Links zeigen auf den jeweiligen Abschnitt
- Danach öffnet sich der Druckdialog des Systems (dort auch „In Datei drucken“/PDF)
- Die Druckansicht ist ein Verlaufseintrag; „Zurück“ führt zum Dokument
- **Nie schwarze Seiten** (Toner-/Tintensparend): Die Druckansicht rendert stets im hellen Theme mit weißem Grund und dunklem Text, auch wenn die App im Dunkel-Theme läuft.
- Kopfzeile (Dokumenttitel, Datum) und Fußzeile („Seite X / Y“) über CSS-Seitenrandboxen; unterstützt von Chromium/WebView2 (Windows), nicht von WebKitGTK (Linux)
- Print-CSS: Seitenumbrüche vor Kapiteln, Diagramme/Bilder/Tabellen werden nicht zerschnitten

### 6a. Seitenleiste „Links“, Suche, Export
- Tab **Links**: *Defekte Links im Baum* (fehlende Dateien, Bilder und Überschriften-Anker in allen Dokumenten des Baums, mit Datei und Zeile; Klick öffnet die Stelle) und *Verlinkt von* (Rückverweise: Dokumente im Projektordner – nächster Ordner mit `.git`/`.obsidian`, sonst der übergeordnete –, die auf das aktuelle Dokument zeigen). Externe Adressen werden nicht geprüft. Der Tab-Titel zeigt `Links ✓` oder `Links ⚠ n`
- Suche im Dokument hebt **alle** Treffer hervor (aktueller Treffer orange), zeigt einen Zähler „3 / 12“ und sucht schon beim Tippen; `Enter`/`F3` weiter, `Shift` zurück, `Esc` leert. Treffer über mehrere Formatierungen hinweg (z. B. halb fett) werden nicht gefunden
- Diagramm-Vollbild: **SVG speichern** (mit Hintergrund) und **PNG speichern** (2-fach) über den Speichern-Dialog. Mermaid-SVGs enthalten HTML-Beschriftungen (`foreignObject`); Browser zeigen sie, manche Vektor-Editoren nicht – dafür PNG nehmen

### 6b. Weitere Bedienung
- **Schnellwahl** (`Strg+K`): Dokumente und Überschriften des Baums per Tippen finden, `Enter` öffnet (bei Überschriften mit Sprung)
- **Lesebreite** umschaltbar (Knopf ↔, wird gemerkt): schmale Spalte (920 px) oder volle Fensterbreite
- **PDF direkt speichern:** Der Druckdialog bietet „Als PDF speichern“ ohne Systemdialog. Wo die WebView das nicht kann (nicht überall getestet), erscheint ein Hinweis, dann über „Drucken“ und den Systemdialog
- **Update-Hinweis:** Beim Start (höchstens alle 12 Stunden) wird die neueste GitHub-Release abgefragt (nur lesend, ohne Anmeldung, es werden keine Daten über den Anwender gesendet). Ist sie neuer, erscheint in der Leiste ein Knopf „⬆ vX.Y.Z“, der die Download-Seite im Browser öffnet. Abschalten: in `settings.json` `"CheckUpdates": false`

### 7. Komfort
- Hell/Dunkel-Theme (merkt sich die Wahl)
- Live-Reload bei externer Änderung der angezeigten Datei (auch atomares Speichern), Scroll-Position bleibt erhalten
- Zoom (`Strg +/−/0`, Buttons), der Zoomfaktor wird je Dokument gemerkt
- Mehrere Fenster (`Strg+N`, Knopf ⧉): je Fenster eigener Verlauf und eigener lokaler Server; die Einstellungen sind gemeinsam
- Kapitel-Navigation am Seitenende: „← Vorheriges Kapitel · ↑ Übergeordnet · Nächstes Kapitel →“ anhand der Link-Reihenfolge im Dokument, von dem aus geöffnet wurde (nicht im Druck)

## Sicherheit
- Server bindet nur an `127.0.0.1`; Zugriff nur mit zufälligem Token im Pfad; Host-Header wird geprüft
- Seiten haben eine strikte Content-Security-Policy: Skripte nur per Nonce (nur eigene), `connect-src 'none'`, keine Frames/Objekte/Formulare. Skripte, Event-Handler oder `fetch` aus Markdown-HTML werden dadurch blockiert – eine fremde `.md` kann keine lokalen Dateien lesen oder versenden
- SVG/HTML-Dateien werden mit `sandbox`-CSP ausgeliefert; ausschließlich lesender Zugriff
- Fremde Server-URLs werden nie an den Browser weitergereicht

## Drittanbieter
- Die Lizenzhinweise stehen in `THIRD-PARTY-NOTICES.md` (und `third-party/`) und liegen jedem Release-Paket bei. Der eigene Code bleibt bewusst ohne Lizenz.
- Eingebettete JavaScript-Bibliotheken liegen unverändert im Repo (`src/MarkDownViewer.Core/web/`), die Pipeline baut nur daraus und lädt nichts nach. Aktualisierungen: feste Version, Prüfsumme gegen die Registry, Test gegen die Beispiel-Diagramme.

## Nicht-Ziele
- Lizenz, Editieren, macOS, Cloud-Sync, Plugins, Code-Signierung der Programme (Windows SmartScreen warnt beim ersten Start)

## Qualität
- 20 automatische Tests (Link-Auflösung, URL-Abbildung, Verlauf, Baum/Zyklen, Suche, Rendering, Baum-Druck, Server-Sicherheit)
- Die Debug-Variante der App besitzt einen Testkanal (`MDV_CMD_FILE`) für automatisierte UI-Tests; er ist im Release-Build nicht enthalten

## Pipeline und Release
- **CI** bei Push und PR: Build + Tests auf Ubuntu und Windows
- **Release** bei Tag `v*`: Tests, `dotnet publish` self-contained je Plattform, Pakete
  - `markdown-viewer-win-x64.zip`
  - `markdown-viewer-linux-x64.tar.gz`
  - `SHA256SUMS.txt`, automatisch generierte Release-Notes
- Manueller Lauf (`workflow_dispatch`) baut nur die Artefakte, ohne Release
- Das erste Release (`v1.0.0`) wird erst auf Freigabe erstellt
