using UnityEngine;

namespace BotanicalGarden.Data
{
    [System.Serializable]
    public struct ItemAmount
    {
        public ItemData item;
        public int amount;
    }

    /// <summary>A lockable garden area.</summary>
    [CreateAssetMenu(menuName = "Botanical Garden/Expansion", fileName = "Expansion_")]
    public class ExpansionData : ScriptableObject
    {
        public string id;
        public string displayName;
        public int requiredLevel = 4;
        public int coinCost = 150;
        public ItemAmount[] requiredMaterials = new ItemAmount[0];
        [TextArea] public string description;
    }
}
