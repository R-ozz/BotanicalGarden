using UnityEngine;

namespace BotanicalGarden.AI
{
    public enum CustomerState { Entering, Browsing, SelectingPlant, WaitingForPlayer, Purchasing, Leaving }

    /// <summary>Tiny explicit state machine: tracks current state, time in state and logs transitions.</summary>
    public class CustomerStateMachine
    {
        public CustomerState Current { get; private set; } = CustomerState.Entering;
        public float TimeInState { get; private set; }
        public System.Action<CustomerState, CustomerState> Changed;
        readonly string _owner;

        public CustomerStateMachine(string owner) { _owner = owner; }

        public void Tick(float dt) => TimeInState += dt;

        public void Go(CustomerState next)
        {
            if (next == Current) return;
            var prev = Current;
            Current = next;
            TimeInState = 0f;
            if (Debug.isDebugBuild) Debug.Log($"[Customer {_owner}] {prev} -> {next}");
            Changed?.Invoke(prev, next);
        }
    }
}
