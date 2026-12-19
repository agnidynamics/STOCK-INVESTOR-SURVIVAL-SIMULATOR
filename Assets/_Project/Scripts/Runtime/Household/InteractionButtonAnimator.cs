using UnityEngine;
using UnityEngine.EventSystems;

namespace StockSim.Runtime.Household
{
    /// <summary>
    /// Handles uniform default appearance, subtle hover enlargement, and active blue glow on click/press.
    /// </summary>
    public sealed class InteractionButtonAnimator : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private UnityEngine.UI.Image backgroundImage;
        [SerializeField] private Sprite defaultSprite;
        [SerializeField] private Sprite hoverSprite;
        [SerializeField] private Sprite activeBlueSprite;
        [SerializeField] private float hoverScale = 1.07f;
        [SerializeField] private float scaleSpeed = 14f;

        private bool _isHovered;
        private bool _isPressed;
        private bool _isSelected;
        private Vector3 _targetScale = Vector3.one;

        public void Configure(UnityEngine.UI.Image bg, Sprite defSprite, Sprite hovSprite, Sprite blueSprite)
        {
            backgroundImage = bg;
            defaultSprite = defSprite;
            hoverSprite = hovSprite;
            activeBlueSprite = blueSprite;
            _isHovered = false;
            _isPressed = false;
            _isSelected = false;
            _targetScale = Vector3.one;
            transform.localScale = Vector3.one;
            RefreshVisuals();
        }

        public void SetSelected(bool selected)
        {
            _isSelected = selected;
            RefreshVisuals();
        }

        private void Update()
        {
            if ((transform.localScale - _targetScale).sqrMagnitude > 0.00001f)
            {
                transform.localScale = Vector3.Lerp(transform.localScale, _targetScale, Time.unscaledDeltaTime * scaleSpeed);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
            _targetScale = Vector3.one * hoverScale;
            RefreshVisuals();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            _isPressed = false;
            _targetScale = Vector3.one;
            RefreshVisuals();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _isPressed = true;
            RefreshVisuals();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _isPressed = false;
            RefreshVisuals();
        }

        private void RefreshVisuals()
        {
            if (backgroundImage == null)
            {
                return;
            }

            if (_isPressed || _isSelected)
            {
                if (activeBlueSprite != null) backgroundImage.sprite = activeBlueSprite;
            }
            else if (_isHovered)
            {
                if (hoverSprite != null) backgroundImage.sprite = hoverSprite;
                else if (defaultSprite != null) backgroundImage.sprite = defaultSprite;
            }
            else
            {
                if (defaultSprite != null) backgroundImage.sprite = defaultSprite;
            }
        }
    }
}
