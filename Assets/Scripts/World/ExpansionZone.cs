using BotanicalGarden.Core;
using BotanicalGarden.Data;
using BotanicalGarden.Systems;
using BotanicalGarden.UI;
using UnityEngine;

namespace BotanicalGarden.World
{
    /// <summary>
    /// A lockable garden area. While locked: building is greyed out and a NotWalkable blocker covers its yard.
    /// Unlocking removes the blocker, rebakes the NavMesh at runtime and activates the area's plant spots / stations.
    /// </summary>
    public class ExpansionZone : Interactable
    {
        public ExpansionData data;
        public SpriteRenderer[] tintWhenLocked;
        public GameObject[] enableWhenUnlocked;
        public GameObject[] disableWhenUnlocked;   // blockers, lock signs
        public UnityEngine.UI.Text label;

        public override string DisplayName => data ? data.displayName : "Alan";
        public override bool ActsImmediately => true;   // the locked plot is not reachable yet

        void OnEnable() { GameEvents.ExpansionUnlocked += OnUnlocked; GameEvents.LevelUp += OnLevel; GameEvents.InventoryChanged += UpdateLabel; GameEvents.CoinsChanged += OnCoins; }
        void OnDisable() { GameEvents.ExpansionUnlocked -= OnUnlocked; GameEvents.LevelUp -= OnLevel; GameEvents.InventoryChanged -= UpdateLabel; GameEvents.CoinsChanged -= OnCoins; }
        void Start() { Apply(false); }

        void OnLevel(int _) => UpdateLabel();
        void OnCoins(int _) => UpdateLabel();

        void OnUnlocked(string id) { if (data && id == data.id) Apply(true); }

        bool Unlocked => data && ExpansionManager.Instance && ExpansionManager.Instance.IsUnlocked(data.id);

        void Apply(bool rebake)
        {
            bool u = Unlocked;
            foreach (var r in tintWhenLocked) if (r) r.color = u ? Color.white : new Color(0.55f, 0.55f, 0.6f, 1f);
            foreach (var g in enableWhenUnlocked) if (g) g.SetActive(u);
            foreach (var g in disableWhenUnlocked) if (g) g.SetActive(!u);
            GetComponent<Collider2D>().enabled = !u;
            UpdateLabel();
            if (rebake && AI.NavMeshManager.Instance) AI.NavMeshManager.Instance.Rebuild();
        }

        void UpdateLabel()
        {
            if (!label || !data || ExpansionManager.Instance == null) return;
            if (Unlocked) { label.text = ""; return; }
            bool lvlOk = LevelManager.Instance && LevelManager.Instance.Level >= data.requiredLevel;
            label.text = lvlOk ? $"{data.displayName}\n{data.coinCost} coin" : $"Sv. {data.requiredLevel}";
        }

        public override void Interact(Player.PlayerInteraction player)
        {
            if (Unlocked || !data) return;
            UIManager.Instance.OpenExpansion(data);
        }
    }
}
