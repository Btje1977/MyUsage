using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;

namespace MyUsage
{
    public class View
    {
        public Snapshot Data = new Snapshot();
        public float Shown;          // 0 = only the strip, 1 = tiles out
        public float Open;           // 0 = card closed, 1 = open
        public bool LightStrip;      // set when the screen behind the strip is dark
        public int Tile;             // 0 today, 1 last 30 days, 2 streak
        public int Transparency = 35;
        public int StripTransparency = 35;
        public bool ShowTokenTypes, ShowActivity, ShowModels, ShowProjects, ShowAverages;
        public DateTime Now = DateTime.Now;
    }

    // Draws everything on a 450 x 640 design surface that sits against the right screen edge:
    // a gauge strip on the edge, three tiles beside it and a card for the chosen tile.
    public static class Renderer
    {
        public const int Width = 520, Height = 760;
        public static readonly RectangleF Strip = new RectangleF(515, 262, 5, 120);
        public static readonly RectangleF Tiles = new RectangleF(430, 200, 76, 244);
        public static RectangleF Panel = new RectangleF(10, 100, 340, 400);

        public static RectangleF Tile(int i) { return new RectangleF(Tiles.X, Tiles.Y + i * 84, 76, 76); }

        static Graphics g;
        static float fade = 1;
        static readonly Color White = Color.White, Grey = Color.FromArgb(199, 199, 204);
        static readonly Color Back = Color.FromArgb(29, 34, 36);      // the grey of the Windows taskbar
        static readonly Color Light = Color.FromArgb(232, 237, 239);
        static readonly Color Accent = Color.FromArgb(24, 188, 242);   // #18BCF2
        static readonly Color Warn = Color.FromArgb(255, 196, 122);
        static readonly Color Faint = Color.FromArgb(46, 255, 255, 255);

        static Color F(Color c) { return Color.FromArgb((int)(c.A * fade), c.R, c.G, c.B); }

        public static Bitmap Draw(View v, float scale)
        {
            Bitmap bmp = new Bitmap((int)Math.Ceiling(Width * scale), (int)Math.Ceiling(Height * scale), PixelFormat.Format32bppPArgb);
            using (g = Graphics.FromImage(bmp))
            {
                g.ScaleTransform(scale, scale);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                int alpha = (100 - v.Transparency) * 255 / 100;
                fade = 1;
                DrawStrip(Color.FromArgb((100 - v.StripTransparency) * 255 / 100, v.LightStrip ? Light : Back));
                if (v.Shown > 0)
                {
                    DrawTiles(v, alpha, (1 - v.Shown) * 100);
                    if (v.Open > 0)
                    {
                        fade = v.Open;
                        DrawCard(v, Color.FromArgb((int)(alpha * fade), Back));
                    }
                }
            }
            return bmp;
        }

        // Upright bar as in the first sketch: the 5-hour limit, or without limit data today against the busiest day.
        static void DrawMeter(View v, RectangleF r)
        {
            Limit five = Current(v.Data.FiveHour, v.Now);
            double level = five != null ? Math.Min(100, five.Used)
                : v.Data.Peak > 0 ? Math.Min(100, 100.0 * v.Data.Today / v.Data.Peak) : 0;
            float h = (float)(r.Height * level / 100);
            using (GraphicsPath track = Rounded(r, 10))
            {
                using (Brush b = new SolidBrush(F(Faint))) g.FillPath(b, track);
                GraphicsState before = g.Save();
                g.SetClip(track);
                using (Brush b = new SolidBrush(F(five != null && five.Used >= 80 ? Warn : Accent)))
                    g.FillRectangle(b, r.X, r.Bottom - h, r.Width, h);
                g.Restore(before);
            }
            bool inside = h >= 28;
            Text(Math.Round(level) + "%", 16, inside ? Back : White, r.X + r.Width / 2, inside ? r.Bottom - h + 6 : r.Bottom - h - 24, 1, true);
            Text(five != null ? "5-hour" : "of peak", 12, Grey, r.X + r.Width / 2, r.Bottom + 6, 1);
        }

        // Rounded on the screen-facing side only, so it sits flush against the edge.
        static void DrawStrip(Color glass)
        {
            RectangleF r = Strip;
            float d = r.Width * 2;
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddArc(r.X, r.Y, d, d, 180, 90);
                p.AddLine(r.Right, r.Y, r.Right, r.Bottom);
                p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                p.CloseFigure();
                using (Brush b = new SolidBrush(glass)) g.FillPath(b, p);
            }
        }

        static void DrawTiles(View v, int alpha, float dx)
        {
            Snapshot d = v.Data;
            string[] values = { Short(d.Today), Short(d.Month), d.Streak + "d" };
            string[] names = { "today", "30 days", "streak" };
            for (int i = 0; i < 3; i++)
            {
                RectangleF r = Tile(i);
                r.X += dx;
                bool on = v.Open > 0 && v.Tile == i;
                using (GraphicsPath p = Rounded(r, 12))
                using (Brush b = new SolidBrush(on ? Accent : Color.FromArgb(alpha, Back)))
                    g.FillPath(b, p);
                Text(values[i], 20, on ? Back : White, r.X + 38, r.Y + 17, 1, true);
                Text(names[i], 12, on ? Back : Grey, r.X + 38, r.Y + 48, 1);
            }
        }

        static void DrawCard(View v, Color glass)
        {
            Snapshot d = v.Data;
            float height = v.Tile == 0 ? 340 + Math.Max(1, d.Sessions.Count) * 40 + (v.ShowActivity ? 50 : 0) + (v.ShowTokenTypes ? 98 : 0)
                : v.Tile == 1 ? 268 + (v.ShowModels ? ShareHeight(d.Models) : 0) + (v.ShowProjects ? ShareHeight(d.Projects) : 0) + (v.ShowModels || v.ShowProjects ? 12 : 0)
                : 252 + (v.ShowAverages ? 56 : 0);
            // Today is wider for its upright bar; the other cards stay next to the tiles.
            float shift = v.Tile == 0 ? 0 : 70;
            Panel = new RectangleF(10 + shift, 100, v.Tile == 0 ? 410 : 340, height);
            using (GraphicsPath p = Rounded(Panel, 16))
            using (Brush b = new SolidBrush(glass))
                g.FillPath(b, p);

            float l = 24 + shift, r = 324 + shift, y = Panel.Y + 18;
            if (v.Tile == 0)
            {
                Text("Today", 13, Grey, l, y, 0);
                if (d.LimitsUpdated.HasValue && (v.Now - d.LimitsUpdated.Value).TotalMinutes >= 5)
                    Text("limits " + Ago(v.Now - d.LimitsUpdated.Value) + " old", 11, Grey, l + 48, y + 2, 0);
                Text(Tokens(d.Today), 40, White, l, y + 18, 0, true);
                DrawMeter(v, new RectangleF(r + 20, y, 56, height - 60));
                y += 78;
                DrawLimit("Current session", Current(d.FiveHour, v.Now), 5 * 3600, v.Now, y); y += 62;
                DrawLimit("All models", Current(d.SevenDay, v.Now), 7 * 86400, v.Now, y); y += 64;
                if (v.ShowActivity)
                {
                    Stat("Replies today", d.TodayReplies.ToString(), l, y);
                    Stat("Active time today", Duration(d.TodaySeconds), l + 156, y);
                    y += 50;
                }
                if (v.ShowTokenTypes)
                {
                    Rule(l, y); y += 9;
                    Line("Input", Tokens(d.TodayIn), l, r, y);
                    Line("Output", Tokens(d.TodayOut), l, r, y + 22);
                    Line("Cache write", Tokens(d.TodayCacheWrite), l, r, y + 44);
                    Line("Cache read", Tokens(d.TodayCacheRead), l, r, y + 66);
                    y += 89;
                }
                Rule(l, y); y += 10;
                Text("Last 30 days", 13, Grey, l, y, 0);
                Text(Tokens(d.Month), 13, Grey, r, y, 2);
                DrawBars(d, l, y + 22, 60);
                y += 96;
                Rule(l, y - 4); y += 6;
                if (d.Sessions.Count == 0)
                {
                    Text(d.FoundLogs ? "No sessions in the last 24 hours" : "No Claude Code logs found", 13, Grey, l, y + 8, 0);
                    y += 40;
                }
                foreach (SessionInfo s in d.Sessions)
                {
                    bool running = (v.Now - s.Last).TotalSeconds < 90;
                    Text(Clip(s.Project, 26), 14, White, l, y + 8, 0);
                    Text(running ? "running" : Ago(v.Now - s.Last) + " ago", 12, running ? Accent : Grey, r, y + 10, 2);
                    y += 40;
                }
            }
            else if (v.Tile == 1)
            {
                Text("Last 30 days", 13, Grey, l, y, 0);
                Text(Tokens(d.Month), 40, White, l, y + 18, 0, true);
                y += 80;
                DrawBars(d, l, y, 100);
                y += 118;
                Stat("Lifetime", Tokens(d.Lifetime), l, y);
                Stat("Peak day", Tokens(d.Peak), l + 104, y);
                Stat("Longest chat", Duration(d.LongestSeconds), l + 208, y);
                y += 56;
                if (v.ShowModels) y = DrawShares("Models, 30 days", d.Models, l, r, y);
                if (v.ShowProjects) y = DrawShares("Top projects, 30 days", d.Projects, l, r, y);
            }
            else
            {
                Text("Current streak", 13, Grey, l, y, 0);
                Text(Days(d.Streak), 40, White, l, y + 18, 0, true);
                y += 80;
                int active = 0;
                foreach (long n in d.Last30) if (n > 0) active++;
                Stat("Longest streak", Days(d.LongestStreak), l, y);
                Stat("Active days, last 30", active.ToString(), l + 156, y);
                y += 60;
                for (int i = 0; i < 30; i++)
                    using (GraphicsPath p = Rounded(new RectangleF(l + (i % 10) * 30.5f, y + (i / 10) * 30, 25, 25), 5))
                    using (Brush b = new SolidBrush(F(d.Last30[i] > 0 ? Accent : Faint)))
                        g.FillPath(b, p);
                y += 98;
                if (v.ShowAverages)
                {
                    Stat("Average active day", Tokens(d.DayAverage), l, y);
                    Stat("Busiest day", d.PeakDay.HasValue ? d.PeakDay.Value.ToString("d MMM yyyy", CultureInfo.InvariantCulture) : "-", l + 156, y);
                }
            }
        }

        static float ShareHeight(System.Collections.Generic.List<Share> list) { return 32 + Math.Max(1, list.Count) * 22; }

        static float DrawShares(string title, System.Collections.Generic.List<Share> list, float l, float r, float y)
        {
            Rule(l, y); y += 9;
            Text(title, 13, Grey, l, y, 0);
            y += 23;
            if (list.Count == 0) { Text("Nothing yet", 14, White, l, y, 0); return y + 22; }
            foreach (Share share in list) { Line(Clip(share.Name, 28), Tokens(share.Tokens), l, r, y); y += 22; }
            return y;
        }

        static void Line(string label, string value, float l, float r, float y)
        {
            Text(label, 14, White, l, y, 0);
            Text(value, 14, Grey, r, y, 2);
        }

        static void DrawBars(Snapshot d, float x, float y, float height)
        {
            long max = 1;
            foreach (long n in d.Last30) max = Math.Max(max, n);
            using (Brush b = new SolidBrush(F(Accent)))
                for (int i = 0; i < 30; i++)
                {
                    float h = Math.Max(2, height * d.Last30[i] / max);
                    g.FillRectangle(b, x + i * 10, y + height - h, 7, h);
                }
        }

        static void Stat(string name, string value, float x, float y)
        {
            Text(name, 12, Grey, x, y, 0);
            Text(value, 18, White, x, y + 18, 0, true);
        }

        static string Days(int n) { return n == 1 ? "1 day" : n + " days"; }

        static string Short(long n)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            if (n >= 1000000000) return (n / 1e9).ToString("0.#", c) + "B";
            if (n >= 1000000) return (n / 1e6).ToString("0", c) + "M";
            if (n >= 1000) return (n / 1e3).ToString("0", c) + "k";
            return n.ToString(c);
        }

        static GraphicsPath Rounded(RectangleF r, float radius)
        {
            float d = radius * 2;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // A window that has passed its reset time starts again at zero.
        static Limit Current(Limit l, DateTime now)
        {
            if (l == null) return null;
            if (l.Resets > 0 && l.Resets <= Unix(now)) { Limit z = new Limit(); return z; }
            return l;
        }

        static long Unix(DateTime t)
        {
            return (long)(t.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
        }

        static void DrawLimit(string label, Limit lim, double window, DateTime now, float y)
        {
            float l = 24, w = 300; // only used on the Today card, which is not shifted
            Text(label, 14, White, l, y, 0);
            Bar(l, y + 23, w, 8, Color.FromArgb(46, 255, 255, 255));
            if (lim == null)
            {
                Text("No limit data yet", 12, Grey, l, y + 37, 0);
                return;
            }
            double left = lim.Resets - Unix(now);
            Bar(l, y + 23, (float)(w * Math.Min(100, lim.Used) / 100), 8, lim.Used >= 80 ? Color.FromArgb(255, 196, 122) : White);
            string used = Math.Round(lim.Used) + "% used · " + Math.Max(0, Math.Round(100 - lim.Used)) + "% left";
            if (left <= 0) { Text(used, 12, White, l, y + 37, 0); return; }
            Text("Resets in " + Countdown(left), 13, Grey, l + w, y, 2);
            double elapsed = 100 * (1 - Math.Min(left, window) / window);
            using (Brush b = new SolidBrush(F(Color.FromArgb(209, 209, 214))))
                g.FillRectangle(b, (float)(l + w * elapsed / 100) - 1, y + 21, 2, 12);
            double spare = elapsed - lim.Used;
            float end = Text(used, 12, White, l, y + 37, 0);
            Text("· " + Math.Abs(Math.Round(spare)) + (spare >= 0 ? "% in reserve" : "% over pace"), 12,
                spare >= 0 ? Grey : Color.FromArgb(255, 196, 122), end + 4, y + 37, 0);
        }

        static void Bar(float x, float y, float w, float h, Color c)
        {
            if (w <= 0) return;
            w = Math.Max(w, h);
            using (GraphicsPath p = new GraphicsPath())
            using (Brush b = new SolidBrush(F(c)))
            {
                p.AddArc(x, y, h, h, 90, 180);
                p.AddArc(x + w - h, y, h, h, 270, 180);
                p.CloseFigure();
                g.FillPath(b, p);
            }
        }

        static void Rule(float x, float y)
        {
            using (Brush b = new SolidBrush(F(Color.FromArgb(46, 255, 255, 255)))) g.FillRectangle(b, x, y, 300, 1);
        }

        // align: 0 left, 1 centre, 2 right. Returns the right-hand end of the text.
        static float Text(string s, float size, Color c, float x, float y, int align, bool bold = false)
        {
            using (Font f = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
            using (Brush b = new SolidBrush(F(c)))
            using (StringFormat sf = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                float w = g.MeasureString(s, f, 1000, sf).Width;
                float left = align == 0 ? x : align == 1 ? x - w / 2 : x - w;
                g.DrawString(s, f, b, left, y, sf);
                return left + w;
            }
        }

        static string Clip(string s, int n) { return s.Length <= n ? s : s.Substring(0, n - 1) + "…"; }

        public static string Tokens(long n)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            if (n >= 1000000000) return (n / 1e9).ToString("0.00", c) + "B";
            if (n >= 1000000) return (n / 1e6).ToString("0.0", c) + "M";
            if (n >= 1000) return (n / 1e3).ToString("0.0", c) + "k";
            return n.ToString(c);
        }

        static string Duration(double seconds)
        {
            int m = (int)(seconds / 60);
            return m >= 60 ? (m / 60) + "h " + (m % 60) + "m" : m + "m";
        }

        static string Countdown(double seconds)
        {
            int m = (int)Math.Ceiling(seconds / 60);
            if (m >= 1440) return (m / 1440) + "d " + (m % 1440 / 60) + "h";
            return m >= 60 ? (m / 60) + "h " + (m % 60) + "m" : m + " min";
        }

        static string Ago(TimeSpan t)
        {
            if (t.TotalDays >= 2) return (int)t.TotalDays + " days";
            if (t.TotalHours >= 1) return (int)t.TotalHours + " h " + t.Minutes + " min";
            return Math.Max(1, (int)t.TotalMinutes) + " min";
        }
    }
}
