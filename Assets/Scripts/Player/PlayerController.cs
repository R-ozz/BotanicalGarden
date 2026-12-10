using BotanicalGarden.Core;
using UnityEngine;
using UnityEngine.AI;

namespace BotanicalGarden.Player
{
    /// <summary>
    /// Tap/click-to-move (path-finding on the scene NavMesh) + optional WASD.
    /// The agent works on the XY plane (NavMeshPlus surface rotated -90° on X).
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class PlayerController : MonoBehaviour
    {
        public float moveSpeed = 4.5f;
        public NavMeshAgent Agent { get; private set; }

        void Awake()
        {
            Agent = GetComponent<NavMeshAgent>();
            Agent.updateRotation = false;
            Agent.updateUpAxis = false;
            Agent.speed = moveSpeed;
            // Enabled in Start, after the scene's NavMeshSurface has registered its data (avoids "no valid NavMesh").
            Agent.enabled = false;
        }

        void Start()
        {
            // Place at the requested spawn point after a scene change.
            var gm = GameManager.Instance;
            string id = gm != null && !string.IsNullOrEmpty(gm.pendingSpawnId) ? gm.pendingSpawnId : "start";
            Agent.enabled = true;
            foreach (var sp in FindObjectsByType<World.SpawnPoint>(FindObjectsSortMode.None))
                if (sp.id == id) { Agent.Warp(sp.transform.position); break; }
            if (!Agent.isOnNavMesh)
                Debug.LogError("[NavMesh] Player is not on a NavMesh. Bake the scene NavMeshSurface (Botanical Garden > 1. Setup Everything).");
            var cam = FindAnyObjectByType<CameraFollow>();
            if (cam) { cam.target = transform; cam.Snap(); }
        }

        void Update()
        {
            var input = InputReader.Instance;
            if (input == null || !Agent.isOnNavMesh) return;
            Vector2 move = input.Move;
            if (move.sqrMagnitude > 0.01f)
            {
                PlayerInteraction.Instance?.CancelPending();
                Agent.ResetPath();
                Agent.velocity = (Vector3)(move.normalized * moveSpeed);
                Agent.Move(Agent.velocity * Time.deltaTime);
            }
        }

        public bool MoveTo(Vector3 worldPos)
        {
            if (!Agent.isOnNavMesh) return false;
            if (NavMesh.SamplePosition(new Vector3(worldPos.x, worldPos.y, 0f), out var hit, 6f, NavMesh.AllAreas))
            {
                Agent.SetDestination(hit.position);
                return true;
            }
            return false;
        }

        public bool Arrived =>
            Agent.isOnNavMesh && !Agent.pathPending &&
            (Agent.remainingDistance <= Agent.stoppingDistance + 0.05f || !Agent.hasPath) &&
            Agent.velocity.sqrMagnitude < 0.05f;
    }
}
