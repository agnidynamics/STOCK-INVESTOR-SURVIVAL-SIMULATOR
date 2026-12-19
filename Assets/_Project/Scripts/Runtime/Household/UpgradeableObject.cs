using System.Collections.Generic;
using StockSim.Data;
using StockSim.Runtime.Player;
using UnityEngine;

namespace StockSim.Runtime.Household
{
    /// <summary>
    /// Marks a household prop (e.g. TV) as upgradeable, referencing UpgradeItemData tiers (cost + preview Sprite).
    /// </summary>
    public sealed class UpgradeableObject : MonoBehaviour, IProximityInteractable
    {
        [SerializeField] private UpgradeItemData catalog;
        [SerializeField] private int currentTierIndex;
        [SerializeField] private float interactionRadius = 2.6f;
        [SerializeField] private UpgradePanelView upgradePanelView;

        private readonly List<InteractionOption> _optionsBuffer = new List<InteractionOption>(1);

        public UpgradeItemData Catalog => catalog;
        public int CurrentTierIndex => currentTierIndex;
        public bool CanUpgrade => catalog != null && currentTierIndex + 1 < catalog.Tiers.Count;
        public UpgradeTierEntry NextTier => CanUpgrade ? catalog.Tiers[currentTierIndex + 1] : null;

        public string TargetDisplayName => catalog != null ? catalog.ItemDisplayName : gameObject.name;
        public string ProximityHintText => $"Press E to interact with {TargetDisplayName}";
        public Transform InteractionOrigin => transform;
        public float InteractionRadius => interactionRadius;

        public IReadOnlyList<InteractionOption> GetInteractionOptions()
        {
            _optionsBuffer.Clear();
            string label = CanUpgrade
                ? $"Upgrade {TargetDisplayName} (${NextTier.upgradeCost:N0})"
                : $"{TargetDisplayName} Info (Maxed)";
            _optionsBuffer.Add(new InteractionOption("open_upgrade", label, isPrimary: true));
            return _optionsBuffer;
        }

        public void ExecuteOption(string optionId, PlayerInteractionCoordinator coordinator)
        {
            if (optionId == "open_upgrade" && upgradePanelView != null)
            {
                upgradePanelView.OpenForTarget(this);
            }
        }

        public void ApplyUpgrade()
        {
            if (!CanUpgrade)
            {
                return;
            }

            currentTierIndex++;
            // Subtle placeholder visual progression until final 3D models are swapped in
            transform.localScale = transform.localScale * 1.12f;
        }
    }
}
