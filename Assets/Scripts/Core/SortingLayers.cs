namespace BotanicalGarden.Core
{
    /// <summary>
    /// Sorting Layer isimleri tek yerde (yazım hatası olmasın diye). Sıralama: üstteki en arkada.
    ///
    /// ÖNEMLİ KURAL: Unity önce Sorting Layer'a, sonra Order in Layer'a, en son Y eksenine bakar
    /// (Renderer2D: Transparency Sort Mode = Custom Axis (0,1,0)). Yani karakter ve mobilya FARKLI katmanlarda olursa
    /// biri her zaman öndedir ve Y-sort hiç çalışmaz. Bu yüzden önünden/arkasından geçilebilen her şey
    /// (karakterler, yerleştirilen mobilyalar, saksılar, kasa tezgahı kesiti, haritadaki ağaç/sera kesitleri)
    /// aynı "Characters" katmanındadır ve kökteki Sorting Group'un Y konumuna (ayak hizası) göre sıralanır.
    /// </summary>
    public static class SortingLayers
    {
        public const string Background = "Background";   // harita / sera arka plan çizimi
        public const string Floor = "Floor";             // zemin işaretleri: yerleştirme ızgarası, ayak izi
        public const string Environment = "Environment"; // zemine yapışık, karakterin hep altında kalan çevre parçaları
        public const string Furniture = "Furniture";     // duvara asılı, hiç kimsenin arkasından geçmediği mobilya (ileride)
        public const string Characters = "Characters";   // Y-SIRALI DÜNYA KATMANI: karakterler + mobilya + kesitler
        public const string Foreground = "Foreground";   // her şeyin önünde kalan ön plan
        public const string Effects = "Effects";         // konuşma balonu, coin efekti
        public const string UI = "UI";                   // dünya etiketleri ve arayüz canvas'ı
    }
}
