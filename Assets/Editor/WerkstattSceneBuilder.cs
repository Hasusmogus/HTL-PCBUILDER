using System.IO;
using PCBuilder.Werkstatt;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PCBuilder.EditorTools
{
    /// <summary>
    /// Baut die Werkstatt-Szene auf: Raum, Werkbank mit ESD-Arbeitsmatte, Beleuchtung,
    /// liegendes PC-Gehäuse und die Top-Down-Kamera.
    /// Aufruf über das Menü "PC Builder > Werkstatt-Szene aufbauen".
    /// Alle Maße in Metern. Der Fokuspunkt der Kamera ist die Mitte der Arbeitsmatte.
    /// </summary>
    public static class WerkstattSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Werkstatt.unity";
        private const string MaterialFolder = "Assets/Materials/Werkstatt";
        private const string CaseModelPath = "Assets/Models/Gltbs/PCCase_Mid.glb";

        // Objekte, die der Builder anlegt. Beim erneuten Aufbauen werden genau diese ersetzt.
        private static readonly string[] ManagedRoots =
        {
            "Werkstatt", "Beleuchtung", "Main Camera", "Directional Light", "PC_Gehaeuse"
        };

        // Werkbank
        private const float TableHeight = 0.9f;        // Oberkante Tischplatte
        private const float TableWidth = 1.8f;         // X
        private const float TableDepth = 0.9f;         // Z
        private const float TableTopThickness = 0.04f;
        private const float LegSize = 0.06f;

        // Arbeitsmatte (ESD-Matte, auf der das Gehäuse liegt)
        private const float MatWidth = 1.1f;
        private const float MatDepth = 0.75f;
        private const float MatThickness = 0.004f;

        // Raum
        private const float BackWallZ = 0.75f;

        [MenuItem("PC Builder/Werkstatt-Szene aufbauen")]
        public static void Build()
        {
            if (!EditorUtility.DisplayDialog(
                    "Werkstatt-Szene aufbauen",
                    "Raum, Werkbank, Licht, Kamera und PC-Gehäuse in der Szene 'Werkstatt' werden neu erzeugt. " +
                    "Änderungen an diesen Objekten gehen dabei verloren. Andere Objekte bleiben erhalten.",
                    "Aufbauen", "Abbrechen"))
                return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            RemoveManagedRoots(scene);

            var materials = new Materials();

            Transform root = new GameObject("Werkstatt").transform;
            BuildRoom(root, materials);
            Transform focus = BuildWorkbench(root, materials);
            BuildLighting();
            PlaceCase(focus.position);
            BuildCamera(focus);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.44f, 0.48f);
            RenderSettings.ambientEquatorColor = new Color(0.30f, 0.29f, 0.27f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.11f, 0.10f);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Werkstatt-Szene aufgebaut und gespeichert.");
        }

        private static void RemoveManagedRoots(Scene scene)
        {
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (System.Array.IndexOf(ManagedRoots, go.name) >= 0)
                    Object.DestroyImmediate(go);
            }
        }

        // ---------------------------------------------------------------- Raum

        private static void BuildRoom(Transform root, Materials m)
        {
            Transform room = Group("Raum", root);

            Box("Boden", room, new Vector3(0f, -0.05f, 0f), new Vector3(6f, 0.1f, 6f), m.Floor, keepCollider: true);
            Box("Wand_Hinten", room, new Vector3(0f, 1.5f, BackWallZ + 0.05f), new Vector3(6f, 3f, 0.1f), m.Wall);
            Box("Wand_Links", room, new Vector3(-2.2f, 1.5f, -1.4f), new Vector3(0.1f, 3f, 4.4f), m.Wall);

            // Lochwand hinter der Werkbank mit ein paar Werkzeugen
            Transform pegboard = Group("Lochwand", room);
            pegboard.localPosition = new Vector3(0f, TableHeight + 0.65f, BackWallZ - 0.01f);
            Box("Platte", pegboard, Vector3.zero, new Vector3(1.6f, 0.9f, 0.02f), m.Pegboard);
            Box("Werkzeug_Zange", pegboard, new Vector3(-0.5f, 0.05f, -0.02f), new Vector3(0.04f, 0.2f, 0.015f), m.ToolRed);
            Box("Werkzeug_Schraubendreher_1", pegboard, new Vector3(-0.3f, 0.0f, -0.02f), new Vector3(0.025f, 0.22f, 0.02f), m.ToolYellow);
            Box("Werkzeug_Schraubendreher_2", pegboard, new Vector3(-0.22f, 0.02f, -0.02f), new Vector3(0.025f, 0.18f, 0.02f), m.ToolRed);
            Box("Kabelrolle", pegboard, new Vector3(0.45f, 0.1f, -0.04f), new Vector3(0.25f, 0.25f, 0.06f), m.Rubber);

            // Wandregal über der Lochwand
            Transform shelf = Group("Wandregal", room);
            shelf.localPosition = new Vector3(0f, TableHeight + 1.2f, BackWallZ - 0.12f);
            Box("Brett", shelf, Vector3.zero, new Vector3(1.6f, 0.025f, 0.24f), m.Wood);
            Box("Karton_1", shelf, new Vector3(-0.55f, 0.13f, 0f), new Vector3(0.35f, 0.24f, 0.2f), m.Cardboard);
            Box("Karton_2", shelf, new Vector3(-0.15f, 0.09f, 0f), new Vector3(0.28f, 0.16f, 0.2f), m.Cardboard);
            Box("Box", shelf, new Vector3(0.5f, 0.07f, 0f), new Vector3(0.4f, 0.12f, 0.2f), m.Plastic);
        }

        // ---------------------------------------------------------------- Werkbank

        /// <returns>Den Fokuspunkt (Mitte der Arbeitsmatte, Oberkante).</returns>
        private static Transform BuildWorkbench(Transform root, Materials m)
        {
            Transform bench = Group("Werkbank", root);

            float topY = TableHeight - TableTopThickness * 0.5f;
            Box("Tischplatte", bench, new Vector3(0f, topY, 0f),
                new Vector3(TableWidth, TableTopThickness, TableDepth), m.Wood, keepCollider: true);

            // Gestell
            float legHeight = TableHeight - TableTopThickness;
            float lx = TableWidth * 0.5f - 0.08f;
            float lz = TableDepth * 0.5f - 0.08f;
            foreach (var (x, z, name) in new[] { (-lx, -lz, "VL"), (lx, -lz, "VR"), (-lx, lz, "HL"), (lx, lz, "HR") })
                Box("Bein_" + name, bench, new Vector3(x, legHeight * 0.5f, z), new Vector3(LegSize, legHeight, LegSize), m.Frame);

            Box("Zarge_Vorne", bench, new Vector3(0f, legHeight - 0.04f, -lz), new Vector3(lx * 2f, 0.08f, 0.03f), m.Frame);
            Box("Zarge_Hinten", bench, new Vector3(0f, legHeight - 0.04f, lz), new Vector3(lx * 2f, 0.08f, 0.03f), m.Frame);
            Box("Ablage", bench, new Vector3(0f, 0.18f, 0f), new Vector3(lx * 2f, 0.025f, lz * 2f), m.Wood);

            // ESD-Arbeitsmatte: hier wird gebaut
            Box("Arbeitsmatte", bench, new Vector3(0f, TableHeight + MatThickness * 0.5f, 0f),
                new Vector3(MatWidth, MatThickness, MatDepth), m.Mat, keepCollider: true);
            Box("Erdungsdruckknopf", bench, new Vector3(MatWidth * 0.5f - 0.04f, TableHeight + MatThickness + 0.003f, -MatDepth * 0.5f + 0.04f),
                new Vector3(0.015f, 0.006f, 0.015f), m.Metal);

            // Ablagen neben der Matte: hier liegen später die Bauteile
            Transform left = Group("Teileablage_Links", bench);
            left.localPosition = new Vector3(-(MatWidth * 0.5f + 0.17f), TableHeight, -0.05f);
            Tray(left, new Vector3(0.24f, 0.03f, 0.5f), m.Plastic, m.TrayInside);

            Transform right = Group("Teileablage_Rechts", bench);
            right.localPosition = new Vector3(MatWidth * 0.5f + 0.17f, TableHeight, 0.12f);
            Tray(right, new Vector3(0.22f, 0.025f, 0.16f), m.Plastic, m.TrayInside);
            Box("Schraube_1", right, new Vector3(-0.04f, 0.012f, 0.02f), new Vector3(0.008f, 0.006f, 0.008f), m.Metal);
            Box("Schraube_2", right, new Vector3(0.02f, 0.012f, -0.03f), new Vector3(0.008f, 0.006f, 0.008f), m.Metal);
            Box("Schraube_3", right, new Vector3(0.05f, 0.012f, 0.03f), new Vector3(0.008f, 0.006f, 0.008f), m.Metal);

            Transform screwdriver = Group("Schraubendreher", bench);
            screwdriver.localPosition = new Vector3(MatWidth * 0.5f + 0.17f, TableHeight, -0.18f);
            screwdriver.localRotation = Quaternion.Euler(0f, 20f, 0f);
            Cylinder("Griff", screwdriver, new Vector3(0f, 0.013f, -0.045f), new Vector3(0.026f, 0.05f, 0.026f), Quaternion.Euler(90f, 0f, 0f), m.ToolYellow);
            Cylinder("Klinge", screwdriver, new Vector3(0f, 0.013f, 0.06f), new Vector3(0.006f, 0.055f, 0.006f), Quaternion.Euler(90f, 0f, 0f), m.Metal);

            Transform focus = Group("Arbeitsflaeche", bench);
            focus.localPosition = new Vector3(0f, TableHeight + MatThickness, 0f);
            return focus;
        }

        private static void Tray(Transform parent, Vector3 size, Material rim, Material inside)
        {
            const float wall = 0.006f;
            Box("Boden", parent, new Vector3(0f, wall * 0.5f, 0f), new Vector3(size.x, wall, size.z), inside);
            Box("Rand_Vorne", parent, new Vector3(0f, size.y * 0.5f, -size.z * 0.5f), new Vector3(size.x, size.y, wall), rim);
            Box("Rand_Hinten", parent, new Vector3(0f, size.y * 0.5f, size.z * 0.5f), new Vector3(size.x, size.y, wall), rim);
            Box("Rand_Links", parent, new Vector3(-size.x * 0.5f, size.y * 0.5f, 0f), new Vector3(wall, size.y, size.z), rim);
            Box("Rand_Rechts", parent, new Vector3(size.x * 0.5f, size.y * 0.5f, 0f), new Vector3(wall, size.y, size.z), rim);
        }

        // ---------------------------------------------------------------- Licht

        private static void BuildLighting()
        {
            Transform lights = new GameObject("Beleuchtung").transform;

            // Schwaches Raumlicht von schräg oben, ohne Schatten
            var sun = new GameObject("Raumlicht").AddComponent<Light>();
            sun.transform.SetParent(lights, false);
            sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.intensity = 0.55f;
            sun.shadows = LightShadows.None;

            // Werkstattlampe direkt über der Matte: Hauptlicht mit weichen Schatten
            var lamp = new GameObject("Werkstattlampe").AddComponent<Light>();
            lamp.transform.SetParent(lights, false);
            lamp.transform.SetPositionAndRotation(new Vector3(0.15f, TableHeight + 1.3f, -0.15f), Quaternion.Euler(84f, -5f, 0f));
            lamp.type = LightType.Spot;
            lamp.color = new Color(1f, 0.97f, 0.92f);
            lamp.intensity = 2.2f;
            lamp.range = 3f;
            lamp.spotAngle = 85f;
            lamp.innerSpotAngle = 50f;
            lamp.shadows = LightShadows.Soft;
            lamp.shadowStrength = 0.8f;
            lamp.shadowBias = 0.02f;
            lamp.shadowNormalBias = 0.2f;
            lamp.shadowNearPlane = 0.1f;

            // Aufhellung von vorne, damit das Gehäuse-Innere nicht zu dunkel ist
            var fill = new GameObject("Aufhelllicht").AddComponent<Light>();
            fill.transform.SetParent(lights, false);
            fill.transform.position = new Vector3(0f, TableHeight + 0.8f, -0.9f);
            fill.type = LightType.Point;
            fill.color = new Color(0.85f, 0.9f, 1f);
            fill.intensity = 0.5f;
            fill.range = 2.5f;
            fill.shadows = LightShadows.None;
        }

        // ---------------------------------------------------------------- Gehäuse

        private static void PlaceCase(Vector3 matCenterTop)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(CaseModelPath);
            if (model == null)
            {
                Debug.LogWarning($"Gehäusemodell nicht gefunden: {CaseModelPath}. Szene wird ohne Gehäuse aufgebaut.");
                return;
            }

            var pcCase = (GameObject)PrefabUtility.InstantiatePrefab(model);
            pcCase.name = "PC_Gehaeuse";

            // Auf die Seite legen: Glas-Seitenteil nach oben, Gehäuse-Oberseite zur Wand (+Z),
            // Rückseite mit I/O-Blende nach links. Entspricht der üblichen Mainboard-Ansicht.
            pcCase.transform.rotation = Quaternion.Euler(0f, 90f, 90f);
            Transform glass = FindChild(pcCase.transform, "Side_Glass");
            if (glass != null && TryGetBounds(glass.gameObject, out Bounds glassBounds)
                              && TryGetBounds(pcCase, out Bounds caseBounds)
                              && glassBounds.center.y < caseBounds.center.y)
            {
                // Glas sitzt auf der anderen Seite: auf die andere Seite legen,
                // Oberseite bleibt zur Wand gerichtet.
                pcCase.transform.rotation = Quaternion.Euler(0f, -90f, -90f);
            }

            // Mittig auf die Matte stellen, Unterkante auf der Matte.
            if (TryGetBounds(pcCase, out Bounds bounds))
            {
                Vector3 offset = new Vector3(matCenterTop.x - bounds.center.x,
                                             matCenterTop.y - bounds.min.y,
                                             matCenterTop.z - bounds.center.z);
                pcCase.transform.position += offset;
            }
        }

        // ---------------------------------------------------------------- Kamera

        private static void BuildCamera(Transform focus)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 30f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.17f, 0.19f);
            go.AddComponent<AudioListener>();

            var controller = go.AddComponent<WorkbenchCamera>();
            var so = new SerializedObject(controller);
            so.FindProperty("focusTarget").objectReferenceValue = focus;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Kamera schon im Editor auf die Startansicht setzen, damit Scene/Game View passen.
            controller.ResetView(instant: true);
        }

        // ---------------------------------------------------------------- Hilfsfunktionen

        private static Transform Group(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        private static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat, bool keepCollider = false)
        {
            return Primitive(PrimitiveType.Cube, name, parent, localPos, size, Quaternion.identity, mat, keepCollider);
        }

        private static GameObject Cylinder(string name, Transform parent, Vector3 localPos, Vector3 size, Quaternion rot, Material mat)
        {
            return Primitive(PrimitiveType.Cylinder, name, parent, localPos, size, rot, mat, false);
        }

        private static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPos,
                                            Vector3 size, Quaternion rot, Material mat, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider)
                Object.DestroyImmediate(go.GetComponent<Collider>());
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        private static Transform FindChild(Transform parent, string nameContains)
        {
            foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.Contains(nameContains))
                    return child;
            }
            return null;
        }

        private static bool TryGetBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return false;
            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return true;
        }

        /// <summary>Materialien der Werkstatt. Werden einmal unter Assets/Materials/Werkstatt angelegt und danach wiederverwendet.</summary>
        private class Materials
        {
            public readonly Material Floor = Get("Boden_Beton", new Color(0.42f, 0.42f, 0.41f), 0.15f);
            public readonly Material Wall = Get("Wand", new Color(0.78f, 0.77f, 0.73f), 0.05f);
            public readonly Material Pegboard = Get("Lochwand", new Color(0.62f, 0.5f, 0.36f), 0.1f);
            public readonly Material Wood = Get("Holz_Tischplatte", new Color(0.66f, 0.49f, 0.32f), 0.3f);
            public readonly Material Frame = Get("Metall_Gestell", new Color(0.18f, 0.19f, 0.2f), 0.45f, 0.7f);
            public readonly Material Mat = Get("ESD_Matte", new Color(0.16f, 0.33f, 0.45f), 0.12f);
            public readonly Material Metal = Get("Metall_Blank", new Color(0.75f, 0.76f, 0.78f), 0.7f, 0.9f);
            public readonly Material Plastic = Get("Kunststoff_Ablage", new Color(0.2f, 0.2f, 0.22f), 0.35f);
            public readonly Material TrayInside = Get("Kunststoff_Ablage_Innen", new Color(0.27f, 0.27f, 0.29f), 0.25f);
            public readonly Material Rubber = Get("Gummi", new Color(0.08f, 0.08f, 0.08f), 0.2f);
            public readonly Material ToolRed = Get("Werkzeug_Rot", new Color(0.72f, 0.12f, 0.1f), 0.5f);
            public readonly Material ToolYellow = Get("Werkzeug_Gelb", new Color(0.92f, 0.7f, 0.1f), 0.5f);
            public readonly Material Cardboard = Get("Karton", new Color(0.6f, 0.45f, 0.28f), 0.05f);

            private static Material Get(string name, Color color, float smoothness, float metallic = 0f)
            {
                string path = $"{MaterialFolder}/{name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat != null)
                    return mat;

                EnsureFolder(MaterialFolder);
                mat = new Material(Shader.Find("Standard")) { name = name, color = color };
                mat.SetFloat("_Glossiness", smoothness);
                mat.SetFloat("_Metallic", metallic);
                AssetDatabase.CreateAsset(mat, path);
                return mat;
            }

            private static void EnsureFolder(string folder)
            {
                if (AssetDatabase.IsValidFolder(folder))
                    return;
                string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
                EnsureFolder(parent);
                AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
            }
        }
    }
}
