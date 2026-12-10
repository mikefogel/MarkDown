# MarkDown Viewer – Spezifikation

Status: aktuell v1.9.0 (umgesetzt, noch nicht veröffentlicht). Releases entstehen per Tag `v*`; v1.0.0 bis v1.8.0 sind veröffentlicht.

## Ziel
Ein schneller, zuverlässiger Desktop-Viewer für Markdown-Dokumentationen, die aus mehreren verlinkten `.md`-Dateien bestehen (z. B. `index.md` → Kapitel → Unterkapitel). Nur lesen, nicht bearbeiten. Rein private Nutzung.

## Technik
- .NET 10 SDK (Avalonia 12 benötigt einen neueren Compiler), C#, Avalonia UI 12
- Rendering: Markdig → HTML → Avalonia `NativeWebView` (WebKitGTK unter Linux, WebView2 unter Windows)
- Mermaid (12.4.1, MIT; Flussdiagramme mit weichen Kurven über `layout: dagre`), KaTeX und highlight.js werden als lokale Assets in die Anwendung eingebettet (offline, kein CDN)
- Lokaler HTTP-Server (Kestrel, nur `127.0.0.1`, zufälliger Port) liefert Seiten, Assets und Dateien aus. Dadurch lösen sich relative Bilder/Links wie im Browser auf.
- Aufteilung: `MarkDownViewer.Core` (Engine, Server, Baum, Verlauf, Suche – ohne UI, getestet) und `MarkDownViewer` (Avalonia-Oberfläche)
- Plattformen: Windows x64, Linux x64 (Linux benötigt WebKitGTK 4.1 + GTK 3), dazu ein RPM für Fedora x64
- Repo: `mikefogel/MarkDown` (public, ohne Lizenzdatei – bewusst), CI/CD mit GitHub Actions
- **Gebaut wird ausschließlich in der Pipeline**, nie lokal.

## Funktionen

### 1. Dateien öffnen
- **Primär per Drag & Drop** auf das Fenster, kein „Datei öffnen“-Menü. Wird ein **Ordner** abgelegt (oder als Argument übergeben), entsteht eine Übersichtsseite mit allen Markdown-Dateien des Ordners (je Unterordner gegliedert, ohne versteckte Ordner, `node_modules`, `bin`, `obj`; höchstens 2000 Dateien). Sie ist die Wurzel des Baums, daher funktionieren Baum, Suche, Linkprüfung und Baumdruck für den ganzen Ordner
- Wird eine Datei auf die Dokumentansicht gezogen, fängt der Viewer die `file://`-Navigation ab und öffnet sie im Viewer
- „✕ Schließen“ (`Strg+W`) führt zurück zur Startseite. Ohne Schließen öffnet der nächste Start automatisch die zuletzt offene Datei wieder
- **Windows:** Auf der Startseite verknüpft ein Knopf den Viewer pro Benutzer (HKCU, ohne Administratorrechte) mit `.md`/`.markdown`; er erscheint dann unter „Öffnen mit“ und in den Standard-Apps (Windows erlaubt es Programmen nicht, sich selbst zum Standard zu machen), „Eintrag entfernen“ macht es rückgängig
- **Einzelinstanz:** Ein zweiter Start (z. B. Doppelklick im Explorer) öffnet die Datei im schon laufenden Fenster und beendet sich (`MDV_MULTI=1` hebt das auf)
- **PDF-Dateien** (`.pdf`) lassen sich genauso öffnen (6i)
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
- Links auf Markdown-, PDF- (6i) und Bilddateien (6j) öffnen im Viewer; Links auf andere Ziele (HTML, sonstige Dateien) und externe URLs mit dem Standardprogramm des Systems
- Fehlende Zieldateien werden als „defekter Link“ (rot, durchgestrichen) markiert
- Tastatur: `Alt+←` / `Alt+→`, Maus-Zurück/Vor-Tasten
- Tastatur im Dokument: `Rücktaste` = zurück, `←`/`→` = Kapitel-Navigation (Klick auf das Feld Vorheriges/Nächstes, falls vorhanden), `Pos1`/`Ende` = Anfang/Ende (nicht in Eingabefeldern oder bei geöffnetem Diagramm/Bild)

### 4. Seitenleiste
- Breite 370 px; die sechs Reiter (Gliederung, Baum, Suche, Links, Aufgaben, Geändert) müssen in **einer** Zeile Platz haben (Prüfung per Fensterfoto)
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

### 6c. Tastatur, Lesezeichen, Fokusmodus, Hilfe
- **Tasten im Dokument** (nicht in Eingabefeldern, nicht bei geöffnetem Diagramm/Bild): `Rücktaste` zurück; `←`/`→` klicken das Kapitelfeld „Vorheriges“/„Nächstes“ (nur wenn vorhanden); `Pos1`/`g` oben, `Ende`/`G` unten; `j`/`k` scrollen um 90 px; `n`/`p` zur nächsten/vorherigen Überschrift; `/` fokussiert die Suche; `o` Gliederung am Rand; `r` Vorlesen
- Das WebView behält den Tastaturfokus. Die Seite (`app.js`) leitet daher Strg+F/K/P/W/N/B/D/T/G, Strg+Umschalt+T, Strg+Tab, F1, F11 und `Esc` (nur im Fokusmodus) über Aktions-Adressen (`…/act/<name>`, wie beim Export) an die App weiter; dieselben Kürzel gelten direkt, wenn die App den Fokus hat
- **Lesezeichen** (`Strg+D`, Menü „Lesezeichen“): Dokument, Scroll-Position und Beschriftung „Titel › nächste Überschrift darüber“; an einer Stelle mit vorhandenem Lesezeichen (±300 px) entfernt `Strg+D` es wieder. Anzeige im Menü und auf der Startseite, „Alle entfernen“ im Menü; höchstens 100; nicht für Hilfe und Ordner-Übersichten
- **Zuletzt gelesene Stelle:** Die Scroll-Position wird je Dokument gemerkt (Prüfung alle 4 s, nur ab 200 px Tiefe, höchstens 300 Einträge) und beim Öffnen per Drag & Drop, Startargument, Liste oder Wiederaufnahme wiederhergestellt – nicht bei Links, Verlauf, Baum oder Suche
- **Fokusmodus** (`F11`): Vollbild ohne Menü, Werkzeugleiste und Seitenleiste; `F11`/`Esc` stellt den vorherigen Zustand wieder her. `Strg+B` blendet die Seitenleiste ein/aus
- **Hilfe** (`F1`, Menü „Hilfe“ mit Hilfe, Tastenkürzel, Info): `Assets/hilfe.md` ist ins Programm eingebettet, wird mit der Versionsnummer nach `%TEMP%/MarkDownViewer/hilfe.md` geschrieben und im Viewer geöffnet (nicht in „Zuletzt geöffnet“, nicht für die Wiederaufnahme)

### 6d. Aufgaben-Kästchen (abhaken und speichern)
Markdown kennt **Kästchen** als GFM-Aufgabenlisten (`- [ ]` offen, `- [x]` erledigt). **Eingabefelder** gibt es in Markdown nicht (nur als eingebettetes HTML, das die Content-Security-Policy blockiert); dafür ist nichts vorgesehen.
- Ein Klick auf ein Kästchen schaltet es um und **schreibt die Änderung in die Markdown-Datei**: in der Quellzeile wird nur das Zeichen in den Klammern getauscht (`[ ]` ↔ `[x]`), alles andere bleibt Byte für Byte unverändert (Zeilenenden, Kodierung, BOM eingeschlossen)
- Jedes Kästchen kennt seine Quellzeile (`data-line`); die Seite meldet Zeile, Zielzustand und die Änderungszeit der Datei beim Rendern. Hat sich die Datei seither geändert oder steht in der Zeile kein Kästchen mehr, wird nichts geschrieben und neu geladen („bitte noch einmal klicken“)
- Geschrieben wird atomar (Temp-Datei `.mdv-*.tmp` im selben Ordner, dann umbenennen); danach lädt der Live-Reload die Seite mit erhaltener Scroll-Position neu
- Schreibgeschützte Dateien: Kästchen bleiben gesperrt, mit Hinweis. In der Druckansicht, in der Hilfe und in Ordner-Übersichten sind sie nie klickbar
- Das ist die **einzige** Schreibaktion des Viewers; Server und Seite bekommen dafür nur Zeile und Zielzustand, nie einen Pfad. Abschaltbar im Menü „Ansicht“ oder mit `"EditCheckboxes": false` in der `settings.json`
- Je Liste erscheint „3 von 7 erledigt“. Der Tab **Aufgaben** der Seitenleiste listet alle offenen Kästchen im Baum (Datei, Zeile); Klick springt dorthin, das Kästchen in der Liste hakt in der Datei ab

### 6e. Tabs, Verlauf, Export
- **Tabs** (`Strg+T` neu, `Strg+Tab` / `Strg+Umschalt+Tab` wechseln, `Strg+W` schließt den Tab; Strg+Klick oder mittlere Maustaste auf einen Link öffnet ihn im neuen Tab). Je Tab eigener Verlauf; die Tableiste erscheint erst ab zwei Tabs
- **Zuletzt geschlossen** (`Strg+Umschalt+T`): die letzten 15 geschlossenen Dokumente (auch beim Schließen des Fensters), gespeichert in der `settings.json`
- **Überschriften-Sprung** (`Strg+G`): Überschrift im aktuellen Dokument eintippen, dorthin springen
- **Lesezeichen mit Notiz:** `Strg+D` fragt eine optionale Notiz ab (an einer Stelle mit Lesezeichen: bearbeiten oder entfernen); die Notiz steht im Menü und auf der Startseite
- **Verlaufsliste:** Rechtsklick auf Zurück/Vor zeigt die letzten 25 Seiten dieses Tabs, Klick springt dorthin
- **Als HTML exportieren** (Menü „Datei“): eine eigenständige Datei aus der fertig gezeichneten Seite (Diagramme und Formeln eingebettet, Bilder als Daten, Stil eingebaut, ohne Skripte). Grenzen: Links auf andere Dokumente werden entfernt, die KaTeX-Schriften sind nicht enthalten (Formeln erscheinen dann in Ersatzschrift)
- **Code-Blöcke:** Knöpfe „Nr.“ (Zeilennummern) und „Speichern“ (Datei mit passender Endung) neben „Kopieren“; **Bilder:** in der Großansicht blättern die Pfeiltasten durch die Bilder des Dokuments

### 6f. Lesen und Navigation
- **Vorlesen** (`r`, Knopf 🔊): die Sprachausgabe des Systems (WebView) liest die Markierung oder ab der Bildschirmposition vor, mit Pause und Tempo (0,6× bis 2×). Fehlt die Sprachausgabe, gibt es den Knopf nicht
- **Textmarker:** Text auswählen, eine von drei Farben wählen; ein Klick auf eine Markierung entfernt sie. Die Markierungen stehen **nie** in der Markdown-Datei, sondern in einer Zusatzdatei je Dokument im Benutzerordner (`highlights/`), mit Textanker und Umgebung, damit sie nach kleinen Änderungen wiederfindbar bleiben. Das Menü „Markierungen“ listet sie und springt dorthin
- **Vorschau-Karte:** Über einer Fußnote zeigt eine Karte den Fußnotentext, über einem Link auf ein Dokument dessen Titel und ersten Absatz (höchstens 40 Vorschauen je Seite)
- **Gliederung am Rand** (`o`, Knopf ☰, Menü „Ansicht“): schmales Inhaltsverzeichnis, das beim Scrollen die aktuelle Überschrift hervorhebt; erst ab 1100 px Fensterbreite
- **Zuletzt geändert:** Tab der Seitenleiste mit den Dokumenten des Baums nach Änderungszeit
- **Dokumentgraph** (Menü „Ansicht“): die Dokumente des Baums als Netz mit ihren Links (auch Wiki-Links); Klick öffnet, Mausrad zoomt, Ziehen verschiebt. Die Graph-Ansicht ist ein Verlaufseintrag
- **Verwaiste Dokumente:** im Tab „Links“ die Markdown-Dateien des Projektordners, auf die nichts verweist (README/index ausgenommen)
- **Ordner beobachten:** Neue, gelöschte oder umbenannte Markdown-Dateien in den Ordnern des Baums (höchstens 30 Ordner) aktualisieren Baum, Links, Aufgaben und Schnellwahl von selbst

### 6g. Darstellung
- **Eigenes Stylesheet:** `viewer.css` im Benutzerordner (für alle) und/oder im Ordner des Dokuments überschreibt Schrift, Farben und Breite. Es gilt nur in der normalen Ansicht, nicht im Druck. Es wird vom eigenen Server ausgeliefert, die Content-Security-Policy bleibt unverändert
- **Schrift:** Menü „Ansicht“: Schriftart (Standard, Serif, Sans, Mono) und Grundgröße (14 bis 22 px)
- **Sepia-Theme** für langes Lesen; der Knopf „Hell/Dunkel“ wechselt Hell → Dunkel → Sepia, das Menü „Ansicht“ wählt direkt. Der Druck bleibt immer weiß
- **Tabellen:** Spalten per Klick sortieren (Zahlen und Text), „CSV kopieren“ (Trennzeichen Semikolon), fester Kopf bei hohen Tabellen

### 6h. Außen herum
- **Linux-Verknüpfung:** Wo kein RPM installiert ist, bietet die Startseite an, im Benutzerordner einen Desktop-Eintrag samt `.md`-Zuordnung anzulegen und wieder zu entfernen (`xdg-mime`)
- **Befehlszeile:** `MarkDownViewer --print datei.md --pdf aus.pdf [--tree]` erzeugt ein PDF ohne sichtbares Fenster und beendet sich. Rückgabewert 0 = Erfolg, 1 = Datei fehlt, 2 = Zeitüberschreitung (90 s), 3 = Fehler beim PDF. Unter Linux (WebKitGTK) liefert die WebView kein PDF ohne Drucker („Drucker nicht gefunden“, Rückgabewert 3); gedacht für Windows (WebView2)

### 6i. PDF-Dateien
PDFs sind gleichberechtigte Dokumente: Tab, Verlauf, Lesezeichen, Zuletzt geöffnet, Leseposition. Dargestellt werden sie mit **pdf.js** (Apache-2.0, eingebettet, kein Nachladen); die Seite läuft wie jede andere über den lokalen Server. Die PDF-Datei wird **nie verändert**.
- **Öffnen:** Drag & Drop, Datei-Dialog (Datei → Datei öffnen …, `Strg+O`), Kommandozeile, „Öffnen mit“, Schnellwahl (`Strg+K`), Ordner-Übersicht und **Links aus Markdown** (`datei.pdf`, `datei.pdf#page=5`, `datei.pdf#search=Begriff`, benannte Ziele). Ist die Option **PDFs im Viewer öffnen** (Menü Ansicht, Standard an) aus, öffnen PDF-Links wie bisher im Standardprogramm
- **Anzeige:** fortlaufendes Scrollen mit Textebene (markieren, kopieren), Links und Formularfelder der PDF; Zoom Seitenbreite/ganze Seite/Originalgröße/Prozent; Drehen; Seitenanordnung (einzeln, Doppelseiten gerade/ungerade, horizontal, Umbruch); **Werkzeuge Auswahl und Hand** (s. u.); Seitenzahl-Eingabe mit Seitenbeschriftung (Roman/„Anhang A“); Miniaturen links ein-/ausblendbar
- **Werkzeuge** (wie im Acrobat, zwei Knöpfe nebeneinander in der Leiste, der aktive ist hervorgehoben; Standard **Auswahl**):
  - **Auswahl-Werkzeug** (`v`, Symbol ↖): Text markieren und kopieren, Markierungen/Notizen anlegen, Klick auf eine Markierung bearbeitet sie; Cursor Textzeiger
  - **Hand-Werkzeug** (`h`, Symbol ✋): Ziehen mit der Maustaste verschiebt den Sichtbereich in alle Richtungen (auch waagerecht, wenn hineingezoomt wurde); es wird dabei kein Text markiert und keine Markierung angelegt; Links in der PDF bleiben per Klick bedienbar; Cursor Hand (greifend beim Ziehen)
  - die Wahl gilt für die geöffnete PDF-Seite und wird nicht gespeichert (jede PDF startet mit Auswahl)
- **Theme:** hell, dunkel (Seiteninhalt invertiert), Sepia – folgt dem App-Theme; Druck immer hell
- **Seitenleiste:** Reiter „Gliederung“ zeigt die Lesezeichen der PDF (verschachtelt, Klick springt), Reiter „Baum“ die PDF als Blatt unter dem Markdown-Dokument, das sie verlinkt; Aufgaben/Geändert bleiben leer
- **Suche:** das Suchfeld der App sucht in der PDF (alle Treffer markiert, „3 / 17“, `Enter`/`F3` weiter); mit **Baum** auch in allen PDFs und Markdown-Dokumenten des Baums (Trefferliste „datei.pdf, S. 12“)
- **Markierungen und Notizen:** Text markieren → Farbe wählen (wie bei Markdown); Notiz je Markierung; Liste aller Markierungen mit Sprung. Gespeichert im Sidecar `%APPDATA%/MarkDownViewer/pdfmarks/<hash>.json`, nie in der PDF
- **Verschlüsselte PDFs:** Passwort-Abfrage in der Seite; das Passwort wird nicht gespeichert
- **Eigenschaften:** Titel, Autor, Thema, Seiten, Seitengröße, Ersteller, PDF-Version, Dateigröße, Datum, PDF-Erzeuger, Fingerabdruck
- **Exportieren:** Text der PDF als `.txt` oder `.md` speichern (alle Seiten, Seitentrenner), aktuelle Seite als PNG, **Kopie speichern** (mit eingetragenen Formularwerten); Original bleibt unverändert
- **Drucken:** `Strg+P` druckt die PDF (alle Seiten, hell, Seitengröße der PDF); Seitenbereich wählt der Druckdialog des Systems
- **Tastatur:** `Bild↓/↑`, `Leertaste` seitenweise, `Pos1`/`Ende`, `←`/`→` vorherige/nächste Seite, `j`/`k` scrollen, `g`/`Strg+G` Seite wählen, `Strg +/−/0` Zoom, `r` drehen, `/` und `Strg+F` suchen, `t` Miniaturen, `i` Eigenschaften; Tabs, Lesezeichen, Fokusmodus, Hilfe wie bei Markdown
- **Position:** wird als `(Seite − 1) × 1000 + Anteil × 1000` gespeichert (Leseposition, Lesezeichen, `y=` in der Adresse) – unabhängig von Zoom und Fenstergröße; Zoom in der Seite ist ein Faktor auf „Automatisch“ (`Strg +/−/0` wie bei Markdown)
- **Live-Reload:** ändert sich die PDF (z. B. neu erzeugt), lädt sie neu, Seite und Position bleiben
- **Grenzen:** keine Bearbeitung/Signatur der PDF, kein JavaScript aus PDFs (pdf.js-Scripting aus), kein OCR; sehr große PDFs laden seitenweise (Streaming)

### 6j. Bilddateien
Verlinkte Bilder (`[Plan](bild.png)`, auch mit Anker) öffnen **direkt im Viewer** statt im Standardprogramm – wie Markdown und PDF mit Tab, Verlauf (Zurück geht), Zuletzt geöffnet, Drag & Drop, Datei-Dialog und Schnellwahl. Formate: **PNG, JPG/JPEG, BMP, SVG** sowie GIF und WebP.
- **Anzeige:** eine schlichte, themefähige Seite (hell/dunkel/Sepia-Hintergrund, Schachbrett-Untergrund bei Transparenz) zeigt das Bild eingepasst ins Fenster; darunter Dateiname, Pixelgröße und Dateigröße. Der App-Zoom (`Strg+Mausrad`) gilt wie sonst
- **Werkzeuge** (zwei Knöpfe oben rechts im Bild, wie bei der PDF): **Hand** (`h`, Standard): Ziehen verschiebt das Bild in alle Richtungen. **Auswahl** (`v`, Symbol ↖): Ziehen zeichnet einen Auswahlrahmen, beim Loslassen wird auf diesen Ausschnitt gezoomt (sehr kleine Rahmen unter 5 px zählen als Klick und tun nichts); `Esc` verwirft den Rahmen. Bilder haben keinen Text, deshalb ist „Auswahl“ hier ein Ausschnitt-Zoom
- **Bedienung:** Mausrad = zoomen (zum Mauszeiger hin), Ziehen mit der Maus = verschieben (Hand), Doppelklick oder `0` = eingepasst ↔ Originalgröße, `+`/`-` = Zoom, `R` = 90° im Uhrzeigersinn drehen (`Umschalt+R` dagegen), `←`/`→` (auch `Bild↑`/`Bild↓`) = vorheriges/nächstes Bild im selben Ordner (alphabetisch, ohne Umbruch; in der Fußzeile „3 / 12“). Gedreht und gezoomt wird nur die Anzeige, nie die Datei
- **Sicherheit:** das Bild wird nur über ein `<img>`-Element geladen. SVG läuft dadurch **ohne Skripte** und ohne Nachladen externer Ressourcen; die Seite hat eine strenge CSP (`img-src 'self'`, keine Skripte außer dem eigenen Nonce-Skript). Die Bilddatei wird nie verändert
- **Seitenleiste:** Gliederung, Aufgaben und Geändert bleiben leer; der Baum zeigt nur das Bild
- **Option „Bilder im Baum und in Ordner-Übersichten“** (Menü Ansicht, Standard **aus**): Ist sie an, erscheinen verlinkte Bilder im Dokumentenbaum als Blätter („🖼 name“) unter dem Dokument, das sie verlinkt (nur Links, keine eingebetteten `![]()`-Bilder; sie zählen nicht für Kapitel-Navigation und Suche). Die Ordner-Übersicht (Abschnitt 1) bekommt zusätzlich den Abschnitt „Bilder“ als **Galerie**: Vorschaubilder (höchstens 200 Stück, rekursiv wie bei PDFs), Klick öffnet das Bild im Viewer. Wird die Option geändert, wird das aktuelle Dokument neu geladen
- Export (Datei → Exportieren) und Druck gelten für das Bild nicht; Drucken druckt die Seite

## Sicherheit
- Server bindet nur an `127.0.0.1`; Zugriff nur mit zufälligem Token im Pfad; Host-Header wird geprüft
- Seiten haben eine strikte Content-Security-Policy: Skripte nur per Nonce (nur eigene), `connect-src 'none'`, keine Frames/Objekte/Formulare. Skripte, Event-Handler oder `fetch` aus Markdown-HTML werden dadurch blockiert – eine fremde `.md` kann keine lokalen Dateien lesen oder versenden
- SVG/HTML-Dateien werden mit `sandbox`-CSP ausgeliefert; ausschließlich lesender Zugriff; einzige Ausnahmen: Kästchen abhaken (6d) und die Zusatzdateien im Benutzerordner (Einstellungen, Textmarker)
- PDF-Seiten (6i) haben eine eigene, ebenso strenge CSP: Skripte nur eigene (`'self'` + Nonce), Worker nur eigene, `connect-src 'self'` (nur zum Laden der eigenen PDF), keine Frames/Formulare; JavaScript innerhalb von PDFs ist abgeschaltet (`enableScripting=false`, `isEvalSupported=false`)
- Fremde Server-URLs werden nie an den Browser weitergereicht

## Drittanbieter
- Die Lizenzhinweise stehen in `THIRD-PARTY-NOTICES.md` (und `third-party/`) und liegen jedem Release-Paket bei. Der eigene Code bleibt bewusst ohne Lizenz.
- **pdf.js** (Apache-2.0, `legacy`-Build) samt Zeichensatz-Tabellen, Standardschriften und WASM-Decodern liegt eingebettet im Programm; **PdfPig** (Apache-2.0) liefert den PDF-Text für die Baumsuche. Beide in `THIRD-PARTY-NOTICES.md`
- Eingebettete JavaScript-Bibliotheken liegen unverändert im Repo (`src/MarkDownViewer.Core/web/`), die Pipeline baut nur daraus und lädt nichts nach. Aktualisierungen: feste Version, Prüfsumme gegen die Registry, Test gegen die Beispiel-Diagramme.

## Geplant (noch nicht umgesetzt)
- Was noch von Hand auf Windows zu prüfen bleibt, steht in „Qualität“

## Nicht-Ziele
- Docker-/Container-Image (verworfen), Lizenz, freies Editieren von Text (der Viewer ändert höchstens Kästchen, siehe 6d), macOS, Cloud-Sync, Plugins, Code-Signierung der Programme (Windows SmartScreen warnt beim ersten Start)

## Qualität
- 100 automatische Tests (Bilder: Viewer-Seite, Baum-Option, Galerie, Nachbarbilder; PDF-Text, PDF im Baum, PDF-Markierungen, PDF-Seite und Assets des Servers, Link-Auflösung, URL-Abbildung, Verlauf, Baum/Zyklen, Suche, Rendering, Baum-Druck, Server-Sicherheit, Wiki-Links, Linkprüfung, Schnellwahl, Update-Prüfung, Ordner-Index, Kästchen schreiben, Textmarker-Speicher, Verlaufsliste, Graph, Vorschau, Sepia/Schrift, verwaiste Dokumente u. a.)
- Die Seite (Tasten, Kästchen, Markierung, Tabellen, Graph, Export) wird mit einem Headless-Browser geprüft, das Zusammenspiel mit der App über den Testkanal (Kästchen schreiben die Datei, Tabs, Graph, Hilfe). Menüs, Dialoge und Fenster werden von Hand geprüft
- Fensterfotos (README) entstehen aus dem echten Debug-Fenster (KDE: `spectacle`); jede UI-Änderung bekommt neue Fotos
- Auf Windows noch nicht geprüft: Menü über der WebView, Tableiste, Verknüpfung, PDF per Befehlszeile (die Pipeline versucht es im Release-Lauf, ohne ihn zu blockieren)
- Die Debug-Variante der App besitzt einen Testkanal (`MDV_CMD_FILE`) für automatisierte UI-Tests; er ist im Release-Build nicht enthalten

## Pipeline und Release
- **CI** bei Push und PR: Build + Tests auf Ubuntu und Windows
- **Release** bei Tag `v*`: Tests, `dotnet publish` self-contained je Plattform, Pakete
  - `markdown-viewer-win-x64.zip`
  - `markdown-viewer-linux-x64.tar.gz`
  - `markdown-viewer-<Version>-1.x86_64.rpm` (Fedora): eigener Job im Container `fedora:latest`, packt den Linux-Build nach `/opt/markdown-viewer`, mit Starter `markdown-viewer`, Desktop-Datei (öffnet Markdown), Symbol; benötigt `webkit2gtk4.1` und `gtk3` (`packaging/`)
  - `SHA256SUMS.txt`, automatisch generierte Release-Notes
- Manueller Lauf (`workflow_dispatch`) baut nur die Artefakte, ohne Release
- Veröffentlicht wird nur auf Freigabe
