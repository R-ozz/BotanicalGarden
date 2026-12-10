using System;

namespace BotanicalGarden.Systems
{
    public enum GrowthStage { Empty, Seed, Sprout, Growing, Ready }

    /// <summary>Serializable runtime state of one plant spot (data only, no visuals).</summary>
    [Serializable]
    public class PlantState
    {
        public string spotId;
        public string plantId;          // empty = nothing planted
        public float growthSeconds;
        public float waterSeconds;      // remaining hydration
        public float health = 100f;
        public bool hasPests;
        public float soil = 1f;         // 0..1 (Level 3 soil system)
        public int harvestCount;
        public int lightLevel;          // LightPreference of the spot (0 Shade, 1 Partial, 2 Bright)
        public string scene;            // scene that owns the spot
        public float posX, posY;        // world position of the plant

        public bool IsEmpty => string.IsNullOrEmpty(plantId);
    }
}
