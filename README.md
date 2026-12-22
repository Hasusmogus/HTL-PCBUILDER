# HTL-PCBUILDER

Ein PC-Bau-Simulator in Unity: Spieler bauen aus einzelnen Komponenten
(Gehäuse, Mainboard, CPU, Kühler, RAM, GPU, Laufwerke, Netzteil, Kabel …)
einen vollständigen PC zusammen. Schulprojekt der 4BHIT.

> **Status:** In Entwicklung. Aktuell enthält das Projekt die 3D-Modelle der
> Komponenten; Szenen und Spiellogik folgen.

## Voraussetzungen

| Tool | Version | Wofür |
| --- | --- | --- |
| [Unity](https://unity.com/releases/editor/archive) | **6000.3.24f1** (Unity 6.3) | Projekt öffnen und bearbeiten |
| [Blender](https://www.blender.org/download/) | 4.x oder neuer | Bearbeiten der `.blend`-Dateien; Unity braucht Blender auch, um `.blend`-Dateien zu importieren |
| Git | aktuell | Versionsverwaltung |

> **Wichtig:** Das Projekt immer mit genau **6000.3.24f1** öffnen. Eine
> neuere Unity-Version schreibt eigene Module in `Packages/manifest.json`,
> die 6000.3.24f1 nicht kennt. Danach lässt sich das Projekt für alle
> anderen nicht mehr ohne Fehler öffnen.

## Projekt öffnen

1. Repository klonen:
   ```powershell
   git clone https://github.com/Hasusmogus/HTL-PCBUILDER.git
   ```
2. Im Unity Hub **Add → Add project from disk** wählen und den geklonten
   Ordner auswählen.
3. Als Editor-Version **6000.3.24f1** einstellen und das Projekt öffnen.
   Der erste Start dauert länger, weil Unity alle Modelle importiert.

## Projektstruktur

```
Assets/
└── Models/
    ├── Blend/    Blender-Quelldateien (.blend), nach Komponententyp gruppiert
    ├── Gltbs/    Exportierte Einzelmodelle (.glb), eine Datei pro Bauteil
    └── JSON/     Bauteil-Katalog (parts.json): echte Produkte mit ihren Daten
                  und der Zuordnung zum jeweiligen Modell
Packages/         Unity-Paketliste (manifest.json, packages-lock.json)
ProjectSettings/  Unity-Projekteinstellungen und Editor-Version
```

## Modelle

Die Komponenten liegen in zwei Formaten vor:

- **`.blend`** in `Assets/Models/Blend/`: Quelldatei zum Bearbeiten in
  Blender. Eine Datei kann mehrere Varianten enthalten (z. B. `GPUs.blend`).
- **`.glb`** in `Assets/Models/Gltbs/`: exportiertes Einzelmodell, das im
  Spiel verwendet wird. Import über das Paket
  [glTFast](https://docs.unity3d.com/Packages/com.unity.cloud.gltfast@latest)
  (`com.unity.cloud.gltfast`).

Vorhandene Bauteile:

| Kategorie | Modelle |
| --- | --- |
| Gehäuse | Midi-Tower (`PCCase_Mid`), Mini-Tower für mATX/ITX (`PCCase_mATX`), Slim-Desktop mit Low-Profile-Slots (`PCCase_Slim`) |
| Mainboards (ATX) | AM4, AM5, LGA1700, LGA1851 |
| Mainboards (mATX) | AM4 (`MB_AM4_mATX01`) |
| CPUs | AM4, AM5, LGA1700, LGA1851 |
| CPU-Kühler | Tower-Kühler 120 mm (`CPUCooler_Tower120`), Low-Profile-Kühler 92 mm (`CPUCooler_LowProfile92`), Halterungen für AM4, AM5 und Intel |
| Wärmeleitpaste | Spritze, Punkt, verteilt |
| Arbeitsspeicher | DDR4, DDR5 |
| Grafikkarten | GT 1030-, RTX 3060 Ti-, RTX 5090- und Arc B580-Klasse |
| Speicher | M.2-SSD 2280 und 2230, 2,5"-SATA-SSD, 3,5"-SATA-HDD |
| Netzwerkkarte | X540-T2-Klasse |
| Lüfter | 120 mm, 140 mm |
| Netzteil | ATX-Netzteil, vollmodular: 160 mm tief (`PSU`) und 140 mm tief (`PSU_ATX140`) |
| Kabel | ATX 24-Pin, EPS 8-Pin, PCIe 8-Pin, 12V-2x6, SATA Daten/Strom, Lüfter, Front-Panel |

### Neues Modell hinzufügen

1. Modell in der passenden `.blend`-Datei in `Assets/Models/Blend/` erstellen
   oder bearbeiten.
2. Als glTF-Binary (`.glb`) nach `Assets/Models/Gltbs/` exportieren.
   Dateiname nach dem Schema `Kategorie_Variante.glb`, z. B. `CPU_AM5.glb`.
   Im Export-Dialog **Include → Custom Properties** und
   **Mesh → Apply Modifiers** aktivieren (beide sind standardmäßig aus). Ohne
   sie fehlen dem Modell die Daten der Snap-Punkte bzw. Fasen und Wandstärken.
3. `.blend`, `.glb` **und** die von Unity erzeugten `.meta`-Dateien
   committen. Ohne die `.meta`-Dateien gehen Verweise auf das Modell verloren.
4. Für das Bauteil einen Eintrag in `Assets/Models/JSON/parts.json` anlegen:
   `model` ist der Name, den das Modell in Unity bekommt (Dateiname ohne
   `.glb`), `modelFile` der Pfad relativ zu `Assets/Models`. Snap-Namen exakt
   so übernehmen, wie sie im Modell heißen.

## Teile-Auswahl

Das Auswahlmenü in der Werkstatt zeigt alle Bauteile aus `parts.json`: links die
Kategorien, oben ein Suchfeld nach Namen. Ein Klick auf ein Teil legt es auf
einen freien Platz auf der Werkbank, **Entfernen** nimmt es wieder weg. Die
Taste **T** öffnet und schließt das Menü.

Auf dem Tisch steht immer genau ein Gehäuse. Ein Klick auf ein anderes tauscht es
aus, solange noch nichts eingebaut ist. Das neue Gehäuse kommt wie jedes andere
Teil über `TeilBereitgestellt` an, das alte wird aus der Szene gelöscht.

Low-Profile-Karten haben im Modell zwei Slotblenden, sichtbar ist nur die zum
Gehäuse passende: im Slim-Gehäuse die kurze (`…_Bracket_LowProfile`), sonst die in
voller Höhe (`…_Bracket_FullHeight`). Der `Renderer` der anderen ist abgeschaltet.
Die Karte wird entsprechend an `Snap_Bracket_Screw_LP` bzw. `Snap_Bracket_Screw`
verschraubt. Im Slim-Gehäuse liegt das Netzteil auf der Seite; die Drehung steht als
`psu_euler_deg` am `Snap_PSU` im Modell.

Für das Bausystem trägt jedes Teil auf dem Tisch die Komponente `BauTeil`:

```csharp
arbeitsTisch.TeilBereitgestellt += teil => { /* neues Teil: teil.TeilId, teil.gameObject */ };
teil.Eingebaut = true;   // nach der Montage, danach zählt es nicht mehr als "auf dem Tisch"
```

**PC Builder → Teile-Auswahl einrichten** legt das Menü in der Werkstatt-Szene
an und ordnet jedem `modelFile` sein Modell zu (`Assets/Models/TeileModelle.asset`).
Den Befehl erneut ausführen, wenn in `parts.json` ein neues Modell dazukommt
oder die Werkstatt-Szene neu aufgebaut wurde. Liegt ein Teil falsch herum auf
dem Tisch, lässt sich seine `Ausrichtung` in diesem Asset ändern.

## Fehler-Feedback

Häufige Anfängerfehler stehen im Fehlerkatalog
`Assets/Models/JSON/fehlerkatalog.json`, jeweils mit Klasse, Erkennungsmerkmal
und Erklärung. Die Erkennung steckt in `Assets/Scripts/Fehler/FehlerRegeln.cs`
unter derselben `id`.

| Klasse | Verhalten |
| --- | --- |
| 1 – physisch unmöglich | Montage wird abgelehnt, das Teil prallt zurück, die Ursache wird rot hervorgehoben und erklärt |
| 2 – montierbar, aber falsch | Warnung mit „Abbrechen“ / „Trotzdem fortfahren“; die Konsequenz zeigt sich später am Prüfpunkt |
| 3 – funktioniert, aber suboptimal | Hinweis unten rechts, ohne Unterbrechung |

Das Bausystem bindet es so ein (ids aus `parts.json`, Snap-Namen wie im Modell):

```csharp
var versuch = new MontageVersuch
{
    teilId = "ram-corsair-vengeance-32gb-ddr5-6000-cl30", teilObjekt = ram,
    zielTeilId = "mb-asrock-b650e-pg-riptide-wifi", zielSnap = "Snap_RAM_A2", zielObjekt = board
};
FehlerFeedback.Instance.PruefeMontage(versuch,
    erlaubt: () => { /* Teil einrasten */ FehlerFeedback.Instance.MeldeEinbau(versuch); },
    abgelehnt: () => { /* Teil zurück in die Hand */ });

FehlerFeedback.Instance.Bauzustand.Setze(Zustand.AbstandshalterMontiert);  // Zustände ohne eigenes Teil
FehlerFeedback.Instance.MeldeAusbau(board);                                // Teil wieder entfernt
FehlerFeedback.Instance.LoesePruefpunktAus("einschalttest");               // Einschalten, Temperatur-, Lasttest
```

Kühlerhalterung bzw. Kabelstecker gibt man in `variante` an
(`"CPUCooler_Mount_AM5"`, `"Plug_Board_ATX24"`), Zustände des Teils in
`merkmale` (`Merkmal.Verdreht`, `Merkmal.Schutzfolie`, `Merkmal.Umgedreht` …).
Ob Grafikkarte und Kühler ins Gehäuse passen, prüfen die Regeln über das
Mainboard: entweder beim Einbau, wenn das Mainboard schon mit `zielTeilId` =
Gehäuse gemeldet ist, oder beim Einsetzen des bereits bestückten Mainboards.
Das Objekt „Fehler-Feedback“ und die Prüfpunkte legt
**PC Builder → Fehler-Feedback einrichten** in der Werkstatt-Szene an.

## Lizenz

Veröffentlicht unter der GNU General Public License v2.0. Details siehe
[LICENSE](LICENSE).
