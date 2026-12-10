using UnityEngine;

namespace BotanicalGarden.Core
{
    /// <summary>
    /// Active-play clock. Growth and timers only advance while the game is running and focused.
    /// Nothing advances while the app is closed or in the background (no real-time catch-up).
    /// </summary>
    [DefaultExecutionOrder(-300)]
    public class GameClock : MonoBehaviour
    {
        public static GameClock Instance { get; private set; }

        public float TotalActiveSeconds { get; set; }
        public float DeltaTime { get; private set; }
        public bool Paused => _appPaused || _uiPaused;

        bool _appPaused;
        bool _uiPaused;

        void Awake() { Instance = this; }

        void Update()
        {
            DeltaTime = Paused ? 0f : Time.deltaTime;
            TotalActiveSeconds += DeltaTime;
        }

        public void SetUiPaused(bool paused) => _uiPaused = paused;

        void OnApplicationPause(bool pause) => _appPaused = pause;
        void OnApplicationFocus(bool focus) => _appPaused = !focus && !IgnoreFocus;

        /// <summary>Set by the -autotest run so a lost window focus cannot freeze the scripted test.</summary>
        public static bool IgnoreFocus;
    }
}
