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
| Gehäuse | Midi-Tower (`PCCase_Mid`) |
| Mainboards (ATX) | AM4, AM5, LGA1700, LGA1851 |
| CPUs | AM4, AM5, LGA1700, LGA1851 |
| CPU-Kühler | Tower-Kühler 120 mm, Halterungen für AM4, AM5 und Intel |
| Wärmeleitpaste | Spritze, Punkt, verteilt |
| Arbeitsspeicher | DDR4, DDR5 |
| Grafikkarten | GT 1030-, RTX 3060 Ti-, RTX 5090- und Arc B580-Klasse |
| Speicher | M.2-SSD 2280, 2,5"-SATA-SSD, 3,5"-SATA-HDD |
| Netzwerkkarte | X540-T2-Klasse |
| Lüfter | 120 mm, 140 mm |
| Netzteil | ATX-Netzteil, vollmodular (`PSU`) |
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

## Lizenz

Veröffentlicht unter der GNU General Public License v2.0. Details siehe
[LICENSE](LICENSE).
