using UnityEngine;

namespace PCBuilder.Fehler
{
    /// <summary>
    /// Ein Prüfpunkt in der Szene (z. B. Einschaltknopf, Temperaturanzeige). Ignorierte Warnungen
    /// der Klasse 2 werden dem nächstgelegenen Prüfpunkt ihrer Art zugeordnet und dort sichtbar,
    /// sobald der Prüfpunkt ausgelöst wird. Auslösen per Klick (braucht einen Collider), über das
    /// Kontextmenü oder vom Bausystem mit <see cref="Ausloesen"/>.
    /// </summary>
    public class Pruefpunkt : MonoBehaviour
    {
        [Tooltip("Art des Prüfpunkts, wie 'pruefpunkt' im Fehlerkatalog: einschalttest, temperaturtest, lasttest.")]
        [SerializeField] private string art = "einschalttest";
        [Tooltip("Name, der dem Spieler angezeigt wird.")]
        [SerializeField] private string anzeigeName = "Einschalttest";
        [Tooltip("Per Mausklick auslösen. Braucht einen Collider an diesem Objekt.")]
        [SerializeField] private bool perKlick = true;

        public string Art => art;
        public string AnzeigeName => string.IsNullOrEmpty(anzeigeName) ? art : anzeigeName;

        public void Einrichten(string neueArt, string neuerName)
        {
            art = neueArt;
            anzeigeName = neuerName;
        }

        [ContextMenu("Auslösen")]
        public void Ausloesen()
        {
            if (FehlerFeedback.Instance != null)
                FehlerFeedback.Instance.LoesePruefpunktAus(this);
        }

        private void OnMouseUpAsButton()
        {
            if (perKlick) Ausloesen();
        }
    }
}
