using UnityEngine;

namespace SISS.UI.HUD
{
    /// <summary>
    /// Applies initial showcase state to PlayerHudController separately from the controller logic.
    /// </summary>
    public sealed class HudPreviewState : MonoBehaviour
    {
        [SerializeField] private PlayerHudController hudController;
        [SerializeField] private string initialDate = "Tue, Apr 15";
        [SerializeField] private string initialTime = "7:45 PM";
        [SerializeField] private float initialCash = 5000f;
        [SerializeField] private float initialLoan = 10000f;
        [SerializeField, Range(0, 100)] private int fatherMood = 74;
        [SerializeField, Range(0, 100)] private int wifeMood = 80;
        [SerializeField, Range(0, 100)] private int daughterMood = 80;
        [SerializeField] private string initialSubtitle = "Markets are showing positive momentum today.";
        [SerializeField] private HudNavTab initialTab = HudNavTab.Home;

        private void Start()
        {
            if (hudController == null)
            {
                return;
            }

            hudController.SetDateTime(initialDate, initialTime);
            hudController.SetFinances((decimal)initialCash, (decimal)initialLoan);
            hudController.SetMoods(fatherMood, wifeMood, daughterMood);
            hudController.SetActiveNavTab(initialTab);
            hudController.ShowSubtitle(initialSubtitle);
        }
    }
}
