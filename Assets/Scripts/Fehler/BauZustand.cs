using System.Collections.Generic;
using UnityEngine;

namespace PCBuilder.Fehler
{
    /// <summary>
    /// Ein Montageversuch: ein Teil soll an einem Snap-Punkt eines anderen Teils eingebaut werden.
    /// Wird vom Bausystem ausgefüllt und an <see cref="FehlerFeedback.PruefeMontage"/> übergeben.
    /// Alle ids sind die "id"-Werte aus parts.json, Snap-Namen exakt wie im Modell.
    /// </summary>
    public class MontageVersuch
    {
        /// <summary>id des Teils, das eingebaut wird (z. B. "ram-corsair-vengeance-32gb-ddr5-6000-cl30").</summary>
        public string teilId;

        /// <summary>Optional: genauere Angabe zum Teil. Bei Kühlerhalterungen der Modellname der
        /// Halterung (z. B. "CPUCooler_Mount_Intel"), bei Kabeln der Knotenname des Steckers
        /// (z. B. "Plug_Board_ATX24").</summary>
        public string variante;

        /// <summary>id des Teils, an dem montiert wird (Mainboard, Gehäuse, Netzteil, GPU ...).</summary>
        public string zielTeilId;

        /// <summary>Name des Snap-Punkts am Ziel (z. B. "Snap_RAM_A1").</summary>
        public string zielSnap;

        /// <summary>Szenenobjekt des Teils. Wird bei Klasse 1 geschüttelt und hervorgehoben.</summary>
        public GameObject teilObjekt;

        /// <summary>Szenenobjekt des Ziel-Teils. Darunter wird der Snap-Punkt gesucht.</summary>
        public GameObject zielObjekt;

        /// <summary>Zustände des Teils, die nicht in parts.json stehen. Siehe <see cref="Merkmal"/>.</summary>
        public HashSet<string> merkmale = new HashSet<string>();

        public MontageVersuch MitMerkmal(string merkmal)
        {
            merkmale.Add(merkmal);
            return this;
        }

        public bool Hat(string merkmal) => merkmale.Contains(merkmal);
    }

    /// <summary>Merkmale eines Montageversuchs, die das Bausystem setzt.</summary>
    public static class Merkmal
    {
        /// <summary>CPU ist gedreht, die Pin-1-Markierung zeigt nicht zur Markierung am Sockel.</summary>
        public const string Verdreht = "verdreht";
        /// <summary>Schutzfolie klebt noch an der Bodenplatte des Kühlers.</summary>
        public const string Schutzfolie = "schutzfolie";
        /// <summary>Kühler hat bereits Wärmeleitpaste aufgetragen (vorab aufgetragen).</summary>
        public const string MitWaermeleitpaste = "mit_waermeleitpaste";
        /// <summary>Lüfter ist umgedreht montiert, Luftstrom entgegen der Vorgabe des Montageplatzes.</summary>
        public const string Umgedreht = "umgedreht";
    }

    /// <summary>Zustände des ganzen Aufbaus, die nicht an einem einzelnen Einbau hängen.</summary>
    public static class Zustand
    {
        public const string AbstandshalterMontiert = "abstandshalter_montiert";
        public const string WaermeleitpasteAufgetragen = "waermeleitpaste_aufgetragen";
    }

    /// <summary>Ein erfolgreich eingebautes Teil.</summary>
    public class Einbau
    {
        public string teilId;
        public string variante;
        public string zielTeilId;
        public string zielSnap;
        public GameObject teilObjekt;
        public GameObject zielObjekt;

        public static Einbau Aus(MontageVersuch v) => new Einbau
        {
            teilId = v.teilId,
            variante = v.variante,
            zielTeilId = v.zielTeilId,
            zielSnap = v.zielSnap,
            teilObjekt = v.teilObjekt,
            zielObjekt = v.zielObjekt
        };
    }

    /// <summary>
    /// Was bisher eingebaut ist und welche Zustände gesetzt sind. Die Fehlerregeln lesen
    /// diesen Zustand, um z. B. das Gehäuse oder bereits gesteckte RAM-Riegel zu finden.
    /// </summary>
    public class BauZustand
    {
        private readonly List<Einbau> einbauten = new List<Einbau>();
        private readonly HashSet<string> zustaende = new HashSet<string>();

        public IReadOnlyList<Einbau> Einbauten => einbauten;

        public void Hinzufuegen(Einbau einbau) => einbauten.Add(einbau);

        public void Entfernen(GameObject teilObjekt) => einbauten.RemoveAll(e => e.teilObjekt == teilObjekt);

        public void Setze(string zustand, bool aktiv = true)
        {
            if (aktiv) zustaende.Add(zustand);
            else zustaende.Remove(zustand);
        }

        public bool Ist(string zustand) => zustaende.Contains(zustand);

        public void Leeren()
        {
            einbauten.Clear();
            zustaende.Clear();
        }

        /// <summary>Erstes eingebautes Teil vom Typ T (z. B. das Gehäuse), sonst null.</summary>
        public T FindeTeil<T>(TeileDaten teile) where T : class
        {
            foreach (var e in einbauten)
            {
                var t = teile.Finde<T>(e.teilId);
                if (t != null) return t;
            }
            return null;
        }

        /// <summary>Alle Einbauten an einem bestimmten Ziel-Teil.</summary>
        public IEnumerable<Einbau> An(string zielTeilId)
        {
            foreach (var e in einbauten)
                if (e.zielTeilId == zielTeilId)
                    yield return e;
        }

        public bool IstBelegt(string zielTeilId, string snap)
        {
            foreach (var e in einbauten)
                if (e.zielTeilId == zielTeilId && e.zielSnap == snap)
                    return true;
            return false;
        }
    }
}
