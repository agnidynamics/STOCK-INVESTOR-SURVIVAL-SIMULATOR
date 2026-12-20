using System.Collections.Generic;
using UnityEngine;

namespace StockSim.Runtime.Player
{
    public readonly struct InteractionOption
    {
        public readonly string OptionId;
        public readonly string Label;
        public readonly bool IsPrimary;

        public InteractionOption(string optionId, string label, bool isPrimary = false)
        {
            OptionId = optionId;
            Label = label;
            IsPrimary = isPrimary;
        }
    }

    public interface IProximityInteractable
    {
        string TargetDisplayName { get; }
        string ProximityHintText { get; }
        Transform InteractionOrigin { get; }
        float InteractionRadius { get; }
        IReadOnlyList<InteractionOption> GetInteractionOptions();
        void ExecuteOption(string optionId, PlayerInteractionCoordinator coordinator);
    }

    public interface IDirectProximityInteractable : IProximityInteractable
    {
        void ExecuteDirect(PlayerInteractionCoordinator coordinator);
    }
}
