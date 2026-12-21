# BOTONİKA – Botanik Bahçe ve Sera Oyunu

Cozy 2D izometrik botanik mağaza + sera yönetim oyunu. Bitki yetiştir, seranı kendin döşe, müşterilere sat, siparişleri tamamla ve bahçeni seviye seviye büyüt. Unity 6 ile geliştirildi, mobil öncelikli ama PC'de oynanabilir.

Geliştiren: **[R-ozz](https://github.com/R-ozz)**

## İndir ve oyna (Windows)

1. Bu sayfanın sağındaki **Releases** bölümünden en son `BOTONİKA.zip` dosyasını indir (ya da Unity'de kendin derle, bkz. [2. Windows .exe](#2-windows-exe)).
2. Zip'i bir klasöre çıkar. Klasördeki tüm dosyalar gerekli, sadece exe'yi kopyalama.
3. `BotanicalGarden.exe` dosyasını çalıştır. Windows "bilgisayarınız korundu" uyarısı verirse **Ek bilgi → Yine de çalıştır**.

## Öne çıkan özellikler

- **Kayan büyük harita:** Başlangıç bahçesi, harita üzerine çizili gerçek oyun arayüzü (seviye/XP, coin, elmas, siparişler, mağaza, çanta, inşa, katalog).
- **48 bitki:** Tohum ek, sula, büyüt, hasat et. Bitkiler seviye 1'den 18'e kadar açılır; ışık, su ve toprak ihtiyaçları var.
- **Sera döşeme:** Saksı, raf, tezgah ve dekorları ızgaraya yerleştir; yeşil/kırmızı önizleme, taşı / döndür / kaldır. Sera kapasitesi seviyeyle artar.
- **Akıllı müşteriler:** NavMesh ile seraya girip rafları gezen, ürün seçip kasada sıraya giren müşteriler. Bazıları oyuncunun yanına gelip soru sorar; diyalogla satış yapılır, stokta olmayan ürün yerine başka ürün önerilebilir.
- **Siparişler, seviyeler ve mekanlar:** Sipariş panosundan teslimat, coin + XP ile seviye atlama, 11 yeni mekan (Tohum Dükkanı, Açık Yetiştirme Bahçesi, Kompost Alanı … Egzotik Sera), her birinin küçük bir bonusu.
- **Aletler:** Eldiven, püskürtücü, budama makası gibi gerçek etkisi olan aletler.
- **Otomatik kayıt:** İlerleme düzenli aralıklarla ve çıkışta kaydedilir.

Nasıl oynanacağı için [3. Nasıl oynanır](#3-nasıl-oynanır), geliştirme sürecinde öğrenilenler için [Docs/OGRENME_NOTLARI.md](Docs/OGRENME_NOTLARI.md).

## Teknik bilgiler

- **Unity sürümü:** 6000.4.8f1
- **Paketler:** URP 17.4.0 (2D Renderer), Input System 1.19.0, UGUI 2.0.0, 2D Sprite/Tilemap, **NavMeshPlus** (proje içinde `Packages/com.h8man.2d.navmeshplus`, MIT, commit `d615919`)
- **Sahneler:** `Assets/Scenes/Garden.unity` (ana bahçe), `Assets/Scenes/Greenhouse.unity` (sera iç mekânı)

## 1. İlk açılış (bir kez)

1. Unity Hub → **Add project from disk** → bu klasör. Unity **6000.4.8f1** ile aç (Windows Build Support (Mono) modülü kurulu olmalı).
2. İlk import bitince menüden: **Botanical Garden → 1. Setup Everything**.
   Bu komut sırasıyla:
   - `Assets/Art` altındaki görsellerin import ayarlarını yapar (Sprite, PPU 100, sıkıştırma yok, boyut küçültme yok, pivotlar, karakter/bitki/araç sayfalarının dilimlenmesi). **PNG dosyalarına dokunmaz.**
   - ScriptableObject'leri üretir (`Assets/ScriptableObjects`, `Assets/Resources/GameDatabase.asset`).
   - Prefabları üretir (`Assets/Prefabs`, `Assets/Resources/GameSystems.prefab`).
   - İki sahneyi kurar, NavMesh'i **bake eder ve kaydeder** (`Assets/Scenes/NavMesh_*.asset`), Build Settings'e ekler.
3. `Assets/Scenes/Garden.unity` aç → **Play**.

Komut satırından (Windows, hepsi + exe):

```
"C:\Program Files\Unity\Hub\Editor\6000.4.8f1\Editor\Unity.exe" -batchmode -quit -projectPath "C:\...\BotanicalGarden" -executeMethod BotanicalGarden.EditorTools.BuildScript.SetupAndBuildWindows -logFile build.log
```

## 2. Windows .exe

Menü: **Botanical Garden → 2. Build Windows (x86_64)** → `Builds/Windows/BotanicalGarden.exe` (+ `BotanicalGarden_Data/`, `UnityPlayer.dll` …). Klasörün tamamı gerekir. Paylaşırken `BotanicalGarden_BurstDebugInformation_DoNotShip` klasörünü dışarıda bırakıp geri kalanını zip'le. 1600×900 pencere, yeniden boyutlandırılabilir.
Development build olarak alınır; NavMesh/müşteri teşhis logları `%USERPROFILE%\AppData\LocalLow\Bobo\BotanicalGarden\Player.log` içine yazılır.

## 3. Nasıl oynanır

| Eylem | PC | Mobil |
|---|---|---|
| Yürü | Sol tık zemine / WASD / Oklar | Zemine dokun |
| Etkileşim | Objeye tıkla (oyuncu NavMesh ile yürür, varınca etkileşir) | Objeye dokun |
| Haritayı kaydır | Sürükle | Tek parmakla sürükle |
| Zoom (bahçe 3x yakın başlar) | Fare tekerleği | İki parmak |

Başlangıç haritası (Level 0) yüklenen **Map.png**'dir. Üstündeki arayüz oyunun gerçek arayüzüdür: sol üstte seviye/XP, sağ üstte coin/elmas/ayarlar, solda Siparişler (pano) / Tohumlar (saksı) / Mağaza (tezgah), sağ altta Çanta (envanter) / Çekiç (inşa & genişleme listesi) / Kitap (bitki kataloğu). Haritada: sera kapısı → seraya gir, çiçek tezgahı → mağaza, fide yatağı → Level 1 bahçe saksıları (6), çekiçli inşaat alanı → genişleme listesi, sol alt çitli parsel → Lv4 Açık Yetiştirme Bahçesi, sağ alt çitli parsel → Lv5 Kompost Alanı. Kilitli seralar (Lv10/15/20), harabe ve diğer parseller dokununca bilgi verir.

Döngü: Bahçe → **Seraya Gir** → Çanta → Mobilya → saksıyı **Yerleştir** → saksıya tıkla → tohum ek → **Sula** → büyüyünce **Hasat** → müşteriler (NavMesh) seraya girer, rafları gezer, ürün seçer, kasada sıraya girer → müşteriye ya da kasaya tıkla → diyalogda **Sat** (bazı müşteriler oyuncunun yanına gelip soru sorar). Sipariş panosu (sol üstteki pano butonu) → **Teslim Et** → coin + XP. Seviye 4'te Açık Yetiştirme Bahçesi, seviye 5'te Kompost Alanı açılır.

## 4. Görsel eşlemesi (orijinal dosyalar birebir kopyalandı, yalnızca İngilizce dosya adı verildi)

| Yüklenen dosya | Projede | Kullanım |
|---|---|---|
| Ana Sera.png | Art/Greenhouses/MainGreenhouse_AnaSera.png | Projede hazır (harita kendi serasını içerdiği için bahçede ayrıca kullanılmıyor) |
| Empty_Sera.png | Art/UI/Backgrounds/GreenhouseInterior_Empty.png | Sera iç mekân arka planı (zemin/mobilyalar buradan izlenip NavMesh'e çevrildi) |
| Yeni çiçek tohumları ve temel siparişler.png | Art/Environment/Buildings/SeedShopOrderBoard.png | Projede hazır (mağaza artık haritadaki tezgahta) |
| Saksı Değişimi ve Toprak İstasyonu..png | …/RepotSoilStation.png | Projede hazır; Lv3 saksı değişimi bitki panelinden yapılır, toprak/saksı tezgahtan alınır |
| Açık Yetiştirme Bahçesi..png | …/OpenGrowingGarden.png | Lv4: açılınca haritadaki sol alt parselin üstünde görünür |
| Kompost Alanı.png | …/CompostArea.png | Lv5: açılınca sağ alt parselin üstünde görünür (kompost kutusu) |
| Tropikal Cam Serası / Yeni Sera Alanı / Egzotik nadir Bitki Serası | Art/Greenhouses/ | Projede hazır (haritada kilitli seralar zaten çizili) |
| Plants.png | Art/Plants/Plants_Sheet.png (48 dilim) | Papatya r0c0, Gül r0c1, Sukulent r2c1, Lavanta r0c7, Monstera r3c0 |
| Karakter 1–6.png | Art/Characters/CharacterN_Walk.png | 8 kare × 4 yön yürüyüş; 1 = oyuncu, 2–6 = müşteri |
| Karakterler.png | Art/Characters/Characters_Lineup.png | HUD portresi |
| Tools.png | Art/UI/Icons/Tools_Sheet.png (35 dilim) | Mağaza/envanter ikonları |
| Map.png | Art/Environment/Backgrounds/Map_Level0.png (birebir kopya) | **Başlangıç (Level 0) bahçe haritası.** Yollar/engeller `Map_Level0_Nav.json`'a piksel piksel izlendi |
| Map.png'deki arayüz | Art/UI/HUD/WorkingCopy_HUD_*.png | Haritadaki HUD'dan kesilmiş **çalışma kopyaları** (orijinal dosyaya dokunulmadı). Seviye/coin/elmas rakamlarının yeri boşaltıldı, yerine canlı değer yazılır; XP çubuğu canlı doluyor |
| Dolu_Sera, 16.9 Sera, Arayuz, Referans Görselleri (1–4) | Art/Reference/ | Yalnızca referans (build'e girmez) |
| Budama ve Sukulent Alanı, Büyülü Bitki Serası Atölyesi, Mor Tonlarda Botanik Laboratuvarı, Renkli Dekoratif Saksı Atölyesi, Tohum ve Çoğaltma İstasyonu, Şifalı Bitkiler Hazırlık Tezgâhı | Art/Greenhouses, Art/Environment/Buildings | Projede hazır, MVP sahnesinde henüz yerleştirilmedi (sonraki seviyeler) |

### Placeholder'lar (hepsi `Art/Placeholders/PLACEHOLDER_*.png`, kolayca değiştirilebilir)
- Pencerelerin (Mağaza, Envanter, Siparişler, Ayarlar, Katalog, İnşa) panel/buton zemini – ayrı pencere görseli sağlanmadı; harita arayüzünün renkleri kullanıldı.
- Bitki büyüme aşamaları: olgun bitki sprite'ı küçük ölçekte gösterilir. `PlantData.stageSprites` doldurulunca otomatik kullanılır.
- Konuşma balonu, uyarı işareti, ilerleme çubuğu, kilitli alan çiti.

## 5. Mimari

`Assets/Scripts` (asmdef: `BotanicalGarden`, editor: `BotanicalGarden.Editor`)

- **Core:** `GameManager` (sahne geçişi, kayıt yükleme), `GameClock` (aktif oyun süresi; uygulama arka plandayken durur), `GameEvents` (event hub), `Bootstrap` (her sahne tek başına oynatılabilir)
- **Data (ScriptableObject):** `PlantData`, `ItemData`, `EconomyConfig`, `ExpansionData`, `CharacterSpriteSet`, `GameDatabase`
- **Systems:** `EconomyManager`, `LevelManager`, `InventoryManager`, `PlantManager` (+`PlantState`), `ShopManager`, `OrderManager`, `ExpansionManager`, `SaveManager` (+`SaveData`)
- **Player:** `InputReader` (Input System; repo'daki TouchController/DragAndDrop/PixelTime PlayerController'dan uyarlandı), `PlayerController` (NavMeshAgent), `PlayerInteraction`, `CameraFollow`, `CharacterAnimator`
- **World:** `Interactable`, `PlantController`, `StationInteractable`, `SceneDoor`, `ExpansionZone`, `InfoInteractable`, `SpawnPoint`
- **AI:** `NavMeshManager` (runtime rebake, hedef rezervasyonu, açılışta path self-test), `TargetPoint`, `CustomerAI`, `CustomerStateMachine` (Entering → Browsing → SelectingPlant → WaitingForPlayer → Purchasing → Leaving), `CustomerManager` (spawn, stok rezervasyonu)
- **UI:** `UIManager`, `UIFactory`, `SafeArea`

NavMesh: NavMeshPlus `NavMeshSurface` (X -90° döndürülmüş, XY düzlemi) + `CollectSources2d`, Physics Colliders. Yürünebilir alanlar `Walkable_*` (NavMeshModifier area 0), engeller `Obstacle_*` ve bina siluetleri (area 1 Not Walkable). Waypoint fallback **yok**: ajan NavMesh'te değilse hata loglanır.

## 6. Ekonomi (hepsi `EconomyConfig` ve `PlantData` asset'lerinde)

| Bitki | Tohum | Büyüme | Satış | Su süresi | Işık | Seviye | XP |
|---|---|---|---|---|---|---|---|
| Papatya | 4 | 40 sn | 12 | 35 sn | Parlak | 1 | 3 |
| Gül | 10 | 75 sn | 26 | 45 sn | Parlak | 1 | 5 |
| Sukulent | 8 | 100 sn | 28 | 120 sn | Yarı gölge | 2 | 6 |
| Lavanta | 14 | 130 sn | 40 | 60 sn | Parlak | 2 | 8 |
| Monstera | 30 | 200 sn | 85 | 70 sn | Gölge | 3 | 14 |

Başlangıç 60 coin + 4 papatya + 2 gül tohumu. Sulama 1 coin. Seviye XP: 30 / 90 / 190 / 330. Müşteri: 18–30 sn'de bir, en fazla 3, sabır 75 sn, bahşiş %0–20 (+dekor başına %3). Sipariş ödülü = satış × 1.5. Açık Bahçe: Lv4, 200 coin, 2 Ahşap Sandık. Kompost: Lv5, 400 coin, 2 Toprak Torbası, 2 Ahşap Sandık.

## 7. Kayıt

`Application.persistentDataPath/botanical_save.json` (+ `.bak`), 20 sn'de bir, sahne geçişinde, arka plana alınca ve çıkışta. Seviye, XP, coin, gem, envanter, bitki spot/konum/tür/büyüme/sağlık/su/toprak, açılan alanlar, aktif ve tamamlanan siparişler kaydedilir. Ayarlar → İlerlemeyi Sıfırla.


## 8. Yeni içerik (Arayuz.png, Plants.png, Tools.png, mekanlar)

- **Harita:** `WorkingCopy_Map_Level0_NoHUD.png` = Map.png'nin çalışma kopyası; harita kaydığı için üzerine çizili arayüz, yakındaki orman dokusuyla dolduruldu. Orijinal Map.png değişmedi (`Map_Level0.png` birebir kopya).
- **Pencereler:** Mağaza / Envanter / Siparişler / diğer pencereler `Art/UI/Windows/WorkingCopy_UI_*.png` parçalarıyla çizilir (Arayuz.png'den kesildi; içi boş hücre/sekme/satır için yalnızca iç kısım krem renkle dolduruldu).
- **Bitkiler:** Plants.png'deki 48 bitkinin hepsi satılabilir; seviye 1'den 18'e kadar açılır.
- **Aletler:** Tools.png ikonları bitki eylemlerinde (sula, hasat, tara, ilaçla, saksı, gübre) ve mağazada; Eldiven, Püskürtücü ve Budama Makası gerçek etki verir.
- **Mekanlar:** 11 mekan görseli mağazanın *Mekanlar* sekmesinde; seviye gelince satın alınır ve haritadaki yerinde belirir (Lv2 Tohum Dükkanı … Lv20 Egzotik Sera). Her birinin küçük bir bonusu var (büyüme, bahşiş, XP, tohum).

## 9. Sera yerleştirme, sabit kasa ve müşteri diyaloğu

Ayrıntılı ve öğretici anlatım (her tekniğin hocanın hangi örneğinden geldiği): **[Docs/OGRENME_NOTLARI.md](Docs/OGRENME_NOTLARI.md)**

- **Yeni görseller:** Sera arka planı `Art/UI/Backgrounds/GreenhouseInterior_Empty_Yeni.png` (Empty_Sera_Yeni.png'nin birebir kopyası), harita `Art/Environment/Backgrounds/Map_Level0_Yeni.png` (Map_Yeni.png'nin birebir kopyası) ve kayan harita için HUD'u yamalanmış çalışma kopyası `WorkingCopy_Map_Level0_Yeni_NoHUD.png`. Eski görseller silinmedi, yedek olarak duruyor.
- **Katmanlar:** Background, Floor, Environment, Furniture, Characters, Foreground, Effects, UI. Karakterler, mobilyalar, saksılar ve görsellerden kesilen nesneler (sera binası, fenerler, kiraz ağacı, kasa tezgahı) aynı Y-sıralı **Characters** katmanında, ayak hizasına göre sıralanır.
- **Sera boş başlar.** Yeni oyunda envantere 2 saksı + 1 bitki tezgahı gelir. Eski kayıttaki sabit saksılardaki bitkiler envantere iade edilir (tohum, hasada hazırsa ürün).
- **Yerleştirme:** Çanta → *Mobilya* sekmesi → **Yerleştir** → obje parmağı / fareyi takip eder ve ızgaraya oturur → yeşil = konabilir, kırmızı = konamaz → **Onayla**. Yerleşmiş objeye dokun: **Taşı / Döndür / Kaldır**. Ya da objeye 0.6 sn basılı tut (taşıma). Saksıdaki bitki panelinde de *Taşı* var. PC kısayolları: R döndür, Enter onayla, Esc iptal, Delete kaldır. Kasa ve sıra alanına, kapı koridoruna, başka objelerin ve karakterlerin üstüne konamaz. Kapıdan kasaya yolu kapatan yerleşim geri alınır. Sera kapasitesi: 6 + seviye başına 2.
- **Sabit kasa:** Kapının solundaki tezgah (görseldeki haliyle). Taşınamaz, yerleştirme sisteminin parçası değil. Müşteriler önünde sıraya girer. Kasaya ya da öndeki müşteriye dokununca kasa diyaloğu açılır.
- **Oyuncuya yaklaşan müşteri:** Serada %30, bahçede %60 ihtimalle müşteri oyuncunun yanına gelir ve "..." balonuyla bekler. Ona dokununca aynı diyalog ve satış sistemi açılır. Konuşurken müşterinin NavMesh hareketi durur, bitince kaldığı davranışa döner.
- **Diyaloglar:** `Assets/ScriptableObjects/Dialogues/` (ScriptableObject). Stokta olmayan ürün istenirse stoktaki başka bir ürün önerilir (*Sat / Vazgeç*).
- **Yer tutucular:** Raf, tezgah, sergi masası ve depo rafı için özel çizim olmadığından `Art/Placeholders/PLACEHOLDER_Furniture_*.png` basit yer tutucuları kullanılıyor. Saksılar ve dekorlar Tools.png ikonlarıdır.
