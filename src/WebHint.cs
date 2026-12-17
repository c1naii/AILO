using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Ailo
{
    internal sealed partial class Browser
    {
        // The website runs in its own HWND above the HTML interface.
        private readonly WebHint webHint = new WebHint();

        private void ShowWebHint(string value)
        {
            if (commandsOpen || String.IsNullOrEmpty(value) || WindowState == FormWindowState.Minimized)
            {
                webHint.Hide();
                return;
            }
            webHint.Display(value, BackColor.GetBrightness() > .5f);
        }

        private sealed class WebHint : Control
        {
            private const TextFormatFlags Format = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis |
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

            public WebHint()
            {
                Visible = false;
                TabStop = false;
                DoubleBuffered = true;
                SetStyle(ControlStyles.Selectable, false);
                Font = new Font("Segoe UI", 9.75f);
            }

            public void Display(string text, bool light)
            {
                Text = text.Length > 2048 ? text.Substring(0, 2048) + "…" : text;
                ForeColor = light ? Color.FromArgb(21,32,56) : Color.FromArgb(246,248,255);
                BackColor = light ? Color.FromArgb(247,250,255) : Color.FromArgb(28,35,51);
                int gap = Math.Max(10, Font.Height * 5 / 9);
                int width = Math.Min(Parent.ClientSize.Width - gap * 2,
                    TextRenderer.MeasureText(Text, Font, Size.Empty, Format).Width + gap * 4);
                int height = Font.Height + gap * 3 / 2;
                int top = Parent.ClientSize.Height - height - gap;
                var area = new Rectangle(gap, top, width, height);
                if (area.Contains(Parent.PointToClient(Cursor.Position))) area.X = Parent.ClientSize.Width - width - gap;
                Bounds = area;
                Show();
                BringToFront();
                Invalidate();
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                if (Width < Height || Height == 0) return;
                using (var path = new GraphicsPath())
                {
                    path.AddArc(0, 0, Height, Height, 90, 180);
                    path.AddArc(Width - Height, 0, Height, Height, 270, 180);
                    path.CloseFigure();
                    Region = new Region(path);
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                int d = Height / 4;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.FillEllipse(Brushes.LightSteelBlue, Height * 3 / 8, (Height - d) / 2, d, d);
                TextRenderer.DrawText(e.Graphics, Text, Font,
                    new Rectangle(Height - d, 0, Width - Height - d, Height), ForeColor, Format);
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x84) { m.Result = new IntPtr(-1); return; } // Let clicks reach the page.
                base.WndProc(ref m);
            }
        }
    }
}
