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
            Application.targetFrameRate = 60;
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
