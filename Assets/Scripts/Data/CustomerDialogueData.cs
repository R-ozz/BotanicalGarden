using UnityEngine;

namespace BotanicalGarden.Data
{
    /// <summary>Konuşma nerede geçiyor? Kasada mı, oyuncunun yanında mı?</summary>
    public enum DialogueContext { Any, Cashier, NearPlayer }

    /// <summary>Oyuncu bir seçeneği seçince ne olur?</summary>
    public enum DialogueAction
    {
        SellRequested,      // kasada: müşterinin istediği ürünü sat
        SellPlant,          // seçenekteki bitkiyi öner ve sat (stokta yoksa alternatif sunulur)
        OfferAlternative,   // stoktaki başka bir ürünü öner
        Info,               // sadece bilgi / yardım (küçük XP)
        Decline             // yardım edemiyorum
    }

    [System.Serializable]
    public class DialogueOption
    {
        public string text;
        public DialogueAction action;
        [Tooltip("SellPlant için hangi bitki önerildi.")]
        public PlantData plant;
        [TextArea] public string reply;
    }

    /// <summary>
    /// Tek bir müşteri sorusu ve oyuncunun cevap seçenekleri. Bütün müşteriler aynı asset'leri kullanır:
    /// her müşteri için ayrı konuşma scripti yazmıyoruz (hocanın EnemyDataSO mantığı: davranış kodda, veri asset'te).
    /// Metinde {urun} = müşterinin istediği ürün, {fiyat} = fiyatı.
    /// </summary>
    [CreateAssetMenu(menuName = "Botanical Garden/Customer Dialogue", fileName = "Dialogue_")]
    public class CustomerDialogueData : ScriptableObject
    {
        public DialogueContext context = DialogueContext.NearPlayer;
        [TextArea] public string question;
        public DialogueOption[] options = new DialogueOption[0];
    }
}
