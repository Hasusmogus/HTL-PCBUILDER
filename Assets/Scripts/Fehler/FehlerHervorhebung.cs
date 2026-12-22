using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PCBuilder.Fehler
{
    /// <summary>
    /// Pulsierende Hervorhebung von Teilen eines Modells und Markierungen an Punkten.
    /// Die Hervorhebung legt eine Kopie des Meshes mit einem immer sichtbaren, halbtransparenten
    /// Material über das Original. Sie hängt am Original und bewegt sich mit.
    /// </summary>
    public class FehlerHervorhebung : MonoBehaviour
    {
        private readonly List<GameObject> overlays = new List<GameObject>();
        private Material material;
        private Color farbe;
        private float dauer;
        private float start;
        private const float Puls = 3f;

        /// <summary>Hebt alle Meshes unter den angegebenen Transforms hervor.</summary>
        public static FehlerHervorhebung Erzeugen(IEnumerable<Transform> ziele, Color farbe, Material basis, float dauer)
        {
            var go = new GameObject("Fehler-Hervorhebung");
            var h = go.AddComponent<FehlerHervorhebung>();
            h.Init(farbe, basis, dauer);
            foreach (var ziel in ziele)
                if (ziel != null)
                    h.Ueberlagern(ziel);
            return h;
        }

        /// <summary>Kugel als Markierung an einem Punkt, z. B. am Snap-Punkt der Ursache.</summary>
        public static FehlerHervorhebung Markierung(Transform an, Color farbe, Material basis, float dauer, float durchmesser = 0.02f)
        {
            var go = new GameObject("Fehler-Markierung");
            var h = go.AddComponent<FehlerHervorhebung>();
            h.Init(farbe, basis, dauer);

            var kugel = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            kugel.name = "Fehler-Markierung_Kugel";
            Object.Destroy(kugel.GetComponent<Collider>());
            kugel.transform.SetParent(an, false);
            kugel.transform.localPosition = Vector3.zero;
            // Größe in Weltmaßen, unabhängig von der Skalierung des Modells.
            Vector3 s = an.lossyScale;
            kugel.transform.localScale = new Vector3(
                durchmesser / Mathf.Max(Mathf.Abs(s.x), 1e-5f),
                durchmesser / Mathf.Max(Mathf.Abs(s.y), 1e-5f),
                durchmesser / Mathf.Max(Mathf.Abs(s.z), 1e-5f));
            kugel.GetComponent<Renderer>().sharedMaterial = h.material;
            h.overlays.Add(kugel);
            return h;
        }

        private void Init(Color f, Material basis, float d)
        {
            farbe = f;
            dauer = d;
            start = Time.unscaledTime;
            if (basis != null)
                material = new Material(basis);
            else
            {
                var shader = Shader.Find("PCBuilder/FehlerHervorhebung");
                material = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
            }
            material.color = farbe;
        }

        private void Ueberlagern(Transform ziel)
        {
            foreach (var filter in ziel.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null || filter.name.StartsWith("Fehler-")) continue;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null || !renderer.enabled) continue;

                var overlay = new GameObject("Fehler-Overlay");
                overlay.transform.SetParent(filter.transform, false);
                overlay.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var r = overlay.AddComponent<MeshRenderer>();
                var mats = new Material[filter.sharedMesh.subMeshCount];
                for (int i = 0; i < mats.Length; i++) mats[i] = material;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                overlays.Add(overlay);
            }
        }

        private void Update()
        {
            float t = Time.unscaledTime - start;
            if (dauer > 0f && t > dauer)
            {
                Destroy(gameObject);
                return;
            }
            float puls = 0.5f + 0.5f * Mathf.Sin(t * Puls * Mathf.PI * 2f / 3f);
            var c = farbe;
            c.a = farbe.a * Mathf.Lerp(0.35f, 1f, puls);
            material.color = c;
        }

        private void OnDestroy()
        {
            foreach (var o in overlays)
                if (o != null) Destroy(o);
            overlays.Clear();
            if (material != null) Destroy(material);
        }

        // ------------------------------------------------------------ Widerstand

        /// <summary>
        /// Lässt das Teil kurz zurückprallen und zittern: der Nutzer "spürt", dass es nicht passt.
        /// Danach steht es wieder genau an der Ausgangsposition.
        /// </summary>
        public static IEnumerator Widerstand(Transform teil, Vector3 richtung, float dauer = 0.45f, float staerke = 0.006f)
        {
            if (teil == null) yield break;
            Vector3 ausgang = teil.localPosition;
            Vector3 zurueck = richtung.sqrMagnitude > 0f ? -richtung.normalized : Vector3.up;
            Vector3 lokal = teil.parent != null ? teil.parent.InverseTransformDirection(zurueck) : zurueck;

            float t = 0f;
            while (t < dauer && teil != null)
            {
                float k = 1f - t / dauer;
                float zittern = Mathf.Sin(t * 70f) * staerke * k;
                float prall = Mathf.Sin(Mathf.Min(t / (dauer * 0.3f), 1f) * Mathf.PI) * staerke * 1.5f;
                teil.localPosition = ausgang + lokal * (prall + zittern);
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            if (teil != null) teil.localPosition = ausgang;
        }

        // ------------------------------------------------------------ Suche

        /// <summary>Alle Kinder (rekursiv), deren Name den Text enthält.</summary>
        public static List<Transform> FindeKnoten(GameObject wurzel, IEnumerable<string> namensteile)
        {
            var treffer = new List<Transform>();
            if (wurzel == null) return treffer;
            foreach (string teil in namensteile)
            {
                if (string.IsNullOrEmpty(teil)) continue;
                foreach (var t in wurzel.GetComponentsInChildren<Transform>(true))
                    if (t.name.Contains(teil) && !t.name.StartsWith("Fehler-") && !treffer.Contains(t))
                        treffer.Add(t);
            }
            return treffer;
        }

        public static Transform FindeKind(GameObject wurzel, string name)
        {
            if (wurzel == null || string.IsNullOrEmpty(name)) return null;
            foreach (var t in wurzel.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }
    }
}
