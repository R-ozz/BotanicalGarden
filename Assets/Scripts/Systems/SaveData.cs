using System;
using System.Collections.Generic;

namespace BotanicalGarden.Systems
{
    [Serializable]
    public class SaveData
    {
        [Serializable]
        public class ItemCount { public string id; public int count; }

        /// <summary>Seraya yerleştirilmiş bir obje: hangi eşya, hangi hücre, aynalı mı.</summary>
        [Serializable]
        public class PlacedItem { public string uid; public string itemId; public string scene; public int cellX, cellY; public bool flipped; }

        public int version = 1;
        public int level = 1;
        public int totalXp;
        public int coins;
        public int gems;
        public float activeSeconds;
        public List<ItemCount> inventory = new List<ItemCount>();
        public List<PlantState> plants = new List<PlantState>();
        public List<string> unlockedAreas = new List<string>();
        public List<Order> activeOrders = new List<Order>();
        public int completedOrders;
        public List<string> completedOrderIds = new List<string>();
        public int orderSerial;
        public float musicVolume = 1f;
        public List<PlacedItem> placedObjects = new List<PlacedItem>();
        public bool greenhouseV2;   // true: yeni boş sera düzenine geçildi (eski sabit saksılar taşındı)
    }
}
