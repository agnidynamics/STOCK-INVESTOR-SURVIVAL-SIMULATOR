using System;
using TMPro;
using UnityEngine;

namespace SISS.UI.HUD
{
    public enum HudNavTab
    {
        Home = 0,
        Shop = 1,
        Sleep = 2
    }

    /// <summary>
    /// Controls the persistent bottom Player HUD, subtitle strip, and mood slide-up panel (GDD 18.1 & 18.2).
    /// </summary>
    public sealed class PlayerHudController : MonoBehaviour
    {
        [Header("Status Pills")]
        [SerializeField] private TMP_Text dateText;
        [SerializeField] private TMP_Text timeText;
        [SerializeField] private TMP_Text cashText;
        [SerializeField] private TMP_Text loanText;

        [Header("Combined Mood Pill")]
        [SerializeField] private UnityEngine.UI.Button moodButton;
        [SerializeField] private TMP_Text moodPercentText;
        [SerializeField] private UnityEngine.UI.Image moodFillImage;
        [SerializeField] private FamilyMoodPopupView moodPopupView;

        [Header("Navigation Buttons")]
        [SerializeField] private UnityEngine.UI.Button homeButton;
        [SerializeField] private UnityEngine.UI.Button shopButton;
        [SerializeField] private UnityEngine.UI.Button sleepButton;
        [SerializeField] private UnityEngine.UI.Image homeBackground;
        [SerializeField] private UnityEngine.UI.Image shopBackground;
        [SerializeField] private UnityEngine.UI.Image sleepBackground;

        [Header("Button Sprites")]
        [SerializeField] private Sprite normalPillSprite;
        [SerializeField] private Sprite activeNavPillSprite;

        [Header("Subtitle Strip")]
        [SerializeField] private CanvasGroup subtitleCanvasGroup;
        [SerializeField] private TMP_Text subtitleText;

        [Header("Audio")]
        [SerializeField] private AudioSource sfxAudioSource;
        [SerializeField] private AudioClip buttonClickClip;

        public event Action OnHomeClicked;
        public event Action OnShopClicked;
        public event Action OnSleepClicked;
        public event Action<bool> OnMoodPanelToggled;

        public HudNavTab ActiveTab { get; private set; } = HudNavTab.Home;

        private void Awake()
        {
            WireButtons();
            ApplyActiveNavVisuals(ActiveTab);
        }

        private void OnDestroy()
        {
            UnwireButtons();
        }

        private void WireButtons()
        {
            if (moodButton != null)
            {
                moodButton.onClick.AddListener(HandleMoodClicked);
            }

            if (homeButton != null)
            {
                homeButton.onClick.AddListener(HandleHomeClicked);
            }

            if (shopButton != null)
            {
                shopButton.onClick.AddListener(HandleShopClicked);
            }

            if (sleepButton != null)
            {
                sleepButton.onClick.AddListener(HandleSleepClicked);
            }
        }

        private void UnwireButtons()
        {
            if (moodButton != null) moodButton.onClick.RemoveListener(HandleMoodClicked);
            if (homeButton != null) homeButton.onClick.RemoveListener(HandleHomeClicked);
            if (shopButton != null) shopButton.onClick.RemoveListener(HandleShopClicked);
            if (sleepButton != null) sleepButton.onClick.RemoveListener(HandleSleepClicked);
        }

        public void SetDateTime(string dateDisplay, string timeDisplay)
        {
            if (dateText != null)
            {
                dateText.text = dateDisplay;
            }

            if (timeText != null)
            {
                timeText.text = timeDisplay;
            }
        }

        public void SetFinances(decimal availableCash, decimal outstandingLoan)
        {
            if (cashText != null)
            {
                cashText.text = FormatWholeOrCentsCurrency(availableCash);
            }

            if (loanText != null)
            {
                loanText.text = $"{FormatWholeOrCentsCurrency(outstandingLoan)} (Loan)";
                loanText.color = outstandingLoan > 0m ? HudColorPalette.LoanRed : HudColorPalette.MoodHappy;
            }
        }

        public void SetMoods(int fatherMood, int wifeMood, int daughterMood)
        {
            int father = Mathf.Clamp(fatherMood, 0, 100);
            int wife = Mathf.Clamp(wifeMood, 0, 100);
            int daughter = Mathf.Clamp(daughterMood, 0, 100);
            int combined = Mathf.RoundToInt((father + wife + daughter) / 3f);

            Color moodColor = HudColorPalette.GetMoodColor(combined);

            if (moodPercentText != null)
            {
                moodPercentText.text = $"{combined}%";
                moodPercentText.color = moodColor;
            }

            if (moodFillImage != null)
            {
                moodFillImage.fillAmount = combined / 100f;
                moodFillImage.color = moodColor;
            }

            if (moodPopupView != null)
            {
                moodPopupView.SetMoodValues(father, wife, daughter);
            }
        }

        public void SetActiveNavTab(HudNavTab tab)
        {
            ActiveTab = tab;
            ApplyActiveNavVisuals(tab);
        }

        public void CloseMoodPopupImmediate()
        {
            if (moodPopupView != null)
            {
                moodPopupView.SetOpen(false, immediate: true);
            }
        }

        public void ShowSubtitle(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                HideSubtitle();
                return;
            }

            if (subtitleText != null)
            {
                subtitleText.text = message;
            }

            if (subtitleCanvasGroup != null)
            {
                subtitleCanvasGroup.gameObject.SetActive(true);
                subtitleCanvasGroup.alpha = 1f;
            }
        }

        public void HideSubtitle()
        {
            if (subtitleText != null)
            {
                subtitleText.text = string.Empty;
            }

            if (subtitleCanvasGroup != null)
            {
                subtitleCanvasGroup.alpha = 0f;
                subtitleCanvasGroup.gameObject.SetActive(false);
            }
        }

        private void ApplyActiveNavVisuals(HudNavTab tab)
        {
            SetNavPillSprite(homeBackground, tab == HudNavTab.Home);
            SetNavPillSprite(shopBackground, tab == HudNavTab.Shop);
            SetNavPillSprite(sleepBackground, tab == HudNavTab.Sleep);
        }

        private void SetNavPillSprite(UnityEngine.UI.Image targetImage, bool isActive)
        {
            if (targetImage == null)
            {
                return;
            }

            Sprite chosen = isActive ? activeNavPillSprite : normalPillSprite;
            if (chosen != null)
            {
                targetImage.sprite = chosen;
            }
        }

        private void HandleMoodClicked()
        {
            PlayButtonClick();
            if (moodPopupView != null)
            {
                moodPopupView.Toggle();
                OnMoodPanelToggled?.Invoke(moodPopupView.IsOpen);
            }
            else
            {
                OnMoodPanelToggled?.Invoke(false);
            }
        }

        private void HandleHomeClicked()
        {
            PlayButtonClick();
            SetActiveNavTab(HudNavTab.Home);
            OnHomeClicked?.Invoke();
        }

        private void HandleShopClicked()
        {
            PlayButtonClick();
            SetActiveNavTab(HudNavTab.Shop);
            OnShopClicked?.Invoke();
        }

        private void HandleSleepClicked()
        {
            PlayButtonClick();
            SetActiveNavTab(HudNavTab.Sleep);
            OnSleepClicked?.Invoke();
        }

        public void PlayButtonClick()
        {
            if (sfxAudioSource != null && buttonClickClip != null)
            {
                sfxAudioSource.pitch = UnityEngine.Random.Range(0.97f, 1.03f);
                sfxAudioSource.PlayOneShot(buttonClickClip);
            }
        }

        private static string FormatWholeOrCentsCurrency(decimal amount)
        {
            return decimal.Truncate(amount) == amount
                ? $"${amount:N0}"
                : $"${amount:N2}";
        }
    }
}
