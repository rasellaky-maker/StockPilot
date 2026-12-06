using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using BO.Models;

namespace StockPilotWinFormsApp.Pages
{
    /// <summary>Price chart drawn with GDI+: candlesticks or a line with area (same idea as Desktop v7).</summary>
    internal sealed class PriceChartControl : Control
    {
        private readonly record struct Candle(int Index, double Open, double High, double Low, double Close);

        private List<PricePoint> _points = new();
        private string _range = "1h";
        private bool _candles = true;
        private string _message = "Select a coin to see its chart.";

        public bool Candles
        {
            get => _candles;
            set { _candles = value; Invalidate(); }
        }

        /// <summary>Low / high / change in % for the loaded range (null when there is no data).</summary>
        public (double Low, double High, double ChangePct, bool Up)? Stats { get; private set; }

        public PriceChartControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
            Font = new Font("Segoe UI", 8.5F);
        }

        public void SetData(IEnumerable<PricePoint> points, string range)
        {
            _points = points.OrderBy(p => p.Time).ToList();
            _range = range;

            if (_points.Count < 2)
            {
                _message = "No price data for this range yet.";
                Stats = null;
            }
            else
            {
                var prices = _points.Select(p => (double)p.Price).ToList();
                double first = prices[0], last = prices[^1];
                double pct = first == 0 ? 0 : (last - first) / first * 100;
                Stats = (prices.Min(), prices.Max(), pct, last >= first);
            }

            Invalidate();
        }

        public void ShowMessage(string message)
        {
            _points = new List<PricePoint>();
            _message = message;
            Stats = null;
            Invalidate();
        }

        private static DateTime ToLocal(DateTime t) =>
            t.Kind == DateTimeKind.Local ? t : DateTime.SpecifyKind(t, DateTimeKind.Utc).ToLocalTime();

        private List<Candle> BuildCandles(int n)
        {
            var t0 = _points[0].Time;
            double span = (_points[^1].Time - t0).TotalSeconds;
            if (span <= 0) span = 1;

            var buckets = new List<double>?[n];
            foreach (var p in _points)
            {
                int idx = (int)Math.Min(n - 1, Math.Floor((p.Time - t0).TotalSeconds / span * n));
                (buckets[idx] ??= new List<double>()).Add((double)p.Price);
            }

            var result = new List<Candle>();
            for (int i = 0; i < n; i++)
            {
                var b = buckets[i];
                if (b == null || b.Count == 0) continue;
                result.Add(new Candle(i, b[0], b.Max(), b.Min(), b[^1]));
            }
            return result;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            const int padL = 8, padR = 72, padT = 12, padB = 28;
            var plot = new RectangleF(padL, padT, Width - padL - padR, Height - padT - padB);

            if (_points.Count < 2 || plot.Width < 40 || plot.Height < 40)
            {
                using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                using var br = new SolidBrush(Theme.TextMuted);
                g.DrawString(_message, Font, br, new RectangleF(0, 0, Width, Height), sf);
                return;
            }

            var prices = _points.Select(p => (double)p.Price).ToList();
            bool up = prices[^1] >= prices[0];

            int candleCount = (int)Math.Clamp(plot.Width / 9, 12, 60);
            var candles = _candles ? BuildCandles(candleCount) : new List<Candle>();
            bool useCandles = _candles && candles.Count > 0;

            double min = useCandles ? candles.Min(c => c.Low) : prices.Min();
            double max = useCandles ? candles.Max(c => c.High) : prices.Max();
            if (max - min < 1e-9) { min -= 0.5; max += 0.5; }
            double pad = (max - min) * 0.06;
            min -= pad;
            max += pad;
            double span = max - min;

            float Y(double p) => (float)(plot.Top + plot.Height * (1 - (p - min) / span));

            // grid + price labels
            using (var gridPen = new Pen(Theme.Line))
            using (var labelBrush = new SolidBrush(Theme.TextMuted))
            {
                for (int k = 0; k < 4; k++)
                {
                    float y = plot.Top + plot.Height * k / 3f;
                    g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
                    double value = max - span * k / 3.0;
                    g.DrawString(value.ToString("N2"), Font, labelBrush, plot.Right + 6, y - 8);
                }
            }

            Color upColor = Theme.Accent, downColor = Theme.Negative;

            if (useCandles)
            {
                float slot = plot.Width / candleCount;
                float half = Math.Max(1.5f, slot * 0.34f);
                using var upPen = new Pen(upColor, 1f);
                using var downPen = new Pen(downColor, 1f);
                using var upBrush = new SolidBrush(upColor);
                using var downBrush = new SolidBrush(downColor);

                foreach (var c in candles)
                {
                    float xc = plot.Left + (c.Index + 0.5f) * slot;
                    float top = Math.Min(Y(c.Open), Y(c.Close));
                    float bottom = Math.Max(Y(c.Open), Y(c.Close));
                    if (bottom - top < 1.5f) bottom = top + 1.5f; // doji stays visible

                    bool isUp = c.Close >= c.Open;
                    g.DrawLine(isUp ? upPen : downPen, xc, Y(c.High), xc, Y(c.Low));
                    g.FillRectangle(isUp ? upBrush : downBrush, xc - half, top, half * 2, bottom - top);
                }
            }
            else
            {
                var pts = new PointF[prices.Count];
                for (int i = 0; i < prices.Count; i++)
                    pts[i] = new PointF(plot.Left + i * plot.Width / (prices.Count - 1), Y(prices[i]));

                Color color = up ? upColor : downColor;
                var area = pts.Concat(new[] { new PointF(plot.Right, plot.Bottom), new PointF(plot.Left, plot.Bottom) }).ToArray();
                using (var fill = new SolidBrush(Color.FromArgb(30, color)))
                    g.FillPolygon(fill, area);
                using var pen = new Pen(color, 2f) { LineJoin = LineJoin.Round };
                g.DrawLines(pen, pts);
            }

            // time axis
            var inv = CultureInfo.InvariantCulture;
            string fmt = _range is "1h" or "24h" ? "HH:mm" : "dd.MM";
            var t0 = ToLocal(_points[0].Time);
            var t1 = ToLocal(_points[^1].Time);
            var mid = t0 + (t1 - t0) / 2;

            using var timeBrush = new SolidBrush(Theme.TextMuted);
            float ty = plot.Bottom + 8;
            string s0 = t0.ToString(fmt, inv), sm = mid.ToString(fmt, inv), s1 = t1.ToString(fmt, inv);
            g.DrawString(s0, Font, timeBrush, plot.Left, ty);
            g.DrawString(sm, Font, timeBrush, plot.Left + plot.Width / 2 - g.MeasureString(sm, Font).Width / 2, ty);
            g.DrawString(s1, Font, timeBrush, plot.Right - g.MeasureString(s1, Font).Width, ty);
        }
    }
}
