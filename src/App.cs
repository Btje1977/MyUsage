using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MyUsage
{
    class Overlay : Form
    {
        readonly View view = new View();
        readonly Scanner scanner = new Scanner();
        readonly System.Windows.Forms.Timer frame = new System.Windows.Forms.Timer();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly NotifyIcon tray = new NotifyIcon();
        float scale = 1;
        bool shown, open, dirty = true, escDown;
        SettingsForm settings;
        volatile bool scanning;
        DateTime nextLook = DateTime.MinValue, nextScan = DateTime.MinValue, lastDraw = DateTime.MinValue, hoverSince = DateTime.MaxValue, awaySince = DateTime.MaxValue;

        public Overlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Text = "MyUsage";
            Settings.Load(view);
            BuildMenu();
            Place();
            frame.Interval = 16;
            frame.Tick += delegate { Tick(); };
            frame.Start();
        }

        // Layered, never takes focus, not in Alt+Tab, always on top.
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= 0x80000 | 0x08000000 | 0x80 | 0x8;
                return p;
            }
        }
        protected override bool ShowWithoutActivation { get { return true; } }

        void Place()
        {
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            float dpi;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX / 96f;
            float s = Math.Min(dpi, area.Height / (float)Renderer.Height);
            Size size = new Size((int)Math.Ceiling(Renderer.Width * s), (int)Math.Ceiling(Renderer.Height * s));
            Rectangle want = new Rectangle(area.Right - size.Width, area.Top + (area.Height - size.Height) / 2, size.Width, size.Height);
            if (want != Bounds || s != scale) { Bounds = want; scale = s; dirty = true; }
        }

        PointF ToDesign(Point screen)
        {
            return new PointF((screen.X - Left) / scale, (screen.Y - Top) / scale);
        }

        void Tick()
        {
            DateTime now = DateTime.Now;
            if (now >= nextScan && !scanning) StartScan(now);
            PointF m = ToDesign(Cursor.Position);
            bool atStrip = m.X >= Renderer.Strip.X - 4 && m.X <= Renderer.Width + 1
                && m.Y >= Renderer.Strip.Top && m.Y <= Renderer.Strip.Bottom;

            if (!shown)
            {
                if (!atStrip) hoverSince = DateTime.MaxValue;
                else if (hoverSince == DateTime.MaxValue) hoverSince = now;
                else if ((now - hoverSince).TotalMilliseconds >= 150) { shown = true; awaySince = DateTime.MaxValue; }
            }
            else
            {
                bool inside = atStrip || settings != null || menu.Visible
                    || RectangleF.FromLTRB(Renderer.Tiles.Left - 12, Renderer.Tiles.Top, Renderer.Width + 1, Renderer.Tiles.Bottom).Contains(m)
                    || (open && RectangleF.FromLTRB(Renderer.Panel.Left, Renderer.Panel.Top, Renderer.Width + 1, Renderer.Panel.Bottom).Contains(m));
                if (inside) awaySince = DateTime.MaxValue;
                else if (awaySince == DateTime.MaxValue) awaySince = now;
                else if ((now - awaySince).TotalMilliseconds >= 600) Hide_();
            }
            if (settings != null) { shown = true; open = true; } // show the effect of each setting
            bool esc = (GetAsyncKeyState(0x1B) & 0x8000) != 0;
            if (esc && !escDown && shown) Hide_();
            escDown = esc;

            dirty |= Step(ref view.Shown, shown ? 1 : 0);
            dirty |= Step(ref view.Open, open ? 1 : 0);
            if ((now - lastDraw).TotalSeconds >= 5) // countdowns, screen changes, staying on top
            {
                Place();
                SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
                dirty = true;
            }
            if (now >= nextLook && Visible) { LookBehindStrip(); nextLook = now.AddMilliseconds(500); }
            bool full = FullScreenApp();
            if (full == Visible) { Visible = !full; dirty = true; }
            if (dirty && Visible) Present();
        }

        // Picks a light strip on a dark background and the other way round. Reads one thin column
        // of pixels just left of the strip, so it never sees the strip itself. Nothing is kept.
        void LookBehindStrip()
        {
            try
            {
                RectangleF s = Renderer.Strip;
                int height = Math.Max(1, (int)(s.Height * scale));
                using (Bitmap column = new Bitmap(1, height))
                {
                    using (Graphics g = Graphics.FromImage(column))
                        g.CopyFromScreen(Left + (int)((s.X - 3) * scale), Top + (int)(s.Y * scale), 0, 0, column.Size);
                    double sum = 0;
                    int count = 0;
                    for (int y = 0; y < height; y += 4, count++)
                    {
                        Color c = column.GetPixel(0, y);
                        sum += 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
                    }
                    double brightness = sum / count;
                    // two thresholds, so a mid-grey background does not make it flicker
                    bool light = view.LightStrip ? brightness < 145 : brightness < 110;
                    if (light != view.LightStrip) { view.LightStrip = light; dirty = true; }
                }
            }
            catch (Exception) { } // the screen cannot be read while Windows is locked
        }

        void Hide_() { shown = false; open = false; hoverSince = DateTime.MaxValue; }

        static bool Step(ref float value, float target)
        {
            if (value == target) return false;
            value = target > value ? Math.Min(target, value + 0.12f) : Math.Max(target, value - 0.12f);
            return true;
        }

        void StartScan(DateTime now)
        {
            scanning = true;
            nextScan = now.AddSeconds(15);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    Snapshot s = scanner.Scan(DateTime.Now);
                    BeginInvoke((MethodInvoker)delegate { view.Data = s; dirty = true; });
                }
                catch (Exception e) { Program.Log(e); }
                finally { scanning = false; }
            });
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            PointF m = ToDesign(Cursor.Position);
            if (e.Button == MouseButtons.Right) { SetForegroundWindow(Handle); menu.Show(Cursor.Position); return; }
            if (!shown && m.X >= Renderer.Strip.X - 2) shown = true;
            else if (shown)
                for (int i = 0; i < 3; i++)
                {
                    if (!Renderer.Tile(i).Contains(m)) continue;
                    open = !(open && view.Tile == i); // the open tile closes, another one switches the card
                    view.Tile = i;
                    nextScan = DateTime.Now;
                    dirty = true;
                }
        }

        void ShowSettings()
        {
            if (settings == null)
            {
                settings = new SettingsForm(view, delegate { dirty = true; });
                settings.FormClosed += delegate
                {
                    settings = null;
                    try { Settings.Save(view); }
                    catch (Exception e) { Program.Log(e); }
                };
                settings.Show();
            }
            settings.Activate();
        }

        void BuildMenu()
        {
            ToolStripMenuItem connect = new ToolStripMenuItem("Connect to Claude Code");
            connect.Click += delegate
            {
                try
                {
                    string exe = Path.Combine(Application.StartupPath, "MyUsageStatus.exe");
                    MessageBox.Show(Connect.IsConnected() ? Connect.Remove() : Connect.Add(exe), "MyUsage");
                }
                catch (Exception e) { Program.Log(e); MessageBox.Show("That did not work: " + e.Message, "MyUsage"); }
                nextScan = DateTime.Now;
            };
            ToolStripMenuItem quit = new ToolStripMenuItem("Quit");
            quit.Click += delegate { tray.Visible = false; Application.Exit(); };
            ToolStripMenuItem prefs = new ToolStripMenuItem("Settings...");
            prefs.Click += delegate { ShowSettings(); };
            ToolStripMenuItem donate = new ToolStripMenuItem("Donate...");
            donate.Click += delegate { Donate.Open(); };
            menu.Items.AddRange(new ToolStripItem[] { prefs, connect, donate, new ToolStripSeparator(), quit });
            menu.Opening += delegate
            {
                connect.Text = Connect.IsConnected() ? "Disconnect from Claude Code" : "Connect to Claude Code";
            };

            // the size Windows uses in the tray at this screen scale
            using (System.IO.Stream ico = typeof(Overlay).Assembly.GetManifestResourceStream("app.ico"))
                tray.Icon = new Icon(ico, SystemInformation.SmallIconSize);
            tray.Text = "MyUsage";
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += delegate { ShowSettings(); };
            tray.Visible = true;
        }

        void Present()
        {
            view.Now = DateTime.Now;
            using (Bitmap bmp = Renderer.Draw(view, scale))
            {
                IntPtr screen = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(screen);
                IntPtr handle = bmp.GetHbitmap(Color.FromArgb(0)), old = SelectObject(mem, handle);
                POINT pos = new POINT(Left, Top), size = new POINT(bmp.Width, bmp.Height), src = new POINT(0, 0);
                BLEND blend = new BLEND();
                blend.Alpha = 255;
                blend.Format = 1;
                UpdateLayeredWindow(Handle, screen, ref pos, ref size, mem, ref src, 0, ref blend, 2);
                SelectObject(mem, old);
                DeleteObject(handle);
                DeleteDC(mem);
                ReleaseDC(IntPtr.Zero, screen);
            }
            dirty = false;
            lastDraw = DateTime.Now;
        }

        bool FullScreenApp()
        {
            IntPtr w = GetForegroundWindow();
            if (w == IntPtr.Zero || w == Handle || w == GetShellWindow()) return false;
            StringBuilder name = new StringBuilder(64);
            GetClassName(w, name, 64);
            string c = name.ToString();
            if (c == "WorkerW" || c == "Progman") return false;
            RECT r;
            if (!GetWindowRect(w, out r)) return false;
            Rectangle s = Screen.PrimaryScreen.Bounds;
            return r.Left <= s.Left && r.Top <= s.Top && r.Right >= s.Right && r.Bottom >= s.Bottom;
        }

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte Op, Flags, Alpha, Format; }

        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref POINT pos, ref POINT size, IntPtr src, ref POINT srcPos, int key, ref BLEND blend, int flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    }

    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        public static void Log(Exception e)
        {
            try { File.AppendAllText(Path.Combine(Paths.DataDir, "error.log"), DateTime.Now + " " + e + Environment.NewLine); }
            catch (Exception) { }
        }

        [STAThread]
        static void Main(string[] args)
        {
            // Used by the uninstaller, so no status line is left behind in Claude Code.
            if (args.Length > 0 && args[0] == "--disconnect")
            {
                try { if (Connect.IsConnected()) Connect.Remove(); }
                catch (Exception e) { Log(e); }
                return;
            }
            bool first;
            using (Mutex one = new Mutex(true, "MyUsageSidebar", out first))
            {
                if (!first) return;
                SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Log(e.Exception); };
                try { Connect.Refresh(); }
                catch (Exception e) { Log(e); }
                Application.Run(new Overlay());
            }
        }
    }
}
