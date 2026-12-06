using System.Drawing;
using System.Windows.Forms;

namespace StockPilotWinFormsApp.Pages
{
    internal static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(8, 11, 16);
        public static readonly Color Card = Color.FromArgb(17, 23, 32);
        public static readonly Color SidebarBg = Color.FromArgb(14, 19, 27);
        public static readonly Color Line = Color.FromArgb(32, 41, 54);
        public static readonly Color InputBg = Color.FromArgb(12, 17, 24);
        public static readonly Color TextMain = Color.FromArgb(241, 245, 249);
        public static readonly Color TextMuted = Color.FromArgb(140, 152, 169);
        public static readonly Color Accent = Color.FromArgb(182, 250, 100);
        public static readonly Color AccentDark = Color.FromArgb(23, 41, 26);
        public static readonly Color Negative = Color.FromArgb(240, 138, 126);

        public static string Eur(decimal v) => v.ToString("N2") + " €";

        public static Label MakeLabel(string text, float size, FontStyle style, Color color)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                BackColor = Color.Transparent,
                ForeColor = color,
                Font = new Font("Segoe UI", size, style)
            };
        }

        public static ThemedButton MakeButton(string text, bool primary, int width = 120, int height = 40)
        {
            var b = new ThemedButton { Text = text, Width = width, Height = height };
            if (primary) b.ApplyPrimary(); else b.ApplySecondary();
            return b;
        }

        public static ThemedButton MakeDangerButton(string text, int width = 120, int height = 40)
        {
            var b = new ThemedButton { Text = text, Width = width, Height = height };
            b.ApplyDanger();
            return b;
        }

        public static void SetToggle(Button b, bool active)
        {
            if (b is ThemedButton t) t.ApplyToggle(active);
        }

        public enum IconKind { Plus, Coins, Logout }

        /// <summary>Line icon drawn in code (transparent background), so it always matches the theme color.</summary>
        public static Bitmap DrawIcon(IconKind kind, Color color, int size = 64)
        {
            var bmp = new Bitmap(size, size);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            g.ScaleTransform(size / 64f, size / 64f);

            using var pen = new Pen(color, 5f)
            {
                StartCap = System.Drawing.Drawing2D.LineCap.Round,
                EndCap = System.Drawing.Drawing2D.LineCap.Round,
                LineJoin = System.Drawing.Drawing2D.LineJoin.Round
            };

            switch (kind)
            {
                case IconKind.Plus:
                    g.DrawLine(pen, 32, 14, 32, 50);
                    g.DrawLine(pen, 14, 32, 50, 32);
                    break;
                case IconKind.Coins:
                    g.DrawEllipse(pen, 8, 22, 30, 30);
                    g.DrawEllipse(pen, 26, 12, 30, 30);
                    break;
                case IconKind.Logout:
                    g.DrawLines(pen, new[] { new PointF(28, 12), new PointF(14, 12), new PointF(14, 52), new PointF(28, 52) });
                    g.DrawLine(pen, 24, 32, 52, 32);
                    g.DrawLines(pen, new[] { new PointF(42, 22), new PointF(52, 32), new PointF(42, 42) });
                    break;
            }

            return bmp;
        }

        /// <summary>Dark input with a border that turns green on focus.</summary>
        public static Panel MakeInput(out TextBox box, int width, string placeholder = "", bool password = false)
        {
            var outer = new Panel { Width = width, Height = 42, BackColor = Line, Padding = new Padding(1) };
            var inner = new Panel { Dock = DockStyle.Fill, BackColor = InputBg };
            var tb = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = InputBg,
                ForeColor = TextMain,
                Font = new Font("Segoe UI", 11F),
                PlaceholderText = placeholder,
                UseSystemPasswordChar = password,
                Location = new Point(12, 10),
                Width = width - 2 - 24,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            tb.Enter += (s, e) => outer.BackColor = Accent;
            tb.Leave += (s, e) => outer.BackColor = Line;
            inner.Controls.Add(tb);
            outer.Controls.Add(inner);
            box = tb;
            return outer;
        }

        public static void StyleGrid(DataGridView g)
        {
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.ReadOnly = true;
            g.RowHeadersVisible = false;
            g.MultiSelect = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.BackgroundColor = Bg;
            g.BorderStyle = BorderStyle.None;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.EnableHeadersVisualStyles = false;
            g.GridColor = Line;
            g.ColumnHeadersHeight = 40;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = SidebarBg,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                SelectionBackColor = SidebarBg,
                SelectionForeColor = TextMuted,
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 0, 0)
            };
            g.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Card,
                ForeColor = TextMain,
                Font = new Font("Segoe UI", 10F),
                SelectionBackColor = AccentDark,
                SelectionForeColor = Accent,
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 0, 0)
            };
            g.RowTemplate.Height = 48;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        }

        public static Image? LoadIcon(string file)
        {
            try
            {
                var path = Path.Combine(AppContext.BaseDirectory, "Icons", file);
                if (!File.Exists(path)) return null;
                using var fs = File.OpenRead(path);
                using var img = Image.FromStream(fs);
                return new Bitmap(img);
            }
            catch
            {
                return null;
            }
        }
    }
}
