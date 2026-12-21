using UnityEngine;

namespace BotanicalGarden.Data
{
    public enum ItemCategory { Seed, Product, Supply, Pot, Tool, Decoration, Material, Furniture }   // Furniture: yeni, sona eklendi (eski kayıtlar bozulmasın)

    /// <summary>Any inventory / shop item. Icons are references to the provided artwork sprites.</summary>
    [CreateAssetMenu(menuName = "Botanical Garden/Item", fileName = "Item_")]
    public class ItemData : ScriptableObject
    {
        public string id;
        public string displayName;
        public ItemCategory category;
        public Sprite icon;
        [Tooltip("Price in the shop. 0 = not sold in the shop.")]
        public int buyPrice;
        [Tooltip("Price a customer pays / base value for orders.")]
        public int sellPrice;
        public int unlockLevel = 1;
        [Tooltip("Tools are bought once and never consumed.")]
        public bool isTool;
        [Tooltip("For Seed/Product items: the plant they belong to.")]
        public PlantData plant;
        [TextArea] public string description;
    }
}
