using System.Drawing;
using System.Windows.Forms;

namespace StockPilotWinFormsApp.Pages
{
    /// <summary>
    /// Owner-drawn flat button. The standard WinForms Button ignores ForeColor when it is disabled
    /// (text becomes black/gray on a dark theme), so every state is painted here with theme colors.
    /// </summary>
    internal sealed class ThemedButton : Button
    {
        public Color NormalBack, HoverBack, DownBack, NormalFore, NormalBorder;
        public Color DisabledBack = Theme.Card, DisabledFore = Color.FromArgb(88, 99, 114), DisabledBorder = Theme.Line;

        private bool _hover, _down;

        public ThemedButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            ApplySecondary();
        }

        public void ApplyPrimary()
        {
            NormalBack = Theme.Accent;
            HoverBack = Color.FromArgb(200, 255, 141);
            DownBack = Color.FromArgb(127, 209, 58);
            NormalFore = Color.FromArgb(16, 21, 13);
            NormalBorder = Theme.Accent;
            Invalidate();
        }

        public void ApplySecondary()
        {
            NormalBack = Theme.Card;
            HoverBack = Color.FromArgb(20, 29, 35);
            DownBack = Theme.AccentDark;
            NormalFore = Theme.TextMain;
            NormalBorder = Theme.Line;
            Invalidate();
        }

        public void ApplyDanger()
        {
            NormalBack = Theme.Card;
            HoverBack = Color.FromArgb(42, 23, 20);
            DownBack = Color.FromArgb(42, 23, 20);
            NormalFore = Theme.Negative;
            NormalBorder = Theme.Negative;
            Invalidate();
        }

        public void ApplyToggle(bool active)
        {
            NormalBack = active ? Theme.AccentDark : Theme.Card;
            HoverBack = active ? Theme.AccentDark : Color.FromArgb(20, 29, 35);
            DownBack = Theme.AccentDark;
            NormalFore = active ? Theme.Accent : Theme.TextMuted;
            NormalBorder = active ? Theme.Accent : Theme.Line;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color back, fore, border;
            if (!Enabled)
            {
                back = DisabledBack; fore = DisabledFore; border = DisabledBorder;
            }
            else
            {
                back = _down ? DownBack : _hover ? HoverBack : NormalBack;
                fore = NormalFore;
                border = NormalBorder;
            }

            using (var fill = new SolidBrush(back))
                e.Graphics.FillRectangle(fill, ClientRectangle);
            using (var pen = new Pen(border))
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);

            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }
}
