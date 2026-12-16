using System;
using System.Collections.Generic;
using UnityEngine;

namespace PCBuilder.Fehler
{
    /// <summary>Die drei Fehlerklassen aus Issue #9. Der Zahlenwert entspricht "klasse" im Fehlerkatalog.</summary>
    public enum FehlerKlasse
    {
        /// <summary>Teil lässt sich nicht montieren. Ursache wird hervorgehoben.</summary>
        PhysischUnmoeglich = 1,
        /// <summary>Montierbar, führt aber zu einem Defekt. Warnung, Konsequenz am Prüfpunkt.</summary>
        MontierbarAberFalsch = 2,
        /// <summary>Funktioniert, ist aber nicht ideal. Hinweis ohne Unterbrechung.</summary>
        Suboptimal = 3
    }

    /// <summary>Ein Eintrag aus Assets/Models/JSON/fehlerkatalog.json.</summary>
    [Serializable]
    public class FehlerEintrag
    {
        public string id;
        public int klasse;
        public string titel;
        public string beispiel;
        public string erkennung;
        public string erklaerung;
        public string loesung;
        public string konsequenz;
        public string pruefpunkt;

        public FehlerKlasse Klasse => (FehlerKlasse)klasse;
    }

    /// <summary>
    /// Lädt den Fehlerkatalog (fehlerkatalog.json) und liefert Einträge nach id.
    /// </summary>
    public class Fehlerkatalog
    {
        [Serializable]
        private class Datei
        {
            public int schemaVersion;
            public List<FehlerEintrag> fehler = new List<FehlerEintrag>();
        }

        private readonly Dictionary<string, FehlerEintrag> eintraege = new Dictionary<string, FehlerEintrag>();

        public IEnumerable<FehlerEintrag> Alle => eintraege.Values;

        public static Fehlerkatalog Laden(TextAsset json)
        {
            var katalog = new Fehlerkatalog();
            if (json == null)
            {
                Debug.LogError("Fehlerkatalog: keine JSON-Datei zugewiesen.");
                return katalog;
            }

            var datei = JsonUtility.FromJson<Datei>(json.text);
            foreach (var eintrag in datei.fehler)
            {
                if (string.IsNullOrEmpty(eintrag.id) || eintrag.klasse < 1 || eintrag.klasse > 3)
                {
                    Debug.LogWarning($"Fehlerkatalog: ungültiger Eintrag '{eintrag.id}' übersprungen.");
                    continue;
                }
                katalog.eintraege[eintrag.id] = eintrag;
            }
            return katalog;
        }

        public FehlerEintrag Finde(string id)
        {
            return id != null && eintraege.TryGetValue(id, out var eintrag) ? eintrag : null;
        }
    }
}
