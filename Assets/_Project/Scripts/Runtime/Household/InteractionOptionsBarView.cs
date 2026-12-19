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
    /// with a trailing Close button that re-enables the FPS controller.
    /// </summary>
    public sealed class InteractionOptionsBarView : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private PlayerInteractionCoordinator coordinator;
        [SerializeField] private PlayerHudController hudController;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private TMP_Text targetLabelText;
        [SerializeField] private Transform buttonContainer;

        [Header("Button Styling")]
        [SerializeField] private Sprite primaryButtonSprite;
        [SerializeField] private Sprite secondaryButtonSprite;
        [SerializeField] private Sprite closeButtonSprite;

        private readonly List<GameObject> _spawnedButtons = new List<GameObject>();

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
                    Sprite sprite = opt.IsPrimary ? primaryButtonSprite : secondaryButtonSprite;
                    CreateActionButton(opt.Label, sprite, () =>
                    {
                        hudController?.PlayButtonClick();
                        coordinator?.SelectOption(opt.OptionId);
                    });
                }
            }

            // Trailing Close button to hide options and reactivate FPS controller
            CreateActionButton("Close", closeButtonSprite != null ? closeButtonSprite : secondaryButtonSprite, () =>
            {
                hudController?.PlayButtonClick();
                coordinator?.DismissCurrentOptions();
            }, new Color32(235, 110, 110, 255));

            ShowImmediate();
        }

        private void HandleOptionsHidden()
        {
            HideImmediate();
            ClearButtons();
        }

        private void CreateActionButton(string label, Sprite bgSprite, UnityEngine.Events.UnityAction onClick, Color? textTint = null)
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
            img.sprite = bgSprite;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.raycastTarget = true;

            var btn = btnGo.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.16f, 1.16f, 1.16f, 1f);
            colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            colors.fadeDuration = 0.1f;
            btn.colors = colors;
            btn.onClick.AddListener(onClick);

            var textGo = new GameObject("Label", typeof(RectTransform));
            textGo.transform.SetParent(btnGo.transform, false);
            var textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(24f, 16f);
            textRect.offsetMax = new Vector2(-24f, -16f);

            var tmp = textGo.AddComponent<TextMeshProUGUI>();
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
