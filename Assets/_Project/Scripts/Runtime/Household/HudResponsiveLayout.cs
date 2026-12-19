using UnityEngine;
using UnityEngine.UI;

namespace SISS.UI.HUD
{
    /// <summary>
    /// Keeps the bottom HUD bar centered and bounded across 4:3, 16:10, 16:9, and 21:9 resolutions
    /// while preserving the 1080p layout proportions.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public sealed class HudResponsiveLayout : MonoBehaviour
    {
        [SerializeField] private float horizontalMargin = 20f;
        [SerializeField] private float maxBarWidth = 1880f;
        [SerializeField] private float baseSpacing = -10f;
        [SerializeField] private float narrowSpacing = -14f;
        [SerializeField] private float narrowThresholdWidth = 1620f;
        [SerializeField] private RectTransform moodAnchorTarget;
        [SerializeField] private RectTransform moodPopupRect;

        private RectTransform _rectTransform;
        private RectTransform _parentRect;
        private HorizontalLayoutGroup _layoutGroup;
        private float _lastParentWidth = -1f;

        private void Awake()
        {
            CacheComponents();
            ApplyResponsiveWidth();
        }

        private void OnEnable()
        {
            CacheComponents();
            ApplyResponsiveWidth();
        }

        private void OnRectTransformDimensionsChange()
        {
            ApplyResponsiveWidth();
        }

        private void Update()
        {
            if (_parentRect == null)
            {
                CacheComponents();
            }

            if (_parentRect != null && !Mathf.Approximately(_parentRect.rect.width, _lastParentWidth))
            {
                ApplyResponsiveWidth();
            }
        }

        private void LateUpdate()
        {
            if (Application.isPlaying)
            {
                AlignMoodPopup();
            }
        }

        private void CacheComponents()
        {
            _rectTransform = GetComponent<RectTransform>();
            _parentRect = transform.parent as RectTransform;
            _layoutGroup = GetComponent<HorizontalLayoutGroup>();
        }

        public void ApplyResponsiveWidth()
        {
            if (_rectTransform == null || _parentRect == null)
            {
                return;
            }

            float parentWidth = _parentRect.rect.width;
            if (parentWidth <= 0f)
            {
                return;
            }

            _lastParentWidth = parentWidth;

            float availableWidth = Mathf.Max(600f, parentWidth - (horizontalMargin * 2f));
            float targetWidth = Mathf.Min(availableWidth, maxBarWidth);

            _rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, targetWidth);

            if (_layoutGroup != null)
            {
                _layoutGroup.spacing = targetWidth < narrowThresholdWidth ? narrowSpacing : baseSpacing;
            }

            if (Application.isPlaying)
            {
                AlignMoodPopup();
            }
        }

        private void AlignMoodPopup()
        {
            if (moodAnchorTarget == null || moodPopupRect == null || _rectTransform == null || _parentRect == null)
            {
                return;
            }

            if (_parentRect.rect.width <= 0f || moodAnchorTarget.rect.width <= 0f)
            {
                return;
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_rectTransform);
            Vector3 localPos = _parentRect.InverseTransformPoint(moodAnchorTarget.position);
            Vector2 anchored = moodPopupRect.anchoredPosition;
            if (!Mathf.Approximately(anchored.x, localPos.x))
            {
                anchored.x = localPos.x;
                moodPopupRect.anchoredPosition = anchored;
            }
        }
    }
}
