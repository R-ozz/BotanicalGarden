using UnityEngine;

namespace BotanicalGarden.AI
{
    /// <summary>
    /// Müşteri durumları (hocanın BaseEnemy'sindeki EnemyState enum'u gibi).
    /// ApproachingPlayer ve Talking yeni eklendi; eski akış (Entering → Browsing → SelectingPlant →
    /// WaitingForPlayer → Purchasing → Leaving) aynen duruyor.
    /// </summary>
    public enum CustomerState { Entering, Browsing, ApproachingPlayer, WaitingForPlayer, Talking, SelectingPlant, Purchasing, Leaving }

    /// <summary>Tiny explicit state machine: tracks current state, time in state and logs transitions.</summary>
    public class CustomerStateMachine
    {
        public CustomerState Current { get; private set; } = CustomerState.Entering;
        public CustomerState Previous { get; private set; } = CustomerState.Entering;
        public float TimeInState { get; private set; }
        public System.Action<CustomerState, CustomerState> Changed;
        string _owner;

        public CustomerStateMachine(string owner) { _owner = owner; }

        public void Tick(float dt) => TimeInState += dt;

        public void Go(CustomerState next)
        {
            if (next == Current) return;
            Previous = Current;
            Current = next;
            TimeInState = 0f;
            if (Debug.isDebugBuild) Debug.Log($"[Customer {_owner}] {Previous} -> {next}");
            Changed?.Invoke(Previous, next);
        }

        /// <summary>Havuzdan tekrar çıkan müşteri için baştan başlat.</summary>
        public void Reset(string owner)
        {
            _owner = owner;
            Previous = Current = CustomerState.Entering;
            TimeInState = 0f;
        }
    }
}
