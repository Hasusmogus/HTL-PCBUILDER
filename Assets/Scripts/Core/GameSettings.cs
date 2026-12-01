namespace PCBuilder.Core
{
    /// <summary>
    /// Schwierigkeitsgrade des Simulators.
    /// </summary>
    public enum Difficulty
    {
        Leicht,
        Mittel,
        Schwer
    }

    /// <summary>
    /// Einstellungen, die vom Start Screen gesetzt und von der Build-Umgebung gelesen werden.
    /// Statisch, damit sie den Szenenwechsel überleben.
    /// </summary>
    public static class GameSettings
    {
        public static Difficulty SelectedDifficulty { get; set; } = Difficulty.Leicht;
    }
}
