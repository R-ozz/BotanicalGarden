using BotanicalGarden.Data;
using BotanicalGarden.Systems;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BotanicalGarden.Core
{
    /// <summary>
    /// Thin coordinator: owns the persistent "GameSystems" object, loads the save once and handles scene travel.
    /// Gameplay logic lives in the individual managers.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public const string GardenScene = "Garden";
        public const string GreenhouseScene = "Greenhouse";

        public static GameManager Instance { get; private set; }
        public GameDatabase Database => GameDatabase.Instance;

        [Tooltip("Where the player appears after a scene change (SpawnPoint id).")]
        public string pendingSpawnId;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            ApplyPerformanceSettings();
        }

        /// <summary>
        /// Mobil / PC performans ayarları (hocanın Performance projesindeki "platforma göre ayar" fikri, basit hali):
        ///  - Mobilde 60 FPS hedefi ve vSync kapalı (vSync açıkken targetFrameRate yok sayılır), ekran kararmasın.
        ///  - PC'de vSync açık: ekran yenileme hızına kilitlenir, GPU boşuna 500+ FPS üretmez.
        ///  - Fizik: 2D oyunda fiziksel çarpışma yok, sadece sorgular (dokunma, yerleştirme). Gereksiz katman çiftleri kapalı.
        /// </summary>
        static void ApplyPerformanceSettings()
        {
            if (Application.isMobilePlatform)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = 60;
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
            }
            else
            {
                QualitySettings.vSyncCount = 1;
                Application.targetFrameRate = -1;
            }
            int characters = LayerMask.NameToLayer("Characters"), placeable = LayerMask.NameToLayer("Placeable");
            if (characters >= 0 && placeable >= 0)
            {
                Physics2D.IgnoreLayerCollision(characters, characters, true);
                Physics2D.IgnoreLayerCollision(characters, placeable, true);
                Physics2D.IgnoreLayerCollision(placeable, placeable, true);
            }
            Physics2D.queriesHitTriggers = true;
        }

        void Start()
        {
            SaveManager.Instance.LoadOrNewGame();
        }

        public void TravelTo(string sceneName, string spawnId)
        {
            SaveManager.Instance.Save();
            pendingSpawnId = spawnId;
            SceneManager.LoadScene(sceneName);
        }

        public static bool IsGreenhouse => SceneManager.GetActiveScene().name == GreenhouseScene;
    }
}
