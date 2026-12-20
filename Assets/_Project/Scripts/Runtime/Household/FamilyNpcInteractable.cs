using System.Collections.Generic;
using StockSim.Core.Household;
using StockSim.Runtime.Player;
using StockSim.Runtime.Session;
using UnityEngine;

namespace StockSim.Runtime.Household
{
    public enum FamilyRole
    {
        Wife,
        Daughter
    }

    /// <summary>
    /// Interactable anchor for Wife and Daughter NPCs (Phase 3A-2).
    /// Sits cleanly on the swappable NPC root so art meshes can be dropped into VisualMesh without rewiring scripts.
    /// </summary>
    public sealed class FamilyNpcInteractable : MonoBehaviour, IDirectProximityInteractable
    {
        [SerializeField] private FamilyRole role = FamilyRole.Daughter;
        [SerializeField] private string displayName = "Daughter";
        [SerializeField] private float interactionRadius = 2.4f;
        [SerializeField] private HouseholdUiCoordinator uiCoordinator;
        [SerializeField] private MarketSessionController sessionController;
        [SerializeField] private HouseholdStateBridge householdState;

        private readonly InteractionOption[] _fallbackOptions =
        {
            new InteractionOption("talk", "Talk", isPrimary: true)
        };

        public FamilyRole Role => role;
        public string TargetDisplayName => displayName;
        public string ProximityHintText => role == FamilyRole.Wife
            ? "Press E to talk to Wife"
            : "Press E to talk to Daughter";
        public Transform InteractionOrigin => transform;
        public float InteractionRadius => interactionRadius;

        public IReadOnlyList<InteractionOption> GetInteractionOptions() => _fallbackOptions;

        public void ExecuteDirect(PlayerInteractionCoordinator coordinator)
        {
            OpenDialogue();
        }

        public void ExecuteOption(string optionId, PlayerInteractionCoordinator coordinator)
        {
            if (optionId == "talk")
            {
                OpenDialogue();
            }
        }

        private void OpenDialogue()
        {
            if (uiCoordinator == null)
            {
                uiCoordinator = FindAnyObjectByType<HouseholdUiCoordinator>();
            }
            if (uiCoordinator != null)
            {
                uiCoordinator.OpenFamilyDialogue(role);
                return;
            }

            if (sessionController == null)
            {
                sessionController = FindAnyObjectByType<MarketSessionController>();
            }
            if (sessionController != null && sessionController.IsInitialized)
            {
                FamilyMember member = role == FamilyRole.Wife ? FamilyMember.Wife : FamilyMember.Daughter;
                HouseholdActionResult res = sessionController.PassTimeWithFamily(member, 60);
                householdState?.ShowSubtitle(res.Message);
            }
        }
    }
}
