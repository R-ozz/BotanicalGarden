using UnityEngine;

namespace BotanicalGarden.Core
{
    /// <summary>
    /// Makes every scene playable on its own: before the first scene loads, instantiate the persistent
    /// GameSystems prefab (managers + UI + EventSystem) from Resources.
    /// </summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            if (Object.FindAnyObjectByType<GameManager>() != null) return;
            bool autotest = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-autotest") >= 0;
            if (autotest) Systems.SaveManager.FileName = "autotest_save.json";
            var prefab = Resources.Load<GameObject>("GameSystems");
            if (prefab == null)
            {
                Debug.LogError("[Botanical] Resources/GameSystems prefab missing. Run menu: Botanical Garden > 1. Setup Everything.");
                return;
            }
            var go = Object.Instantiate(prefab);
            go.name = "GameSystems";
            if (autotest) go.AddComponent<AutoTest>();
        }
    }
}
