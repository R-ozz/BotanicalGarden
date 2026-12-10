using BotanicalGarden.Core;
using UnityEngine;

namespace BotanicalGarden.World
{
    public class SceneDoor : Interactable
    {
        public string targetScene = GameManager.GreenhouseScene;
        public string targetSpawnId = "from_garden";
        public string label = "Seraya Gir";

        public override string DisplayName => label;

        public override void Interact(Player.PlayerInteraction player)
        {
            GameManager.Instance.TravelTo(targetScene, targetSpawnId);
        }
    }
}
