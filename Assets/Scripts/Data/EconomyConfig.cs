using UnityEngine;

namespace BotanicalGarden.Data
{
    /// <summary>Central balancing table. All tuning lives here, not in code.</summary>
    [CreateAssetMenu(menuName = "Botanical Garden/Economy Config", fileName = "EconomyConfig")]
    public class EconomyConfig : ScriptableObject
    {
        [Header("Start")]
        public int startCoins = 60;
        public int startGems = 10;
        public int inventoryCapacity = 60;

        [Header("Care")]
        public int wateringCost = 1;
        [Tooltip("Health lost per second while dry.")]
        public float dryHealthLossPerSecond = 1.5f;
        [Tooltip("Health regained per second when no problems.")]
        public float healthRegenPerSecond = 2f;
        [Tooltip("Chance per active minute that a growing plant gets pests (level >= pestsFromLevel).")]
        [Range(0, 1)] public float pestChancePerMinute = 0.12f;
        public int pestsFromLevel = 2;
        public float pestHealthLossPerSecond = 0.8f;
        [Tooltip("Soil quality lost per harvest (Level 3+ soil system).")]
        public float soilLossPerHarvest = 0.34f;
        public int soilSystemLevel = 3;
        [Tooltip("Plants below this health stop growing (but never die).")]
        public float wiltThreshold = 30f;

        [Header("Customers")]
        public Vector2 customerSpawnInterval = new Vector2(18f, 30f);
        public int maxCustomers = 3;
        public float customerPatience = 75f;
        [Range(0, 1)] public float customerTipMax = 0.2f;
        public int xpPerCustomerSale = 2;
        [Tooltip("Serada müşterinin kasaya gitmek yerine oyuncuya gelip soru sorma şansı.")]
        [Range(0, 1)] public float approachPlayerChanceGreenhouse = 0.3f;
        [Tooltip("Bahçede (kasa yok) müşterinin oyuncuya gelme şansı.")]
        [Range(0, 1)] public float approachPlayerChanceGarden = 0.6f;
        [Tooltip("Oyuncunun yanında konuşmak için bekleme süresi (sn).")]
        public float nearPlayerPatience = 25f;
        public int xpPerHelpfulAnswer = 1;

        [Header("Greenhouse placement")]
        [Tooltip("Seviye 1de seraya konabilecek obje sayısı.")]
        public int greenhouseBaseCapacity = 6;
        [Tooltip("Her seviye atlayınca eklenen yer.")]
        public int greenhouseCapacityPerLevel = 2;

        [Header("Orders")]
        public int activeOrderSlots = 3;
        public float orderRewardMultiplier = 1.5f;
        public float orderXpPerItem = 3f;
        public float orderRefreshSeconds = 20f;

        [Header("Compost (Level 5)")]
        public int compostInputProducts = 2;
        public int compostXp = 4;

        [Header("XP needed to REACH level N (index 0 = level 1)")]
        public int[] levelXp = { 0, 30, 90, 190, 330, 520 };
        public int levelUpGemReward = 2;
    }
}
