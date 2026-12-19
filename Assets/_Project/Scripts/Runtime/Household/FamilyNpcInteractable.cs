using System.Collections.Generic;
using StockSim.Runtime.Player;
using UnityEngine;

namespace StockSim.Runtime.Household
{
    public enum FamilyRole
    {
        Wife,
        Daughter
    }

    /// <summary>
    /// Placeholder interactable for Wife and Daughter NPCs (GDD 11.4).
    /// </summary>
    public sealed class FamilyNpcInteractable : MonoBehaviour, IProximityInteractable
    {
        [SerializeField] private FamilyRole role = FamilyRole.Daughter;
        [SerializeField] private string displayName = "Daughter";
        [SerializeField] private float interactionRadius = 2.3f;
        [SerializeField] private HouseholdStateBridge householdState;

        private static readonly InteractionOption[] DaughterOptions =
        {
            new InteractionOption("play", "Play", isPrimary: true),
            new InteractionOption("hug", "Hug"),
            new InteractionOption("buy_toy", "Buy Toy ($25)")
        };

        private static readonly InteractionOption[] WifeOptions =
        {
            new InteractionOption("talk", "Talk", isPrimary: true),
            new InteractionOption("hug", "Hug"),
            new InteractionOption("give_gift", "Give Gift ($40)")
        };

        public string TargetDisplayName => displayName;
        public string ProximityHintText => role == FamilyRole.Wife
            ? "Press E to talk to Wife"
            : "Press E to talk to Daughter";
        public Transform InteractionOrigin => transform;
        public float InteractionRadius => interactionRadius;

        public IReadOnlyList<InteractionOption> GetInteractionOptions()
        {
            return role == FamilyRole.Daughter ? DaughterOptions : WifeOptions;
        }

        public void ExecuteOption(string optionId, PlayerInteractionCoordinator coordinator)
        {
            if (householdState == null)
            {
                return;
            }

            if (role == FamilyRole.Daughter)
            {
                switch (optionId)
                {
                    case "play":
                        householdState.ApplyDaughterMoodBoost(4);
                        householdState.ShowSubtitle("Daughter: \"Yay! Let's play together, Dad!\"");
                        break;
                    case "hug":
                        householdState.ApplyDaughterMoodBoost(3);
                        householdState.ShowSubtitle("You hug your daughter. She smiles brightly.");
                        break;
                    case "buy_toy":
                        if (householdState.TrySpendCash(25))
                        {
                            householdState.ApplyDaughterMoodBoost(8);
                            householdState.ShowSubtitle("Daughter: \"Thank you for the new toy!\"");
                        }
                        else
                        {
                            householdState.ShowSubtitle("Not enough cash for a toy ($25).");
                        }
                        break;
                }
            }
            else
            {
                switch (optionId)
                {
                    case "talk":
                        householdState.ApplyWifeMoodBoost(3);
                        householdState.ShowSubtitle("Wife: \"Take your time with the market today—we've got this.\"");
                        break;
                    case "hug":
                        householdState.ApplyWifeMoodBoost(4);
                        householdState.ShowSubtitle("You share a supportive hug with your wife.");
                        break;
                    case "give_gift":
                        if (householdState.TrySpendCash(40))
                        {
                            householdState.ApplyWifeMoodBoost(8);
                            householdState.ShowSubtitle("Wife: \"That's so thoughtful of you—thank you!\"");
                        }
                        else
                        {
                            householdState.ShowSubtitle("Not enough cash for a gift ($40).");
                        }
                        break;
                }
            }
        }
    }
}
