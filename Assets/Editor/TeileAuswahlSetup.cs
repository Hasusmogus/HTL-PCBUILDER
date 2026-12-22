using System.Collections.Generic;
using System.Linq;
using PCBuilder.Teile;
using PCBuilder.UI;
using PCBuilder.Werkstatt;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PCBuilder.EditorTools
{
    /// <summary>
    /// Richtet die Teile-Auswahl in der Werkstatt-Szene ein: Modellzuordnung aus parts.json,
    /// Arbeitstisch und Auswahlmenü. Aufruf über "PC Builder > Teile-Auswahl einrichten", auch
    /// nachdem neue Modelle in parts.json dazugekommen sind oder die Werkstatt neu aufgebaut wurde.
    /// </summary>
    public static class TeileAuswahlSetup
    {
        private const string ScenePath = "Assets/Scenes/Werkstatt.unity";
        private const string PartsPath = "Assets/Models/JSON/parts.json";
        private const string ModelRoot = "Assets/Models/";
        private const string ModellePath = "Assets/Models/TeileModelle.asset";
        private const string UxmlPath = "Assets/UI/TeileMenu/TeileMenu.uxml";
        private const string PanelSettingsPath = "Assets/UI/StartMenu/StartMenuPanelSettings.asset";

        private const string RootName = "Teile-Auswahl";
        private const string CaseName = "PC_Gehaeuse";

        // Bei diesen Kategorien zeigt die negative Achse nach oben: Lüfterseite bzw. Kühlkörper sichtbar.
        private static readonly string[] Umgedreht = { "gpu", "nic", "psu" };

        [MenuItem("PC Builder/Teile-Auswahl einrichten")]
        public static void Einrichten()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var parts = AssetDatabase.LoadAssetAtPath<TextAsset>(PartsPath);
            var katalog = TeileKatalog.Laden(parts);
            var modelle = AktualisiereModelle(katalog);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.name == RootName)
                    Object.DestroyImmediate(go);

            KennzeichneGehaeuse(katalog);
            BaueAuswahl(parts, modelle);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"Teile-Auswahl eingerichtet: {katalog.Teile.Count} Teile, {modelle.eintraege.Count} Modelle.");
        }

        /// <summary>Ergänzt fehlende Modelle. Von Hand angepasste Ausrichtungen bleiben erhalten.</summary>
        private static TeileModelle AktualisiereModelle(TeileKatalog katalog)
        {
            var modelle = AssetDatabase.LoadAssetAtPath<TeileModelle>(ModellePath);
            if (modelle == null)
            {
                modelle = ScriptableObject.CreateInstance<TeileModelle>();
                AssetDatabase.CreateAsset(modelle, ModellePath);
            }

            var alt = modelle.eintraege;
            modelle.eintraege = new List<TeileModelle.Eintrag>();
            foreach (var teil in katalog.Teile.GroupBy(t => t.modelFile).Select(g => g.First()))
            {
                var modell = AssetDatabase.LoadAssetAtPath<GameObject>(ModelRoot + teil.modelFile);
                if (modell == null)
                {
                    Debug.LogWarning($"Teile-Auswahl: Modell nicht gefunden: {ModelRoot}{teil.modelFile} ({teil.id})");
                    continue;
                }
                var vorhanden = alt.Find(e => e.modelFile == teil.modelFile);
                modelle.eintraege.Add(new TeileModelle.Eintrag
                {
                    modelFile = teil.modelFile,
                    modell = modell,
                    ausrichtung = vorhanden != null ? vorhanden.ausrichtung : Ausrichtung(teil, modell)
                });
            }
            EditorUtility.SetDirty(modelle);
            return modelle;
        }

        /// <summary>Legt das Teil auf seine flachste Seite.</summary>
        private static Vector3 Ausrichtung(Teil teil, GameObject modell)
        {
            var instanz = Object.Instantiate(modell);
            Vector3 groesse = Bounds(instanz).size;
            Object.DestroyImmediate(instanz);

            // Bei 2,5"-SSDs sind auf der positiven Seite die Schraubenlöcher, das Etikett ist gegenüber.
            bool umgedreht = Umgedreht.Contains(teil.category) || teil.formFactor == "2.5in";
            // Mainboard und Gehäuse: Anschlüsse nach links, wie beim liegenden Gehäuse in der Szene.
            float drehung = teil.category == "motherboard" || teil.category == "case" ? 90f : 0f;

            if (groesse.x <= groesse.y && groesse.x <= groesse.z)
                return new Vector3(0f, drehung, umgedreht ? -90f : 90f);
            if (groesse.y <= groesse.z)
                return new Vector3(umgedreht ? 180f : 0f, drehung, 0f);
            return new Vector3(umgedreht ? 90f : -90f, drehung, 0f);
        }

        /// <summary>Das Gehäuse liegt schon in der Szene und wird als Bauteil aus dem Katalog gekennzeichnet.</summary>
        private static void KennzeichneGehaeuse(TeileKatalog katalog)
        {
            var gehaeuse = GameObject.Find(CaseName);
            var teil = katalog.Teile.FirstOrDefault(t => t.category == "case");
            if (gehaeuse == null || teil == null)
            {
                Debug.LogWarning($"Teile-Auswahl: '{CaseName}' fehlt in der Szene oder in parts.json.");
                return;
            }
            if (!gehaeuse.TryGetComponent(out BauTeil bauTeil))
                bauTeil = gehaeuse.AddComponent<BauTeil>();
            bauTeil.Einrichten(teil.id, teil.category, 0, istFest: true);
        }

        private static void BaueAuswahl(TextAsset parts, TeileModelle modelle)
        {
            var root = new GameObject(RootName);

            var tisch = new GameObject("Arbeitstisch").AddComponent<ArbeitsTisch>();
            tisch.transform.SetParent(root.transform, false);
            var so = new SerializedObject(tisch);
            so.FindProperty("modelle").objectReferenceValue = modelle;
            SetzeFlaechen(so.FindProperty("flaechen"));
            so.ApplyModifiedPropertiesWithoutUndo();

            var menu = new GameObject("Teile-Menue");
            menu.transform.SetParent(root.transform, false);
            var doc = menu.AddComponent<UIDocument>();
            doc.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath);
            doc.sortingOrder = -10; // unter Pausenmenü und Fehlermeldungen

            so = new SerializedObject(menu.AddComponent<TeileMenuController>());
            so.FindProperty("teileKatalog").objectReferenceValue = parts;
            so.FindProperty("arbeitsTisch").objectReferenceValue = tisch;
            so.FindProperty("kamera").objectReferenceValue = Object.FindFirstObjectByType<WorkbenchCamera>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetzeFlaechen(SerializedProperty flaechen)
        {
            // Zuerst die Arbeitsmatte (immer im Bild), dann die ganze Tischplatte, dann die linke Ablage.
            var matte = Bounds(GameObject.Find("Arbeitsmatte"));
            var platte = Bounds(GameObject.Find("Tischplatte"));
            var ablage = Bounds(GameObject.Find("Teileablage_Links").transform.Find("Boden").gameObject);

            flaechen.arraySize = 3;
            Setze(0, matte, matte.max.y, 0.01f);
            Setze(1, platte, matte.max.y, 0.01f);
            Setze(2, ablage, ablage.max.y, 0.01f);

            void Setze(int index, Bounds b, float hoehe, float rand)
            {
                var f = flaechen.GetArrayElementAtIndex(index);
                f.FindPropertyRelative("mitte").vector3Value = new Vector3(b.center.x, hoehe, b.center.z);
                f.FindPropertyRelative("groesse").vector2Value = new Vector2(b.size.x - 2f * rand, b.size.z - 2f * rand);
            }
        }

        private static Bounds Bounds(GameObject go)
        {
            var renderer = go.GetComponentsInChildren<Renderer>();
            var b = renderer[0].bounds;
            foreach (var r in renderer) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
