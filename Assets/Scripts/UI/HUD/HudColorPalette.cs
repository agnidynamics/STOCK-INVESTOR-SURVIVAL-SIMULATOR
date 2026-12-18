using UnityEngine;

namespace SISS.UI.HUD
{
    /// <summary>
    /// Centralized color tokens for the InvestorPro Player HUD, derived from the concept art.
    /// </summary>
    public static class HudColorPalette
    {
        public static readonly Color TextPrimary = new Color32(243, 246, 250, 255);
        public static readonly Color TextSecondary = new Color32(168, 184, 206, 255);
        public static readonly Color LoanRed = new Color32(235, 87, 87, 255);

        public static readonly Color MoodHappy = new Color32(46, 212, 122, 255);
        public static readonly Color MoodNeutral = new Color32(76, 195, 255, 255);
        public static readonly Color MoodBored = new Color32(245, 166, 35, 255);
        public static readonly Color MoodSad = new Color32(235, 87, 87, 255);

        public static readonly Color Divider = new Color32(255, 255, 255, 76);

        public static Color GetMoodColor(int moodValue)
        {
            if (moodValue >= 75) return MoodHappy;
            if (moodValue >= 50) return MoodNeutral;
            if (moodValue >= 25) return MoodBored;
            return MoodSad;
        }

        public static string GetMoodStateLabel(int moodValue)
        {
            if (moodValue >= 75) return "Happy";
            if (moodValue >= 50) return "Neutral";
            if (moodValue >= 25) return "Bored";
            return "Sad";
        }
    }
}
