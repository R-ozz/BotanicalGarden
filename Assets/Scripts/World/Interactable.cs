using UnityEngine;

namespace BotanicalGarden.World
{
    /// <summary>Anything the player can tap. The player walks (via NavMesh) to the closest reachable point, then Interact() runs.</summary>
    [RequireComponent(typeof(Collider2D))]
    public abstract class Interactable : MonoBehaviour
    {
        [Tooltip("Higher wins when several colliders overlap the tap.")]
        public int priority = 1;
        [Tooltip("Optional: where the player should stand. Defaults to this transform.")]
        public Transform standPoint;
        [Tooltip("Max distance from standPoint to interact once the player stopped walking.")]
        public float interactRange = 4.5f;

        /// <summary>True: runs on tap without walking there first (info signs, locked buildings, build menu).</summary>
        public virtual bool ActsImmediately => false;

        public Vector3 StandPosition => standPoint ? standPoint.position : transform.position;

        public abstract string DisplayName { get; }
        public abstract void Interact(Player.PlayerInteraction player);

        protected virtual void Reset()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }
    }
}
