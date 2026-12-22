# HTL-PCBUILDER

PC-Bau-Simulator in Unity **6000.3.24f1** (nur diese Version), Built-in Render Pipeline,
UI Toolkit, altes Input-System, glTFast. Aufbau, Modelle und Schnittstellen fürs Bausystem
stehen in `README.md`; dort nachlesen statt neu herleiten.

## Subagents

Standard ist, die Aufgabe selbst zu erledigen. Ein Subagent startet ohne Vorwissen und kostet
zusätzliche Tokens, er muss sich also lohnen.

- **Subagent verwenden** für breite Suche über viele Dateien, Webrecherche zu Produktdaten
  und ein unabhängiges Review größerer Änderungen (Diff mitgeben, nicht die eigene Einschätzung).
- **Selbst machen:** kleine Änderungen, Suche mit bekanntem Ziel und alles, was auf dem
  vorherigen Schritt aufbaut (Modell → `parts.json` → Setup → Test).
- Unabhängige Aufträge gleichzeitig starten, höchstens drei. Jeder Auftrag nennt Ziel, Dateien,
  schon Bekanntes und die gewünschte Form der Antwort.
- Nie zwei Agents an denselben Dateien. `parts.json`, `fehlerkatalog.json`,
  `TeileModelle.asset` und `*.unity` ändert immer nur einer.
- Ergebnisse vor dem Weiterverwenden prüfen, vor allem Zahlen und Quellen.

## Unity

- Pro Projektordner läuft nur ein Editor. Ist das Projekt offen, für Tests einen eigenen
  `git worktree` verwenden und den Editor des Nutzers nicht schließen.
- `Library/` nie aus einem offenen Projekt kopieren: Das erzeugt „Missing Script“-Fehler und
  leere Verweise. Unity neu importieren lassen.
- Nach jeder Änderung an C# kompilieren und das Log auf `error CS` prüfen:
  `Unity -batchmode -nographics -quit -projectPath <Ordner> -logFile <Datei>`
- Es gibt kein Test-Framework. Temporäre Testskripte (`Assets/Editor/Tmp*.cs`) samt `.meta` vor
  dem Commit löschen. Nur als getestet melden, was wirklich gelaufen ist.
- Unity ändert `.vscode/settings.json`, `Packages/*.json` und `ProjectSettings/` oft von selbst.
  Solche Änderungen nicht mitcommitten, aber auch nicht im Ordner des Nutzers verwerfen.
- `.meta`-Dateien immer mitcommitten.

## Teile und Modelle

- `parts.json` und `fehlerkatalog.json` gezielt ergänzen, nie ganz neu formatieren.
- Technische Daten nur aus belegten Quellen. Unbekannt heißt `0`, `false` oder `""`;
  Abweichungen vom echten Produkt kommen ins Feld `notes`.
- Snap-Namen müssen exakt den Knoten im `.glb` entsprechen.
- GLB-Export aus Blender mit **Custom Properties** und **Apply Modifiers**.
- Nach einem neuen Modell **PC Builder → Teile-Auswahl einrichten** ausführen und
  `TeileModelle.asset` committen. Das baut auch das Menü in `Werkstatt.unity` neu auf: Haben sich
  dort nur `fileID`s geändert, die Szene zurücksetzen.
- Neue Fehler brauchen einen Eintrag im Katalog **und** eine Regel mit derselben `id` in
  `FehlerRegeln.cs`. Prüfen, dass vorhandene Teile den Fehler auslösen können.

## Konventionen

- Deutsch: Oberfläche, Code-Kommentare, README, Pull Requests. Englisch: Commit-Nachrichten.
- Für jede Aufgabe ein Branch von `main` (`feature/…`, `fix/…`) und ein Pull Request.
  Commit, Push, PR und Merge nur auf Wunsch des Nutzers.
- Claude nirgends nennen: kein `Co-Authored-By`, kein „Generated with“.
