using UnityEngine;

namespace PCBuilder.Core
{
    /// <summary>
    /// Zentraler Pausenzustand des Spiels. Hält über Time.timeScale alles an, was mit
    /// skalierter Zeit läuft (Physik, Animationen, Time.deltaTime).
    /// Skripte, die Eingaben lesen oder mit unskalierter Zeit arbeiten, müssen
    /// <see cref="IsPaused"/> selbst abfragen.
    /// </summary>
    public static class GamePause
    {
        public static bool IsPaused { get; private set; }

        public static void SetPaused(bool paused)
        {
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
        }
    }
}
