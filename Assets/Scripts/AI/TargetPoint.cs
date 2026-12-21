using UnityEngine;

namespace BotanicalGarden.AI
{
    public enum TargetPointType { Entrance, Browse, Queue, Exit, Service }

    /// <summary>A NavMesh destination customers can reserve (one customer per point).</summary>
    public class TargetPoint : MonoBehaviour
    {
        public TargetPointType type;
        [Tooltip("Queue order (0 = front of the cashier line).")]
        public int order;
        [Tooltip("Oyuncunun yerleştirdiği bir mobilyanın önündeki nokta (müşteriler önce bunlara bakar).")]
        public bool isPlaced;
        public Object ReservedBy { get; set; }
        public bool IsFree => ReservedBy == null;

        void OnDrawGizmos()
        {
            Gizmos.color = type == TargetPointType.Browse ? Color.green : type == TargetPointType.Queue ? Color.yellow : Color.magenta;
            Gizmos.DrawWireSphere(transform.position, 0.25f);
        }
    }
}
