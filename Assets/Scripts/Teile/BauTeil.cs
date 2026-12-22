using UnityEngine;

namespace PCBuilder.Teile
{
    /// <summary>
    /// Kennzeichnet ein Szenenobjekt als Bauteil aus parts.json. Das Bausystem liest hier die
    /// <see cref="TeilId"/> (z. B. für MontageVersuch.teilId) und setzt <see cref="Eingebaut"/>,
    /// sobald das Teil montiert ist.
    /// </summary>
    public class BauTeil : MonoBehaviour
    {
        [Tooltip("id aus parts.json.")]
        [SerializeField] private string teilId;
        [Tooltip("Kategorie wie 'category' in parts.json.")]
        [SerializeField] private string kategorie;
        [Tooltip("Gehört fest zur Szene und kann nicht über das Menü vom Tisch genommen werden.")]
        [SerializeField] private bool fest;

        public string TeilId => teilId;
        public string Kategorie => kategorie;
        public bool Fest => fest;

        /// <summary>Teile mit derselben Nummer wurden gemeinsam bereitgestellt (z. B. die Riegel eines RAM-Kits).</summary>
        public int Satz { get; private set; }

        /// <summary>Eingebaute Teile liegen nicht mehr auf dem Tisch und können dort nicht entfernt werden.</summary>
        public bool Eingebaut { get; set; }

        public void Einrichten(string id, string kategorieSchluessel, int satz, bool istFest = false)
        {
            teilId = id;
            kategorie = kategorieSchluessel;
            Satz = satz;
            fest = istFest;
        }
    }
}
