using System;
using System.Collections.Generic;
using System.Linq;
using PCBuilder.Fehler;
using PCBuilder.Teile;
using UnityEngine;

namespace PCBuilder.Werkstatt
{
    /// <summary>
    /// Legt ausgewählte Bauteile auf freie Stellen der Werkbank und stellt sie so für den Einbau
    /// bereit. Das Bausystem erfährt über <see cref="TeilBereitgestellt"/> von neuen Teilen.
    /// Startet vor dem Auswahlmenü, das beim Aufbau schon die Teile auf dem Tisch abfragt.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class ArbeitsTisch : MonoBehaviour
    {
        [Serializable]
        public struct Flaeche
        {
            [Tooltip("Mitte der Fläche in Weltkoordinaten, Y = Oberkante.")]
            public Vector3 mitte;
            [Tooltip("Breite (X) und Tiefe (Z) in Metern.")]
            public Vector2 groesse;

            public Rect Rechteck => new Rect(mitte.x - groesse.x * 0.5f, mitte.z - groesse.y * 0.5f, groesse.x, groesse.y);
        }

        [SerializeField] private TeileModelle modelle;
        [Tooltip("Flächen für Bauteile. Die erste Fläche mit freiem Platz wird verwendet.")]
        [SerializeField] private Flaeche[] flaechen = Array.Empty<Flaeche>();
        [Tooltip("Mindestabstand zwischen zwei Teilen in Metern.")]
        [SerializeField] private float abstand = 0.012f;

        private const float Raster = 0.01f;
        private const float GrossAb = 0.2f;             // Kantenlänge, ab der ein Teil als groß gilt
        private const float HindernisHoehe = 0.5f;      // So weit über der Fläche zählen Objekte als Hindernis
        private const float HindernisToleranz = 0.003f; // Matte und Tischplatte selbst sind kein Hindernis

        // Namensendungen der Slotblenden in den Kartenmodellen
        private const string BlendeVoll = "_Bracket_FullHeight";
        private const string BlendeLowProfile = "_Bracket_LowProfile";

        private readonly List<BauTeil> teile = new List<BauTeil>();
        private int naechsterSatz = 1;
        // Das Gehäuse, das beim Start in der Szene steht, hat Slots in voller Höhe.
        private bool lowProfileSlots;

        /// <summary>Ein Teil liegt neu auf dem Tisch und kann eingebaut werden.</summary>
        public event Action<BauTeil> TeilBereitgestellt;

        /// <summary>Alle Bauteile, die auf dem Tisch liegen und noch nicht eingebaut sind.</summary>
        public IEnumerable<BauTeil> TeileAufTisch => teile.Where(t => t != null && !t.Eingebaut);

        private void Awake()
        {
            // Bauteile, die schon in der Szene liegen (z. B. das Gehäuse).
            teile.AddRange(FindObjectsByType<BauTeil>(FindObjectsSortMode.None));
        }

        /// <summary>Wie oft das Teil auf dem Tisch liegt. Ein RAM-Kit zählt als ein Teil.</summary>
        public int Anzahl(string teilId) =>
            TeileAufTisch.Where(t => t.TeilId == teilId).Select(t => t.Satz).Distinct().Count();

        public bool KannEntfernen(string teilId) => LetzterEntfernbarer(teilId) != null;

        /// <summary>
        /// Legt das Teil auf den Tisch. Bei einem RAM-Kit werden alle Riegel hingelegt.
        /// </summary>
        /// <returns>False, wenn das nicht möglich ist. <paramref name="meldung"/> nennt dann den Grund.</returns>
        public bool LegeAufTisch(Teil teil, out string meldung)
        {
            var eintrag = modelle != null ? modelle.Finde(teil.modelFile) : null;
            if (eintrag == null || eintrag.modell == null)
            {
                Debug.LogError($"Arbeitstisch: kein Modell für '{teil.modelFile}'. " +
                               "\"PC Builder > Teile-Auswahl einrichten\" erneut ausführen.");
                meldung = $"Für {teil.AnzeigeName} gibt es noch kein Modell.";
                return false;
            }

            // Gebaut wird immer in genau einem Gehäuse: ein anderes ersetzt das bisherige.
            var gehaeuse = teil.category == "case" ? teile.Find(t => t != null && t.Kategorie == teil.category) : null;
            if (gehaeuse != null)
                return WechsleGehaeuse(gehaeuse, teil, eintrag, out meldung);

            var neu = new List<BauTeil>();
            for (int i = 0; i < teil.Stueckzahl; i++)
            {
                var bauTeil = Erzeuge(teil, eintrag);
                if (bauTeil == null)
                {
                    // Ein halbes Kit nützt nichts: alles wieder wegnehmen.
                    foreach (var t in neu) Vernichte(t);
                    meldung = "Auf dem Tisch ist kein Platz mehr. Nimm zuerst ein Teil weg.";
                    return false;
                }
                neu.Add(bauTeil);
                teile.Add(bauTeil);
            }

            naechsterSatz++;
            foreach (var t in neu) TeilBereitgestellt?.Invoke(t);
            meldung = $"{teil.AnzeigeName} liegt auf dem Tisch.";
            return true;
        }

        /// <summary>
        /// Stellt das neue Gehäuse an die Stelle des alten. Teile, die dabei im Weg liegen, rücken auf
        /// einen freien Platz.
        /// </summary>
        private bool WechsleGehaeuse(BauTeil alt, Teil teil, TeileModelle.Eintrag eintrag, out string meldung)
        {
            if (alt.TeilId == teil.id)
            {
                meldung = $"{teil.AnzeigeName} steht schon auf dem Tisch.";
                return false;
            }
            if (IstBestueckt(alt))
            {
                meldung = "Im Gehäuse sind schon Teile eingebaut. Baue sie zuerst aus.";
                return false;
            }

            Bounds platzAlt = Grenzen(alt.gameObject);
            var go = Instantiate(eintrag.modell, alt.transform.parent);
            go.name = alt.name;
            go.transform.SetPositionAndRotation(Vector3.zero, alt.transform.rotation);
            Bounds grenzen = Grenzen(go);
            go.transform.position = new Vector3(platzAlt.center.x - grenzen.center.x, platzAlt.min.y - grenzen.min.y,
                                                platzAlt.center.z - grenzen.center.z);
            alt.gameObject.SetActive(false);

            if (!RaeumePlatz(go))
            {
                go.SetActive(false);
                Destroy(go);
                alt.gameObject.SetActive(true);
                meldung = "Für dieses Gehäuse ist zu wenig Platz. Nimm zuerst ein Teil weg.";
                return false;
            }

            var neu = go.AddComponent<BauTeil>();
            neu.Einrichten(teil.id, teil.category, naechsterSatz++, istFest: true);
            if (FehlerFeedback.Instance != null)
            {
                FehlerFeedback.Instance.MeldeAusbau(alt.gameObject);
                FehlerFeedback.Instance.Bauzustand.Setze(Zustand.AbstandshalterMontiert, false);
            }
            Vernichte(alt);
            teile.Add(neu);
            lowProfileSlots = teil.LowProfileSlots;
            foreach (var t in teile) WaehleSlotblende(t.gameObject);
            TeilBereitgestellt?.Invoke(neu);
            meldung = $"{teil.AnzeigeName} steht jetzt auf dem Tisch.";
            return true;
        }

        private static bool IstBestueckt(BauTeil gehaeuse) =>
            gehaeuse.GetComponentsInChildren<BauTeil>().Any(t => t != gehaeuse && t.Eingebaut)
            || (FehlerFeedback.Instance != null && FehlerFeedback.Instance.Bauzustand.An(gehaeuse.TeilId).Any());

        /// <summary>Legt alle Teile um, die das Gehäuse berühren würden. Ohne genug Platz bleibt alles, wie es war.</summary>
        private bool RaeumePlatz(GameObject gehaeuse)
        {
            Rect grundriss = Grundriss(Grenzen(gehaeuse));
            var imWeg = TeileAufTisch.Where(t => t.gameObject.activeInHierarchy && t.Kategorie != "case"
                                                 && Grundriss(Grenzen(t.gameObject), 0f).Overlaps(grundriss)).ToList();
            var vorher = imWeg.Select(t => t.transform.position).ToList();
            for (int i = 0; i < imWeg.Count; i++)
            {
                Bounds b = Grenzen(imWeg[i].gameObject);
                if (!FindePlatz(imWeg[i].gameObject, b, out Vector3 platz))
                {
                    for (int k = 0; k < i; k++) imWeg[k].transform.position = vorher[k];
                    return false;
                }
                imWeg[i].transform.position += platz - new Vector3(b.center.x, b.min.y, b.center.z);
            }
            return true;
        }

        /// <summary>Nimmt das zuletzt bereitgestellte, nicht eingebaute Exemplar wieder vom Tisch.</summary>
        public bool NimmVomTisch(string teilId)
        {
            var letztes = LetzterEntfernbarer(teilId);
            if (letztes == null) return false;
            foreach (var t in TeileAufTisch.Where(t => t.TeilId == teilId && t.Satz == letztes.Satz && !t.Fest).ToList())
                Vernichte(t);
            return true;
        }

        private BauTeil LetzterEntfernbarer(string teilId) =>
            TeileAufTisch.Where(t => t.TeilId == teilId && !t.Fest).OrderByDescending(t => t.Satz).FirstOrDefault();

        private void Vernichte(BauTeil teil)
        {
            teile.Remove(teil);
            // Destroy wirkt erst am Ende des Frames, der Platz soll aber sofort frei sein.
            teil.gameObject.SetActive(false);
            Destroy(teil.gameObject);
        }

        // ------------------------------------------------------------ Platzieren

        private BauTeil Erzeuge(Teil teil, TeileModelle.Eintrag eintrag)
        {
            var go = Instantiate(eintrag.modell, transform);
            go.name = eintrag.modell.name;
            WaehleSlotblende(go);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Bounds lokal = Grenzen(go);

            // Passt das Teil so nicht, wird es zusätzlich um 90 Grad gedreht versucht.
            foreach (float drehung in new[] { 0f, 90f })
            {
                go.transform.SetPositionAndRotation(Vector3.zero,
                    Quaternion.Euler(0f, drehung, 0f) * Quaternion.Euler(eintrag.ausrichtung));
                Bounds grenzen = Grenzen(go);
                if (!FindePlatz(go, grenzen, out Vector3 platz)) continue;

                go.transform.position = platz - new Vector3(grenzen.center.x, grenzen.min.y, grenzen.center.z);
                var box = go.AddComponent<BoxCollider>(); // damit das Teil angeklickt werden kann
                box.center = lokal.center;
                box.size = lokal.size;
                var bauTeil = go.AddComponent<BauTeil>();
                bauTeil.Einrichten(teil.id, teil.category, naechsterSatz);
                return bauTeil;
            }

            go.SetActive(false);
            Destroy(go);
            return null;
        }

        /// <summary>
        /// Low-Profile-Karten bringen beide Slotblenden im Modell mit. Gezeigt wird nur die, die zum
        /// Gehäuse passt. Die andere bleibt als abgeschalteter Renderer erhalten, damit der Platz für
        /// die lange Blende auf dem Tisch frei bleibt und die Karte beim Gehäusewechsel nirgends anstößt.
        /// </summary>
        private void WaehleSlotblende(GameObject karte)
        {
            var blenden = karte.GetComponentsInChildren<Renderer>();
            var voll = blenden.FirstOrDefault(r => r.name.EndsWith(BlendeVoll));
            var kurz = blenden.FirstOrDefault(r => r.name.EndsWith(BlendeLowProfile));
            if (voll == null || kurz == null) return;
            voll.enabled = !lowProfileSlots;
            kurz.enabled = lowProfileSlots;
        }

        /// <summary>
        /// Sucht eine freie Stelle. Große Teile kommen nach hinten und kleine nach vorne, damit
        /// kleine Teile nicht die wenigen Plätze für Mainboard und Grafikkarte verstellen. In jeder
        /// Reihe wird von der Mitte nach außen gesucht, damit die Teile nahe am Gehäuse liegen.
        /// </summary>
        private bool FindePlatz(GameObject teil, Bounds grenzen, out Vector3 platz)
        {
            Vector2 groesse = new Vector2(grenzen.size.x, grenzen.size.z);
            bool gross = Mathf.Max(groesse.x, groesse.y) >= GrossAb;

            foreach (var flaeche in flaechen)
            {
                Rect rechteck = flaeche.Rechteck;
                var hindernisse = Hindernisse(flaeche, teil);
                int spaltenJeSeite = Mathf.FloorToInt((rechteck.width - groesse.x) * 0.5f / Raster);
                if (rechteck.width < groesse.x) continue;
                int zeilen = Mathf.FloorToInt((rechteck.height - groesse.y) / Raster);

                for (int z = 0; z <= zeilen; z++)
                {
                    float vorne = gross ? rechteck.yMax - groesse.y - z * Raster : rechteck.yMin + z * Raster;
                    for (int i = 0; i <= spaltenJeSeite * 2; i++)
                    {
                        // 0, -1, +1, -2, +2 ... Rasterschritte von der Mitte
                        int schritt = i % 2 == 0 ? i / 2 : -(i + 1) / 2;
                        float links = rechteck.center.x - groesse.x * 0.5f + schritt * Raster;
                        var stelle = new Rect(links, vorne, groesse.x, groesse.y);
                        if (hindernisse.Any(h => h.Overlaps(stelle))) continue;

                        platz = new Vector3(stelle.center.x, flaeche.mitte.y, stelle.center.y);
                        return true;
                    }
                }
            }

            platz = default;
            return false;
        }

        /// <summary>Grundrisse aller sichtbaren Objekte auf der Fläche, um den Mindestabstand vergrößert.</summary>
        private List<Rect> Hindernisse(Flaeche flaeche, GameObject ignorieren)
        {
            float unten = flaeche.mitte.y + HindernisToleranz;
            float oben = flaeche.mitte.y + HindernisHoehe;
            var ergebnis = new List<Rect>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                Bounds b = r.bounds;
                if (b.max.y < unten || b.min.y > oben || r.transform.IsChildOf(ignorieren.transform)) continue;
                var grundriss = Grundriss(b);
                if (grundriss.Overlaps(flaeche.Rechteck)) ergebnis.Add(grundriss);
            }
            return ergebnis;
        }

        private Rect Grundriss(Bounds b) => Grundriss(b, abstand);

        private static Rect Grundriss(Bounds b, float rand) =>
            new Rect(b.min.x - rand, b.min.z - rand, b.size.x + 2f * rand, b.size.z + 2f * rand);

        private static Bounds Grenzen(GameObject go)
        {
            var renderer = go.GetComponentsInChildren<Renderer>();
            if (renderer.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = renderer[0].bounds;
            foreach (var r in renderer) b.Encapsulate(r.bounds);
            return b;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            foreach (var f in flaechen)
                Gizmos.DrawWireCube(f.mitte, new Vector3(f.groesse.x, 0.001f, f.groesse.y));
        }
    }
}
