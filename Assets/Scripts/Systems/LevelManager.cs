using BotanicalGarden.Core;
using BotanicalGarden.Data;
using UnityEngine;

namespace BotanicalGarden.Systems
{
    [DefaultExecutionOrder(-200)]
    public class LevelManager : MonoBehaviour
    {
        public static LevelManager Instance { get; private set; }
        public const int MvpMaxLevel = 20;   // places on the map go up to level 20

        public int Level { get; private set; } = 1;
        public int TotalXp { get; private set; }

        int[] Table => GameDatabase.Instance.economy.levelXp;

        void Awake() { Instance = this; }

        public void SetState(int level, int totalXp)
        {
            Level = Mathf.Clamp(level, 1, MvpMaxLevel);
            TotalXp = Mathf.Max(0, totalXp);
            Broadcast();
        }

        public void AddXp(int amount)
        {
            if (amount <= 0) return;
            float bonus = ExpansionManager.Instance ? ExpansionManager.Instance.Bonus(e => e.xpBonus) : 0f;
            TotalXp += Mathf.RoundToInt(amount * (1f + bonus));
            int before = Level;
            while (Level < MvpMaxLevel && Level < Table.Length && TotalXp >= Table[Level])
            {
                Level++;
                EconomyManager.Instance.AddGems(GameDatabase.Instance.economy.levelUpGemReward);
                GameEvents.RaiseLevelUp(Level);
            }
            if (Level > before) GameEvents.ShowToast($"Seviye {Level}! {UnlockText(Level)}");   // one toast, latest level only
            Broadcast();
        }

        public string UnlockText(int level)
        {
            foreach (var l in GameDatabase.Instance.levels)
                if (l.level == level) return l.unlockText;
            return "";
        }

        void Broadcast()
        {
            int cur = TotalXp - Table[Mathf.Clamp(Level - 1, 0, Table.Length - 1)];
            int need = Level < Table.Length ? Table[Level] - Table[Level - 1] : 0;
            if (Level >= MvpMaxLevel) need = 0;
            GameEvents.RaiseXp(Level, cur, need);
        }
    }
}
