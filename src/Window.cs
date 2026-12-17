using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Ailo
{
    internal sealed partial class Browser
    {
        private const int WM_NCCALCSIZE = 0x83, WM_SYSCOMMAND = 0x112;
        private const int SC_RESTORE = 0xF120, SC_MAXIMIZE = 0xF030;
        private readonly ResizeEdges edges = new ResizeEdges();
        private FormWindowState lastState;

        private Size normalSize;
        private bool restoring;

        protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
        {
            // WinForms otherwise adds the native caption back to the saved client size.
            if (restoring && !normalSize.IsEmpty)
            {
                width = normalSize.Width;
                height = normalSize.Height;
            }
            base.SetBoundsCore(x, y, width, height, specified);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        // Keep a native resizable window for DWM transitions and Snap, but draw the entire client area.
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                const int caption = 0xC00000, thickFrame = 0x40000, minMax = 0x30000;
                cp.Style |= caption | thickFrame | minMax;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int noBorder = -2; // DWMWA_COLOR_NONE on Windows 11
            DwmSetWindowAttribute(Handle, 34, ref noBorder, sizeof(int));
        }

        private void WindowAnimation(bool enabled)
        {
            int disabled = enabled ? 0 : 1;
            DwmSetWindowAttribute(Handle, 3, ref disabled, sizeof(int)); // DWMWA_TRANSITIONS_FORCEDISABLED
        }

        private void ToggleSize()
        {
            int command = WindowState == FormWindowState.Maximized ? SC_RESTORE : SC_MAXIMIZE;
            SendMessage(Handle, WM_SYSCOMMAND, (IntPtr)command, IntPtr.Zero);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_SYSCOMMAND)
            {
                int command = (int)(m.WParam.ToInt64() & 0xFFF0);
                if (command == SC_MAXIMIZE && WindowState == FormWindowState.Normal) normalSize = Size;
                if (command == SC_RESTORE && WindowState == FormWindowState.Maximized)
                {
                    restoring = true;
                    try { base.WndProc(ref m); }
                    finally { restoring = false; }
                    return;
                }
            }
            if (m.Msg == WM_NCCALCSIZE)
            {
                if (m.WParam != IntPtr.Zero && IsZoomed(m.HWnd))
                {
                    var screen = Screen.FromHandle(m.HWnd).WorkingArea;
                    Marshal.Copy(new[] { screen.Left, screen.Top, screen.Right, screen.Bottom }, 0, m.LParam, 4);
                }
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        [DllImport("user32.dll")]
        private static extern bool IsZoomed(IntPtr window);

        // A transparent hit region keeps WebView2 painted all the way to each edge.
        private sealed class ResizeEdges : Control
        {
            public ResizeEdges() { TabStop = false; }
            protected override CreateParams CreateParams
            {
                get { var cp = base.CreateParams; cp.ExStyle |= 0x20; return cp; }
            }
            protected override void OnPaintBackground(PaintEventArgs e) { }
            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                if (Width < 10 || Height < 10) return;
                var area = new Region(ClientRectangle);
                area.Exclude(Rectangle.Inflate(ClientRectangle, -4, -4));
                Region = area;
            }
            private int Edge(Point p)
            {
                bool left = p.X < 10, right = p.X >= Width - 10;
                if (p.Y < 10) return left ? 13 : right ? 14 : 12;
                if (p.Y >= Height - 10) return left ? 16 : right ? 17 : 15;
                return left ? 10 : 11;
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                int hit = Edge(e.Location);
                Cursor = hit == 13 || hit == 17 ? Cursors.SizeNWSE :
                    hit == 14 || hit == 16 ? Cursors.SizeNESW :
                    hit == 12 || hit == 15 ? Cursors.SizeNS : Cursors.SizeWE;
            }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                Capture = false;
                var p = PointToScreen(e.Location);
                SendMessage(Parent.Handle, 0xA1, (IntPtr)Edge(e.Location), (IntPtr)((p.Y << 16) | (p.X & 65535)));
            }
        }
    }
}
