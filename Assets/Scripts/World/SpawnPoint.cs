using UnityEngine;

namespace BotanicalGarden.World
{
    public class SpawnPoint : MonoBehaviour
    {
        public string id = "start";
        void OnDrawGizmos() { Gizmos.color = Color.cyan; Gizmos.DrawWireSphere(transform.position, 0.3f); }
    }
}
