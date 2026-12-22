using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace PCBuilder.Teile
{
    /// <summary>
    /// Ein Bauteil aus parts.json mit den Feldern, die Auswahlmenü und Arbeitstisch brauchen.
    /// JsonUtility lässt Felder, die es in einer Kategorie nicht gibt, auf 0 bzw. leer.
    /// </summary>
    [Serializable]
    public class Teil
    {
        public string id, category, manufacturer, name, modelFile;

        // Technische Daten für die Kurzbeschreibung
        public string socket, chipset, memoryType, formFactor, vramType, interfaceName, efficiency, standard;
        public int cores, threads, tdpW, tdpRatingW, speedMhz, casLatency, moduleCount, totalCapacityGb;
        public int vramGb, capacityGb, wattage, sizeMm, rpmMax, ports, maxGpuLengthMm, maxCpuCoolerHeightMm;
        public float heightMm, lengthMm, contentsG, thermalConductivityWmK;
        public string expansionSlotProfile;
        public List<string> motherboardSupport;

        /// <summary>Hersteller und Name, so wie sie dem Spieler angezeigt und durchsucht werden.</summary>
        public string AnzeigeName => string.IsNullOrEmpty(manufacturer) ? name : $"{manufacturer} {name}";

        /// <summary>Wie viele Modelle zu diesem Teil gehören (ein RAM-Kit besteht aus mehreren Riegeln).</summary>
        public int Stueckzahl => Mathf.Max(1, moduleCount);

        /// <summary>Gehäuse, dessen Slots nur Low-Profile-Karten mit kurzer Slotblende aufnehmen.</summary>
        public bool LowProfileSlots => expansionSlotProfile == "low_profile";

        /// <summary>Die wichtigsten technischen Daten in einer Zeile.</summary>
        public string Kurzbeschreibung
        {
            get
            {
                switch (category)
                {
                    case "case": return Zeile(Bauform(formFactor), string.Join("/", motherboardSupport ?? new List<string>()),
                                               LowProfileSlots ? "Low-Profile-Slots" : "", $"GPU bis {maxGpuLengthMm} mm", $"Kühler bis {maxCpuCoolerHeightMm} mm");
                    case "motherboard": return Zeile($"Sockel {socket}", chipset, memoryType, formFactor);
                    case "cpu": return Zeile($"Sockel {socket}", $"{cores} Kerne / {threads} Threads", $"{tdpW} W");
                    case "cpu_cooler": return Zeile($"{Zahl(heightMm)} mm hoch", tdpRatingW > 0 ? $"bis {tdpRatingW} W" : "");
                    case "thermal_paste": return Zeile($"{Zahl(contentsG)} g", $"{Zahl(thermalConductivityWmK)} W/mK");
                    case "ram": return Zeile($"{totalCapacityGb} GB", $"{memoryType}-{speedMhz}", $"CL{casLatency}", $"{Stueckzahl} Riegel");
                    case "gpu": return Zeile($"{vramGb} GB {vramType}", $"{Zahl(lengthMm)} mm lang", $"{tdpW} W");
                    case "storage": return Zeile(Kapazitaet(capacityGb), interfaceName, formFactor);
                    case "nic": return Zeile($"{ports} Anschlüsse", $"{Zahl(lengthMm)} mm lang");
                    case "psu": return Zeile($"{wattage} W", efficiency, formFactor);
                    case "fan": return Zeile($"{sizeMm} mm", $"bis {rpmMax} U/min");
                    case "cable": return standard ?? "";
                    default: return "";
                }
            }
        }

        // Geschützte Leerzeichen, damit nur zwischen den Angaben umgebrochen wird und nicht vor "W" oder "mm".
        private static string Zeile(params string[] werte) =>
            string.Join(" · ", werte.Where(w => !string.IsNullOrEmpty(w)).Select(w => w.Replace(' ', '\u00A0')));

        private static string Zahl(float wert) => wert.ToString("0.#", CultureInfo.GetCultureInfo("de-AT"));

        private static string Bauform(string formFactor)
        {
            switch (formFactor)
            {
                case "mid_tower": return "Midi-Tower";
                case "mini_tower": return "Mini-Tower";
                case "slim_desktop": return "Slim-Desktop";
                default: return formFactor;
            }
        }

        private static string Kapazitaet(int gb) => gb >= 1000 ? $"{Zahl(gb / 1000f)} TB" : $"{gb} GB";
    }

    /// <summary>Eine Hardware-Kategorie: Schlüssel wie "category" in parts.json und Name für die Anzeige.</summary>
    public class TeileKategorie
    {
        public readonly string schluessel;
        public readonly string anzeigeName;

        public TeileKategorie(string schluessel, string anzeigeName)
        {
            this.schluessel = schluessel;
            this.anzeigeName = anzeigeName;
        }
    }

    /// <summary>
    /// Alle auswählbaren Bauteile aus parts.json, nach Kategorie und Name filterbar.
    /// </summary>
    public class TeileKatalog
    {
        /// <summary>Alle Kategorien in der Reihenfolge, in der sie im Menü stehen.</summary>
        public static readonly IReadOnlyList<TeileKategorie> Kategorien = new[]
        {
            new TeileKategorie("case", "Gehäuse"),
            new TeileKategorie("motherboard", "Mainboard"),
            new TeileKategorie("cpu", "CPU"),
            new TeileKategorie("cpu_cooler", "CPU-Kühler"),
            new TeileKategorie("thermal_paste", "Wärmeleitpaste"),
            new TeileKategorie("ram", "Arbeitsspeicher"),
            new TeileKategorie("gpu", "Grafikkarte"),
            new TeileKategorie("storage", "Speicher"),
            new TeileKategorie("nic", "Netzwerkkarte"),
            new TeileKategorie("psu", "Netzteil"),
            new TeileKategorie("fan", "Lüfter"),
            new TeileKategorie("cable", "Kabel"),
        };

        [Serializable]
        private class Datei
        {
            public List<Teil> cases, motherboards, cpus, cpuCoolers, thermalPastes, memory, gpus, storage,
                              networkCards, powerSupplies, fans, cables;

            public IEnumerable<Teil> Alle() =>
                new[] { cases, motherboards, cpus, cpuCoolers, thermalPastes, memory, gpus, storage,
                        networkCards, powerSupplies, fans, cables }
                    .Where(liste => liste != null).SelectMany(liste => liste);
        }

        private readonly List<Teil> teile = new List<Teil>();

        public IReadOnlyList<Teil> Teile => teile;

        public static TeileKatalog Laden(TextAsset partsJson)
        {
            var katalog = new TeileKatalog();
            if (partsJson == null)
            {
                Debug.LogError("Teile-Auswahl: parts.json ist nicht zugewiesen.");
                return katalog;
            }

            foreach (var teil in JsonUtility.FromJson<Datei>(partsJson.text).Alle())
            {
                if (string.IsNullOrEmpty(teil.id) || Kategorien.All(k => k.schluessel != teil.category))
                    Debug.LogWarning($"Teile-Auswahl: '{teil.name}' hat keine id oder eine unbekannte Kategorie '{teil.category}'.");
                else
                    katalog.teile.Add(teil);
            }
            return katalog;
        }

        /// <summary>
        /// Teile einer Kategorie, deren Name den Suchtext enthält. Jedes Wort muss vorkommen, die
        /// Reihenfolge sowie Groß- und Kleinschreibung sind egal. Namen, die den ganzen Suchtext am
        /// Stück enthalten, stehen vorne ("Ryzen 9" vor "Ryzen 7 9800X3D").
        /// </summary>
        /// <param name="kategorie">Schlüssel der Kategorie, null = alle Kategorien.</param>
        /// <param name="suchtext">Leer = alle Teile der Kategorie.</param>
        public List<Teil> Suche(string kategorie, string suchtext)
        {
            string[] woerter = (suchtext ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            string amStueck = string.Join(" ", woerter);
            return teile.Where(t => (kategorie == null || t.category == kategorie)
                                    && woerter.All(w => Enthaelt(t.AnzeigeName, w)))
                        .OrderByDescending(t => Enthaelt(t.AnzeigeName, amStueck)).ToList();
        }

        // Auch ohne Leerzeichen vergleichen, damit "16GB" und "RTX5090" gefunden werden.
        private static bool Enthaelt(string text, string wort) =>
            text.IndexOf(wort, StringComparison.OrdinalIgnoreCase) >= 0
            || text.Replace(" ", "").IndexOf(wort, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
