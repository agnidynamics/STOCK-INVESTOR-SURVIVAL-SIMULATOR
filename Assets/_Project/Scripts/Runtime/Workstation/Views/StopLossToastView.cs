using System.Collections;
using StockSim.Core.Portfolio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Workstation.Views
{
    /// <summary>
    /// Non-blocking InvestorPro toast displayed when a Stop Loss executes automatically at 1 Hz.
    /// </summary>
    public sealed class StopLossToastView : MonoBehaviour
    {
        [SerializeField] private TMP_Text badgeText;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private Button dismissButton;
        [SerializeField] private float autoHideSeconds = 8.0f;

        private Coroutine _autoHideRoutine;

        public bool IsOpen => gameObject.activeSelf;
        public string LastMessage { get; private set; } = string.Empty;

        public void Initialize()
        {
            if (dismissButton != null)
            {
                dismissButton.onClick.RemoveAllListeners();
                dismissButton.onClick.AddListener(Hide);
            }
            Hide();
        }

        public void Show(StopLossExecutionEvent evt)
        {
            if (evt == null) return;

            string msg = $"Stop Loss Triggered: Sold {evt.SharesSold} {evt.Ticker} @ {InvestorProTheme.FormatCurrency(evt.ExecutionPrice)} ({InvestorProTheme.FormatSignedCurrency(evt.RealizedPnLUsd)})";
            LastMessage = msg;

            if (badgeText != null) badgeText.text = "STOP LOSS EXECUTED";
            if (messageText != null)
            {
                messageText.text = msg;
                messageText.color = InvestorProTheme.TextPrimary;
            }

            gameObject.SetActive(true);
            transform.SetAsLastSibling();

            if (_autoHideRoutine != null) StopCoroutine(_autoHideRoutine);
            _autoHideRoutine = StartCoroutine(AutoHideRoutine());
        }

        public void Hide()
        {
            if (_autoHideRoutine != null)
            {
                StopCoroutine(_autoHideRoutine);
                _autoHideRoutine = null;
            }
            gameObject.SetActive(false);
        }

        private IEnumerator AutoHideRoutine()
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(1.0f, autoHideSeconds));
            gameObject.SetActive(false);
            _autoHideRoutine = null;
        }
    }
}
