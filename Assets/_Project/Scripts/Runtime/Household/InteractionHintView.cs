using StockSim.Runtime.Player;
using TMPro;
using UnityEngine;

namespace StockSim.Runtime.Household
{
    /// <summary>
    /// Displays the "Press E to talk to Wife/Daughter" or "Press E to interact" prompt while nearby.
    /// </summary>
    public sealed class InteractionHintView : MonoBehaviour
    {
        [SerializeField] private PlayerInteractionCoordinator coordinator;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private TMP_Text hintText;

        private void Awake()
        {
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }
            Hide();
        }

        private void OnEnable()
        {
            if (coordinator != null)
            {
                coordinator.OnHintShown += Show;
                coordinator.OnHintHidden += Hide;
            }
        }

        private void OnDisable()
        {
            if (coordinator != null)
            {
                coordinator.OnHintShown -= Show;
                coordinator.OnHintHidden -= Hide;
            }
        }

        public void Show(string message)
        {
            if (hintText != null)
            {
                hintText.text = message;
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
            gameObject.SetActive(true);
        }

        public void Hide()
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
