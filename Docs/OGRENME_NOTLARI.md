# Öğrenme Notları: Sera Yerleştirme, Müşteri Diyaloğu ve Performans

Bu belge, bu güncellemede kullanılan her tekniği şu sırayla anlatır: **hocanın hangi örneğinden geldi**, **nasıl çalışıyor**, **neden burada uygun**, **projede nerede**.
Hocanın projeleri sadece okundu (`Desktop/BOTONİCA/TEACHER'S UNITY PROJECTS`), hiçbir dosyası değiştirilmedi veya kopyalanmadı.
Bir tekniğin "hocadan geldiği" sadece o dosya gerçekten incelendiyse yazıldı.

---

## 1. Object Pooling (müşteriler ve coin yazıları)

- **Hocanın örneği:** `OOP Project/Assets/Scripts/Pool/BulletPoolManager.cs` ve `PooledBullet.cs`.
  `UnityEngine.Pool.ObjectPool<T>` kuruluyor: `createFunc`, `actionOnGet`, `actionOnRelease`, `actionOnDestroy`, `collectionCheck`, `defaultCapacity`, `maxSize`. Mermi kendi havuzunu `SetPool` ile tanıyor ve işi bitince `pool.Release(this)` diyor.
- **Nasıl çalışıyor:** `Get()` havuzda kapalı bir obje varsa onu açar, yoksa `createFunc` ile yeni oluşturur. `Release()` objeyi yok etmez, kapatıp havuza koyar. Havuz `maxSize`'dan fazla tutmaz, fazlası `actionOnDestroy` ile silinir.
- **Neden uygun:** Müşteriler gelip gidiyor (her biri NavMeshAgent, Animator ve collider taşıyan büyük bir obje). Her seferinde `Instantiate` + `Destroy` hem CPU harcar hem de GC (çöp toplayıcı) takılmalarına yol açar. Mobilde bu takılma hissedilir.
- **Projede:**
  - `Assets/Scripts/AI/CustomerManager.cs`: `_customerPool` (müşteri) ve `_popupPool` (satış sonrası "+25" yazısı).
  - `Assets/Scripts/AI/CustomerAI.cs`: `SetPool`, `OnSpawned` (havuzdan çıkınca durumunu sıfırlar, `Warp` ile kapıya ışınlanır), `ReturnToPool` (Destroy yerine).
  - `Assets/Scripts/World/CoinPopup.cs`: hocanın `PooledBullet` ile aynı yapı.

## 2. NonAlloc fizik sorguları

- **Hocanın örneği:** `OOP Project/Assets/Scripts/Debugger/OptimizedPhysicsAndUI.cs`.
  `Physics.RaycastNonAlloc` önceden ayrılmış bir `RaycastHit[]` dizisiyle çağrılıyor ve transform önbelleğe alınıyor (`_cachedTransform`).
- **2D karşılığı:** Unity 6'da `Physics2D.OverlapPointNonAlloc` ve `OverlapBoxNonAlloc` eskidi (obsolete). Yerine aynı fikirle çalışan `Physics2D.OverlapPoint(nokta, ContactFilter2D, Collider2D[])` ve `Physics2D.OverlapBox(..., ContactFilter2D, Collider2D[])` kullanıldı: sonuç dizisi bir kere oluşturulur, her çağrıda tekrar kullanılır.
- **Neden uygun:** Eskiden her dokunuşta `OverlapPointAll` yeni bir dizi oluşturuyordu. Yerleştirme modunda ise obje her hücre değiştirdiğinde çakışma kontrolü yapılıyor. İkisi de sık çalışan kod.
- **Projede:** `Player/PlayerInteraction.cs` (`_pickHits`), `World/PlacementSystem.cs` (`_hits`, `CanPlaceAt`).

## 3. Fizik optimizasyonu (Rigidbody2D, katman matrisi)

- **Hocanın örneği:** `OptimizedPhysicsAndUI.cs`'deki önbellekleme ve az sorgu fikri. Katman matrisi ayrıca Unity'nin 2D fizik kuralıdır (hocanın reposunda doğrudan bir örneği yok).
- **Nasıl çalışıyor:**
  - Hareket eden bir collider'ın Rigidbody2D'si yoksa Box2D onu "statik" sayar ve her hareket ettiğinde yeniden kurar. Karakterlere **kinematic Rigidbody2D** eklendi.
  - Bu oyunda fiziksel çarpışma yok, sadece sorgular var. Bu yüzden Characters ↔ Characters, Characters ↔ Placeable, Placeable ↔ Placeable çarpışmaları kapatıldı.
- **Projede:** `Editor/SceneBuilder.cs` (`BuildCharacterPrefab`, `SetupPhysicsMatrix`), `Core/GameManager.cs` (`ApplyPerformanceSettings`, oyun başında da uygulanır).

## 4. UI optimizasyonu (nested canvas, tekrar kullanılan butonlar)

- **Hocanın örneği:** `OptimizedPhysicsAndUI.cs`: metin her karede değil, sadece değişince güncelleniyor (`SetText`).
- **Nasıl çalışıyor:** Bir Canvas içindeki tek bir metin değişse bile Unity o canvas'ın tamamını yeniden oluşturur (rebuild). Diyalog penceresi ve yerleştirme çubuğu **kendi alt Canvas'larında** duruyor: değiştiklerinde sadece kendileri yeniden çizilir, HUD etkilenmez. Kapalıyken `Canvas.enabled = false` yapılıyor (GameObject'i kapatıp açmaktan ucuz). Diyalog seçenek butonları bir kere oluşturulup tekrar kullanılıyor.
- **Projede:** `UI/DialogueUI.cs`, `World/PlacementSystem.cs` (`BuildBar`).

## 5. Gelişmiş Input System (Hold etkileşimi, kodla tanımlanan aksiyonlar)

- **Hocanın örnekleri:**
  - `Performance/Assets/Scripts/AdvancedInputController.cs`: `Hold(duration=1.2)` ve `MultiTap` etkileşimleri, `SwitchCurrentActionMap("UI"/"Player")`.
  - `PixelTime/Assets/Scripts/TileBuildingManager.cs`: InputAction'lar kodda `new InputAction(...)` ile tanımlanıyor.
- **Nasıl çalışıyor:**
  - Yerleşmiş bir objeye **0.6 saniye basılı tutunca** taşıma modu açılır: `new InputAction("HoldToMove", binding: "<Pointer>/press", interactions: "hold(duration=0.6)")`. `<Pointer>` hem fareyi hem dokunmayı kapsar, yani PC ve mobilde aynı kod çalışır.
  - Klavye kısayolları: R = döndür, Enter = onayla, Esc = iptal, Delete = kaldır.
  - Diyalog açıkken oyuncu yürümesin diye `InputReader.GameplayEnabled = false` yapılıyor. Bu, hocanın action map değiştirme fikrinin basit hali.
- **Projede:** `World/PlacementSystem.cs` (Awake), `Player/InputReader.cs` (`GameplayEnabled`, `PointerPosition`, `PointerHeld`).

## 6. Grid ile yerleştirme ve yeşil/kırmızı hayalet önizleme

- **Hocanın örneği:** `PixelTime/Assets/Scripts/TileBuildingManager.cs`: `WorldToCell` ile ızgaraya oturtma, hayalet önizlemeyi yeşil/kırmızı boyama, yerleşimi JSON olarak kaydetme (orada PlayerPrefs).
- **Nasıl çalışıyor:** `Grid` bileşeni (hücre 0.25 birim) dünya konumunu hücreye çevirir (`WorldToCell`, `CellToWorld`). Obje parmağı veya fareyi takip eder ve hücreye oturur. Her hücre değişiminde kontrol edilir:
  1. Ayak izinin köşeleri düzenlenebilir zeminde mi (`PolygonCollider2D.OverlapPoint`)?
  2. Başka obje, yasak bölge (kasa ve sıra alanı, kapı koridoru) veya karakterle çakışıyor mu (`OverlapBox` + Placeable/Characters katman filtresi)?
  3. Onaydan sonra NavMesh arka planda yeniden hesaplanır ve kapıdan kasaya yol açık mı diye bakılır. Yol kapandıysa yerleşim geri alınır.
- **Kayıt:** Yerleşimler `SaveData.placedObjects` listesine yazılır (SaveManager JSON).
- **Projede:** `World/PlacementSystem.cs`, `World/PlacedObject.cs`, `Data/PlaceableData.cs`, `Systems/SaveManager.cs`.

## 7. ScriptableObject ile veri (diyaloglar, yerleştirilebilir objeler)

- **Hocanın örneği:** `OOP Project/Assets/Scripts/ScriptableObjects/ItemDataSO.cs` ve ondan türeyen `PotionDataSO` / `WeaponDataSO`.
- **Nasıl çalışıyor:**
  - `PlaceableData : ItemData`: saksı, raf ve dekor normal bir eşya gibi mağazada satılır ve envantere girer. Ek olarak prefab, ayak izi (hücre), bitki yuvası sayısı, depo bonusu ve dekor bilgisi taşır.
  - `CustomerDialogueData`: soru, bağlam (kasa / oyuncunun yanı) ve seçenekler (metin, aksiyon, önerilen bitki, müşterinin cevabı). Her müşteri için ayrı script yazılmaz: davranış kodda, metin asset'te durur.
- **Projede:** `Data/PlaceableData.cs`, `Data/CustomerDialogueData.cs`, `Editor/DataAssetBuilder.cs` (asset'leri oluşturur), `Assets/ScriptableObjects/Dialogues/`.

## 8. Enum durum makinesi (müşteri)

- **Hocanın örneği:** `OOP Project/Assets/Scripts/Enemies/BaseEnemy.cs`: enum + `switch` ile durum makinesi.
- **Nasıl çalışıyor:** `CustomerState { Entering, Browsing, ApproachingPlayer, WaitingForPlayer, Talking, SelectingPlant, Purchasing, Leaving }`. `Update` içindeki `switch` her durumda ne yapılacağını söyler. Konuşma sırasında `NavMeshAgent.isStopped = true` olur, konuşma bitince müşteri doğru duruma döner: satın aldıysa çıkar, almadıysa gezinmeye veya kasaya döner.
- **Projede:** `AI/CustomerStateMachine.cs`, `AI/CustomerAI.cs`.

## 9. Olay (event) sistemi

- **Hocanın örneği:** `OOP Project/Assets/Scripts/Events/GameEvent.cs`: statik olay merkezi, OnEnable'da abone ol, OnDisable'da çık.
- **Projede:** `Core/GameEvents.cs`'e `PlacementChanged` eklendi.

## 10. Önbellekleme ve gereksiz işi azaltma

- **Hocanın örneği:** `OOP Project/Assets/Scripts/Debugger/ProfillerBencMarkTest.cs`: cached transform, `CompareTag`, StringBuilder.
- **Projede:**
  - `CameraFollow.cs`: oyuncunun NavMeshAgent'ı her karede `GetComponent` ile aranmıyor, bir kere alınıp saklanıyor.
  - `CustomerAI.cs`: oyuncuya yaklaşırken yol her karede değil 0.4 saniyede bir hesaplanıyor. "Konuşabilirsin" göstergesi saniyede 4 kez kontrol ediliyor.
  - `NavMeshManager.cs`: LINQ yerine tekrar kullanılan bir liste (`_scratch`), her rezervasyonda çöp oluşmuyor.

## 11. Mobil / PC performans ayarları

- **Hocanın örneği:** `Performance` projesi, platforma göre ayar fikri.
- **Projede:** `Core/GameManager.cs` → `ApplyPerformanceSettings`. Mobilde 60 FPS hedefi, vSync kapalı ve ekran kararmıyor. PC'de vSync açık, ekran hızına kilitli.

---

## 2D URP'ye uymadığı için zorlanmayan teknikler

| Teknik | Hocanın örneği | Neden burada kullanılmadı |
|---|---|---|
| **GPU Instancing** | `InstancedCubeMat` (instancing açık materyal) | 2D URP'de SpriteRenderer'lar zaten **SRP Batcher / dinamik batching** ile birleştiriliyor. Sprite materyalinde GPU instancing seçeneği yok; zorlamak hiçbir şey kazandırmaz. |
| **MaterialPropertyBlock** | `BatchingAndPropertyBlockDemo.cs` (MeshRenderer rengi) | SpriteRenderer'ın rengi (`SpriteRenderer.color`) zaten **vertex rengi** olarak gider ve batching'i bozmaz. Yeşil/kırmızı hayalet bu yüzden `color` ile boyanıyor. MaterialPropertyBlock kullanmak SpriteRenderer'da batching'i bozabilir. |
| **Lightmapping** | `OOP Project/Scenes/New Scene` (baked lightmap) | URP 2D Renderer'da baked GI / lightmap yok. Işık zaten boyalı görselin içinde, sahnede tek bir Global Light 2D var. |
| **Distance culling / LOD** | `CullingMonitorAndDynamicLOD.cs` | Kamera görüntü dışındaki sprite'ları zaten çizmiyor (frustum culling). Sahneler küçük olduğu için ek LOD gerekmiyor. |

---

## Katmanlı çizim (Sorting Layers) özeti

Sıralama: `Background, Floor, Default, Environment, Furniture, Characters, Foreground, Effects, UI`.

- **Kural:** Unity önce Sorting Layer'a, sonra Order in Layer'a, en son Y eksenine bakar (Renderer2D: Custom Axis 0,1,0). Önünden ve arkasından geçilebilen her şey (karakterler, yerleştirilen mobilyalar, saksılar, kasa tezgahı ve haritadaki sera binası, fener, ağaç kesitleri) **aynı "Characters" katmanında** durur ve kökteki **Sorting Group**'un ayak hizasına göre sıralanır. Karakterlere yüksek Order verilmedi.
- **Kesitler (occluder):** Görsellerden piksel değiştirilmeden kesildi (`Assets/Art/Environment/Occluders/`). Kökleri nesnenin zemin çizgisinde (`Occluders_Yeni.json` → `sortY`). Kasa tezgahı çapraz durduğu için iki parça: sol uç öndedir, sağ uç daha geridedir.
- **Konuşma balonu:** Karakterin içinde ama kendi Sorting Group'u `sortAtRoot` ile Effects katmanında, böylece başka bir karakterin arkasında kalmaz.
- **UI:** Canvas "UI" katmanında, dünya sıralamasından bağımsız.
- **Yer tutucular:** Raf, tezgah, sergi masası ve depo rafı için özel çizim yoktu. `Assets/Art/Placeholders/PLACEHOLDER_Furniture_*.png` basit ahşap yer tutucularıdır. Gerçek çizimler aynı isimle değiştirilebilir. Saksılar ve dekorlar verilen Tools.png ikonlarını kullanır.
