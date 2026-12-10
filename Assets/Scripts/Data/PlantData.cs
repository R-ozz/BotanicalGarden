using UnityEngine;

namespace BotanicalGarden.Data
{
    public enum LightPreference { Shade, Partial, Bright }

    /// <summary>Shared definition for every plant type. No per-plant scripts.</summary>
    [CreateAssetMenu(menuName = "Botanical Garden/Plant", fileName = "Plant_")]
    public class PlantData : ScriptableObject
    {
        public string id;
        public string displayName;

        [Header("Economy")]
        public int seedCost = 5;
        public int sellingPrice = 15;
        public int xpOnHarvest = 3;
        public int unlockLevel = 1;

        [Header("Growth & care")]
        [Tooltip("Active-play seconds from seed to harvestable.")]
        public float growingDuration = 45f;
        [Tooltip("Seconds a full watering lasts. Higher = less water needed.")]
        public float waterRequirementSeconds = 40f;
        public LightPreference lightPreference = LightPreference.Bright;
        public float maxHealth = 100f;
        [Tooltip("Products received on harvest (min..max).")]
        public Vector2Int harvestYield = new Vector2Int(1, 2);
        [Range(0, 1)] public float seedReturnChance = 0.25f;

        [Header("Items")]
        public ItemData seedItem;
        public ItemData productItem;

        [Header("Visuals (provided artwork)")]
        public Sprite matureSprite;
        [Tooltip("Optional: dedicated sprites for Seed / Sprout / Growing stages. Leave empty to use a scaled mature sprite.")]
        public Sprite[] stageSprites = new Sprite[0];
    }
}
