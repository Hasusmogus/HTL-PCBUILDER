using System;
using System.Collections.Generic;
using UnityEngine;

namespace PCBuilder.Fehler
{
    /// <summary>
    /// Die Felder aus parts.json, die die Fehlererkennung braucht. JsonUtility liest nur diese
    /// Felder und ignoriert alle anderen. Jede Kategorie hat eine eigene Klasse, weil gleiche
    /// Schlüssel je nach Kategorie andere Typen haben (z. B. "sockets").
    /// </summary>
    public class TeileDaten
    {
        [Serializable] public class Cpu { public string id, name, socket; public int ddr4MaxSpeedMhz, ddr5MaxSpeedMhz; }

        [Serializable] public class RamSlot { public string snap, label, channel; public int installOrder; }
        [Serializable] public class M2Slot { public string snap, pcieGen; public bool sata; public List<string> sizes = new List<string>(); }
        [Serializable] public class PcieSlot { public string snap, size, pcieGen, source; public int lanes; }
        [Serializable] public class Anschluss { public string snap, type; }
        [Serializable] public class FanHeader { public string snap, label; }

        [Serializable]
        public class Mainboard
        {
            public string id, name, socket, formFactor, memoryType, cpuSnap, cpuCoolerSnap, coolerMountKit;
            public List<RamSlot> ramSlots = new List<RamSlot>();
            public List<M2Slot> m2Slots = new List<M2Slot>();
            public List<PcieSlot> pcieSlots = new List<PcieSlot>();
            public List<Anschluss> powerConnectors = new List<Anschluss>();
            public List<Anschluss> headers = new List<Anschluss>();
            public List<FanHeader> fanHeaders = new List<FanHeader>();
        }

        [Serializable] public class Ram { public string id, name, memoryType; public int speedMhz, moduleCount; }
        [Serializable] public class Gpu { public string id, name, pcieConnector, profile; public float lengthMm; public int pcieLanes, recommendedPsuW; public List<Anschluss> powerConnectors = new List<Anschluss>(); }
        [Serializable] public class Speicher { public string id, name, type, interfaceName, m2Size; }

        [Serializable] public class FanMount { public string snap, position, airflow; public int sizeMm; }
        [Serializable]
        public class Gehaeuse
        {
            public string id, name, expansionSlotProfile;
            public List<string> motherboardSupport = new List<string>();
            public float maxGpuLengthMm, maxCpuCoolerHeightMm;
            public List<FanMount> fanMounts = new List<FanMount>();
        }

        [Serializable] public class PsuSocket { public string type, label; public List<string> snaps = new List<string>(); }
        [Serializable] public class Netzteil { public string id, name; public int wattage; public List<PsuSocket> sockets = new List<PsuSocket>(); }

        [Serializable] public class MountKit { public string model; public List<string> sockets = new List<string>(); }
        [Serializable] public class Kuehler { public string id, name, fanHeader; public float heightMm; public List<string> sockets = new List<string>(); public List<MountKit> mountKits = new List<MountKit>(); }

        [Serializable] public class Luefter { public string id, name; public int sizeMm; }

        [Serializable] public class Stecker { public string node, end, matesWith, placeAtHint; }
        [Serializable] public class Kabel { public string id, name; public List<Stecker> plugs = new List<Stecker>(); }

        [Serializable] public class WaermeleitPaste { public string id, name; }

        [Serializable]
        private class Datei
        {
            public List<Cpu> cpus = new List<Cpu>();
            public List<Mainboard> motherboards = new List<Mainboard>();
            public List<Ram> memory = new List<Ram>();
            public List<Gpu> gpus = new List<Gpu>();
            public List<Speicher> storage = new List<Speicher>();
            public List<Gehaeuse> cases = new List<Gehaeuse>();
            public List<Netzteil> powerSupplies = new List<Netzteil>();
            public List<Kuehler> cpuCoolers = new List<Kuehler>();
            public List<Luefter> fans = new List<Luefter>();
            public List<Kabel> cables = new List<Kabel>();
            public List<WaermeleitPaste> thermalPastes = new List<WaermeleitPaste>();
        }

        private readonly Dictionary<string, object> nachId = new Dictionary<string, object>();

        public static TeileDaten Laden(TextAsset partsJson)
        {
            var daten = new TeileDaten();
            if (partsJson == null)
            {
                Debug.LogError("Fehler-Feedback: parts.json ist nicht zugewiesen.");
                return daten;
            }

            var datei = JsonUtility.FromJson<Datei>(partsJson.text);
            daten.Eintragen(datei.cpus, c => c.id);
            daten.Eintragen(datei.motherboards, m => m.id);
            daten.Eintragen(datei.memory, r => r.id);
            daten.Eintragen(datei.gpus, g => g.id);
            daten.Eintragen(datei.storage, s => s.id);
            daten.Eintragen(datei.cases, c => c.id);
            daten.Eintragen(datei.powerSupplies, p => p.id);
            daten.Eintragen(datei.cpuCoolers, k => k.id);
            daten.Eintragen(datei.fans, f => f.id);
            daten.Eintragen(datei.cables, k => k.id);
            daten.Eintragen(datei.thermalPastes, p => p.id);
            return daten;
        }

        private void Eintragen<T>(List<T> liste, Func<T, string> id)
        {
            foreach (var eintrag in liste)
            {
                string key = id(eintrag);
                if (!string.IsNullOrEmpty(key))
                    nachId[key] = eintrag;
            }
        }

        /// <summary>Teil mit dieser id, wenn es vom Typ T ist, sonst null.</summary>
        public T Finde<T>(string id) where T : class
        {
            return id != null && nachId.TryGetValue(id, out var eintrag) ? eintrag as T : null;
        }
    }
}
