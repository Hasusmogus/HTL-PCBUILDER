using System;
using System.Collections.Generic;
using UnityEngine;

namespace PCBuilder.Teile
{
    /// <summary>
    /// Ordnet jedem "modelFile" aus parts.json das importierte Modell zu, damit es auch im fertigen
    /// Build geladen werden kann. Wird über "PC Builder > Teile-Auswahl einrichten" erzeugt.
    /// </summary>
    public class TeileModelle : ScriptableObject
    {
        [Serializable]
        public class Eintrag
        {
            [Tooltip("Wie 'modelFile' in parts.json, z. B. Gltbs/CPU_AM5.glb.")]
            public string modelFile;
            public GameObject modell;
            [Tooltip("Drehung (Euler), mit der das Teil flach und mit der richtigen Seite nach oben auf dem Tisch liegt.")]
            public Vector3 ausrichtung;
        }

        public List<Eintrag> eintraege = new List<Eintrag>();

        public Eintrag Finde(string modelFile) => eintraege.Find(e => e.modelFile == modelFile);
    }
}
