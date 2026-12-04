# Aufgaben, Tabellen und Code

Kästchen lassen sich **anklicken**: Der Viewer schreibt den Haken direkt in diese Datei.[^1]
Mit dem Textmarker kannst du Sätze farbig hervorheben – markiere einfach Text und wähle eine Farbe.

[^1]: Nur das Zeichen in den Klammern wird getauscht, der Rest der Datei bleibt unverändert.

## Release vorbereiten

- [x] Tests laufen grün
- [x] Version in der Projektdatei erhöhen
- [ ] Release-Notizen schreiben
- [ ] Tag setzen und Pipeline abwarten
- [ ] Pakete auf Windows und Linux ausprobieren

## Pakete im Vergleich

Ein Klick auf eine Spaltenüberschrift sortiert die Tabelle, „CSV kopieren“ übernimmt sie in die Zwischenablage.

| Paket | Größe (MB) | Plattform |
|---|---:|---|
| Windows (zip) | 118 | Windows 10/11 |
| Linux (tar.gz) | 96 | beliebige Distribution |
| Fedora (rpm) | 97 | Fedora |
| Quelltext | 2 | – |

## Beispiel-Skript

```python
def gruss(name: str) -> str:
    """Gibt eine freundliche Begrüßung zurück."""
    return f"Hallo, {name}!"


if __name__ == "__main__":
    print(gruss("Welt"))
```

Weiter zu den [Diagrammen](diagramme.md) – fahre mit der Maus über den Link für eine Vorschau.
