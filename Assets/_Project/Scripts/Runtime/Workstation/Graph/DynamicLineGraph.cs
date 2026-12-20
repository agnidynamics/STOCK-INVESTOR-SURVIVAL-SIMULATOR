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
        [SerializeField] private float padTop = 14f;
        [SerializeField] private float padBottom = 14f;

        private readonly List<NormalizedSample> _samples = new List<NormalizedSample>(64);
        private double _yMin = 0.0d;
        private double _yMax = 100.0d;

        public GraphDisplayMode CurrentMode { get; private set; } = GraphDisplayMode.Intraday;
        public Color CurrentLineColor { get; private set; } = new Color(0.18f, 0.90f, 0.55f, 1f);
        public double ReferencePrice { get; private set; }
        public int PlottedPointCount => _samples.Count;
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

            if (!isWeekday)
            {
                IsShowingWaitingState = true;
                ReferencePrice = state.PreviousClose;
                CurrentLineColor = InvestorProTheme.NeutralSlate;
                ComputeYRange(ReferencePrice);
                SetOverlayMessage("Weekend  -  Market Closed. Trading resumes Monday at 10:00 AM.");
                SetVerticesDirty();
                return;
            }

            bool hasPoints = state.TodayHourlyPoints != null && state.TodayHourlyPoints.Count > 0;
            if (!isMarketOpen && !marketClosedToday && !hasPoints)
            {
                IsShowingWaitingState = true;
                ReferencePrice = state.PreviousClose;
                CurrentLineColor = InvestorProTheme.NeutralSlate;
                ComputeYRange(ReferencePrice);
                SetOverlayMessage($"Pre-Market  -  Opens at 10:00 AM  (Prev Close: {InvestorProTheme.FormatCurrency(state.PreviousClose)})");
                SetVerticesDirty();
                return;
            }

            IsShowingWaitingState = false;
            SetOverlayMessage(string.Empty);

            // Recorded hourly points (10 AM..4 PM)
            if (hasPoints)
            {
                for (int i = 0; i < state.TodayHourlyPoints.Count; i++)
                {
                    HourlyPricePoint pt = state.TodayHourlyPoints[i];
                    float nx = Mathf.Clamp01((pt.Hour - 10f) / 6f);
                    _samples.Add(new NormalizedSample(nx, pt.Price));
                }
            }
            else
            {
                _samples.Add(new NormalizedSample(0f, state.OpenPrice));
            }

            // Append live point during active market hours
            if (isMarketOpen)
            {
                float liveX = Mathf.Clamp01(
                    (float)((currentInGameSeconds - GameClock.MarketOpenSeconds) / GameClock.MarketDurationSeconds));
                if (_samples.Count == 0 || liveX > _samples[_samples.Count - 1].x + 0.002f)
                {
                    _samples.Add(new NormalizedSample(liveX, state.CurrentPrice));
                }
                else
                {
                    // Update tip cleanly if we are right on top of the latest hour
                    _samples[_samples.Count - 1] = new NormalizedSample(_samples[_samples.Count - 1].x, state.CurrentPrice);
                }
            }

            ReferencePrice = state.OpenPrice;
            CurrentLineColor = state.CurrentPrice >= state.OpenPrice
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

            double initialPrice = state.Definition.InitialSharePrice;
            var points = new List<(string label, double price)>();
            points.Add(("Start", initialPrice));

            if (state.DailyClosingHistory != null && state.DailyClosingHistory.Count > 0)
            {
                for (int i = 0; i < state.DailyClosingHistory.Count; i++)
                {
                    DailyClosingPrice dc = state.DailyClosingHistory[i];
                    points.Add(($"D{dc.DayNumber}", dc.ClosePrice));
                }
            }
            else
            {
                // Day 1 before first 4 PM close: plot baseline to live current price
                points.Add(("Today", state.CurrentPrice));
            }

            int n = points.Count;
            for (int i = 0; i < n; i++)
            {
                float nx = n > 1 ? (float)i / (n - 1) : 0.5f;
                _samples.Add(new NormalizedSample(nx, points[i].price));
            }

            SetLifetimeXLabels(points);

            ReferencePrice = initialPrice;
            double latestPrice = _samples[_samples.Count - 1].price;
            CurrentLineColor = latestPrice >= ReferencePrice
                ? InvestorProTheme.PositiveGreen
                : InvestorProTheme.NegativeRed;

            ComputeYRange(ReferencePrice);
            SetVerticesDirty();
        }

        private void ComputeYRange(double refPrice)
        {
            double minRaw = refPrice;
            double maxRaw = refPrice;

            for (int i = 0; i < _samples.Count; i++)
            {
                double p = _samples[i].price;
                if (p < minRaw) minRaw = p;
                if (p > maxRaw) maxRaw = p;
            }

            double span = Math.Max(0.05d, maxRaw - minRaw);
            _yMin = Math.Max(0.0d, minRaw - span * 0.10d);
            _yMax = maxRaw + span * 0.10d;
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
                }
            }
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

            // Map points to pixel coords
            var pts = new Vector2[_samples.Count];
            for (int i = 0; i < _samples.Count; i++)
            {
                float px = x0 + _samples[i].x * w;
                float py = MapPriceY(_samples[i].price, y0, h);
                pts[i] = new Vector2(px, py);
            }

            // 3. Translucent vertical gradient area fill underneath polyline
            Color topFill = new Color(CurrentLineColor.r, CurrentLineColor.g, CurrentLineColor.b, 0.22f);
            Color botFill = new Color(CurrentLineColor.r, CurrentLineColor.g, CurrentLineColor.b, 0.015f);
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector2 a = pts[i];
                Vector2 b = pts[i + 1];
                AddGradientQuad(vh, new Vector2(a.x, y0), new Vector2(b.x, y0), b, a, botFill, botFill, topFill, topFill);
            }

            // 4. Polyline segments
            float halfThick = lineThickness * 0.5f;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                AddSegment(vh, pts[i], pts[i + 1], halfThick, CurrentLineColor);
            }

            // 5. Point markers + highlight dot on latest point
            for (int i = 0; i < pts.Length; i++)
            {
                bool isLast = i == pts.Length - 1;
                float radius = isLast ? 6.5f : 3.5f;
                AddDisc(vh, pts[i], radius, isLast ? Color.white : CurrentLineColor, 10);
                if (isLast)
                {
                    AddDisc(vh, pts[i], 4.0f, CurrentLineColor, 10);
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
