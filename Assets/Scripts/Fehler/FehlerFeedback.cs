using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PCBuilder.Fehler
{
    /// <summary>
    /// Einstiegspunkt des Fehler-Feedbacks (Issue #9). Das Bausystem ruft auf:
    ///   1. <see cref="PruefeMontage"/> bevor ein Teil einrastet. Je nach Fehlerklasse wird die
    ///      Montage abgelehnt (Klasse 1), nach einer Warnung erlaubt oder abgelehnt (Klasse 2)
    ///      oder sofort erlaubt.
    ///   2. <see cref="MeldeEinbau"/> nachdem das Teil eingerastet ist. Danach werden
    ///      suboptimale Aufbauten gemeldet (Klasse 3).
    ///   3. <see cref="MeldeAusbau"/> wenn ein Teil wieder entfernt wird.
    ///   4. <see cref="LoesePruefpunktAus(string)"/> beim Einschalten, Temperatur- oder Lasttest.
    ///      Konsequenzen ignorierter Warnungen werden dann am Prüfpunkt sichtbar.
    /// Zustände ohne eigenes Teil (z. B. Abstandshalter, Wärmeleitpaste) setzt das Bausystem über
    /// <see cref="Bauzustand"/>.
    /// </summary>
    public class FehlerFeedback : MonoBehaviour
    {
        public static FehlerFeedback Instance { get; private set; }

        [Header("Daten")]
        [Tooltip("Assets/Models/JSON/parts.json")]
        [SerializeField] private TextAsset teileKatalog;
        [Tooltip("Assets/Models/JSON/fehlerkatalog.json")]
        [SerializeField] private TextAsset fehlerkatalog;

        [Header("Darstellung")]
        [SerializeField] private FehlerFeedbackUI ui;
        [Tooltip("Material mit dem Shader PCBuilder/FehlerHervorhebung. Leer = wird zur Laufzeit erzeugt.")]
        [SerializeField] private Material hervorhebungMaterial;
        [SerializeField] private Color farbeKlasse1 = new Color(1f, 0.2f, 0.15f, 0.55f);
        [SerializeField] private Color farbeKlasse2 = new Color(1f, 0.62f, 0.1f, 0.5f);
        [SerializeField] private Color farbeKlasse3 = new Color(0.35f, 0.6f, 1f, 0.45f);
        [Tooltip("Sekunden, die die Ursache eines Klasse-1-Fehlers hervorgehoben bleibt.")]
        [SerializeField] private float dauerKlasse1 = 6f;
        [Tooltip("Sekunden, die ein Klasse-3-Hinweis hervorgehoben bleibt.")]
        [SerializeField] private float dauerKlasse3 = 5f;
        [Tooltip("Durchmesser der Markierung am Snap-Punkt in Metern.")]
        [SerializeField] private float markierungGroesse = 0.018f;

        /// <summary>Wird für jeden erkannten Fehler ausgelöst (z. B. für Statistik oder Hinweis-System).</summary>
        public event Action<Befund> FehlerErkannt;

        public BauZustand Bauzustand { get; } = new BauZustand();
        public Fehlerkatalog Katalog { get; private set; }
        public TeileDaten Teile { get; private set; }

        /// <summary>Ignorierte Warnungen, deren Konsequenz noch am Prüfpunkt sichtbar wird.</summary>
        public IReadOnlyList<Befund> OffeneKonsequenzen => offeneKonsequenzen;

        private readonly List<Befund> offeneKonsequenzen = new List<Befund>();
        private readonly List<FehlerHervorhebung> aktiveHervorhebungen = new List<FehlerHervorhebung>();
        private readonly List<FehlerHervorhebung> konsequenzHervorhebungen = new List<FehlerHervorhebung>();
        private FehlerRegeln regeln;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("Fehler-Feedback: mehr als eine Instanz in der Szene, diese wird deaktiviert.");
                enabled = false;
                return;
            }
            Instance = this;
            Katalog = Fehlerkatalog.Laden(fehlerkatalog);
            Teile = TeileDaten.Laden(teileKatalog);
            regeln = new FehlerRegeln(Teile, Katalog);
            if (ui == null) ui = GetComponent<FehlerFeedbackUI>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------ Montage

        /// <summary>
        /// Prüft einen Montageversuch, bevor das Teil einrastet. Genau einer der Callbacks wird
        /// aufgerufen; bei Klasse 2 erst, nachdem der Spieler die Warnung beantwortet hat.
        /// </summary>
        public void PruefeMontage(MontageVersuch versuch, Action erlaubt, Action abgelehnt)
        {
            HervorhebungenEntfernen();
            var befunde = regeln.VorMontage(versuch, Bauzustand);

            var unmoeglich = befunde.Where(b => b.Klasse == FehlerKlasse.PhysischUnmoeglich).ToList();
            if (unmoeglich.Count > 0)
            {
                foreach (var b in unmoeglich) FehlerErkannt?.Invoke(b);
                ZeigeKlasse1(unmoeglich[0], abgelehnt);
                return;
            }

            var warnungen = befunde.Where(b => b.Klasse == FehlerKlasse.MontierbarAberFalsch).ToList();
            if (warnungen.Count == 0)
            {
                erlaubt?.Invoke();
                return;
            }
            foreach (var b in warnungen) FehlerErkannt?.Invoke(b);
            WarnungenNacheinander(warnungen, 0, erlaubt, abgelehnt);
        }

        private void WarnungenNacheinander(List<Befund> warnungen, int index, Action erlaubt, Action abgelehnt)
        {
            if (index >= warnungen.Count)
            {
                HervorhebungenEntfernen();
                offeneKonsequenzen.AddRange(warnungen);
                erlaubt?.Invoke();
                return;
            }

            var befund = warnungen[index];
            HervorhebungenEntfernen();
            Hervorheben(befund, farbeKlasse2, 0f);

            if (ui == null)
            {
                Debug.LogWarning($"Fehler-Feedback (Klasse 2): {befund.Titel} – {befund.Erklaerung}");
                WarnungenNacheinander(warnungen, index + 1, erlaubt, abgelehnt);
                return;
            }

            ui.ZeigeKlasse2(befund,
                fortfahren: () => WarnungenNacheinander(warnungen, index + 1, erlaubt, abgelehnt),
                abbrechen: () =>
                {
                    HervorhebungenEntfernen();
                    abgelehnt?.Invoke();
                });
        }

        /// <summary>
        /// Meldet ein eingerastetes Teil. Trägt es in den Bauzustand ein und meldet suboptimale
        /// Aufbauten (Klasse 3) ohne den Spielfluss zu unterbrechen.
        /// </summary>
        public void MeldeEinbau(MontageVersuch versuch)
        {
            Bauzustand.Hinzufuegen(Einbau.Aus(versuch));
            foreach (var befund in regeln.NachEinbau(versuch, Bauzustand))
            {
                FehlerErkannt?.Invoke(befund);
                if (ui != null) ui.ZeigeKlasse3(befund);
                else Debug.Log($"Fehler-Feedback (Klasse 3): {befund.Titel} – {befund.Erklaerung}");
                Hervorheben(befund, farbeKlasse3, dauerKlasse3, teilHervorheben: false);
            }
        }

        /// <summary>Meldet, dass ein Teil wieder ausgebaut wurde. Seine offenen Konsequenzen entfallen.</summary>
        public void MeldeAusbau(GameObject teilObjekt)
        {
            Bauzustand.Entfernen(teilObjekt);
            offeneKonsequenzen.RemoveAll(b => b.versuch.teilObjekt == teilObjekt || b.versuch.zielObjekt == teilObjekt);
        }

        /// <summary>Setzt alles zurück (neuer Aufbau).</summary>
        public void Zuruecksetzen()
        {
            Bauzustand.Leeren();
            offeneKonsequenzen.Clear();
            HervorhebungenEntfernen();
            KonsequenzHervorhebungenEntfernen();
            if (ui != null) ui.AllesAusblenden();
        }

        // ------------------------------------------------------------ Prüfpunkte

        /// <summary>Löst den nächstgelegenen Prüfpunkt dieser Art aus (oder zeigt die Konsequenzen ohne Prüfpunkt-Objekt).</summary>
        public void LoesePruefpunktAus(string art)
        {
            var punkt = FindObjectsByType<Pruefpunkt>(FindObjectsSortMode.None).FirstOrDefault(p => p.Art == art);
            if (punkt != null)
                LoesePruefpunktAus(punkt);
            else
                ZeigeKonsequenzen(art, art, null);
        }

        public void LoesePruefpunktAus(Pruefpunkt punkt)
        {
            ZeigeKonsequenzen(punkt.Art, punkt.AnzeigeName, punkt);
        }

        private void ZeigeKonsequenzen(string art, string anzeigeName, Pruefpunkt punkt)
        {
            KonsequenzHervorhebungenEntfernen();
            var alle = FindObjectsByType<Pruefpunkt>(FindObjectsSortMode.None).Where(p => p.Art == art).ToList();

            // Jede Konsequenz zeigt sich am Prüfpunkt, der dem betroffenen Teil am nächsten liegt.
            var hier = offeneKonsequenzen
                .Where(b => b.eintrag.pruefpunkt == art)
                .Where(b => punkt == null || alle.Count <= 1 || NaechsterPruefpunkt(b, alle) == punkt)
                .ToList();

            if (hier.Count == 0)
            {
                if (ui != null)
                    ui.ZeigeKonsequenzen(anzeigeName, hier);
                Debug.Log($"Prüfpunkt '{anzeigeName}': keine Probleme.");
                return;
            }

            foreach (var b in hier)
            {
                var teil = b.versuch.teilObjekt;
                if (teil != null)
                    konsequenzHervorhebungen.Add(FehlerHervorhebung.Erzeugen(new[] { teil.transform }, farbeKlasse1, hervorhebungMaterial, 0f));
            }
            if (punkt != null)
                konsequenzHervorhebungen.Add(FehlerHervorhebung.Markierung(punkt.transform, farbeKlasse1, hervorhebungMaterial, 0f, markierungGroesse * 2f));

            if (ui != null)
                ui.ZeigeKonsequenzen(anzeigeName, hier, KonsequenzHervorhebungenEntfernen);
            else
                foreach (var b in hier) Debug.LogWarning($"Prüfpunkt '{anzeigeName}': {b.Titel} – {b.Konsequenz}");
        }

        private static Pruefpunkt NaechsterPruefpunkt(Befund b, List<Pruefpunkt> punkte)
        {
            var teil = b.versuch.teilObjekt != null ? b.versuch.teilObjekt : b.versuch.zielObjekt;
            if (teil == null) return punkte[0];
            Vector3 pos = teil.transform.position;
            return punkte.OrderBy(p => (p.transform.position - pos).sqrMagnitude).First();
        }

        // ------------------------------------------------------------ Hervorhebung

        /// <summary>Hebt die Ursache hervor, zeigt die Erklärung und lässt das Teil zurückprallen.
        /// <paramref name="abgelehnt"/> wird erst nach dem Zurückprallen aufgerufen, damit das
        /// Bausystem das Teil danach wieder frei bewegen kann.</summary>
        private void ZeigeKlasse1(Befund befund, Action abgelehnt)
        {
            Hervorheben(befund, farbeKlasse1, dauerKlasse1);

            if (ui != null) ui.ZeigeKlasse1(befund);
            else Debug.LogWarning($"Fehler-Feedback (Klasse 1): {befund.Titel} – {befund.Erklaerung}");

            var teil = befund.versuch.teilObjekt;
            if (teil == null)
            {
                abgelehnt?.Invoke();
                return;
            }
            var snap = FehlerHervorhebung.FindeKind(befund.versuch.zielObjekt, befund.versuch.zielSnap);
            Vector3 richtung = snap != null ? snap.position - teil.transform.position : Vector3.down;
            StartCoroutine(WiderstandUndDann(teil.transform, richtung, abgelehnt));
        }

        private System.Collections.IEnumerator WiderstandUndDann(Transform teil, Vector3 richtung, Action danach)
        {
            yield return FehlerHervorhebung.Widerstand(teil, richtung);
            danach?.Invoke();
        }

        private void Hervorheben(Befund befund, Color farbe, float dauer, bool teilHervorheben = true)
        {
            var v = befund.versuch;
            var teilObjekt = befund.ursacheObjekt != null ? befund.ursacheObjekt : v.teilObjekt;
            var ziele = new List<Transform>();
            if (teilHervorheben)
                ziele.AddRange(FehlerHervorhebung.FindeKnoten(teilObjekt, befund.knotenAmTeil));
            ziele.AddRange(FehlerHervorhebung.FindeKnoten(v.zielObjekt, befund.knotenAmZiel));

            // Nichts Genaueres gefunden: das ganze Teil hervorheben.
            if (ziele.Count == 0 && teilHervorheben && teilObjekt != null)
                ziele.Add(teilObjekt.transform);

            if (ziele.Count > 0)
                aktiveHervorhebungen.Add(FehlerHervorhebung.Erzeugen(ziele, farbe, hervorhebungMaterial, dauer));

            var snap = FehlerHervorhebung.FindeKind(v.zielObjekt, v.zielSnap);
            if (snap != null)
                aktiveHervorhebungen.Add(FehlerHervorhebung.Markierung(snap, farbe, hervorhebungMaterial, dauer, markierungGroesse));
        }

        private void HervorhebungenEntfernen()
        {
            foreach (var h in aktiveHervorhebungen)
                if (h != null) Destroy(h.gameObject);
            aktiveHervorhebungen.Clear();
        }

        private void KonsequenzHervorhebungenEntfernen()
        {
            foreach (var h in konsequenzHervorhebungen)
                if (h != null) Destroy(h.gameObject);
            konsequenzHervorhebungen.Clear();
        }
    }
}
