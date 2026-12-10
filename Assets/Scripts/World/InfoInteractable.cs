using BotanicalGarden.Core;
using BotanicalGarden.Systems;
using BotanicalGarden.UI;
using UnityEngine;

namespace BotanicalGarden.World
{
    /// <summary>
    /// Tap target on something painted on the map that is not playable yet (locked greenhouses, ruins, future plots)
    /// or that opens a menu (construction site -> build list). Answers immediately, no walking.
    /// </summary>
    public class InfoInteractable : Interactable
    {
        public enum Action { Toast, OpenBuildMenu }

        public string title = "Bilgi";
        [TextArea] public string message;
        [Tooltip("0 = no level shown.")]
        public int requiredLevel;
        public Action action = Action.Toast;

        public override string DisplayName => title;
        public override bool ActsImmediately => true;

        public override void Interact(Player.PlayerInteraction player)
        {
            if (action == Action.OpenBuildMenu) { UIManager.Instance.OpenBuild(); return; }
            string lvl = requiredLevel > 0
                ? $" Seviye {requiredLevel} gerekli (şu an {(LevelManager.Instance ? LevelManager.Instance.Level : 1)})."
                : "";
            GameEvents.ShowToast($"{title}: {message}{lvl}");
        }
    }
}
