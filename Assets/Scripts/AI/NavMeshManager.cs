using System.Collections.Generic;
using NavMeshPlus.Components;
using UnityEngine;
using UnityEngine.AI;

namespace BotanicalGarden.AI
{
    /// <summary>
    /// Owns the scene's NavMeshPlus surface: runtime rebake (after an expansion or a furniture placement), point
    /// reservations so customers never share a target, and a start-up self test that proves paths exist.
    /// Yerleştirilen mobilyaların önündeki "inceleme noktaları" çalışma anında Register/Unregister ile eklenir.
    /// </summary>
    public class NavMeshManager : MonoBehaviour
    {
        public static NavMeshManager Instance { get; private set; }
        public NavMeshSurface surface;
        public bool selfTestOnStart = true;

        readonly List<TargetPoint> _points = new List<TargetPoint>();
        // Tek bir liste tekrar tekrar kullanılır: her rezervasyonda yeni liste (çöp/GC) oluşmasın.
        readonly List<TargetPoint> _scratch = new List<TargetPoint>();
        AsyncOperation _rebake;
        bool _rebakeAgain;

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

        public void Register(TargetPoint p) { if (p != null && !_points.Contains(p)) _points.Add(p); }
        public void Unregister(TargetPoint p) { if (p != null) { p.ReservedBy = null; _points.Remove(p); } }

        /// <summary>Senkron yeniden pişirme (genişleme açılınca, tek seferlik).</summary>
        public void Rebuild()
        {
            if (surface == null) { Debug.LogError("[NavMesh] NavMeshManager has no surface."); return; }
            Physics2D.SyncTransforms();
            surface.BuildNavMesh();
            Debug.Log("[NavMesh] Surface rebuilt at runtime.");
        }

        /// <summary>
        /// Arka planda güncelleme: mobilya konunca oyun donmasın diye UpdateNavMesh (AsyncOperation) kullanılır.
        /// Bir güncelleme sürerken yenisi istenirse bittiğinde bir kez daha çalıştırılır.
        /// </summary>
        public void RebuildAsync()
        {
            if (surface == null || surface.navMeshData == null) { Rebuild(); return; }
            if (_rebake != null && !_rebake.isDone) { _rebakeAgain = true; return; }
            Physics2D.SyncTransforms();
            _rebake = surface.UpdateNavMesh(surface.navMeshData);
            _rebake.completed += _ =>
            {
                if (Debug.isDebugBuild) Debug.Log("[NavMesh] Surface updated (async).");
                if (_rebakeAgain) { _rebakeAgain = false; RebuildAsync(); }
            };
        }

        public bool IsRebaking => _rebake != null && !_rebake.isDone;

        public void SelfTest()
        {
            var tri = NavMesh.CalculateTriangulation();
            Debug.Log($"[NavMesh] Triangulation: {tri.vertices.Length} vertices, {tri.indices.Length / 3} triangles.");
            var entrance = First(TargetPointType.Entrance);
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

        /// <summary>Boştaki bir noktayı rastgele ayırır. preferPlaced: önce mobilyaların önündeki noktalara bak.</summary>
        public TargetPoint ReserveRandom(TargetPointType type, Object owner, bool preferPlaced = false)
        {
            _scratch.Clear();
            if (preferPlaced)
                foreach (var p in _points) if (p.type == type && p.IsFree && p.isPlaced && p.isActiveAndEnabled) _scratch.Add(p);
            if (_scratch.Count == 0)
                foreach (var p in _points) if (p.type == type && p.IsFree && p.isActiveAndEnabled) _scratch.Add(p);
            if (_scratch.Count == 0) return null;
            var pick = _scratch[Random.Range(0, _scratch.Count)];
            pick.ReservedBy = owner;
            return pick;
        }

        /// <summary>Lowest free queue slot (front of the line first).</summary>
        public TargetPoint ReserveQueue(Object owner, int maxOrder = int.MaxValue)
        {
            TargetPoint slot = null;
            foreach (var p in _points)
                if (p.type == TargetPointType.Queue && p.IsFree && p.order < maxOrder && (slot == null || p.order < slot.order)) slot = p;
            if (slot != null) slot.ReservedBy = owner;
            return slot;
        }

        public TargetPoint First(TargetPointType type)
        {
            foreach (var p in _points) if (p.type == type) return p;
            return null;
        }

        public bool Has(TargetPointType type) => First(type) != null;

        public void Release(TargetPoint p, Object owner)
        {
            if (p != null && p.ReservedBy == owner) p.ReservedBy = null;
        }
    }
}
