using PCBuilder.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PCBuilder.UI
{
    /// <summary>
    /// Steuert den Pausenscreen: ESC öffnet und schließt das Overlay. Solange es offen ist,
    /// steht das Spiel. Von hier geht es zurück ins Spiel oder ins Hauptmenü.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class PauseMenuController : MonoBehaviour
    {
        [Tooltip("Name der Hauptmenü-Szene. Muss in den Build Settings eingetragen sein.")]
        [SerializeField] private string mainMenuSceneName = "StartMenu";
        [SerializeField] private KeyCode toggleKey = KeyCode.Escape;

        private VisualElement overlay;
        private VisualElement pausePanel;
        private VisualElement messagePanel;

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;

            overlay = root.Q<VisualElement>("pause-overlay");
            pausePanel = root.Q<VisualElement>("pause-panel");
            messagePanel = root.Q<VisualElement>("message-panel");

            root.Q<Button>("resume-button").clicked += () => SetPaused(false);
            // Platzhalter, bis Speichern und Laden umgesetzt ist (Issue #21).
            root.Q<Button>("save-load-button").clicked += () => ShowPanel(messagePanel);
            root.Q<Button>("main-menu-button").clicked += GoToMainMenu;
            root.Q<Button>("message-ok-button").clicked += () => ShowPanel(pausePanel);

            SetPaused(false);
        }

        private void OnDisable()
        {
            // Auch beim Szenenwechsel: die nächste Szene darf nicht mit angehaltener Zeit starten.
            GamePause.SetPaused(false);
        }

        private void Update()
        {
            if (Input.GetKeyDown(toggleKey))
                SetPaused(!GamePause.IsPaused);
        }

        private void SetPaused(bool paused)
        {
            GamePause.SetPaused(paused);
            overlay.style.display = paused ? DisplayStyle.Flex : DisplayStyle.None;
            ShowPanel(pausePanel);

            // Sonst behält der zuletzt geklickte Button den Fokus und könnte
            // im laufenden Spiel noch mit Enter ausgelöst werden.
            if (!paused)
                overlay.focusController?.focusedElement?.Blur();
        }

        private void ShowPanel(VisualElement panel)
        {
            pausePanel.style.display = panel == pausePanel ? DisplayStyle.Flex : DisplayStyle.None;
            messagePanel.style.display = panel == messagePanel ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void GoToMainMenu()
        {
            if (!Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
            {
                Debug.LogError($"Szene '{mainMenuSceneName}' ist nicht in den Build Settings eingetragen.");
                return;
            }

            // Die Pause bleibt bis zum Entladen der Szene aktiv und wird in OnDisable aufgehoben.
            SceneManager.LoadScene(mainMenuSceneName);
        }
    }
}
