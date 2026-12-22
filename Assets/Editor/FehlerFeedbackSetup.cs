using PCBuilder.Fehler;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PCBuilder.EditorTools
{
    /// <summary>
    /// Richtet das Fehler-Feedback in der Werkstatt-Szene ein: Objekt "Fehler-Feedback" mit UI und
    /// Katalogen sowie die Prüfpunkte (Einschalt-, Temperatur- und Lasttest) neben dem Gehäuse.
    /// Aufruf über das Menü "PC Builder > Fehler-Feedback einrichten". Ersetzt nur diese Objekte.
    /// </summary>
    public static class FehlerFeedbackSetup
    {
        private const string ScenePath = "Assets/Scenes/Werkstatt.unity";
        private const string PartsPath = "Assets/Models/JSON/parts.json";
        private const string KatalogPath = "Assets/Models/JSON/fehlerkatalog.json";
        private const string UssPath = "Assets/UI/FehlerFeedback/FehlerFeedback.uss";
        private const string PanelSettingsPath = "Assets/UI/FehlerFeedback/FehlerFeedbackPanelSettings.asset";
        private const string ThemePanelSettingsPath = "Assets/UI/StartMenu/StartMenuPanelSettings.asset";
        private const string MaterialFolder = "Assets/Materials/Fehler";
        private const string ShaderName = "PCBuilder/FehlerHervorhebung";

        private const string FeedbackRoot = "Fehler-Feedback";
        private const string PruefpunkteRoot = "Pruefpunkte";

        [MenuItem("PC Builder/Fehler-Feedback einrichten")]
        public static void Einrichten()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (GameObject go in scene.GetRootGameObjects())
                if (go.name == FeedbackRoot || go.name == PruefpunkteRoot)
                    Object.DestroyImmediate(go);

            BaueFeedback();
            BauePruefpunkte();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Fehler-Feedback in der Werkstatt-Szene eingerichtet.");
        }

        private static void BaueFeedback()
        {
            var go = new GameObject(FeedbackRoot);
            var doc = go.AddComponent<UIDocument>();
            doc.panelSettings = PanelSettings();
            doc.sortingOrder = 100;

            var ui = go.AddComponent<FehlerFeedbackUI>();
            var uiSo = new SerializedObject(ui);
            uiSo.FindProperty("styleSheet").objectReferenceValue = AssetDatabase.LoadAssetAtPath<StyleSheet>(UssPath);
            uiSo.ApplyModifiedPropertiesWithoutUndo();

            var feedback = go.AddComponent<FehlerFeedback>();
            var so = new SerializedObject(feedback);
            so.FindProperty("teileKatalog").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(PartsPath);
            so.FindProperty("fehlerkatalog").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(KatalogPath);
            so.FindProperty("ui").objectReferenceValue = ui;
            so.FindProperty("hervorhebungMaterial").objectReferenceValue = HervorhebungMaterial();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BauePruefpunkte()
        {
            var root = new GameObject(PruefpunkteRoot).transform;

            // Neben dem Gehäuse auf der Arbeitsmatte, Reihe entlang der Tiefe (Z).
            Bounds b = GehaeuseBounds();
            float x = b.max.x + 0.07f;
            float y = b.min.y;
            var material = PruefpunktMaterial();

            Pruefpunkt(root, "einschalttest", "Einschalttest", new Vector3(x, y, b.center.z - 0.08f), material);
            Pruefpunkt(root, "temperaturtest", "Temperaturtest", new Vector3(x, y, b.center.z), material);
            Pruefpunkt(root, "lasttest", "Lasttest", new Vector3(x, y, b.center.z + 0.08f), material);
        }

        private static void Pruefpunkt(Transform parent, string art, string name, Vector3 position, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "Pruefpunkt_" + name;
            go.transform.SetParent(parent, false);
            go.transform.position = position + Vector3.up * 0.008f;
            go.transform.localScale = new Vector3(0.04f, 0.008f, 0.04f);
            go.GetComponent<Renderer>().sharedMaterial = material;
            go.AddComponent<Pruefpunkt>().Einrichten(art, name);
        }

        private static Bounds GehaeuseBounds()
        {
            var pcCase = GameObject.Find("PC_Gehaeuse");
            if (pcCase == null)
                return new Bounds(new Vector3(0f, 0.904f, 0f), new Vector3(0.5f, 0f, 0.25f));
            var renderers = pcCase.GetComponentsInChildren<Renderer>();
            var bounds = new Bounds(pcCase.transform.position, Vector3.zero);
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        private static PanelSettings PanelSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (settings != null) return settings;

            var vorlage = AssetDatabase.LoadAssetAtPath<PanelSettings>(ThemePanelSettingsPath);
            settings = vorlage != null ? Object.Instantiate(vorlage) : ScriptableObject.CreateInstance<PanelSettings>();
            settings.name = "FehlerFeedbackPanelSettings";
            settings.sortingOrder = 100;
            settings.clearColor = false;
            settings.clearDepthStencil = false;
            AssetDatabase.CreateAsset(settings, PanelSettingsPath);
            return settings;
        }

        private static Material HervorhebungMaterial()
        {
            string path = $"{MaterialFolder}/FehlerHervorhebung.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            OrdnerAnlegen();
            mat = new Material(Shader.Find(ShaderName)) { name = "FehlerHervorhebung" };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material PruefpunktMaterial()
        {
            string path = $"{MaterialFolder}/Pruefpunkt.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            OrdnerAnlegen();
            mat = new Material(Shader.Find("Standard")) { name = "Pruefpunkt", color = new Color(0.85f, 0.75f, 0.2f) };
            mat.SetFloat("_Glossiness", 0.5f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void OrdnerAnlegen()
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/Materials", "Fehler");
        }
    }
}
