using System;
using System.Collections.Generic;
using StockSim.Core.Market;
using StockSim.Runtime.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Workstation.Views
{
    public sealed class CompaniesTabView : MonoBehaviour
    {
        [Serializable]
        public sealed class SectorChipBinding
        {
            public int sectorValue = -1; // -1 = All Sectors, else (int)MarketSector
            public Button button;
            public Image background;
            public TMP_Text label;
        }

        [Header("Filters")]
        [SerializeField] private SectorChipBinding[] sectorChips;
        [SerializeField] private TMP_InputField searchInput;
        [SerializeField] private Button clearSearchButton;
        [SerializeField] private TMP_Text countLabel;

        [Header("Rows")]
        [SerializeField] private Transform rowsContainer;
        [SerializeField] private CompanyRowView rowTemplate;

        private readonly List<CompanyRowView> _rows = new List<CompanyRowView>(50);
        private MarketSessionController _session;
        private Action<string> _onInfoClicked;
        private Action<string> _onTradeClicked;
        private MarketSector? _activeSectorFilter;
        private string _searchQuery = string.Empty;

        public int VisibleRowCount { get; private set; }
        public MarketSector? ActiveSectorFilter => _activeSectorFilter;
        public string SearchQuery => _searchQuery;

        public void Bind(
            MarketSessionController session,
            Action<string> onInfoClicked,
            Action<string> onTradeClicked)
        {
            Unbind();
            _session = session;
            _onInfoClicked = onInfoClicked;
            _onTradeClicked = onTradeClicked;

            if (sectorChips != null)
            {
                for (int i = 0; i < sectorChips.Length; i++)
                {
                    SectorChipBinding chip = sectorChips[i];
                    if (chip?.button == null) continue;
                    int val = chip.sectorValue;
                    chip.button.onClick.RemoveAllListeners();
                    chip.button.onClick.AddListener(() =>
                    {
                        SetSectorFilter(val < 0 ? (MarketSector?)null : (MarketSector)val);
                    });
                }
            }

            if (searchInput != null)
            {
                searchInput.onValueChanged.RemoveAllListeners();
                searchInput.onValueChanged.AddListener(SetSearchQuery);
            }
            if (clearSearchButton != null)
            {
                clearSearchButton.onClick.RemoveAllListeners();
                clearSearchButton.onClick.AddListener(() =>
                {
                    if (searchInput != null) searchInput.text = string.Empty;
                    SetSearchQuery(string.Empty);
                });
            }

            if (_session != null)
            {
                _session.OnSessionInitialized += RebuildRows;
                _session.OnPricesUpdated += RefreshLivePrices;
            }

            RebuildRows();
            UpdateChipVisuals();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Unbind()
        {
            if (_session != null)
            {
                _session.OnSessionInitialized -= RebuildRows;
                _session.OnPricesUpdated -= RefreshLivePrices;
            }
        }

        public void SetSectorFilter(MarketSector? sector)
        {
            _activeSectorFilter = sector;
            UpdateChipVisuals();
            ApplyFilters();
        }

        public void SetSearchQuery(string query)
        {
            string raw = query ?? string.Empty;
            _searchQuery = raw.Trim();
            if (searchInput != null && !string.Equals(searchInput.text, raw, StringComparison.Ordinal))
            {
                searchInput.SetTextWithoutNotify(raw);
            }
            if (clearSearchButton != null)
            {
                clearSearchButton.gameObject.SetActive(!string.IsNullOrEmpty(raw));
            }
            ApplyFilters();
        }

        public IReadOnlyList<string> GetVisibleCompanyIds()
        {
            var ids = new List<string>(VisibleRowCount);
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i] != null && _rows[i].gameObject.activeSelf)
                {
                    ids.Add(_rows[i].CompanyId);
                }
            }
            return ids;
        }

        public CompanyRowView GetRowByCompanyId(string companyId)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i] != null && string.Equals(_rows[i].CompanyId, companyId, StringComparison.Ordinal))
                {
                    return _rows[i];
                }
            }
            return null;
        }

        public void RebuildRows()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rows[i] != null) Destroy(_rows[i].gameObject);
            }
            _rows.Clear();

            if (_session == null || !_session.IsInitialized || rowTemplate == null || rowsContainer == null)
            {
                VisibleRowCount = 0;
                return;
            }

            rowTemplate.gameObject.SetActive(false);

            // SDD v1.2 §10.2: default list sorted by Market Capitalization, highest to lowest.
            IReadOnlyList<CompanyRuntimeState> companies = _session.GetCompaniesSortedByMarketCap();
            for (int i = 0; i < companies.Count; i++)
            {
                CompanyRowView row = Instantiate(rowTemplate, rowsContainer);
                row.name = $"Row_{companies[i].Definition.Ticker}";
                row.gameObject.SetActive(true);
                row.BindStatic(companies[i], (i % 2) == 1, HandleInfoClicked, HandleTradeClicked);
                _rows.Add(row);
            }

            ApplyFilters();
        }

        public void RefreshLivePrices()
        {
            if (_session == null || !_session.IsInitialized) return;

            for (int i = 0; i < _rows.Count; i++)
            {
                CompanyRowView row = _rows[i];
                if (row == null) continue;
                CompanyRuntimeState state = _session.Session.PricingEngine.GetCompany(row.CompanyId);
                if (state != null)
                {
                    row.RefreshLive(state);
                }
            }
        }

        private void ApplyFilters()
        {
            int visible = 0;
            bool hasQuery = !string.IsNullOrEmpty(_searchQuery);

            for (int i = 0; i < _rows.Count; i++)
            {
                CompanyRowView row = _rows[i];
                if (row == null) continue;

                bool matchesSector = !_activeSectorFilter.HasValue || row.Sector == _activeSectorFilter.Value;
                bool matchesQuery = !hasQuery
                    || (row.CompanyName != null && row.CompanyName.IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0)
                    || (row.Ticker != null && row.Ticker.IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0);

                bool show = matchesSector && matchesQuery;
                row.gameObject.SetActive(show);
                if (show) visible++;
            }

            VisibleRowCount = visible;
            if (countLabel != null)
            {
                countLabel.text = $"Showing {visible} of {_rows.Count} companies  (by Market Cap)";
            }
        }

        private void UpdateChipVisuals()
        {
            if (sectorChips == null) return;
            for (int i = 0; i < sectorChips.Length; i++)
            {
                SectorChipBinding chip = sectorChips[i];
                if (chip == null) continue;
                bool isActive = (!_activeSectorFilter.HasValue && chip.sectorValue < 0)
                    || (_activeSectorFilter.HasValue && chip.sectorValue == (int)_activeSectorFilter.Value);

                if (chip.background != null)
                {
                    chip.background.color = isActive ? InvestorProTheme.ChipActive : InvestorProTheme.ChipInactive;
                }
                if (chip.label != null)
                {
                    chip.label.color = isActive ? InvestorProTheme.TextPrimary : InvestorProTheme.TextMuted;
                }
            }
        }

        private void HandleInfoClicked(string companyId)
        {
            _onInfoClicked?.Invoke(companyId);
        }

        private void HandleTradeClicked(string companyId)
        {
            _session?.SelectCompany(companyId);
            _onTradeClicked?.Invoke(companyId);
        }
    }
}
