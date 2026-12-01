using System;
using System.Collections.Generic;
using PCBuilder.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace PCBuilder.UI
{
    /// <summary>
    /// Steuert den Start Screen: Spiel starten, Schwierigkeitsgrad wählen, Anwendung beenden.
    /// Noch nicht implementierte Schwierigkeitsgrade zeigen eine "noch nicht verfügbar"-Meldung
    /// und führen danach zurück zur Auswahl.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class StartMenuController : MonoBehaviour
    {
        [Serializable]
        public class DifficultyOption
        {
            public Difficulty difficulty;
            public string displayName;
            [Tooltip("Nur verfügbare Modi können gestartet werden. Andere zeigen 'noch nicht verfügbar'.")]
            public bool available;
        }

        [Tooltip("Name der Build-Umgebung-Szene. Muss in den Build Settings eingetragen sein.")]
        [SerializeField] private string buildSceneName = "Werkstatt";

        [SerializeField] private List<DifficultyOption> difficulties = new List<DifficultyOption>
        {
            new DifficultyOption { difficulty = Difficulty.Leicht, displayName = "Leicht", available = true },
            new DifficultyOption { difficulty = Difficulty.Mittel, displayName = "Mittel", available = false },
            new DifficultyOption { difficulty = Difficulty.Schwer, displayName = "Schwer", available = false },
        };

        private VisualElement mainPanel;
        private VisualElement difficultyPanel;
        private VisualElement messagePanel;
        private VisualElement difficultyList;
        private Label messageLabel;
        private Button difficultyButton;
        private VisualElement messageReturnPanel;

        private void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;

            mainPanel = root.Q<VisualElement>("main-panel");
            difficultyPanel = root.Q<VisualElement>("difficulty-panel");
            messagePanel = root.Q<VisualElement>("message-panel");
            difficultyList = root.Q<VisualElement>("difficulty-list");
            messageLabel = root.Q<Label>("message-label");
            difficultyButton = root.Q<Button>("difficulty-button");

            root.Q<Button>("start-button").clicked += StartGame;
            difficultyButton.clicked += () => ShowPanel(difficultyPanel);
            root.Q<Button>("quit-button").clicked += QuitGame;
            root.Q<Button>("difficulty-back-button").clicked += () => ShowPanel(mainPanel);
            root.Q<Button>("message-ok-button").clicked += () => ShowPanel(messageReturnPanel);

            BuildDifficultyButtons();
            UpdateDifficultyButtonText();
            ShowPanel(mainPanel);
        }

        private void BuildDifficultyButtons()
        {
            difficultyList.Clear();
            foreach (var option in difficulties)
            {
                var button = new Button(() => SelectDifficulty(option)) { text = option.displayName };
                button.AddToClassList("menu-button");
                if (!option.available)
                    button.AddToClassList("menu-button--unavailable");
                if (option.difficulty == GameSettings.SelectedDifficulty)
                    button.AddToClassList("menu-button--selected");
                difficultyList.Add(button);
            }
        }

        private void SelectDifficulty(DifficultyOption option)
        {
            if (!option.available)
            {
                ShowMessage($"Der Schwierigkeitsgrad \"{option.displayName}\" ist noch nicht verfügbar.");
                return;
            }

            GameSettings.SelectedDifficulty = option.difficulty;
            BuildDifficultyButtons();
            UpdateDifficultyButtonText();
            ShowPanel(mainPanel);
        }

        private void UpdateDifficultyButtonText()
        {
            var current = difficulties.Find(d => d.difficulty == GameSettings.SelectedDifficulty);
            var name = current != null ? current.displayName : GameSettings.SelectedDifficulty.ToString();
            difficultyButton.text = $"Schwierigkeitsgrad: {name}";
        }

        private void StartGame()
        {
            if (!Application.CanStreamedLevelBeLoaded(buildSceneName))
            {
                Debug.LogError($"Szene '{buildSceneName}' ist nicht in den Build Settings eingetragen.");
                ShowMessage("Die Build-Umgebung konnte nicht geladen werden.", mainPanel);
                return;
            }

            SceneManager.LoadScene(buildSceneName);
        }

        private void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void ShowMessage(string text, VisualElement returnTo = null)
        {
            messageLabel.text = text;
            messageReturnPanel = returnTo ?? difficultyPanel;
            ShowPanel(messagePanel);
        }

        private void ShowPanel(VisualElement panel)
        {
            mainPanel.style.display = panel == mainPanel ? DisplayStyle.Flex : DisplayStyle.None;
            difficultyPanel.style.display = panel == difficultyPanel ? DisplayStyle.Flex : DisplayStyle.None;
            messagePanel.style.display = panel == messagePanel ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
