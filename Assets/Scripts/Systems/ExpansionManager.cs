using System.Collections.Generic;
using BotanicalGarden.Core;
using BotanicalGarden.Data;
using UnityEngine;

namespace BotanicalGarden.Systems
{
    [DefaultExecutionOrder(-200)]
    public class ExpansionManager : MonoBehaviour
    {
        public static ExpansionManager Instance { get; private set; }
        readonly HashSet<string> _unlocked = new HashSet<string>();

        void Awake() { Instance = this; }

        public bool IsUnlocked(string id) => _unlocked.Contains(id);

        public string Requirements(ExpansionData e)
        {
            var parts = new List<string> { $"Seviye {e.requiredLevel}", $"{e.coinCost} coin" };
            foreach (var m in e.requiredMaterials)
                if (m.item != null)
                    parts.Add($"{m.amount}x {m.item.displayName} ({InventoryManager.Instance.Count(m.item)}/{m.amount})");
            return string.Join(" • ", parts);
        }

        public bool CanUnlock(ExpansionData e, out string reason)
        {
            reason = "";
            if (IsUnlocked(e.id)) { reason = "Zaten açık."; return false; }
            if (LevelManager.Instance.Level < e.requiredLevel) { reason = $"Seviye {e.requiredLevel} gerekli."; return false; }
            if (!EconomyManager.Instance.CanAfford(e.coinCost)) { reason = $"{e.coinCost} coin gerekli."; return false; }
            foreach (var m in e.requiredMaterials)
                if (m.item != null && !InventoryManager.Instance.Has(m.item, m.amount))
                { reason = $"{m.amount}x {m.item.displayName} gerekli."; return false; }
            return true;
        }

        public bool TryUnlock(ExpansionData e)
        {
            if (!CanUnlock(e, out var reason)) { GameEvents.ShowToast(reason); return false; }
            EconomyManager.Instance.TrySpend(e.coinCost);
            foreach (var m in e.requiredMaterials)
                if (m.item != null) InventoryManager.Instance.Remove(m.item, m.amount);
            _unlocked.Add(e.id);
            LevelManager.Instance.AddXp(10);
            GameEvents.ShowToast($"{e.displayName} açıldı!");
            GameEvents.RaiseExpansion(e.id);
            SaveManager.Instance.Save();
            return true;
        }

        /// <summary>Sum of a bonus over every owned place (e.g. x => x.growthBonus).</summary>
        public float Bonus(System.Func<ExpansionData, float> pick)
        {
            float b = 0f;
            var db = GameDatabase.Instance;
            if (db == null || db.expansions == null) return 0f;
            foreach (var e in db.expansions) if (e != null && _unlocked.Contains(e.id)) b += pick(e);
            return b;
        }

        public List<string> Export() => new List<string>(_unlocked);
        public void Import(List<string> ids)
        {
            _unlocked.Clear();
            if (ids != null) foreach (var id in ids) _unlocked.Add(id);
        }
    }
}
