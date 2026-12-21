using UnityEngine;

namespace BotanicalGarden.Data
{
    /// <summary>
    /// Serada yerleştirilebilen obje (saksı, raf, masa, kitaplık, dekor).
    /// Hocanın OOP Project'indeki "PotionDataSO : ItemDataSO" kalıtımı gibi: ItemData'nın bütün alanlarını
    /// (isim, ikon, fiyat, seviye) miras alır, sadece yerleştirmeye özel alanları ekler.
    /// Böylece mağaza ve envanter bu objeleri normal eşya gibi görür, ayrı bir sistem gerekmez.
    /// </summary>
    [CreateAssetMenu(menuName = "Botanical Garden/Placeable", fileName = "Place_")]
    public class PlaceableData : ItemData
    {
        [Header("Yerleştirme")]
        [Tooltip("Sahneye konacak prefab (PlacedObject bileşeni taşır).")]
        public GameObject prefab;
        [Tooltip("Zeminde kapladığı hücre sayısı (genişlik x derinlik).")]
        public Vector2Int footprint = Vector2Int.one;
        [Tooltip("Bitki ekilebilen yuva sayısı (saksı 1, raf 4...). Sadece bilgi; yuvalar prefabda.")]
        public int plantSlots;
        [Tooltip("Kitaplık / depolama rafı: envanter kapasitesine eklenen miktar.")]
        public int storageBonus;
        [Tooltip("Dekor: yerleştirilince müşteri bahşişini artırır.")]
        public bool isDecoration;
        [Tooltip("Saksı: bitki ekilince saksı çizimi gizlenir (Plants.png çizimlerinin kendi saksısı var).")]
        public bool hideArtWhenPlanted;
    }
}
