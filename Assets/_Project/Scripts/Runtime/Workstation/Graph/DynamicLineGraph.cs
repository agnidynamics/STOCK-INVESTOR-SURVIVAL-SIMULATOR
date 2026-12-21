using System;
using System.Collections.Generic;
using StockSim.Core.Clock;
using StockSim.Core.Market;
using StockSim.Runtime.Workstation.Views;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StockSim.Runtime.Workstation.Graph
{
    public enum GraphDisplayMode
    {
        Intraday = 0,
        Lifetime = 1
    }

    /// <summary>
    /// Native single-draw-call MaskableGraphic line chart for World Space uGUI.
    /// Event-driven ONLY: regenerates geometry strictly when SetIntradayData / SetLifetimeData is called.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DynamicLineGraph : MaskableGraphic
    {
        private struct NormalizedSample
        {
            public float x; // 0..1
            public double price;

            public NormalizedSample(float x, double price)
            {
                this.x = x;
                this.price = price;
            }
        }

        [Header("Axis Labels (Optional)")]
        [SerializeField] private TMP_Text[] yAxisLabels; // 5 labels, top -> bottom
        [SerializeField] private TMP_Text[] xAxisLabels; // 7 for Intraday, up to 5 for Lifetime
        [SerializeField] private TMP_Text emptyOverlayText;

        [Header("Styling")]
        [SerializeField] private float lineThickness = 3.5f;
        [SerializeField] private float refDashWidth = 14f;
        [SerializeField] private float refDashGap = 10f;
        [SerializeField] private float padLeft = 10f;
        [SerializeField] private float padRight = 16f;
        [SerializeField] private float padTop = 20f;
        [SerializeField] private float padBottom = 14f;

        private readonly List<NormalizedSample> _samples = new List<NormalizedSample>(64);
        private double _yMin = 0.0d;
        private double _yMax = 100.0d;

        public GraphDisplayMode CurrentMode { get; private set; } = GraphDisplayMode.Intraday;
        public Color CurrentLineColor { get; private set; } = new Color(0.18f, 0.90f, 0.55f, 1f);
        public double ReferencePrice { get; private set; }
        public double YMin => _yMin;
        public double YMax => _yMax;
        public int PlottedPointCount => _samples.Count;
        public double FirstSamplePrice => _samples.Count > 0 ? _samples[0].price : 0.0d;
        public Vector2 FirstSampleNormalized
        {
            get
            {
                if (_samples.Count == 0) return Vector2.zero;
                double ny = (_yMax > _yMin) ? (_samples[0].price - _yMin) / (_yMax - _yMin) : 0.5d;
                return new Vector2(_samples[0].x, Mathf.Clamp01((float)ny));
            }
        }
        public bool IsShowingWaitingState { get; private set; }

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        public void ConfigureLabels(TMP_Text[] yLabels, TMP_Text[] xLabels, TMP_Text emptyText)
        {
            yAxisLabels = yLabels;
            xAxisLabels = xLabels;
            emptyOverlayText = emptyText;
        }

        public void SetIntradayData(
            CompanyRuntimeState state,
            double currentInGameSeconds,
            bool isWeekday,
            bool isMarketOpen,
            bool marketClosedToday)
        {
            CurrentMode = GraphDisplayMode.Intraday;
            _samples.Clear();

            if (state == null)
            {
                IsShowingWaitingState = true;
                SetOverlayMessage("No company selected.");
                SetVerticesDirty();
                return;
            }

            SetIntradayXLabels();

            double openPrice = ResolveValidPrice(state.OpenPrice, state.PreviousClose, state.Definition.InitialSharePrice);
            double prevClose = ResolveValidPrice(state.PreviousClose, state.Definition.InitialSharePrice, openPrice);
            double currentPrice = ResolveValidPrice(state.CurrentPrice, openPrice, prevClose);

            if (!isWeekday)
            {
                IsShowingWaitingState = true;
                ReferencePrice = prevClose;
                CurrentLineColor = InvestorProTheme.NeutralSlate;
                ComputeYRange(ReferencePrice);
                SetOverlayMessage("Weekend  -  Market Closed. Trading resumes Monday at 10:00 AM.");
                SetVerticesDirty();
                return;
            }

            bool hasIntraday = state.TodayIntradayPoints != null && state.TodayIntradayPoints.Count > 0;
            bool hasHourly = state.TodayHourlyPoints != null && state.TodayHourlyPoints.Count > 0;
            if (!isMarketOpen && !marketClosedToday && !hasIntraday && !hasHourly)
            {
                IsShowingWaitingState = true;
                ReferencePrice = prevClose;
                CurrentLineColor = InvestorProTheme.NeutralSlate;
                ComputeYRange(ReferencePrice);
                SetOverlayMessage($"Pre-Market  -  Opens at 10:00 AM  (Prev Close: {InvestorProTheme.FormatCurrency(prevClose)})");
                SetVerticesDirty();
                return;
            }

            IsShowingWaitingState = false;
            SetOverlayMessage(string.Empty);

            // Always anchor point 0 strictly at (10:00 AM, OpenPrice) directly on the reference line.
            _samples.Add(new NormalizedSample(0f, openPrice));

            if (hasIntraday)
            {
                for (int i = 0; i < state.TodayIntradayPoints.Count; i++)
                {
                    IntradayPricePoint pt = state.TodayIntradayPoints[i];
                    if (!IsValidPrice(pt.Price)) continue;

                    float nx = Mathf.Clamp01(
                        (float)((pt.InGameSeconds - GameClock.MarketOpenSeconds) / GameClock.MarketDurationSeconds));
                    if (nx <= 0.0001f) continue;

                    NormalizedSample last = _samples[_samples.Count - 1];
                    if (nx < last.x) continue;

                    if (nx - last.x < 0.0005f && _samples.Count > 1)
                    {
                        _samples[_samples.Count - 1] = new NormalizedSample(last.x, pt.Price);
                    }
                    else
                    {
                        _samples.Add(new NormalizedSample(nx, pt.Price));
                    }
                }
            }
            else if (hasHourly)
            {
                // Fallback for legacy saves that only stored hourly points.
                for (int i = 0; i < state.TodayHourlyPoints.Count; i++)
                {
                    HourlyPricePoint pt = state.TodayHourlyPoints[i];
                    if (!IsValidPrice(pt.Price)) continue;

                    float nx = Mathf.Clamp01((pt.Hour - 10f) / 6f);
                    if (nx <= 0.0001f) continue;

                    NormalizedSample last = _samples[_samples.Count - 1];
                    if (nx > last.x + 0.0005f)
                    {
                        _samples.Add(new NormalizedSample(nx, pt.Price));
                    }
                }
            }

            // Append or update the live tip without ever overwriting the (0, OpenPrice) anchor.
            if (isMarketOpen)
            {
                float liveX = Mathf.Clamp01(
                    (float)((currentInGameSeconds - GameClock.MarketOpenSeconds) / GameClock.MarketDurationSeconds));
                NormalizedSample last = _samples[_samples.Count - 1];
                if (liveX > last.x + 0.0005f)
                {
                    _samples.Add(new NormalizedSample(liveX, currentPrice));
                }
                else if (_samples.Count > 1)
                {
                    _samples[_samples.Count - 1] = new NormalizedSample(last.x, currentPrice);
                }
            }
            else if (marketClosedToday && _samples[_samples.Count - 1].x < 0.999f)
            {
                _samples.Add(new NormalizedSample(1f, currentPrice));
            }

            ReferencePrice = openPrice;
            CurrentLineColor = currentPrice >= openPrice
                ? InvestorProTheme.PositiveGreen
                : InvestorProTheme.NegativeRed;

            ComputeYRange(ReferencePrice);
            SetVerticesDirty();
        }

        public void SetLifetimeData(CompanyRuntimeState state)
        {
            CurrentMode = GraphDisplayMode.Lifetime;
            _samples.Clear();

            if (state == null)
            {
                IsShowingWaitingState = true;
                SetOverlayMessage("No company selected.");
                SetVerticesDirty();
                return;
            }

            IsShowingWaitingState = false;
            SetOverlayMessage(string.Empty);

            double initialPrice = ResolveValidPrice(state.Definition.InitialSharePrice, state.PreviousClose, 1.0d);
            var points = new List<(string label, double price)>();
            bool hasPreSimHistory = state.DailyClosingHistory != null
                && state.DailyClosingHistory.Count > 0
                && state.DailyClosingHistory[0].DayNumber <= 0;

            if (!hasPreSimHistory)
            {
                points.Add(("Start", initialPrice));
            }

            if (state.DailyClosingHistory != null && state.DailyClosingHistory.Count > 0)
            {
                for (int i = 0; i < state.DailyClosingHistory.Count; i++)
                {
                    DailyClosingPrice dc = state.DailyClosingHistory[i];
                    if (!IsValidPrice(dc.ClosePrice)) continue;
                    points.Add((FormatLifetimePointLabel(dc), dc.ClosePrice));
                }
            }

            if (points.Count == 0)
            {
                points.Add(("Start", initialPrice));
            }

            if (points.Count == 1)
            {
                // Day 1 before first 4 PM close: plot baseline to live current price
                double livePrice = ResolveValidPrice(state.CurrentPrice, state.OpenPrice, initialPrice);
                points.Add(("Today", livePrice));
            }

            int n = points.Count;
            for (int i = 0; i < n; i++)
            {
                float nx = n > 1 ? (float)i / (n - 1) : 0.5f;
                _samples.Add(new NormalizedSample(nx, points[i].price));
            }

            SetLifetimeXLabels(points);

            ReferencePrice = points[0].price;
            double latestPrice = _samples[_samples.Count - 1].price;
            CurrentLineColor = latestPrice >= ReferencePrice
                ? InvestorProTheme.PositiveGreen
                : InvestorProTheme.NegativeRed;

            ComputeYRange(ReferencePrice);
            SetVerticesDirty();
        }

        private void ComputeYRange(double refPrice)
        {
            double safeRef = IsValidPrice(refPrice) ? refPrice : 1.0d;
            double minRaw = safeRef;
            double maxRaw = safeRef;

            for (int i = 0; i < _samples.Count; i++)
            {
                double p = _samples[i].price;
                if (!IsValidPrice(p)) continue;
                if (p < minRaw) minRaw = p;
                if (p > maxRaw) maxRaw = p;
            }

            // Guarantee at least +/- 1.5% vertical span around ReferencePrice so early-morning moves
            // stay cleanly centered on the reference line instead of stretching corner-to-corner.
            double minHalfSpan = Math.Max(0.05d, safeRef * 0.015d);
            double minAllowed = safeRef - minHalfSpan;
            double maxAllowed = safeRef + minHalfSpan;

            if (minRaw < minAllowed || maxRaw > maxAllowed)
            {
                double span = Math.Max(minHalfSpan * 2.0d, maxRaw - minRaw);
                double pad = span * 0.10d;
                _yMin = Math.Max(0.01d, Math.Min(minRaw, minAllowed) - pad);
                _yMax = Math.Max(maxRaw, maxAllowed) + pad;
            }
            else
            {
                _yMin = Math.Max(0.01d, minAllowed);
                _yMax = maxAllowed;
            }

            if (_yMax <= _yMin + 0.01d) _yMax = _yMin + 0.10d;

            if (yAxisLabels != null && yAxisLabels.Length > 0)
            {
                int count = yAxisLabels.Length;
                for (int i = 0; i < count; i++)
                {
                    if (yAxisLabels[i] == null) continue;
                    double t = count > 1 ? 1.0d - ((double)i / (count - 1)) : 0.5d;
                    double val = _yMin + (_yMax - _yMin) * t;
                    yAxisLabels[i].text = InvestorProTheme.FormatCurrency(val);
                    yAxisLabels[i].color = InvestorProTheme.ChartYAxisLabel;
                }
            }
        }

        private static bool IsValidPrice(double price)
        {
            return price > 0.0d && !double.IsNaN(price) && !double.IsInfinity(price);
        }

        private static double ResolveValidPrice(double primary, double fallback1, double fallback2)
        {
            if (IsValidPrice(primary)) return primary;
            if (IsValidPrice(fallback1)) return fallback1;
            if (IsValidPrice(fallback2)) return fallback2;
            return 1.0d;
        }

        private static string FormatLifetimePointLabel(DailyClosingPrice dc)
        {
            if (dc.DayNumber <= 0 && !string.IsNullOrEmpty(dc.DateIso))
            {
                if (DateTime.TryParseExact(
                    dc.DateIso,
                    "yyyy-MM-dd",
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None,
                    out DateTime dt))
                {
                    return dt.ToString("MMM dd", System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            return dc.DayNumber >= 1 ? $"D{dc.DayNumber}" : dc.DateIso;
        }

        private void SetIntradayXLabels()
        {
            if (xAxisLabels == null || xAxisLabels.Length == 0) return;
            string[] labels = { "10 AM", "11 AM", "12 PM", "1 PM", "2 PM", "3 PM", "4 PM" };
            for (int i = 0; i < xAxisLabels.Length; i++)
            {
                if (xAxisLabels[i] == null) continue;
                xAxisLabels[i].text = i < labels.Length ? labels[i] : string.Empty;
                xAxisLabels[i].gameObject.SetActive(i < labels.Length);
            }
        }

        private void SetLifetimeXLabels(List<(string label, double price)> points)
        {
            if (xAxisLabels == null || xAxisLabels.Length == 0) return;
            int count = xAxisLabels.Length;
            int n = points.Count;

            // Avoid duplicate labels when fewer data points than label slots (e.g., Day 1 has only Start & Today).
            if (n <= count)
            {
                for (int i = 0; i < count; i++)
                {
                    if (xAxisLabels[i] == null) continue;
                    if (i == 0)
                    {
                        xAxisLabels[i].gameObject.SetActive(true);
                        xAxisLabels[i].text = points[0].label;
                    }
                    else if (i == count - 1 && n > 1)
                    {
                        xAxisLabels[i].gameObject.SetActive(true);
                        xAxisLabels[i].text = points[n - 1].label;
                    }
                    else if (n >= 3 && i < n - 1 && i < count - 1)
                    {
                        xAxisLabels[i].gameObject.SetActive(true);
                        xAxisLabels[i].text = points[i].label;
                    }
                    else
                    {
                        xAxisLabels[i].gameObject.SetActive(false);
                    }
                }
                return;
            }

            for (int i = 0; i < count; i++)
            {
                if (xAxisLabels[i] == null) continue;
                xAxisLabels[i].gameObject.SetActive(true);
                int idx = count > 1 ? Mathf.RoundToInt((float)i / (count - 1) * (n - 1)) : 0;
                idx = Mathf.Clamp(idx, 0, n - 1);
                xAxisLabels[i].text = points[idx].label;
            }
        }

        private void SetOverlayMessage(string msg)
        {
            if (emptyOverlayText == null) return;
            bool show = !string.IsNullOrEmpty(msg);
            emptyOverlayText.gameObject.SetActive(show);
            if (show) emptyOverlayText.text = msg;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            Rect r = rectTransform.rect;
            float x0 = r.xMin + padLeft;
            float x1 = r.xMax - padRight;
            float y0 = r.yMin + padBottom;
            float y1 = r.yMax - padTop;
            float w = x1 - x0;
            float h = y1 - y0;
            if (w <= 4f || h <= 4f) return;

            // 1. Subtle horizontal gridlines (5 evenly spaced)
            Color gridCol = InvestorProTheme.GraphGridLine;
            for (int i = 0; i < 5; i++)
            {
                float gy = y0 + (i / 4f) * h;
                AddQuad(vh, new Vector2(x0, gy - 0.75f), new Vector2(x1, gy - 0.75f), new Vector2(x1, gy + 0.75f), new Vector2(x0, gy + 0.75f), gridCol);
            }

            // 2. Dashed horizontal reference line at ReferencePrice
            float refY = MapPriceY(ReferencePrice, y0, h);
            Color refCol = InvestorProTheme.GraphRefLine;
            float curX = x0;
            while (curX < x1)
            {
                float segEnd = Mathf.Min(x1, curX + refDashWidth);
                AddQuad(vh, new Vector2(curX, refY - 1f), new Vector2(segEnd, refY - 1f), new Vector2(segEnd, refY + 1f), new Vector2(curX, refY + 1f), refCol);
                curX += refDashWidth + refDashGap;
            }

            if (IsShowingWaitingState || _samples.Count == 0)
            {
                return;
            }

            // Map points to pixel coords clamped strictly inside plot rect
            var pts = new Vector2[_samples.Count];
            for (int i = 0; i < _samples.Count; i++)
            {
                float px = Mathf.Clamp(x0 + Mathf.Clamp01(_samples[i].x) * w, x0, x1);
                float py = MapPriceY(_samples[i].price, y0, h);
                pts[i] = new Vector2(px, py);
            }

            // 3. Translucent vertical gradient area fill underneath polyline
            Color topFill = new Color(CurrentLineColor.r, CurrentLineColor.g, CurrentLineColor.b, 0.22f);
            Color botFill = new Color(CurrentLineColor.r, CurrentLineColor.g, CurrentLineColor.b, 0.01f);
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 a = pts[i];
                Vector2 b = pts[i + 1];
                if (b.x - a.x < 0.01f) continue;
                AddGradientQuad(vh, new Vector2(a.x, y0), new Vector2(b.x, y0), b, a, botFill, botFill, topFill, topFill);
            }

            // 4. Polyline segments (+ subtle join discs for clean bends when point count is modest)
            float halfThick = lineThickness * 0.5f;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                AddSegment(vh, pts[i], pts[i + 1], halfThick, CurrentLineColor);
                if (i > 0 && pts.Length <= 80)
                {
                    AddDisc(vh, pts[i], halfThick, CurrentLineColor, 6);
                }
            }

            // 5. Point markers + highlight dot on latest point
            if (CurrentMode == GraphDisplayMode.Lifetime)
            {
                bool drawAllNodes = pts.Length <= 20;
                for (int i = 0; i < pts.Length; i++)
                {
                    bool isLast = i == pts.Length - 1;
                    if (!drawAllNodes && !isLast && i != 0) continue;
                    float radius = isLast ? 6.5f : 3.5f;
                    AddDisc(vh, pts[i], radius, isLast ? Color.white : CurrentLineColor, 10);
                    if (isLast)
                    {
                        AddDisc(vh, pts[i], 4.0f, CurrentLineColor, 10);
                    }
                }
            }
            else if (pts.Length > 0)
            {
                // Intraday: clean anchor dot at 10:00 AM open + live tip highlight dot.
                AddDisc(vh, pts[0], 4.0f, CurrentLineColor, 10);
                if (pts.Length > 1)
                {
                    Vector2 tip = pts[pts.Length - 1];
                    AddDisc(vh, tip, 6.5f, Color.white, 10);
                    AddDisc(vh, tip, 4.0f, CurrentLineColor, 10);
                }
            }
        }

        private float MapPriceY(double price, float y0, float height)
        {
            double norm = (_yMax > _yMin) ? (price - _yMin) / (_yMax - _yMin) : 0.5d;
            return y0 + Mathf.Clamp01((float)norm) * height;
        }

        private static void AddSegment(VertexHelper vh, Vector2 a, Vector2 b, float halfThickness, Color color)
        {
            Vector2 dir = b - a;
            float len = dir.magnitude;
            if (len < 0.001f) return;
            Vector2 normal = new Vector2(-dir.y / len, dir.x / len) * halfThickness;
            AddQuad(vh, a - normal, b - normal, b + normal, a + normal, color);
        }

        private static void AddQuad(VertexHelper vh, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Color color)
        {
            int idx = vh.currentVertCount;
            vh.AddVert(p0, color, Vector2.zero);
            vh.AddVert(p1, color, Vector2.zero);
            vh.AddVert(p2, color, Vector2.zero);
            vh.AddVert(p3, color, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }

        private static void AddGradientQuad(
            VertexHelper vh,
            Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3,
            Color c0, Color c1, Color c2, Color c3)
        {
            int idx = vh.currentVertCount;
            vh.AddVert(p0, c0, Vector2.zero);
            vh.AddVert(p1, c1, Vector2.zero);
            vh.AddVert(p2, c2, Vector2.zero);
            vh.AddVert(p3, c3, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }

        private static void AddDisc(VertexHelper vh, Vector2 center, float radius, Color color, int segments)
        {
            int centerIdx = vh.currentVertCount;
            vh.AddVert(center, color, Vector2.zero);
            for (int i = 0; i <= segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                vh.AddVert(center + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius), color, Vector2.zero);
                if (i > 0)
                {
                    vh.AddTriangle(centerIdx, centerIdx + i, centerIdx + i + 1);
                }
            }
        }
    }
}
