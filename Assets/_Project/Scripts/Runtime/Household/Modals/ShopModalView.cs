using System;
using System.Collections.Generic;
using StockSim.Core.Household;
using StockSim.Runtime.Session;
using StockSim.Runtime.Workstation.Views;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Household.Modals
{
    public sealed class ShopModalView : MonoBehaviour
    {
        [Header("Header & Feedback")]
        [SerializeField] private TMP_Text cashHeaderText;
        [SerializeField] private TMP_Text feedbackText;

        [Header("Catalog Rows")]
        [SerializeField] private Transform rowsContainer;
        [SerializeField] private ShopItemRowView rowTemplate;

        [Header("Actions")]
        [SerializeField] private Button closeButton;
        [SerializeField] private Button backdropButton;

        private readonly List<ShopItemRowView> _rows = new List<ShopItemRowView>();
        private MarketSessionController _session;
        private Action _onClose;
        private string _lastFeedback = string.Empty;
        private bool _lastFeedbackError;

        public bool IsOpen => gameObject.activeSelf;
        public int RenderedRowCount => _rows.Count;
        public IReadOnlyList<ShopItemRowView> Rows => _rows;
        public Button CloseButton => closeButton;

        public void Initialize(MarketSessionController session, Action onClose)
        {
            UnbindEvents();
            _session = session;
            _onClose = onClose;

            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(() => _onClose?.Invoke());
            }
            if (backdropButton != null)
            {
                backdropButton.onClick.RemoveAllListeners();
                backdropButton.onClick.AddListener(() => _onClose?.Invoke());
            }

            if (_session != null)
            {
                _session.OnPortfolioOrCashChanged += HandleCashChanged;
            }

            Close();
        }

        private void OnDestroy()
        {
            UnbindEvents();
        }

        private void UnbindEvents()
        {
            if (_session != null)
            {
                _session.OnPortfolioOrCashChanged -= HandleCashChanged;
            }
        }

        public void Open()
        {
            _lastFeedback = string.Empty;
            _lastFeedbackError = false;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            RebuildRows();
            RefreshHeaderAndStates();
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        public void RefreshHeaderAndStates()
        {
            if (_session == null || !_session.IsInitialized) return;

            double cash = _session.Session.Financials.AvailableCash;
            if (cashHeaderText != null)
            {
                cashHeaderText.text = $"Available Cash: {InvestorProTheme.FormatCurrency(cash)}";
            }

            if (feedbackText != null)
            {
                if (!string.IsNullOrEmpty(_lastFeedback))
                {
                    feedbackText.text = _lastFeedback;
                    feedbackText.color = _lastFeedbackError ? InvestorProTheme.NegativeRed : InvestorProTheme.PositiveGreen;
                }
                else
                {
                    feedbackText.text = "Buy gifts to lift Wife/Daughter mood immediately, or permanent upgrades to slow daily decay.";
                    feedbackText.color = InvestorProTheme.TextMuted;
                }
            }

            IReadOnlyList<ShopItemDefinition> catalog = _session.GetShopCatalog();
            var byId = new Dictionary<string, ShopItemDefinition>(StringComparer.Ordinal);
            for (int i = 0; i < catalog.Count; i++)
            {
                byId[catalog[i].ItemId] = catalog[i];
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                ShopItemRowView row = _rows[i];
                if (row == null || !byId.TryGetValue(row.ItemId, out ShopItemDefinition item)) continue;
                bool isOwned = item.IsOneTime && _session.Session.SurvivalState.OwnsItem(item.ItemId);
                bool canAfford = cash + 1e-9d >= item.PriceUsd;
                row.RefreshState(isOwned, canAfford, item.PriceUsd);
            }
        }

        private void RebuildRows()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i] != null) Destroy(_rows[i].gameObject);
            }
            _rows.Clear();

            if (_session == null || !_session.IsInitialized || rowTemplate == null || rowsContainer == null)
            {
                return;
            }

            rowTemplate.gameObject.SetActive(false);
            IReadOnlyList<ShopItemDefinition> catalog = _session.GetShopCatalog();
            double cash = _session.Session.Financials.AvailableCash;

            for (int i = 0; i < catalog.Count; i++)
            {
                ShopItemDefinition item = catalog[i];
                ShopItemRowView row = Instantiate(rowTemplate, rowsContainer);
                row.name = $"ShopItem_{item.ItemId}";
                row.gameObject.SetActive(true);
                bool isOwned = item.IsOneTime && _session.Session.SurvivalState.OwnsItem(item.ItemId);
                bool canAfford = cash + 1e-9d >= item.PriceUsd;
                row.Bind(item, (i % 2) == 1, isOwned, canAfford, HandleBuyItem);
                _rows.Add(row);
            }
        }

        private void HandleBuyItem(string itemId)
        {
            if (_session == null || !_session.IsInitialized) return;
            HouseholdActionResult result = _session.PurchaseShopItem(itemId);
            _lastFeedback = result.Message;
            _lastFeedbackError = !result.Success;
            RefreshHeaderAndStates();
        }

        private void HandleCashChanged()
        {
            if (IsOpen)
            {
                RefreshHeaderAndStates();
            }
        }
    }
}
