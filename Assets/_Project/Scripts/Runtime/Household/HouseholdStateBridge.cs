using SISS.UI.HUD;
using UnityEngine;

namespace StockSim.Runtime.Household
{
    /// <summary>
    /// Holds live household cash, loan, and mood values and pushes updates to PlayerHudController.
    /// </summary>
    public sealed class HouseholdStateBridge : MonoBehaviour
    {
        [SerializeField] private PlayerHudController hudController;
        [SerializeField] private int availableCash = 5000;
        [SerializeField] private int outstandingLoan = 10000;
        [SerializeField, Range(0, 100)] private int fatherMood = 74;
        [SerializeField, Range(0, 100)] private int wifeMood = 80;
        [SerializeField, Range(0, 100)] private int daughterMood = 80;

        public int AvailableCash => availableCash;
        public int OutstandingLoan => outstandingLoan;

        private void Start()
        {
            PushToHud();
        }

        public bool TrySpendCash(int amount)
        {
            if (amount <= 0) return true;
            if (availableCash < amount) return false;

            availableCash -= amount;
            PushToHud();
            return true;
        }

        public void ApplyMoodBoostAll(int delta)
        {
            fatherMood = Mathf.Clamp(fatherMood + delta, 0, 100);
            wifeMood = Mathf.Clamp(wifeMood + delta, 0, 100);
            daughterMood = Mathf.Clamp(daughterMood + delta, 0, 100);
            PushToHud();
        }

        public void ApplyWifeMoodBoost(int delta)
        {
            wifeMood = Mathf.Clamp(wifeMood + delta, 0, 100);
            PushToHud();
        }

        public void ApplyDaughterMoodBoost(int delta)
        {
            daughterMood = Mathf.Clamp(daughterMood + delta, 0, 100);
            PushToHud();
        }

        public void ShowSubtitle(string message)
        {
            hudController?.ShowSubtitle(message);
        }

        private void PushToHud()
        {
            if (hudController == null) return;
            hudController.SetFinances(availableCash, outstandingLoan);
            hudController.SetMoods(fatherMood, wifeMood, daughterMood);
        }
    }
}
