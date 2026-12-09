using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KunBounce
{
    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)] internal struct Point { public int X, Y; public Point(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] internal struct Size { public int Width, Height; public Size(int width, int height) { Width = width; Height = height; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] internal struct Blend { public byte Operation, Flags, Alpha, Format; }
        [DllImport("user32.dll")] internal static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] internal static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll", SetLastError = true)] internal static extern bool UpdateLayeredWindow(IntPtr window, IntPtr dest, ref Point location, ref Size size, IntPtr source, ref Point origin, int key, ref Blend blend, int flags);
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("shcore.dll")] internal static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
        [DllImport("user32.dll")] internal static extern IntPtr MonitorFromPoint(Point point, uint flags);
        [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Point point);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr window, int message, IntPtr wparam, IntPtr lparam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr FindWindow(string className, string title);
        [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr icon);

        internal static float ScreenScale(Screen screen)
        {
            try
            {
                uint horizontal, vertical;
                IntPtr monitor = MonitorFromPoint(new Point(screen.Bounds.Left + 4, screen.Bounds.Top + 4), 2);
                if (GetDpiForMonitor(monitor, 0, out horizontal, out vertical) == 0) return horizontal / 96f;
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            return 1f;
        }
    }

    internal class SpriteWindow : Form
    {
        private readonly bool passThrough;
        internal Action CaptureLost;
        internal SpriteWindow(bool inputTransparent)
        {
            passThrough = inputTransparent;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            Text = "KunBounce sprite";
            Cursor = inputTransparent ? Cursors.Default : Cursors.Hand;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= 0x80000 | 0x08000000 | 0x80;
                if (passThrough) parameters.ExStyle |= 0x20;
                return parameters;
            }
        }
        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x21) { message.Result = new IntPtr(3); return; }
            base.WndProc(ref message);
        }
        protected override void OnMouseCaptureChanged(EventArgs args)
        {
            base.OnMouseCaptureChanged(args);
            if (!Capture && CaptureLost != null) CaptureLost();
        }
        internal void Present(Bitmap bitmap, int left, int top)
        {
            IntPtr screen = Native.GetDC(IntPtr.Zero);
            IntPtr memory = Native.CreateCompatibleDC(screen);
            IntPtr image = bitmap.GetHbitmap(Color.FromArgb(0));
            IntPtr previous = Native.SelectObject(memory, image);
            try
            {
                Native.Point location = new Native.Point(left, top);
                Native.Point origin = new Native.Point(0, 0);
                Native.Size size = new Native.Size(bitmap.Width, bitmap.Height);
                Native.Blend blend = new Native.Blend { Alpha = 255, Format = 1 };
                if (!Native.UpdateLayeredWindow(Handle, screen, ref location, ref size, memory, ref origin, 0, ref blend, 2))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            finally
            {
                Native.SelectObject(memory, previous);
                Native.DeleteObject(image);
                Native.DeleteDC(memory);
                Native.ReleaseDC(IntPtr.Zero, screen);
            }
        }
    }

    internal sealed class MessageWindow : Form
    {
        internal Action ToggleRequested;
        internal Action DisplayRequested;
        internal Action DesktopChanged;
        internal bool HotkeyReady;
        internal MessageWindow()
        {
            Text = "KunBounce.Controller.1";
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.None;
            HotkeyReady = Native.RegisterHotKey(Handle, 1, 0x4003, (uint)Keys.B);
        }
        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x312 && ToggleRequested != null) ToggleRequested();
            if (message.Msg == 0x8001 && DisplayRequested != null) DisplayRequested();
            if ((message.Msg == 0x7E || message.Msg == 0x1A) && DesktopChanged != null) DesktopChanged();
            base.WndProc(ref message);
        }
        protected override void Dispose(bool disposing)
        {
            if (HotkeyReady) { Native.UnregisterHotKey(Handle, 1); HotkeyReady = false; }
            base.Dispose(disposing);
        }
    }
}
