using System.Collections.Generic;
using StockSim.Runtime.Player;
using UnityEngine;

namespace StockSim.Runtime.Workstation
{
    /// <summary>
    /// Computer desk interactable that offers "Trading / Research Mode" when the player is close.
    /// </summary>
    public sealed class ComputerInteractable : MonoBehaviour, IProximityInteractable
    {
        [SerializeField] private string displayName = "Workstation Computer";
        [SerializeField] private float interactionRadius = 2.4f;
        [SerializeField] private Transform monitorCameraAnchor;

        private static readonly InteractionOption[] Options =
        {
            new InteractionOption("trading_mode", "Trading / Research Mode", isPrimary: true)
        };

        public string TargetDisplayName => displayName;
        public string ProximityHintText => "Press E to interact with Computer";
        public Transform InteractionOrigin => transform;
        public float InteractionRadius => interactionRadius;

        public IReadOnlyList<InteractionOption> GetInteractionOptions() => Options;

        public void ExecuteOption(string optionId, PlayerInteractionCoordinator coordinator)
        {
            if (optionId == "trading_mode" && coordinator != null)
            {
                coordinator.EnterTradingMode(monitorCameraAnchor);
            }
        }
    }
}
