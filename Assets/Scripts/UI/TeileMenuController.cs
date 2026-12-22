using PCBuilder.Teile;
using PCBuilder.Werkstatt;
using UnityEngine;
using UnityEngine.UIElements;

namespace PCBuilder.UI
{
    /// <summary>
    /// Auswahlmenü für Bauteile: links die Kategorien, oben das Suchfeld, darunter die Teile.
    /// Ein Klick auf ein Teil legt es auf den Arbeitstisch. Die Taste T öffnet und schließt das Menü.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class TeileMenuController : MonoBehaviour
    {
        [Tooltip("Assets/Models/JSON/parts.json")]
        [SerializeField] private TextAsset teileKatalog;
        [SerializeField] private ArbeitsTisch arbeitsTisch;
        [SerializeField] private WorkbenchCamera kamera;
        [SerializeField] private KeyCode umschaltTaste = KeyCode.T;
        [SerializeField] private bool beimStartOffen = true;

        private TeileKatalog katalog;
        private string kategorie; // null = alle Kategorien
        private bool suchfeldAktiv;

        private VisualElement menu, kategorienLeiste;
        private ScrollView liste;
        private TextField suchfeld;
        private Label titel, meldung;
        private Button oeffnenKnopf, leerenKnopf;

        public bool Offen => menu != null && menu.style.display == DisplayStyle.Flex;

        private void Awake()
        {
            katalog = TeileKatalog.Laden(teileKatalog);
        }

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            // Klicks neben dem Menü gehören der Szene.
            root.pickingMode = PickingMode.Ignore;

            menu = root.Q<VisualElement>("teile-menu");
            kategorienLeiste = root.Q<ScrollView>("teile-kategorien");
            liste = root.Q<ScrollView>("teile-liste");
            suchfeld = root.Q<TextField>("teile-suche");
            titel = root.Q<Label>("teile-titel");
            meldung = root.Q<Label>("teile-meldung");
            oeffnenKnopf = root.Q<Button>("teile-oeffnen");
            leerenKnopf = root.Q<Button>("teile-suche-leeren");

            oeffnenKnopf.clicked += () => ZeigeMenu(true);
            root.Q<Button>("teile-schliessen").clicked += () => ZeigeMenu(false);
            leerenKnopf.clicked += () => suchfeld.value = "";
            suchfeld.RegisterValueChangedCallback(_ => AktualisiereListe(nachOben: true));
            suchfeld.RegisterCallback<FocusInEvent>(_ => suchfeldAktiv = true);
            suchfeld.RegisterCallback<FocusOutEvent>(_ => suchfeldAktiv = false);
            menu.RegisterCallback<GeometryChangedEvent>(_ => PasseKameraAn());

            BaueKategorien();
            WaehleKategorie(null);
            ZeigeMenu(beimStartOffen);
        }

        private void OnDisable()
        {
            suchfeldAktiv = false;
            if (kamera == null) return;
            kamera.KeyboardBlocked = false;
            kamera.MouseBlocked = false;
            kamera.GetComponent<Camera>().rect = new Rect(0f, 0f, 1f, 1f);
        }

        private void Update()
        {
            // Im Suchfeld ist T ein Buchstabe, im angehaltenen Spiel bleibt das Menü, wie es ist.
            if (!suchfeldAktiv && Time.timeScale > 0f && Input.GetKeyDown(umschaltTaste))
                ZeigeMenu(!Offen);

            if (kamera == null) return;
            kamera.KeyboardBlocked = suchfeldAktiv;
            kamera.MouseBlocked = Offen && MausUeberMenu();
        }

        public void ZeigeMenu(bool offen)
        {
            menu.style.display = offen ? DisplayStyle.Flex : DisplayStyle.None;
            oeffnenKnopf.style.display = offen ? DisplayStyle.None : DisplayStyle.Flex;
            if (offen) AktualisiereListe(nachOben: false);
            else suchfeld.Blur();
            PasseKameraAn();
        }

        // ------------------------------------------------------------ Kategorien

        private void BaueKategorien()
        {
            kategorienLeiste.Clear();
            KategorieKnopf(null, "Alle Teile");
            foreach (var k in TeileKatalog.Kategorien)
                KategorieKnopf(k.schluessel, k.anzeigeName);
        }

        private void KategorieKnopf(string schluessel, string name)
        {
            // Ohne Fokus, sonst lösen Leertaste und Pfeiltasten den zuletzt geklickten Knopf aus.
            var knopf = new Button(() => WaehleKategorie(schluessel)) { text = name, userData = schluessel, focusable = false };
            knopf.AddToClassList("teile-kategorie");
            kategorienLeiste.Add(knopf);
        }

        private void WaehleKategorie(string schluessel)
        {
            kategorie = schluessel;
            foreach (var knopf in kategorienLeiste.Query<Button>(className: "teile-kategorie").ToList())
            {
                bool aktiv = (string)knopf.userData == schluessel;
                knopf.EnableInClassList("teile-kategorie--aktiv", aktiv);
                if (aktiv) titel.text = knopf.text;
            }
            AktualisiereListe(nachOben: true);
        }

        // ------------------------------------------------------------ Teileliste

        private void AktualisiereListe(bool nachOben)
        {
            var treffer = katalog.Suche(kategorie, suchfeld.value);
            leerenKnopf.style.display = string.IsNullOrEmpty(suchfeld.value) ? DisplayStyle.None : DisplayStyle.Flex;

            liste.Clear();
            foreach (var teil in treffer)
                liste.Add(Karte(teil));
            if (treffer.Count == 0)
                ZeigeKeineTreffer();
            if (nachOben)
                liste.scrollOffset = Vector2.zero;
        }

        private void ZeigeKeineTreffer()
        {
            liste.Add(Text($"Kein Teil mit \"{suchfeld.value}\" gefunden.", "teile-leer"));

            int ueberall = kategorie == null ? 0 : katalog.Suche(null, suchfeld.value).Count;
            if (ueberall == 0) return;
            var knopf = new Button(() => WaehleKategorie(null)) { text = $"In allen Kategorien anzeigen ({ueberall})", focusable = false };
            knopf.AddToClassList("teile-knopf");
            liste.Add(knopf);
        }

        private VisualElement Karte(Teil teil)
        {
            var karte = new VisualElement { name = teil.id };
            karte.AddToClassList("teile-karte");
            karte.AddManipulator(new Clickable(() => LegeAufTisch(teil)));

            var text = new VisualElement { pickingMode = PickingMode.Ignore };
            text.AddToClassList("teile-karte-text");
            text.Add(Text(teil.AnzeigeName, "teile-karte-name"));
            text.Add(Text(teil.Kurzbeschreibung, "teile-karte-daten"));
            karte.Add(text);

            int anzahl = arbeitsTisch.Anzahl(teil.id);
            if (anzahl > 0)
            {
                karte.AddToClassList("teile-karte--auf-tisch");
                text.Add(Text(anzahl == 1 ? "Auf dem Tisch" : $"{anzahl}x auf dem Tisch", "teile-karte-anzahl"));
            }
            if (arbeitsTisch.KannEntfernen(teil.id))
            {
                var knopf = new Button(() => NimmVomTisch(teil)) { text = "Entfernen", focusable = false };
                knopf.AddToClassList("teile-knopf");
                karte.Add(knopf);
            }
            return karte;
        }

        private void LegeAufTisch(Teil teil)
        {
            bool erfolg = arbeitsTisch.LegeAufTisch(teil, out string text);
            ZeigeMeldung(text, !erfolg);
            AktualisiereListe(nachOben: false);
        }

        private void NimmVomTisch(Teil teil)
        {
            if (arbeitsTisch.NimmVomTisch(teil.id))
                ZeigeMeldung($"{teil.AnzeigeName} wurde vom Tisch genommen.", fehler: false);
            AktualisiereListe(nachOben: false);
        }

        private void ZeigeMeldung(string text, bool fehler)
        {
            meldung.text = text;
            meldung.EnableInClassList("teile-meldung--fehler", fehler);
        }

        private static Label Text(string text, string klasse)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(klasse);
            return label;
        }

        // ------------------------------------------------------------ Kamera

        /// <summary>Die Kamera zeichnet nur neben dem Menü, damit es nichts vom Tisch verdeckt.</summary>
        private void PasseKameraAn()
        {
            if (kamera == null) return;
            float gesamt = menu.panel != null ? menu.panel.visualTree.layout.width : 0f;
            float links = Offen && gesamt > 0f && menu.layout.width > 0f ? Mathf.Clamp(menu.layout.width / gesamt, 0f, 0.8f) : 0f;
            var cam = kamera.GetComponent<Camera>();
            // Mit HDR beachtet die Built-in-Pipeline den Bildausschnitt nicht immer und verzerrt das Bild.
            cam.allowHDR = false;
            cam.rect = new Rect(links, 0f, 1f - links, 1f);
        }

        private bool MausUeberMenu()
        {
            Vector2 maus = Input.mousePosition;
            maus.y = Screen.height - maus.y;
            return menu.panel != null && menu.worldBound.Contains(RuntimePanelUtils.ScreenToPanel(menu.panel, maus));
        }
    }
}
