using System.Collections.Generic;
using System.Text;
using BotanicalGarden.Core;
using BotanicalGarden.Data;
using UnityEngine;

namespace BotanicalGarden.Systems
{
    /// <summary>
    /// Owns all plant states across both scenes and advances growth with active-play time.
    /// Scene objects (PlantController) only display state and forward player actions here.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class PlantManager : MonoBehaviour
    {
        public static PlantManager Instance { get; private set; }

        readonly Dictionary<string, PlantState> _states = new Dictionary<string, PlantState>();
        float _tickTimer;
        float _pestTimer;

        EconomyConfig Cfg => GameDatabase.Instance.economy;

        /// <summary>Owned tools from Tools.png that change care (shears, mister, gloves).</summary>
        static bool HasTool(string id)
        {
            var it = GameDatabase.Instance.GetItem(id);
            return it != null && InventoryManager.Instance != null && InventoryManager.Instance.Has(it);
        }

        void Awake() { Instance = this; }

        public PlantState GetOrCreate(string spotId, int lightLevel)
        {
            if (string.IsNullOrEmpty(spotId)) return null;   // prefab kopyası henüz kimlik almadıysa durum oluşturma
            if (!_states.TryGetValue(spotId, out var s))
            {
                s = new PlantState { spotId = spotId, lightLevel = lightLevel };
                _states[spotId] = s;
            }
            s.lightLevel = lightLevel;
            return s;
        }

        /// <summary>Yerleştirilen saksı / raf envantere geri alınınca boş saksı durumunu siler.</summary>
        public void Remove(string spotId)
        {
            if (!string.IsNullOrEmpty(spotId)) _states.Remove(spotId);
        }

        public PlantState Get(string spotId) => _states.TryGetValue(spotId, out var s) ? s : null;
        public PlantData DataOf(PlantState s) => s == null || s.IsEmpty ? null : GameDatabase.Instance.GetPlant(s.plantId);

        void Update()
        {
            float dt = GameClock.Instance != null ? GameClock.Instance.DeltaTime : Time.deltaTime;
            if (dt <= 0f) return;

            _pestTimer += dt;
            bool pestRoll = _pestTimer >= 60f;
            if (pestRoll) _pestTimer = 0f;

            foreach (var s in _states.Values)
            {
                var data = DataOf(s);
                if (data == null) continue;
                Tick(s, data, dt, pestRoll);
            }

            _tickTimer += dt;
            if (_tickTimer >= 0.5f)
            {
                _tickTimer = 0f;
                foreach (var s in _states.Values) if (!s.IsEmpty) GameEvents.RaisePlant(s.spotId);
            }
        }

        void Tick(PlantState s, PlantData d, float dt, bool pestRoll)
        {
            bool ready = s.growthSeconds >= d.growingDuration;
            s.waterSeconds = Mathf.Max(0f, s.waterSeconds - dt);

            float loss = 0f;
            if (s.waterSeconds <= 0f) loss += Cfg.dryHealthLossPerSecond;
            if (s.hasPests) loss += Cfg.pestHealthLossPerSecond * (HasTool("tool_gloves") ? 0.5f : 1f);

            if (loss > 0f) s.health = Mathf.Max(5f, s.health - loss * dt);   // never dies completely
            else s.health = Mathf.Min(d.maxHealth, s.health + Cfg.healthRegenPerSecond * dt);

            if (pestRoll && !ready && !s.hasPests && LevelManager.Instance.Level >= Cfg.pestsFromLevel
                && Random.value < Cfg.pestChancePerMinute)
            {
                s.hasPests = true;
                GameEvents.ShowToast($"{d.displayName} bitkisinde zararlı var! Tara ve ilaçla.");
            }

            if (!ready && s.waterSeconds > 0f)
                s.growthSeconds = Mathf.Min(d.growingDuration, s.growthSeconds + dt * GrowthMultiplier(s, d));
        }

        public float GrowthMultiplier(PlantState s, PlantData d)
        {
            if (s.health < Cfg.wiltThreshold) return 0f;
            float m = 1f;
            int lightDiff = Mathf.Abs((int)d.lightPreference - s.lightLevel);
            if (lightDiff == 1) m *= 0.75f; else if (lightDiff >= 2) m *= 0.5f;
            if (LevelManager.Instance.Level >= Cfg.soilSystemLevel && s.soil < 0.34f) m *= 0.6f;
            if (ExpansionManager.Instance) m *= 1f + ExpansionManager.Instance.Bonus(e => e.growthBonus);
            return m;
        }

        public static GrowthStage StageOf(PlantState s, PlantData d)
        {
            if (s == null || d == null) return GrowthStage.Empty;
            float t = s.growthSeconds / Mathf.Max(1f, d.growingDuration);
            if (t >= 1f) return GrowthStage.Ready;
            if (t >= 0.5f) return GrowthStage.Growing;
            if (t >= 0.2f) return GrowthStage.Sprout;
            return GrowthStage.Seed;
        }

        public static float Progress(PlantState s, PlantData d) =>
            s == null || d == null ? 0f : Mathf.Clamp01(s.growthSeconds / Mathf.Max(1f, d.growingDuration));

        // ---------- Player actions ----------

        public bool Plant(string spotId, PlantData plant)
        {
            var s = Get(spotId);
            if (s == null || !s.IsEmpty || plant == null) return false;
            if (LevelManager.Instance.Level < plant.unlockLevel)
            {
                GameEvents.ShowToast($"{plant.displayName} seviye {plant.unlockLevel}'de açılır.");
                return false;
            }
            if (!InventoryManager.Instance.Remove(plant.seedItem, 1))
            {
                GameEvents.ShowToast($"{plant.displayName} tohumu yok. Mağazadan al.");
                return false;
            }
            s.plantId = plant.id;
            s.growthSeconds = 0f;
            s.waterSeconds = plant.waterRequirementSeconds * 0.5f;
            s.health = plant.maxHealth;
            s.hasPests = false;
            GameEvents.RaisePlant(spotId);
            return true;
        }

        public bool Water(string spotId)
        {
            var s = Get(spotId); var d = DataOf(s);
            if (d == null) return false;
            if (s.waterSeconds > d.waterRequirementSeconds * 0.8f)
            {
                GameEvents.ShowToast("Toprak zaten nemli.");
                return false;
            }
            if (!EconomyManager.Instance.TrySpend(Cfg.wateringCost)) return false;
            s.waterSeconds = d.waterRequirementSeconds * (HasTool("tool_mister") ? 1.25f : 1f);
            GameEvents.RaisePlant(spotId);
            return true;
        }

        public bool TreatPests(string spotId, ItemData sprayTool)
        {
            var s = Get(spotId);
            if (s == null || !s.hasPests) return false;
            if (!InventoryManager.Instance.Has(sprayTool))
            {
                GameEvents.ShowToast("Zararlı için Sprey gerekli (Mağaza > Araçlar).");
                return false;
            }
            s.hasPests = false;
            GameEvents.RaisePlant(spotId);
            return true;
        }

        public bool Repot(string spotId, ItemData soilBag, ItemData pot)
        {
            var s = Get(spotId);
            if (s == null) return false;
            if (LevelManager.Instance.Level < Cfg.soilSystemLevel)
            {
                GameEvents.ShowToast($"Saksı değiştirme seviye {Cfg.soilSystemLevel}'te açılır.");
                return false;
            }
            if (s.soil >= 0.99f) { GameEvents.ShowToast("Toprak zaten taze."); return false; }
            if (!InventoryManager.Instance.Has(soilBag) || !InventoryManager.Instance.Has(pot))
            {
                GameEvents.ShowToast("Saksı değişimi için 1 Toprak Torbası + 1 Saksı gerekli.");
                return false;
            }
            InventoryManager.Instance.Remove(soilBag, 1);
            InventoryManager.Instance.Remove(pot, 1);
            s.soil = 1f;
            LevelManager.Instance.AddXp(2);
            GameEvents.RaisePlant(spotId);
            return true;
        }

        public bool Fertilize(string spotId, ItemData fertilizer)
        {
            var s = Get(spotId); var d = DataOf(s);
            if (d == null || StageOf(s, d) == GrowthStage.Ready) return false;
            if (!InventoryManager.Instance.Remove(fertilizer, 1))
            {
                GameEvents.ShowToast("Gübre yok. Kompost alanında üret.");
                return false;
            }
            s.growthSeconds = Mathf.Min(d.growingDuration, s.growthSeconds + d.growingDuration * 0.3f);
            s.health = Mathf.Min(d.maxHealth, s.health + 20f);
            GameEvents.RaisePlant(spotId);
            return true;
        }

        public bool Harvest(string spotId)
        {
            var s = Get(spotId); var d = DataOf(s);
            if (d == null || StageOf(s, d) != GrowthStage.Ready) return false;
            int amount = Random.Range(d.harvestYield.x, d.harvestYield.y + 1) + (HasTool("tool_shears") && Random.value < 0.3f ? 1 : 0);
            bool seed = Random.value < d.seedReturnChance + (ExpansionManager.Instance ? ExpansionManager.Instance.Bonus(e => e.seedReturnBonus) : 0f);
            int needed = amount + (seed ? 1 : 0);
            if (!InventoryManager.Instance.CanAdd(d.productItem, needed))
            {
                GameEvents.ShowToast("Depo dolu! Önce ürün sat.");
                return false;
            }
            InventoryManager.Instance.Add(d.productItem, amount);
            if (seed) InventoryManager.Instance.Add(d.seedItem, 1);
            LevelManager.Instance.AddXp(d.xpOnHarvest);

            s.harvestCount++;
            if (LevelManager.Instance.Level >= Cfg.soilSystemLevel) s.soil = Mathf.Max(0f, s.soil - Cfg.soilLossPerHarvest);
            s.plantId = "";
            s.growthSeconds = 0f;
            s.hasPests = false;
            GameEvents.ShowToast($"+{amount} {d.productItem.displayName}" + (seed ? " (+1 tohum)" : ""));
            GameEvents.RaisePlant(spotId);
            return true;
        }

        /// <summary>Scanner: diagnosis text + recommended care.</summary>
        public string Scan(string spotId)
        {
            var s = Get(spotId); var d = DataOf(s);
            var sb = new StringBuilder();
            if (s == null) return "Bilinmeyen alan.";
            string[] lightNames = { "Gölge", "Yarı gölge", "Parlak ışık" };
            if (d == null)
            {
                sb.AppendLine("Boş saksı.");
                sb.AppendLine($"Işık: {lightNames[s.lightLevel]}");
                if (LevelManager.Instance.Level >= Cfg.soilSystemLevel) sb.AppendLine($"Toprak kalitesi: %{Mathf.RoundToInt(s.soil * 100)}");
                sb.Append("Öneri: Bir tohum ek.");
                return sb.ToString();
            }
            var stage = StageOf(s, d);
            sb.AppendLine($"<b>{d.displayName}</b> – {StageName(stage)} (%{Mathf.RoundToInt(Progress(s, d) * 100)})");
            sb.AppendLine($"Sağlık: {Mathf.RoundToInt(s.health)}/{Mathf.RoundToInt(d.maxHealth)}");
            sb.AppendLine($"Su: {(s.waterSeconds <= 0 ? "KURU" : $"%{Mathf.RoundToInt(100 * s.waterSeconds / d.waterRequirementSeconds)}")}");
            sb.AppendLine($"Işık: {lightNames[s.lightLevel]} (tercih: {lightNames[(int)d.lightPreference]})");

            var problems = new List<string>();
            var care = new List<string>();
            if (s.waterSeconds <= 0f) { problems.Add("Susuz kalmış"); care.Add("Sula"); }
            if (s.hasPests) { problems.Add("Zararlı böcek"); care.Add("Sprey ile ilaçla"); }
            if (LevelManager.Instance.Level >= Cfg.soilSystemLevel && s.soil < 0.34f) { problems.Add("Toprak yorgun"); care.Add("Saksı değiştir"); }
            if ((int)d.lightPreference != s.lightLevel) problems.Add("Işık ideal değil (büyüme yavaş)");
            if (s.health < Cfg.wiltThreshold) problems.Add("Solgun – büyüme durdu");
            if (stage == GrowthStage.Ready) care.Add("Hasat et");

            sb.AppendLine("Sorun: " + (problems.Count == 0 ? "Yok, bitki sağlıklı." : string.Join(", ", problems)));
            sb.Append("Bakım: " + (care.Count == 0 ? "Büyümesini bekle." : string.Join(", ", care)));
            return sb.ToString();
        }

        public static string StageName(GrowthStage g)
        {
            switch (g)
            {
                case GrowthStage.Seed: return "Tohum";
                case GrowthStage.Sprout: return "Filiz";
                case GrowthStage.Growing: return "Büyüyor";
                case GrowthStage.Ready: return "Hasada hazır";
                default: return "Boş";
            }
        }

        public List<PlantState> Export() => new List<PlantState>(_states.Values);

        public void Import(List<PlantState> list)
        {
            _states.Clear();
            if (list == null) return;
            foreach (var s in list) if (!string.IsNullOrEmpty(s.spotId)) _states[s.spotId] = s;
        }
    }
}
