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

            var seedGeneric = Tool(2, 4);
            var daisy = MakePlant("daisy", "Papatya", Plant(0, 0), Tool(2, 0), 4, 40f, 12, 35f, LightPreference.Bright, 1, 3, new Vector2Int(1, 2));
            var rose = MakePlant("rose", "Gül", Plant(0, 1), seedGeneric, 10, 75f, 26, 45f, LightPreference.Bright, 1, 5, new Vector2Int(1, 2));
            var succ = MakePlant("succulent", "Sukulent", Plant(2, 1), Tool(2, 3), 8, 100f, 28, 120f, LightPreference.Partial, 2, 6, new Vector2Int(1, 2));
            var lav = MakePlant("lavender", "Lavanta", Plant(0, 7), Tool(2, 1), 14, 130f, 40, 60f, LightPreference.Bright, 2, 8, new Vector2Int(1, 2));
            var mon = MakePlant("monstera", "Monstera", Plant(3, 0), seedGeneric, 30, 200f, 85, 70f, LightPreference.Shade, 3, 14, new Vector2Int(1, 1));

            // ----- shop items
            var soil = Item("soil_bag", "Toprak Torbası", ItemCategory.Supply, Tool(2, 5), 12, 0, 3, false, "Saksı değiştirirken toprağı yeniler.");
            var fert = Item("fertilizer", "Gübre", ItemCategory.Supply, Tool(3, 5), 35, 0, 5, false, "Büyümeyi %30 hızlandırır. Kompostta bedava üretilir.");
            var crate = Item("planter_crate", "Ahşap Sandık", ItemCategory.Material, Tool(4, 5), 25, 0, 3, false, "Genişleme malzemesi.");
            Item("pot_terracotta", "Toprak Saksı", ItemCategory.Pot, Tool(3, 0), 10, 0, 3, false, "Saksı değiştirmek için.");
            Item("pot_cream", "Krem Saksı", ItemCategory.Pot, Tool(3, 1), 18, 0, 3, false, "Saksı değiştirmek için (şık).");
            Item("tool_watering_can", "Sulama Kabı", ItemCategory.Tool, Tool(0, 0), 0, 0, 1, true, "Bitkileri sular.");
            Item("tool_scanner", "Bitki Tarayıcı", ItemCategory.Tool, Tool(4, 3), 0, 0, 1, true, "Bitki durumunu gösterir.");
            Item("tool_spray", "İlaç Spreyi", ItemCategory.Tool, Tool(0, 2), 45, 0, 2, true, "Zararlıları temizler.");
            Item("deco_flower_basket", "Çiçek Sepeti", ItemCategory.Decoration, Tool(4, 6), 80, 0, 2, false, "Dekor: müşteri bahşişi +%3.");
            Item("deco_hanging_basket", "Asma Saksı", ItemCategory.Decoration, Tool(3, 3), 120, 0, 3, false, "Dekor: müşteri bahşişi +%3.");
            Item("deco_lantern_sign", "Bitki Kitabı", ItemCategory.Decoration, Tool(4, 2), 150, 0, 4, false, "Dekor: müşteri bahşişi +%3.");

            // ----- expansions
            var expGarden = Asset<ExpansionData>($"{SO}/Expansions/Expansion_open_garden.asset");
            expGarden.id = "open_garden"; expGarden.displayName = "Açık Yetiştirme Bahçesi"; expGarden.requiredLevel = 4;
            expGarden.coinCost = 200;
            expGarden.requiredMaterials = new[] { new ItemAmount { item = crate, amount = 2 } };
            expGarden.description = "Haritanın sol altındaki çitli parsel: açık alanda 4 yeni yetiştirme yeri. Parsele giden yol açılır.";
            EditorUtility.SetDirty(expGarden);

            var expCompost = Asset<ExpansionData>($"{SO}/Expansions/Expansion_compost.asset");
            expCompost.id = "compost"; expCompost.displayName = "Kompost Alanı ve Bahçe Genişlemesi"; expCompost.requiredLevel = 5;
            expCompost.coinCost = 400;
            expCompost.requiredMaterials = new[] { new ItemAmount { item = soil, amount = 2 }, new ItemAmount { item = crate, amount = 2 } };
            expCompost.description = "Sağ alttaki çitli parsel, ilk bahçe genişlemesi: kompost kutusu (2 ürün → 1 gübre) ve 2 yeni saksı.";
            EditorUtility.SetDirty(expCompost);

            // ----- characters
            var charSets = new List<CharacterSpriteSet>();
            for (int i = 1; i <= 6; i++)
            {
                string sheet = $"Assets/Art/Characters/Character{i}_Walk.png";
                var set = Asset<CharacterSpriteSet>($"{SO}/Characters/Chars_Character{i}.asset");
                set.down = Frames(sheet, $"Character{i}_Walk_down_");
                set.up = Frames(sheet, $"Character{i}_Walk_up_");
                set.left = Frames(sheet, $"Character{i}_Walk_left_");
                set.right = Frames(sheet, $"Character{i}_Walk_right_");
                set.framesPerSecond = 10f;
                EditorUtility.SetDirty(set);
                charSets.Add(set);
            }

            // ----- database
            Directory.CreateDirectory("Assets/Resources");
            var db = Asset<GameDatabase>("Assets/Resources/GameDatabase.asset");
            db.economy = eco;
            db.plants = plants.ToArray();
            db.items = items.ToArray();
            db.expansions = new[] { expGarden, expCompost };
            db.playerSprites = charSets[0];
            db.customerSprites = charSets.GetRange(1, 5).ToArray();
            db.orderTemplates = new[]
            {
                new OrderTemplate { plant = daisy, minAmount = 2, maxAmount = 3, fromLevel = 1 },
                new OrderTemplate { plant = rose, minAmount = 1, maxAmount = 2, fromLevel = 1 },
                new OrderTemplate { plant = succ, minAmount = 2, maxAmount = 3, fromLevel = 2 },
                new OrderTemplate { plant = lav, minAmount = 1, maxAmount = 2, fromLevel = 2 },
                new OrderTemplate { plant = mon, minAmount = 1, maxAmount = 1, fromLevel = 3 },
            };
            db.levels = new[]
            {
                new LevelInfo { level = 1, unlockText = "Ana sera, Papatya, Gül, sulama, ilk müşteri." },
                new LevelInfo { level = 2, unlockText = "Yeni tohumlar: Sukulent, Lavanta. Yeni siparişler, İlaç Spreyi." },
                new LevelInfo { level = 3, unlockText = "Toprak sistemi ve saksı değiştirme. Monstera." },
                new LevelInfo { level = 4, unlockText = "Açık alan yetiştiriciliği açılabilir." },
                new LevelInfo { level = 5, unlockText = "Kompost alanı ve ilk bahçe genişlemesi." },
            };
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            Debug.Log("[Botanical] Data assets created.");
            return db;
        }
    }
}
