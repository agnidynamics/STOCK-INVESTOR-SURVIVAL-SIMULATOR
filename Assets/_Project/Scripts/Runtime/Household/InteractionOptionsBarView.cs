using System.Collections.Generic;
using SISS.UI.HUD;
using StockSim.Runtime.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Household
{
    /// <summary>
    /// Displays proximity-based contextual interaction buttons at the bottom of the screen
    /// with uniform default states, hover enlargement, blue active click state, and a trailing Close button.
    /// </summary>
    public sealed class InteractionOptionsBarView : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private PlayerInteractionCoordinator coordinator;
        [SerializeField] private PlayerHudController hudController;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private TMP_Text targetLabelText;
        [SerializeField] private Transform buttonContainer;

        [Header("Button Sprites & Font")]
        [SerializeField] private Sprite defaultButtonSprite;
        [SerializeField] private Sprite hoverButtonSprite;
        [SerializeField] private Sprite activeBlueSprite;
        [SerializeField] private TMP_FontAsset buttonFont;

        private readonly List<GameObject> _spawnedButtons = new List<GameObject>();
        private readonly List<InteractionButtonAnimator> _buttonAnimators = new List<InteractionButtonAnimator>();

        private void Awake()
        {
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }
            HideImmediate();
        }

        private void OnEnable()
        {
            if (coordinator != null)
            {
                coordinator.OnOptionsShown += HandleOptionsShown;
                coordinator.OnOptionsHidden += HandleOptionsHidden;
            }
        }

        private void OnDisable()
        {
            if (coordinator != null)
            {
                coordinator.OnOptionsShown -= HandleOptionsShown;
                coordinator.OnOptionsHidden -= HandleOptionsHidden;
            }
        }

        private void HandleOptionsShown(IProximityInteractable target, IReadOnlyList<InteractionOption> options)
        {
            ClearButtons();

            if (targetLabelText != null)
            {
                targetLabelText.text = target.TargetDisplayName;
            }

            if (options != null)
            {
                for (int i = 0; i < options.Count; i++)
                {
                    InteractionOption opt = options[i];
                    CreateActionButton(opt.Label, null, anim =>
                    {
                        SelectButtonVisual(anim);
                        hudController?.PlayButtonClick();
                        coordinator?.SelectOption(opt.OptionId);
                    });
                }
            }

            // Trailing Close button with the exact same default state, hover scale, and click blue state
            CreateActionButton("Close", new Color32(235, 110, 110, 255), anim =>
            {
                SelectButtonVisual(anim);
                hudController?.PlayButtonClick();
                coordinator?.DismissCurrentOptions();
            });

            ShowImmediate();
        }

        private void HandleOptionsHidden()
        {
            HideImmediate();
            ClearButtons();
        }

        private void SelectButtonVisual(InteractionButtonAnimator selected)
        {
            for (int i = 0; i < _buttonAnimators.Count; i++)
            {
                if (_buttonAnimators[i] != null)
                {
                    _buttonAnimators[i].SetSelected(_buttonAnimators[i] == selected);
                }
            }
        }

        private void CreateActionButton(
            string label,
            Color? textTint,
            System.Action<InteractionButtonAnimator> onClicked)
        {
            if (buttonContainer == null)
            {
                return;
            }

            var btnGo = new GameObject($"Option_{label}", typeof(RectTransform));
            btnGo.transform.SetParent(buttonContainer, false);

            var le = btnGo.AddComponent<LayoutElement>();
            le.preferredHeight = 72f;
            le.minWidth = Mathf.Max(140f, label.Length * 13f + 72f);
            le.preferredWidth = Mathf.Max(160f, label.Length * 14f + 84f);

            var img = btnGo.AddComponent<UnityEngine.UI.Image>();
            img.sprite = defaultButtonSprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.raycastTarget = true;

            var btn = btnGo.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;

            var animator = btnGo.AddComponent<InteractionButtonAnimator>();
            animator.Configure(img, defaultButtonSprite, hoverButtonSprite, activeBlueSprite);
            btn.onClick.AddListener(() => onClicked?.Invoke(animator));

            var textGo = new GameObject("Label", typeof(RectTransform));
            textGo.transform.SetParent(btnGo.transform, false);
            var textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(24f, 16f);
            textRect.offsetMax = new Vector2(-24f, -16f);

            var tmp = textGo.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset resolvedFont = buttonFont != null ? buttonFont : (targetLabelText != null ? targetLabelText.font : null);
            if (resolvedFont != null)
            {
                tmp.font = resolvedFont;
                if (resolvedFont.material != null) tmp.fontSharedMaterial = resolvedFont.material;
            }
            tmp.text = label;
            tmp.fontSize = 21f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = textTint ?? HudColorPalette.TextPrimary;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 15f;
            tmp.fontSizeMax = 22f;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;

            _spawnedButtons.Add(btnGo);
            _buttonAnimators.Add(animator);
        }

        private void ClearButtons()
        {
            for (int i = 0; i < _spawnedButtons.Count; i++)
            {
                if (_spawnedButtons[i] != null)
                {
                    Destroy(_spawnedButtons[i]);
                }
            }
            _spawnedButtons.Clear();
            _buttonAnimators.Clear();
        }

        private void ShowImmediate()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }
            gameObject.SetActive(true);
        }

        private void HideImmediate()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
        }
    }
}
