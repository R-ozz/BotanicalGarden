using System.Collections.Generic;
using System.IO;
using BotanicalGarden.Data;
using UnityEditor;
using UnityEngine;
using static BotanicalGarden.EditorTools.AssetImportSetup;

namespace BotanicalGarden.EditorTools
{
    /// <summary>Creates / updates every ScriptableObject (plants, items, economy, expansions, characters, database).</summary>
    public static class DataAssetBuilder
    {
        const string SO = "Assets/ScriptableObjects";
        public const string PlantsSheet = "Assets/Art/Plants/Plants_Sheet.png";
        public const string ToolsSheet = "Assets/Art/UI/Icons/Tools_Sheet.png";

        static Sprite Plant(int r, int c) => Sub(PlantsSheet, $"Plants_Sheet_r{r}_c{c}");
        public static Sprite Tool(int r, int c) => Sub(ToolsSheet, $"Tools_Sheet_r{r}_c{c}");

        /// <summary>Yer tutucu mobilya çizimi (PLACEHOLDER_Furniture_<id>.png). Yoksa null.</summary>
        static Sprite FurnitureArt(string id) => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Placeholders/PLACEHOLDER_Furniture_{id}.png");

        static T Asset<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                a = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(a, path);
            }
            return a;
        }

        [MenuItem("Botanical Garden/Steps/B. Create Data Assets")]
        public static GameDatabase Run()
        {
            var eco = Asset<EconomyConfig>($"{SO}/Config/EconomyConfig.asset");
            EditorUtility.SetDirty(eco);

            var items = new List<ItemData>();
            ItemData Item(string id, string name, ItemCategory cat, Sprite icon, int buy, int sell, int lvl, bool tool = false, string desc = "")
            {
                var it = Asset<ItemData>($"{SO}/Items/{cat}/Item_{id}.asset");
                it.id = id; it.displayName = name; it.category = cat; it.icon = icon; it.buyPrice = buy; it.sellPrice = sell;
                it.unlockLevel = lvl; it.isTool = tool; it.description = desc;
                EditorUtility.SetDirty(it);
                items.Add(it);
                return it;
            }

            // ----- plants: (id, name, plantsheet row/col, seed icon, seedCost, grow s, sell, water s, light, lvl, xp)
            var plants = new List<PlantData>();
            PlantData MakePlant(string id, string name, Sprite art, Sprite seedIcon, int seedCost, float grow, int sell,
                                float water, LightPreference light, int lvl, int xp, Vector2Int yield)
            {
                var p = Asset<PlantData>($"{SO}/Plants/Plant_{id}.asset");
                p.id = id; p.displayName = name; p.matureSprite = art;
                p.seedCost = seedCost; p.growingDuration = grow; p.sellingPrice = sell;
                p.waterRequirementSeconds = water; p.lightPreference = light; p.unlockLevel = lvl; p.xpOnHarvest = xp;
                p.maxHealth = 100; p.harvestYield = yield; p.seedReturnChance = 0.25f;
                p.seedItem = Item("seed_" + id, name + " Tohumu", ItemCategory.Seed, seedIcon, seedCost, 0, lvl);
                p.productItem = Item("flower_" + id, name, ItemCategory.Product, art, 0, sell, lvl);
                p.seedItem.plant = p; p.productItem.plant = p;
                EditorUtility.SetDirty(p);
                plants.Add(p);
                return p;
            }

            // ----- the 48 sellable plants of Plants.png (8 x 6 sheet), unlocked over levels 1..18
            var seedGeneric = Tool(2, 4);
            var seedDaisy = Tool(2, 0); var seedLavender = Tool(2, 1); var seedHerb = Tool(2, 3);
            // kind: F flower, S succulent/cactus, L foliage, H herb, T tree/shrub
            var table = new (string id, string name, int r, int c, int lvl, char kind)[]
            {
                ("daisy", "Papatya", 0, 0, 1, 'F'), ("rose", "Gül", 0, 1, 1, 'F'), ("tulip", "Lale", 0, 2, 1, 'F'),
                ("hydrangea", "Ortanca", 0, 3, 3, 'F'), ("pansy", "Hercai Menekşe", 0, 4, 1, 'F'), ("lily", "Zambak", 0, 5, 4, 'F'),
                ("carnation", "Karanfil", 0, 6, 2, 'F'), ("lavender", "Lavanta", 0, 7, 2, 'F'),
                ("begonia", "Begonya", 1, 0, 3, 'F'), ("hibiscus", "Hibiskus", 1, 1, 5, 'F'), ("sunflower", "Ayçiçeği", 1, 2, 3, 'F'),
                ("marigold", "Kadife Çiçeği", 1, 3, 2, 'F'), ("echinacea", "Ekinezya", 1, 4, 6, 'F'), ("gardenia", "Gardenya", 1, 5, 7, 'F'),
                ("impatiens", "Cam Güzeli", 1, 6, 4, 'F'), ("morning_glory", "Gündüz Sefası", 1, 7, 6, 'F'),
                ("aloe", "Aloe Vera", 2, 0, 4, 'S'), ("succulent", "Sukulent", 2, 1, 2, 'S'), ("haworthia", "Zebra Kaktüsü", 2, 2, 5, 'S'),
                ("jade", "Yeşim Bitkisi", 2, 3, 6, 'S'), ("string_of_pearls", "İnci Dizisi", 2, 4, 8, 'S'), ("sedum", "Sedum", 2, 5, 7, 'S'),
                ("lithops", "Canlı Taş", 2, 6, 9, 'S'), ("purple_echeveria", "Mor Ekeverya", 2, 7, 10, 'S'),
                ("monstera", "Monstera", 3, 0, 3, 'L'), ("aglaonema", "Aglaonema", 3, 1, 8, 'L'), ("areca", "Areka Palmiyesi", 3, 2, 9, 'L'),
                ("bird_of_paradise", "Cennet Kuşu", 3, 3, 12, 'L'), ("rubber_plant", "Kauçuk", 3, 4, 10, 'L'), ("dieffenbachia", "Difenbahya", 3, 5, 11, 'L'),
                ("monstera_adansonii", "Delikli Monstera", 3, 6, 13, 'L'), ("anthurium", "Antoryum", 3, 7, 12, 'L'),
                ("french_lavender", "Fransız Lavantası", 4, 0, 5, 'H'), ("basil", "Fesleğen", 4, 1, 2, 'H'), ("rosemary", "Biberiye", 4, 2, 4, 'H'),
                ("mint", "Nane", 4, 3, 3, 'H'), ("thyme", "Kekik", 4, 4, 5, 'H'), ("sage", "Adaçayı", 4, 5, 6, 'H'),
                ("oregano", "Mercanköşk", 4, 6, 7, 'H'), ("chamomile", "Tıbbi Papatya", 4, 7, 8, 'H'),
                ("bonsai", "Bonsai", 5, 0, 18, 'T'), ("lemon_tree", "Limon Ağacı", 5, 1, 14, 'T'), ("olive_tree", "Zeytin Ağacı", 5, 2, 15, 'T'),
                ("japanese_maple", "Japon Akçaağacı", 5, 3, 17, 'T'), ("boxwood", "Şimşir", 5, 4, 13, 'T'), ("ivy", "Sarmaşık", 5, 5, 9, 'L'),
                ("cactus", "Kaktüs", 5, 6, 11, 'S'), ("orchid", "Orkide", 5, 7, 16, 'F'),
            };
            // hand-tuned values kept for the original five (seed, grow, sell, water, xp)
            var tuned = new Dictionary<string, (int seed, float grow, int sell, float water, int xp)>
            {
                { "daisy", (4, 40f, 12, 35f, 3) }, { "rose", (10, 75f, 26, 45f, 5) }, { "succulent", (8, 100f, 28, 120f, 6) },
                { "lavender", (14, 130f, 40, 60f, 8) }, { "monstera", (30, 200f, 85, 70f, 14) },
            };
            var byId = new Dictionary<string, PlantData>();
            foreach (var t in table)
            {
                float growK = t.kind == 'S' ? 1.3f : t.kind == 'L' ? 1.3f : t.kind == 'T' ? 1.6f : t.kind == 'H' ? 0.9f : 1f;
                float water = t.kind == 'S' ? 120f : t.kind == 'L' ? 70f : t.kind == 'T' ? 90f : t.kind == 'H' ? 45f : 40f;
                var light = t.kind == 'L' ? LightPreference.Shade : (t.kind == 'S' || t.kind == 'T') ? LightPreference.Partial : LightPreference.Bright;
                int seed = Mathf.RoundToInt(4f * Mathf.Pow(1.28f, t.lvl - 1));
                float grow = Mathf.Round((40f + 14f * (t.lvl - 1)) * growK);
                int sell = Mathf.RoundToInt(seed * 2.4f + 6f + t.lvl * 1.5f);
                int xp = 2 + t.lvl + (t.kind == 'T' ? 3 : 0);
                if (tuned.TryGetValue(t.id, out var v)) { seed = v.seed; grow = v.grow; sell = v.sell; water = v.water; xp = v.xp; }
                var icon = t.id == "daisy" ? seedDaisy : (t.id == "lavender" || t.id == "french_lavender") ? seedLavender : t.kind == 'H' ? seedHerb : seedGeneric;
                var yield = t.kind == 'T' || t.kind == 'L' ? new Vector2Int(1, 1) : new Vector2Int(1, 2);
                byId[t.id] = MakePlant(t.id, t.name, Plant(t.r, t.c), icon, seed, grow, sell, water, light, t.lvl, xp, yield);
            }
            var daisy = byId["daisy"];

            // ----- shop items (icons from Tools.png)
            var soil = Item("soil_bag", "Toprak Torbası", ItemCategory.Supply, Tool(2, 5), 12, 0, 3, false, "Saksı değiştirirken toprağı yeniler.");
            var fert = Item("fertilizer", "Gübre", ItemCategory.Supply, Tool(3, 5), 35, 0, 5, false, "Büyümeyi %30 hızlandırır. Kompostta bedava üretilir.");
            var crate = Item("planter_crate", "Ahşap Sandık", ItemCategory.Material, Tool(4, 5), 25, 0, 3, false, "Genişleme malzemesi.");
            Item("pot_terracotta", "Toprak Saksı", ItemCategory.Pot, Tool(3, 0), 10, 0, 3, false, "Saksı değiştirmek için.");
            Item("pot_cream", "Krem Saksı", ItemCategory.Pot, Tool(3, 1), 18, 0, 3, false, "Saksı değiştirmek için (şık).");
            Item("tool_watering_can", "Sulama Kabı", ItemCategory.Tool, Tool(0, 0), 0, 0, 1, true, "Bitkileri sular.");
            Item("tool_scanner", "Bitki Tarayıcı", ItemCategory.Tool, Tool(4, 3), 0, 0, 1, true, "Bitki durumunu gösterir.");
            Item("tool_spray", "İlaç Spreyi", ItemCategory.Tool, Tool(0, 2), 45, 0, 2, true, "Zararlıları temizler.");
            Item("tool_gloves", "Bahçe Eldiveni", ItemCategory.Tool, Tool(1, 5), 70, 0, 2, true, "Zararlıların verdiği hasar yarıya iner.");
            Item("tool_mister", "Püskürtücü", ItemCategory.Tool, Tool(0, 3), 90, 0, 3, true, "Sulama %25 daha uzun dayanır.");
            Item("tool_shears", "Budama Makası", ItemCategory.Tool, Tool(0, 4), 120, 0, 4, true, "Hasatta %30 şansla +1 ürün.");
            // ----- yerleştirilebilir objeler (seraya konur). Eski deco_* id'leri korunur: eski kayıttaki dekorlar kaybolmaz.
            PlaceableData Placeable(string id, string name, ItemCategory cat, Sprite icon, int buy, int lvl, Vector2Int footprint,
                                    int slots, bool deco, bool potArt, int storage, string desc)
            {
                // Eski sürümde deco_* düz ItemData idi (Items/Decoration). Aynı id iki kez listelenmesin diye eski asset silinir.
                string old = $"{SO}/Items/Decoration/Item_{id}.asset";
                if (AssetDatabase.LoadAssetAtPath<ScriptableObject>(old) != null) AssetDatabase.DeleteAsset(old);
                var p = Asset<PlaceableData>($"{SO}/Items/Placeables/Item_{id}.asset");
                p.id = id; p.displayName = name; p.category = cat; p.icon = icon; p.buyPrice = buy; p.sellPrice = 0;
                p.unlockLevel = lvl; p.isTool = false; p.description = desc;
                p.footprint = footprint; p.plantSlots = slots; p.isDecoration = deco; p.hideArtWhenPlanted = potArt; p.storageBonus = storage;
                EditorUtility.SetDirty(p);
                items.Add(p);
                return p;
            }
            var furnitureIcon = FurnitureArt("place_shelf");
            Placeable("place_pot_terracotta", "Toprak Saksı (Yer)", ItemCategory.Furniture, Tool(3, 0), 15, 1, new Vector2Int(2, 1), 1, false, true, 0, "Seraya koy, içine 1 bitki ek.");
            Placeable("place_pot_cream", "Krem Saksı (Yer)", ItemCategory.Furniture, Tool(3, 1), 25, 2, new Vector2Int(2, 1), 1, false, true, 0, "Seraya koy, içine 1 bitki ek.");
            Placeable("place_bench", "Bitki Tezgahı", ItemCategory.Furniture, FurnitureArt("place_bench"), 60, 1, new Vector2Int(7, 2), 3, false, false, 0, "3 bitkilik tezgah.");
            Placeable("place_display", "Sergi Masası", ItemCategory.Furniture, FurnitureArt("place_display"), 70, 2, new Vector2Int(5, 2), 2, false, false, 0, "2 bitkilik küçük masa.");
            Placeable("place_shelf", "Bitki Rafı", ItemCategory.Furniture, furnitureIcon, 120, 3, new Vector2Int(6, 2), 4, false, false, 0, "İki katlı raf: 4 bitki.");
            Placeable("place_storage", "Depo Rafı", ItemCategory.Furniture, FurnitureArt("place_storage"), 150, 3, new Vector2Int(5, 2), 0, false, false, 10, "Depo kapasitesi +10.");
            Placeable("deco_flower_basket", "Çiçek Sepeti", ItemCategory.Decoration, Tool(4, 6), 80, 2, new Vector2Int(2, 1), 0, true, false, 0, "Dekor: yerleştirince müşteri bahşişi +%3.");
            Placeable("deco_seed_jar", "Tohum Kavanozu", ItemCategory.Decoration, Tool(3, 6), 60, 2, new Vector2Int(2, 1), 0, true, false, 0, "Dekor: yerleştirince müşteri bahşişi +%3.");
            Placeable("deco_planter_box", "Ahşap Saksılık", ItemCategory.Furniture, Tool(3, 2), 100, 3, new Vector2Int(4, 2), 2, false, false, 0, "2 bitkilik ahşap saksılık.");
            Placeable("deco_hanging_basket", "Sarkan Sepet", ItemCategory.Decoration, Tool(3, 3), 120, 3, new Vector2Int(2, 1), 0, true, false, 0, "Dekor: yerleştirince müşteri bahşişi +%3.");
            Placeable("deco_lantern_sign", "Bitki Kitabı", ItemCategory.Decoration, Tool(4, 2), 150, 4, new Vector2Int(2, 1), 0, true, false, 0, "Dekor: yerleştirince müşteri bahşişi +%3.");
            Placeable("deco_crate", "Ahşap Kasa", ItemCategory.Decoration, Tool(4, 5), 40, 1, new Vector2Int(3, 2), 0, true, false, 0, "Dekor: yerleştirince müşteri bahşişi +%3.");

            // ----- places: the provided building images, bought in the shop ("Mekanlar") and shown on their map spot
            var places = new List<ExpansionData>();
            ExpansionData Place(string id, string name, string art, int lvl, int cost, ItemAmount[] mats, string desc,
                                float growth = 0, float tip = 0, float xp = 0, float seedRet = 0)
            {
                var e = Asset<ExpansionData>($"{SO}/Expansions/Expansion_{id}.asset");
                e.id = id; e.displayName = name; e.requiredLevel = lvl; e.coinCost = cost;
                e.requiredMaterials = mats ?? new ItemAmount[0]; e.description = desc; e.art = Single(art);
                e.growthBonus = growth; e.tipBonus = tip; e.xpBonus = xp; e.seedReturnBonus = seedRet;
                EditorUtility.SetDirty(e);
                places.Add(e);
                return e;
            }
            const string B = "Assets/Art/Environment/Buildings/", G = "Assets/Art/Greenhouses/";
            Place("seed_shop", "Tohum Dükkanı ve Sipariş Panosu", B + "SeedShopOrderBoard.png", 2, 120, null,
                  "Şelalenin yanındaki kütüklerin yerine kurulur. Sipariş panosu ve tohum rafı. Müşteri bahşişi +%5.", tip: 0.05f);
            Place("repot_station", "Saksı Değişimi ve Toprak İstasyonu", B + "RepotSoilStation.png", 3, 150, null,
                  "Sol parsele kurulur. Toprak ve saksı burada; bitkiler %5 hızlı büyür.", growth: 0.05f);
            Place("open_garden", "Açık Yetiştirme Bahçesi", B + "OpenGrowingGarden.png", 4, 200, new[] { new ItemAmount { item = crate, amount = 2 } },
                  "Sol alttaki çitli parsel: açık alanda 4 yeni yetiştirme yeri. Parsele giden yol açılır.");
            Place("compost", "Kompost Alanı", B + "CompostArea.png", 5, 400,
                  new[] { new ItemAmount { item = soil, amount = 2 }, new ItemAmount { item = crate, amount = 2 } },
                  "Sağ alttaki çitli parsel, ilk bahçe genişlemesi: kompost kutusu (2 ürün → 1 gübre) ve 2 yeni saksı.");
            Place("seed_propagation", "Tohum ve Çoğaltma İstasyonu", B + "SeedPropagationStation.png", 6, 600, null,
                  "İnşaat alanına kurulur. Hasatta tohum geri gelme şansı +%15.", seedRet: 0.15f);
            Place("pruning_succulent", "Budama ve Sukulent Alanı", B + "PruningSucculentArea.png", 7, 800, null,
                  "Eski harabenin yerine kurulur. Bitkiler %10 hızlı büyür.", growth: 0.10f);
            Place("pot_workshop", "Renkli Dekoratif Saksı Atölyesi", B + "DecorativePotWorkshop.png", 8, 1000, null,
                  "Üstteki parsele kurulur. Müşteri bahşişi +%10.", tip: 0.10f);
            Place("botanic_lab", "Botanik Laboratuvarı", G + "BotanicLab.png", 9, 1300, null,
                  "Sağdaki parsele kurulur. Kazanılan XP +%15.", xp: 0.15f);
            Place("tropical_greenhouse", "Tropikal Cam Serası", G + "TropicalGreenhouse.png", 10, 1800, null,
                  "Lv.10 serası. Bitkiler %10 hızlı büyür.", growth: 0.10f);
            Place("new_greenhouse", "Yeni Sera Alanı", G + "NewGreenhouseArea.png", 15, 3000, null,
                  "Lv.15 serası. Bitkiler %10 hızlı büyür, bahşiş +%5.", growth: 0.10f, tip: 0.05f);
            Place("exotic_greenhouse", "Egzotik Nadir Bitki Serası", G + "ExoticGreenhouse.png", 20, 5000, null,
                  "Lv.20 serası. XP +%20, bahşiş +%10.", tip: 0.10f, xp: 0.20f);

            eco.customerSpawnInterval = new Vector2(35f, 55f);   // calmer shop
            eco.maxCustomers = 3;
            eco.levelXp = new[] { 0, 30, 90, 190, 330, 520, 760, 1050, 1400, 1820, 2320, 2900, 3570, 4340, 5220, 6220, 7350, 8620, 10040, 11620, 13400 };

            // ----- characters
            var charSets = new List<CharacterSpriteSet>();
            for (int i = 1; i <= 6; i++)
            {
                string sheet = $"Assets/Art/Characters/Character{i}_Walk.png";
                var set = Asset<CharacterSpriteSet>($"{SO}/Characters/Chars_Character{i}.asset");
                set.down = Frames(sheet, $"Character{i}_Walk_down_");
                set.up = Frames(sheet, $"Character{i}_Walk_up_");
                // The sheets' 3rd row faces right and the 4th row faces left (slices are named by row), so swap here.
                set.left = Frames(sheet, $"Character{i}_Walk_right_");
                set.right = Frames(sheet, $"Character{i}_Walk_left_");
                set.framesPerSecond = 10f;
                EditorUtility.SetDirty(set);
                charSets.Add(set);
            }

            // ----- müşteri diyalogları (kullanıcının örnek cümleleri). Davranış kodda, metin asset'te.
            var dialogues = new List<CustomerDialogueData>();
            void Dialogue(string file, DialogueContext ctx, string question, params DialogueOption[] options)
            {
                var d = Asset<CustomerDialogueData>($"{SO}/Dialogues/Dialogue_{file}.asset");
                d.context = ctx; d.question = question; d.options = options;
                EditorUtility.SetDirty(d);
                dialogues.Add(d);
            }
            DialogueOption Opt(string text, DialogueAction action, string reply, string plantId = null) =>
                new DialogueOption { text = text, action = action, reply = reply, plant = plantId != null ? byId[plantId] : null };

            Dialogue("EasyCare", DialogueContext.NearPlayer, "Bana bakımı kolay bir bitki önerebilir misin?",
                Opt("Sukulent önerebilirim.", DialogueAction.SellPlant, "Harika, az su istiyormuş. Alıyorum!", "succulent"),
                Opt("Monstera'ya bakabilirsin.", DialogueAction.SellPlant, "Ne güzel yaprakları var. Bunu alayım!", "monstera"),
                Opt("Şu anda yardımcı olamıyorum.", DialogueAction.Decline, "Tamam, ben biraz daha bakınayım."));
            Dialogue("PinkFlower", DialogueContext.NearPlayer, "Merhaba! Bana güzel bir pembe çiçek önerebilir misin?",
                Opt("Gül çok güzel olur.", DialogueAction.SellPlant, "Pembe gül! Tam aradığım.", "rose"),
                Opt("Lale de pembe açar.", DialogueAction.SellPlant, "Lale olsun o zaman.", "tulip"),
                Opt("Şu anda yardımcı olamıyorum.", DialogueAction.Decline, "Peki, teşekkürler."));
            Dialogue("CareHard", DialogueContext.NearPlayer, "Bu bitkinin bakımı zor mu?",
                Opt("Hayır, haftada bir sulaman yeter.", DialogueAction.Info, "Oh, içim rahatladı!"),
                Opt("Bunun yerine sukulent önereyim.", DialogueAction.SellPlant, "Daha kolaysa onu alayım.", "succulent"),
                Opt("Şu anda yardımcı olamıyorum.", DialogueAction.Decline, "Anladım, sonra sorarım."));
            Dialogue("NeedSucculent", DialogueContext.NearPlayer, "Bana bir sukulent lazım, yardımcı olabilir misin?",
                Opt("Tabii, işte sukulent.", DialogueAction.SellPlant, "Süper, teşekkürler!", "succulent"),
                Opt("Aloe vera da sukulenttir.", DialogueAction.SellPlant, "Aloe vera olsun!", "aloe"),
                Opt("Şu anda yardımcı olamıyorum.", DialogueAction.Decline, "Başka zaman uğrarım."));
            Dialogue("Lavender", DialogueContext.NearPlayer, "Burada lavanta bulabilir miyim?",
                Opt("Evet, lavantamız var.", DialogueAction.SellPlant, "Kokusuna bayılıyorum. Alıyorum!", "lavender"),
                Opt("Stokta ne varsa göstereyim.", DialogueAction.OfferAlternative, ""),
                Opt("Şu anda yardımcı olamıyorum.", DialogueAction.Decline, "Peki, belki sonra."));
            Dialogue("NewPlant", DialogueContext.NearPlayer, "Yeni bir bitki arıyorum, ne önerirsin?",
                Opt("Stoktaki en iyi bitkiyi göstereyim.", DialogueAction.OfferAlternative, ""),
                Opt("Papatya her yere yakışır.", DialogueAction.SellPlant, "Sade ve güzel. Alayım!", "daisy"),
                Opt("Şu anda yardımcı olamıyorum.", DialogueAction.Decline, "Tamam, etrafa bakayım."));
            // Kasada: müşteri seçtiği ürünü getirmiştir ({urun}, {fiyat} müşterinin istediği ürünle dolar).
            Dialogue("Cashier_Buy", DialogueContext.Cashier, "Merhaba! {urun} almak istiyorum. Fiyatı {fiyat} coin, değil mi?",
                Opt("Evet, buyurun. (Sat)", DialogueAction.SellRequested, "Teşekkürler, iyi günler!"),
                Opt("Onun yerine başka bir şey önereyim.", DialogueAction.OfferAlternative, ""),
                Opt("Kusura bakmayın, satamıyorum.", DialogueAction.Decline, "Hmm, peki..."));
            Dialogue("Cashier_Gift", DialogueContext.Cashier, "Bu {urun} hediye için. Paketleyebilir misiniz?",
                Opt("Tabii, paketleyip satayım.", DialogueAction.SellRequested, "Çok tatlı oldu, teşekkürler!"),
                Opt("Bakımı kolay, sevecekler.", DialogueAction.Info, "Bilgi için sağ olun, biraz düşüneceğim."),
                Opt("Şu anda satamıyorum.", DialogueAction.Decline, "Başka yerden bakarım."));

            // ----- database
            Directory.CreateDirectory("Assets/Resources");
            var db = Asset<GameDatabase>("Assets/Resources/GameDatabase.asset");
            db.economy = eco;
            db.plants = plants.ToArray();
            db.items = items.ToArray();
            db.dialogues = dialogues.ToArray();
            db.expansions = places.ToArray();
            db.playerSprites = charSets[0];
            db.customerSprites = charSets.GetRange(1, 5).ToArray();
            var templates = new List<OrderTemplate>();
            foreach (var pd in plants)
                templates.Add(new OrderTemplate { plant = pd, minAmount = 1, maxAmount = pd.unlockLevel <= 5 ? 3 : 2, fromLevel = pd.unlockLevel });
            db.orderTemplates = templates.ToArray();
            var levels = new List<LevelInfo>();
            for (int l = 1; l <= 20; l++)
            {
                var parts = new List<string>();
                var names = plants.FindAll(pd => pd.unlockLevel == l).ConvertAll(pd => pd.displayName);
                if (names.Count > 0) parts.Add("Yeni bitkiler: " + string.Join(", ", names) + ".");
                foreach (var e in places) if (e.requiredLevel == l) parts.Add($"Mağazada yeni mekan: {e.displayName}.");
                if (l == 3) parts.Add("Toprak sistemi ve saksı değiştirme.");
                levels.Add(new LevelInfo { level = l, unlockText = string.Join(" ", parts) });
            }
            db.levels = levels.ToArray();
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            Debug.Log("[Botanical] Data assets created.");
            return db;
        }
    }
}
