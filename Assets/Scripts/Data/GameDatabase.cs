using UnityEngine;

namespace BotanicalGarden.Data
{
    [System.Serializable]
    public class LevelInfo
    {
        public int level;
        [TextArea] public string unlockText;
    }

    [System.Serializable]
    public class OrderTemplate
    {
        public PlantData plant;
        public int minAmount = 1;
        public int maxAmount = 2;
        public int fromLevel = 1;
    }

    /// <summary>Single registry of all game data. Loaded from Resources so every scene can be played directly.</summary>
    [CreateAssetMenu(menuName = "Botanical Garden/Game Database", fileName = "GameDatabase")]
    public class GameDatabase : ScriptableObject
    {
        public EconomyConfig economy;
        public PlantData[] plants;
        public ItemData[] items;
        public ExpansionData[] expansions;
        public OrderTemplate[] orderTemplates;
        public LevelInfo[] levels;
        [Tooltip("Customer walk sheets (sliced sprites, 4 rows x 8 frames).")]
        public CharacterSpriteSet[] customerSprites;
        public CharacterSpriteSet playerSprites;
        [Tooltip("Müşteri soruları (ScriptableObject). Bağlam: kasa / oyuncunun yanı / her ikisi.")]
        public CustomerDialogueData[] dialogues;

        public ItemData GetItem(string id)
        {
            foreach (var i in items) if (i != null && i.id == id) return i;
            return null;
        }

        public PlantData GetPlant(string id)
        {
            foreach (var p in plants) if (p != null && p.id == id) return p;
            return null;
        }

        public ExpansionData GetExpansion(string id)
        {
            foreach (var e in expansions) if (e != null && e.id == id) return e;
            return null;
        }

        static GameDatabase _instance;
        public static GameDatabase Instance
        {
            get
            {
                if (_instance == null) _instance = Resources.Load<GameDatabase>("GameDatabase");
                return _instance;
            }
        }
    }
}
