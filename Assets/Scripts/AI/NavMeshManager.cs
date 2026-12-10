using System.Collections.Generic;
using System.Linq;
using NavMeshPlus.Components;
using UnityEngine;
using UnityEngine.AI;

namespace BotanicalGarden.AI
{
    /// <summary>
    /// Owns the scene's NavMeshPlus surface: runtime rebake (after an expansion), point reservations so customers
    /// never share a target, and a start-up self test that proves paths exist (results go to the log / Player.log).
    /// </summary>
    public class NavMeshManager : MonoBehaviour
    {
        public static NavMeshManager Instance { get; private set; }
        public NavMeshSurface surface;
        public bool selfTestOnStart = true;

        readonly List<TargetPoint> _points = new List<TargetPoint>();

        void Awake()
        {
            Instance = this;
            _points.AddRange(FindObjectsByType<TargetPoint>(FindObjectsSortMode.None));
        }

        void Start()
        {
            if (surface != null && surface.navMeshData == null)
            {
                Debug.LogWarning("[NavMesh] No baked data found, baking at runtime.");
                Rebuild();
            }
            if (selfTestOnStart) SelfTest();
        }

        public void Rebuild()
        {
            if (surface == null) { Debug.LogError("[NavMesh] NavMeshManager has no surface."); return; }
            Physics2D.SyncTransforms();
            surface.BuildNavMesh();
            Debug.Log("[NavMesh] Surface rebuilt at runtime.");
        }

        public void SelfTest()
        {
            var tri = NavMesh.CalculateTriangulation();
            Debug.Log($"[NavMesh] Triangulation: {tri.vertices.Length} vertices, {tri.indices.Length / 3} triangles.");
            var entrance = _points.FirstOrDefault(p => p.type == TargetPointType.Entrance);
            if (entrance == null) return;
            int ok = 0, fail = 0;
            var path = new NavMeshPath();
            foreach (var p in _points)
            {
                if (p == entrance) continue;
                bool found = NavMesh.SamplePosition(entrance.transform.position, out var a, 1f, NavMesh.AllAreas) &&
                             NavMesh.SamplePosition(p.transform.position, out var b, 1f, NavMesh.AllAreas) &&
                             NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) &&
                             path.status == NavMeshPathStatus.PathComplete;
                if (found) ok++;
                else { fail++; Debug.LogWarning($"[NavMesh] No complete path Entrance -> {p.name} ({p.type})"); }
            }
            Debug.Log($"[NavMesh] Self-test: {ok} reachable target points, {fail} unreachable.");
        }

        public TargetPoint ReserveRandom(TargetPointType type, Object owner)
        {
            var free = _points.Where(p => p.type == type && p.IsFree).ToList();
            if (free.Count == 0) return null;
            var pick = free[Random.Range(0, free.Count)];
            pick.ReservedBy = owner;
            return pick;
        }

        /// <summary>Lowest free queue slot (front of the line first).</summary>
        public TargetPoint ReserveQueue(Object owner, int maxOrder = int.MaxValue)
        {
            var slot = _points.Where(p => p.type == TargetPointType.Queue && p.IsFree && p.order < maxOrder)
                              .OrderBy(p => p.order).FirstOrDefault();
            if (slot != null) slot.ReservedBy = owner;
            return slot;
        }

        public TargetPoint First(TargetPointType type) => _points.FirstOrDefault(p => p.type == type);

        public void Release(TargetPoint p, Object owner)
        {
            if (p != null && p.ReservedBy == owner) p.ReservedBy = null;
        }
    }
}
