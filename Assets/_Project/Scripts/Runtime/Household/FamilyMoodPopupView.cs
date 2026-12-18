using TMPro;
using UnityEngine;

namespace SISS.UI.HUD
{
    /// <summary>
    /// Slide-up panel displaying individual mood values for Father, Wife, and Daughter (GDD 11.1 & 18.2).
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class FamilyMoodPopupView : MonoBehaviour
    {
        [Header("Player / Father")]
        [SerializeField] private TMP_Text fatherValueText;
        [SerializeField] private UnityEngine.UI.Image fatherFillImage;

        [Header("Wife")]
        [SerializeField] private TMP_Text wifeValueText;
        [SerializeField] private UnityEngine.UI.Image wifeFillImage;

        [Header("Daughter")]
        [SerializeField] private TMP_Text daughterValueText;
        [SerializeField] private UnityEngine.UI.Image daughterFillImage;

        [Header("Animation")]
        [SerializeField] private float slideDistance = 16f;
        [SerializeField] private float transitionSpeed = 12f;

        private CanvasGroup _canvasGroup;
        private RectTransform _rectTransform;
        private float _openAnchoredY;
        private bool _isOpen;
        private float _visibility;
        private bool _initialized;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            InitializeIfNeeded();
        }

        private void InitializeIfNeeded()
        {
            if (_initialized)
            {
                return;
            }

            _canvasGroup = GetComponent<CanvasGroup>();
            _rectTransform = GetComponent<RectTransform>();
            _openAnchoredY = _rectTransform.anchoredPosition.y;
            _initialized = true;
            ApplyVisibilityImmediate(false);
        }

        private void Update()
        {
            float target = _isOpen ? 1f : 0f;
            if (Mathf.Approximately(_visibility, target))
            {
                return;
            }

            _visibility = Mathf.MoveTowards(_visibility, target, Time.unscaledDeltaTime * transitionSpeed);
            ApplyVisibility(_visibility);
        }

        public void SetOpen(bool open, bool immediate = false)
        {
            InitializeIfNeeded();
            _isOpen = open;
            if (immediate)
            {
                ApplyVisibilityImmediate(open);
            }
            else if (open && !gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }
        }

        public void Toggle()
        {
            SetOpen(!_isOpen);
        }

        public void SetMoodValues(int fatherMood, int wifeMood, int daughterMood)
        {
            UpdateRow(fatherValueText, fatherFillImage, Mathf.Clamp(fatherMood, 0, 100));
            UpdateRow(wifeValueText, wifeFillImage, Mathf.Clamp(wifeMood, 0, 100));
            UpdateRow(daughterValueText, daughterFillImage, Mathf.Clamp(daughterMood, 0, 100));
        }

        private static void UpdateRow(TMP_Text label, UnityEngine.UI.Image fill, int mood)
        {
            Color color = HudColorPalette.GetMoodColor(mood);
            string state = HudColorPalette.GetMoodStateLabel(mood);

            if (label != null)
            {
                label.text = $"{mood}%  {state}";
                label.color = color;
            }

            if (fill != null)
            {
                fill.fillAmount = mood / 100f;
                fill.color = color;
            }
        }

        private void ApplyVisibilityImmediate(bool open)
        {
            _visibility = open ? 1f : 0f;
            ApplyVisibility(_visibility);
        }

        private void ApplyVisibility(float t)
        {
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = t;
                _canvasGroup.interactable = t > 0.9f;
                _canvasGroup.blocksRaycasts = t > 0.1f;
            }

            if (_rectTransform != null)
            {
                Vector2 pos = _rectTransform.anchoredPosition;
                pos.y = _openAnchoredY - slideDistance * (1f - t);
                _rectTransform.anchoredPosition = pos;
            }
        }
    }
}
