using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace PCBuilder.Fehler
{
    /// <summary>
    /// Anzeige des Fehler-Feedbacks mit UI Toolkit. Baut die Elemente im Code auf, das Aussehen
    /// steht in Assets/UI/FehlerFeedback/FehlerFeedback.uss.
    ///   Klasse 1: Karte oben in der Mitte, verschwindet nach einiger Zeit oder per Klick.
    ///   Klasse 2: Dialog mit "Abbrechen" und "Trotzdem fortfahren".
    ///   Klasse 3: Hinweis unten rechts, blendet sich selbst aus, unterbricht nichts.
    ///   Prüfpunkt: Konsequenzen ignorierter Warnungen links oben.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class FehlerFeedbackUI : MonoBehaviour
    {
        [SerializeField] private StyleSheet styleSheet;
        [Tooltip("Sekunden, die eine Klasse-1-Meldung sichtbar bleibt.")]
        [SerializeField] private float klasse1Dauer = 10f;
        [Tooltip("Sekunden, die ein Klasse-3-Hinweis sichtbar bleibt.")]
        [SerializeField] private float klasse3Dauer = 9f;
        [SerializeField] private int maxHinweise = 3;

        private VisualElement oben, dialogEbene, hinweise, links;
        private IVisualElementScheduledItem obenAusblenden;
        private Action dialogAbbrechen;

        /// <summary>True, solange ein Warndialog (Klasse 2) offen ist.</summary>
        public bool DialogOffen => dialogEbene != null && dialogEbene.childCount > 0;

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            if (styleSheet != null && !root.styleSheets.Contains(styleSheet))
                root.styleSheets.Add(styleSheet);

            var ebene = new VisualElement { name = "fehler-feedback", pickingMode = PickingMode.Ignore };
            ebene.AddToClassList("fehler-root");
            root.Add(ebene);

            links = Ebene("fehler-links");
            hinweise = Ebene("fehler-hinweise");
            oben = Ebene("fehler-oben");
            dialogEbene = new VisualElement { name = "fehler-dialog", pickingMode = PickingMode.Ignore };
            dialogEbene.AddToClassList("fehler-root");
            ebene.Add(links);
            ebene.Add(hinweise);
            ebene.Add(oben);
            ebene.Add(dialogEbene);

            VisualElement Ebene(string klasse)
            {
                var e = new VisualElement { name = klasse, pickingMode = PickingMode.Ignore };
                e.AddToClassList(klasse);
                return e;
            }
        }

        // ------------------------------------------------------------ Klasse 1

        public void ZeigeKlasse1(Befund befund)
        {
            oben.Clear();
            obenAusblenden?.Pause();

            var karte = Karte(befund, "Passt nicht");
            var knoepfe = Knoepfe(karte);
            knoepfe.Add(Knopf("Verstanden", () => oben.Clear()));
            oben.Add(karte);

            obenAusblenden = oben.schedule.Execute(() => oben.Clear()).StartingIn((long)(klasse1Dauer * 1000));
        }

        // ------------------------------------------------------------ Klasse 2

        /// <summary>Zeigt die Warnung. Genau einer der beiden Callbacks wird aufgerufen.</summary>
        public void ZeigeKlasse2(Befund befund, Action fortfahren, Action abbrechen)
        {
            // Ein offener Dialog wird wie "Abbrechen" behandelt, damit kein Callback verloren geht.
            SchliesseDialog(abbrechen: true);

            var hintergrund = new VisualElement();
            hintergrund.AddToClassList("fehler-dialog-hintergrund");

            var karte = Karte(befund, "Warnung: montierbar, aber falsch");
            var knoepfe = Knoepfe(karte);
            dialogAbbrechen = abbrechen;
            knoepfe.Add(Knopf("Trotzdem fortfahren", () =>
            {
                dialogAbbrechen = null;
                dialogEbene.Clear();
                fortfahren?.Invoke();
            }, "fehler-knopf--warnung"));
            var abbrechenKnopf = Knopf("Abbrechen", () => SchliesseDialog(abbrechen: true));
            knoepfe.Add(abbrechenKnopf);

            hintergrund.Add(karte);
            dialogEbene.Add(hintergrund);
            abbrechenKnopf.Focus();
        }

        public void SchliesseDialog(bool abbrechen)
        {
            if (!DialogOffen) return;
            var callback = dialogAbbrechen;
            dialogAbbrechen = null;
            dialogEbene.Clear();
            if (abbrechen) callback?.Invoke();
        }

        // ------------------------------------------------------------ Klasse 3

        public void ZeigeKlasse3(Befund befund)
        {
            var karte = Karte(befund, "Hinweis");
            karte.RegisterCallback<ClickEvent>(_ => karte.RemoveFromHierarchy());
            hinweise.Add(karte);
            while (hinweise.childCount > maxHinweise)
                hinweise.RemoveAt(0);
            karte.schedule.Execute(() => karte.RemoveFromHierarchy()).StartingIn((long)(klasse3Dauer * 1000));
        }

        // ------------------------------------------------------------ Prüfpunkt

        public void ZeigeKonsequenzen(string pruefpunktName, IList<Befund> befunde, Action geschlossen = null)
        {
            links.Clear();
            if (befunde.Count == 0) return;

            var karte = new VisualElement();
            karte.AddToClassList("fehler-karte");
            karte.AddToClassList("fehler-karte--konsequenz");
            karte.Add(Text($"Prüfpunkt: {pruefpunktName}", "fehler-kopf"));
            karte.Add(Text(befunde.Count == 1 ? "Ein Problem ist aufgetreten" : $"{befunde.Count} Probleme sind aufgetreten", "fehler-titel"));
            foreach (var b in befunde)
            {
                karte.Add(Text($"{b.Titel}", "fehler-text"));
                karte.Add(Text(b.Konsequenz, "fehler-konsequenz"));
                if (!string.IsNullOrEmpty(b.Loesung))
                    karte.Add(Text("Lösung: " + b.Loesung, "fehler-loesung"));
            }
            Knoepfe(karte).Add(Knopf("Schließen", () =>
            {
                links.Clear();
                geschlossen?.Invoke();
            }));
            links.Add(karte);
        }

        public void AllesAusblenden()
        {
            SchliesseDialog(abbrechen: true);
            oben?.Clear();
            hinweise?.Clear();
            links?.Clear();
        }

        // ------------------------------------------------------------ Bausteine

        private static VisualElement Karte(Befund befund, string kopf)
        {
            var karte = new VisualElement();
            karte.AddToClassList("fehler-karte");
            karte.AddToClassList("fehler-karte--klasse" + (int)befund.Klasse);
            karte.Add(Text(kopf, "fehler-kopf"));
            karte.Add(Text(befund.Titel, "fehler-titel"));
            karte.Add(Text(befund.Erklaerung, "fehler-text"));
            if (!string.IsNullOrEmpty(befund.Loesung))
                karte.Add(Text(befund.Loesung, "fehler-loesung"));
            return karte;
        }

        private static VisualElement Knoepfe(VisualElement karte)
        {
            var zeile = new VisualElement();
            zeile.AddToClassList("fehler-knoepfe");
            karte.Add(zeile);
            return zeile;
        }

        private static Button Knopf(string text, Action klick, string zusatzKlasse = null)
        {
            var b = new Button(klick) { text = text };
            b.AddToClassList("fehler-knopf");
            if (zusatzKlasse != null) b.AddToClassList(zusatzKlasse);
            return b;
        }

        private static Label Text(string text, string klasse)
        {
            var l = new Label(text);
            l.AddToClassList(klasse);
            return l;
        }
    }
}
