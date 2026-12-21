using BotanicalGarden.Core;
using BotanicalGarden.Data;
using BotanicalGarden.Systems;
using BotanicalGarden.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BotanicalGarden.World
{
    /// <summary>
    /// A plant spot in the world. Displays the PlantState owned by PlantManager (sprite, growth bar, warnings)
    /// and opens the care menu. Same component for every plant type.
    /// </summary>
    public class PlantController : Interactable
    {
        public string spotId;
        public LightPreference spotLight = LightPreference.Bright;
        [Tooltip("If set, the spot is only usable after this expansion is unlocked.")]
        public string requiredExpansionId;

        [Header("Visual references")]
        public SpriteRenderer plantRenderer;
        public SpriteRenderer emptyPotRenderer;
        public SpriteRenderer warningRenderer;
        public Transform progressFill;
        public GameObject progressRoot;
        public float matureScale = 0.35f;

        PlantState _state;

        public PlantState State => _state;
        public PlantData Data => PlantManager.Instance ? PlantManager.Instance.DataOf(_state) : null;
        public override string DisplayName => Data ? Data.displayName : "Boş saksı";

        public bool IsAvailable => string.IsNullOrEmpty(requiredExpansionId) ||
                                   (ExpansionManager.Instance && ExpansionManager.Instance.IsUnlocked(requiredExpansionId));

        void OnEnable()
        {
            GameEvents.PlantChanged += OnPlantChanged;
            GameEvents.ExpansionUnlocked += OnExpansion;
        }

        void OnDisable()
        {
            GameEvents.PlantChanged -= OnPlantChanged;
            GameEvents.ExpansionUnlocked -= OnExpansion;
        }

        void Start() { Bind(); }

        /// <summary>Saksıyı PlantManager durumuna bağlar. Yerleştirilen objeler spotId verdikten sonra tekrar çağırabilir.</summary>
        public void Bind()
        {
            if (PlantManager.Instance == null || string.IsNullOrEmpty(spotId)) return;
            _state = PlantManager.Instance.GetOrCreate(spotId, (int)spotLight);
            _state.scene = SceneManager.GetActiveScene().name;
            _state.posX = transform.position.x; _state.posY = transform.position.y;
            Refresh();
        }

        void OnPlantChanged(string id) { if (id == spotId) Refresh(); }
        void OnExpansion(string id) { if (id == requiredExpansionId) Refresh(); }

        public void Refresh()
        {
            bool available = IsAvailable;
            GetComponent<Collider2D>().enabled = available;
            if (emptyPotRenderer) emptyPotRenderer.enabled = available;
            if (!available)
            {
                if (plantRenderer) plantRenderer.enabled = false;
                if (progressRoot) progressRoot.SetActive(false);
                if (warningRenderer) warningRenderer.enabled = false;
                return;
            }
            // Always re-fetch: a save load replaces the state objects.
            _state = PlantManager.Instance.GetOrCreate(spotId, (int)spotLight);
            if (_state == null) return;

            var d = Data;
            var stage = PlantManager.StageOf(_state, d);
            if (d == null)
            {
                plantRenderer.enabled = false;
                if (progressRoot) progressRoot.SetActive(false);
                if (warningRenderer) warningRenderer.enabled = false;
                if (emptyPotRenderer) emptyPotRenderer.enabled = true;
                return;
            }

            // Planted: the potted plant artwork replaces the empty pot and grows in size with each stage.
            if (emptyPotRenderer) emptyPotRenderer.enabled = false;
            plantRenderer.enabled = true;
            int stageIndex = (int)stage - 1; // Seed=0, Sprout=1, Growing=2, Ready=3
            if (d.stageSprites != null && stageIndex < d.stageSprites.Length && d.stageSprites[stageIndex] != null)
            {
                plantRenderer.sprite = d.stageSprites[stageIndex];
                plantRenderer.transform.localScale = Vector3.one * matureScale;
            }
            else
            {
                // PLACEHOLDER growth visual: mature artwork shown smaller until stage sprites are provided.
                plantRenderer.sprite = d.matureSprite;
                float s = stage == GrowthStage.Seed ? 0.6f : stage == GrowthStage.Sprout ? 0.75f : stage == GrowthStage.Growing ? 0.9f : 1f;
                plantRenderer.transform.localScale = Vector3.one * matureScale * s;
            }
            bool wilted = _state.health < GameDatabase.Instance.economy.wiltThreshold;
            plantRenderer.color = wilted ? new Color(0.75f, 0.7f, 0.55f) : Color.white;

            if (progressRoot)
            {
                progressRoot.SetActive(stage != GrowthStage.Ready);
                if (progressFill) progressFill.localScale = new Vector3(PlantManager.Progress(_state, d), 1f, 1f);
            }

            if (warningRenderer)
            {
                bool problem = _state.waterSeconds <= 0f || _state.hasPests || wilted ||
                               (LevelManager.Instance.Level >= GameDatabase.Instance.economy.soilSystemLevel && _state.soil < 0.34f);
                bool ready = stage == GrowthStage.Ready;
                warningRenderer.enabled = problem || ready;
                warningRenderer.color = ready && !problem ? new Color(0.35f, 0.85f, 0.35f) : new Color(1f, 0.4f, 0.3f);
            }
        }

        public override void Interact(Player.PlayerInteraction player)
        {
            if (!IsAvailable) { GameEvents.ShowToast("Bu alan kilitli."); return; }
            UIManager.Instance.OpenPlantActions(this);
        }
    }
}
