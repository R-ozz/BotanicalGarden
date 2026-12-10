using BotanicalGarden.Core;
using BotanicalGarden.Data;
using UnityEngine;

namespace BotanicalGarden.Systems
{
    [DefaultExecutionOrder(-200)]
    public class EconomyManager : MonoBehaviour
    {
        public static EconomyManager Instance { get; private set; }
        public EconomyConfig Config => GameDatabase.Instance.economy;

        public int Coins { get; private set; }
        public int Gems { get; private set; }

        void Awake() { Instance = this; }

        public void SetState(int coins, int gems)
        {
            Coins = coins; Gems = gems;
            GameEvents.RaiseCoins(Coins); GameEvents.RaiseGems(Gems);
        }

        public bool CanAfford(int amount) => Coins >= amount;

        public bool TrySpend(int amount)
        {
            if (amount < 0) return false;
            if (Coins < amount)
            {
                GameEvents.ShowToast("Yeterli coin yok!");
                return false;
            }
            Coins -= amount;
            GameEvents.RaiseCoins(Coins);
            return true;
        }

        public void AddCoins(int amount)
        {
            if (amount <= 0) return;
            Coins += amount;
            GameEvents.RaiseCoins(Coins);
        }

        public void AddGems(int amount)
        {
            if (amount <= 0) return;
            Gems += amount;
            GameEvents.RaiseGems(Gems);
        }
    }
}
