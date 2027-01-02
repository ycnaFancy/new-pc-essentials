using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace DshLauncher
{
    internal static class Gdi
    {
        public static GraphicsPath Round(Rectangle r, int rad)
        {
            GraphicsPath p = new GraphicsPath();
            if (rad <= 0 || r.Width <= 0 || r.Height <= 0) { if (r.Width > 0 && r.Height > 0) p.AddRectangle(r); return p; }
            int d = rad * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Rectangle r, int rad, Color c)
        {
            using (GraphicsPath p = Round(r, rad))
            using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void StrokeRound(Graphics g, Rectangle r, int rad, Color c, float w)
        {
            using (GraphicsPath p = Round(r, rad))
            using (Pen pen = new Pen(c, w)) { pen.Alignment = PenAlignment.Inset; g.DrawPath(pen, p); }
        }

        public static Bitmap Pose(string skin, string state, int size)
        {
            try
            {
                Bitmap[] fr = Mascot.Frames(skin, state);
                if (fr == null || fr.Length == 0) return null;
                Bitmap src = fr[0];
                Rectangle box = Mascot.BoxOf(skin, state);
                Bitmap dst = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(dst))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    float scale = Math.Min((float)size / box.Width, (float)size / box.Height);
                    int w = (int)(box.Width * scale), h = (int)(box.Height * scale);
                    g.DrawImage(src, new Rectangle((size - w) / 2, size - h, w, h), box, GraphicsUnit.Pixel);
                }
                return dst;
            }
            catch { return null; }
        }
    }

    internal static class Fonts
    {
        public static readonly Font Title = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold);
        public static readonly Font Head = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold);
        public static readonly Font Card = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
        public static readonly Font RowTitle = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
        public static readonly Font Body = new Font("Microsoft YaHei UI", 9.5f);
        public static readonly Font Small = new Font("Microsoft YaHei UI", 8.5f);
    }

    internal sealed class NavButton : Control
    {
        public bool Active;
        public int Index;
        public event EventHandler Selected;
        bool hover;

        public NavButton(int index, string text)
        {
            Index = index;
            Text = text;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            BackColor = Color.FromArgb(0xFA, 0xFB, 0xFD);
        }

        public void SetActive(bool v)
        {
            if (Active == v) return;
            Active = v;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { if (Selected != null) Selected(this, EventArgs.Empty); base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (Active) Gdi.FillRound(g, r, Cfg.Px(8), Ui.BlueSoft);
            else if (hover) Gdi.FillRound(g, r, Cfg.Px(8), Ui.HoverBg);
            if (Active)
            {
                int bw = Math.Max(2, Cfg.Px(3));
                Rectangle bar = new Rectangle(Cfg.Px(8), Height / 2 - Cfg.Px(9), bw, Cfg.Px(18));
                using (GraphicsPath p = Gdi.Round(bar, bw / 2)) using (SolidBrush b = new SolidBrush(Ui.Blue)) g.FillPath(b, p);
            }
            Font f = Active ? Fonts.Card : Fonts.Body;
            Color c = Active ? Ui.Blue : Ui.Grey;
            Rectangle tr = new Rectangle(Cfg.Px(24), 0, Width - Cfg.Px(24), Height);
            TextRenderer.DrawText(g, Text, f, tr, c, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        }
    }

    // 分类标签：自绘的胶囊按钮，点击切换选中分类
    internal sealed class ChipButton : Control
    {
        public bool Active;
        public string Key = "";
        public event EventHandler Picked;
        bool hover;

        public ChipButton(string text, string key)
        {
            Text = text;
            Key = key;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            BackColor = Color.FromArgb(0xF6, 0xF8, 0xFB);
        }

        public void SetActive(bool v)
        {
            if (Active == v) return;
            Active = v;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { if (Picked != null) Picked(this, EventArgs.Empty); base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (Active) Gdi.FillRound(g, r, Cfg.Px(12), Ui.Blue);
            else
            {
                Gdi.FillRound(g, r, Cfg.Px(12), Ui.Page);
                Gdi.StrokeRound(g, r, Cfg.Px(12), hover ? Ui.Blue : Ui.BtnBorder, 1f);
            }
            Color c = Active ? Color.White : Ui.Grey;
            TextRenderer.DrawText(g, Text, Fonts.Small, r, c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class PoseBox : Control
    {
        public string Skin = "deepy";
        public string State = "happy";
        public Color Bg = Color.FromArgb(0xF9, 0xFA, 0xFC);
        Bitmap bmp;

        public PoseBox(int size)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Bg;
            Size = new Size(size, size);
            Reload();
        }

        public void Reload()
        {
            if (bmp != null) { try { bmp.Dispose(); } catch { } bmp = null; }
            bmp = Gdi.Pose(Skin, State, Math.Max(Width, Height) * 2);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Bg);
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            e.Graphics.SmoothingMode = SmoothingMode.HighQuality;
            if (bmp != null)
            {
                e.Graphics.DrawImage(bmp, new Rectangle(0, 0, Width, Height));
            }
        }
    }

    internal sealed class AppRow : Control
    {
        public AppItem Item;
        public bool Selected;
        public DlTask Task;
        public bool Locked;
        public event EventHandler Toggled;
        bool hover;
        static readonly Color CardBg = Color.White;
        static readonly Color CardSel = Color.FromArgb(0xF7, 0xFA, 0xFF);

        public AppRow(AppItem item)
        {
            Item = item;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            BackColor = Ui.ContentBg;
        }

        public void SetSelected(bool v) { if (Selected != v) { Selected = v; Invalidate(); } }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e)
        {
            if (Locked) return;
            if (Toggled != null) Toggled(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill = Selected ? CardSel : (hover ? Ui.HoverBg : CardBg);
            Gdi.FillRound(g, r, Cfg.Px(8), fill);
            Color border = Selected ? Color.FromArgb(0xBC, 0xD2, 0xFB) : Ui.Hair;
            Gdi.StrokeRound(g, r, Cfg.Px(8), border, Math.Max(1f, Cfg.Dpi / 96f));

            // checkbox
            int cb = Cfg.Px(18);
            Rectangle box = new Rectangle(Cfg.Px(14), (Height - cb) / 2, cb, cb);
            if (Selected)
            {
                Gdi.FillRound(g, box, Cfg.Px(4), Locked ? Color.FromArgb(0xA8, 0xBB, 0xE8) : Ui.Blue);
                using (Pen pen = new Pen(Color.White, Math.Max(1.6f, Cfg.Dpi / 96f * 1.8f)))
                {
                    pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round;
                    int cx = box.X + box.Width / 2, cy = box.Y + box.Height / 2;
                    int u = box.Width / 10;
                    g.DrawLines(pen, new Point[] {
                        new Point(cx - 4 * u, cy - u / 2),
                        new Point(cx - u, cy + 3 * u),
                        new Point(cx + 5 * u, cy - 3 * u)
                    });
                }
            }
            else
            {
                Gdi.FillRound(g, box, Cfg.Px(4), Color.White);
                Gdi.StrokeRound(g, box, Cfg.Px(4), Color.FromArgb(0xC2, 0xCC, 0xDA), Math.Max(1.2f, Cfg.Dpi / 96f));
            }

            int textLeft = Cfg.Px(44);
            int rightArea = Cfg.Px(190);
            int textWidth = Width - textLeft - rightArea - Cfg.Px(8);

            // name
            Rectangle nameRect = new Rectangle(textLeft, Cfg.Px(9), textWidth, Cfg.Px(23));
            TextRenderer.DrawText(g, Item.Name, Fonts.RowTitle, nameRect, Ui.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            Size nameSize = TextRenderer.MeasureText(g, Item.Name, Fonts.RowTitle, new Size(textWidth, Cfg.Px(23)), TextFormatFlags.NoPrefix);
            int pillX = textLeft + Math.Min(nameSize.Width, textWidth) + Cfg.Px(8);
            string ver = Item.Version ?? "";
            if (ver.Length > 0 && char.IsDigit(ver[0])) ver = "v" + ver;
            if (ver.Length > 0)
            {
                Size vs = TextRenderer.MeasureText(g, ver, Fonts.Small);
                int pillW = vs.Width + Cfg.Px(12);
                if (pillX + pillW < Width - rightArea - Cfg.Px(4))
                {
                    Rectangle pill = new Rectangle(pillX, Cfg.Px(12), pillW, Cfg.Px(18));
                    Gdi.FillRound(g, pill, Cfg.Px(9), Ui.BlueSoft);
                    TextRenderer.DrawText(g, ver, Fonts.Small, pill, Ui.Blue, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
            }

            // meta line
            string meta = AppItem.SizeText(Item.Size);
            if (!string.IsNullOrEmpty(Item.AssetName)) meta += " · " + Item.AssetName;
            Rectangle metaRect = new Rectangle(textLeft, Cfg.Px(34), Width - textLeft - rightArea - Cfg.Px(2), Cfg.Px(18));
            TextRenderer.DrawText(g, meta, Fonts.Small, metaRect, Ui.Sub, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            // 来源标记：原主直连 / 备用包（仓库缓存包）
            string badge = "";
            Color badgeFg = Ui.Sub;
            Color badgeBg = Color.White;
            if (Item.Fallback)
            {
                badge = "备用包";
                badgeFg = Ui.Amber;
                badgeBg = Color.FromArgb(0xFD, 0xF1, 0xE3);
            }
            else if (Item.Source == "upstream")
            {
                badge = "原主直连";
                badgeFg = Ui.Green;
                badgeBg = Color.FromArgb(0xEC, 0xF8, 0xF2);
            }
            if (badge.Length > 0)
            {
                Size bs = TextRenderer.MeasureText(g, badge, Fonts.Small);
                int bw = bs.Width + Cfg.Px(10);
                Rectangle brect = new Rectangle(metaRect.Right - bw, Cfg.Px(34), bw, Cfg.Px(18));
                Gdi.FillRound(g, brect, Cfg.Px(4), badgeBg);
                TextRenderer.DrawText(g, badge, Fonts.Small, brect, badgeFg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            // right area: status + progress
            int rx = Width - rightArea;
            Rectangle rightRect = new Rectangle(rx, Cfg.Px(10), rightArea - Cfg.Px(16), Cfg.Px(20));
            DlTask t = Task;
            if (t != null && (t.State == DlState.Running || t.State == DlState.Pending))
            {
                string st = t.State == DlState.Pending ? "等待中" : (t.Status + "  " + (t.Total > 0 ? (t.Done * 100 / t.Total) + "%" : ""));
                TextRenderer.DrawText(g, st, Fonts.Small, rightRect, t.State == DlState.Pending ? Ui.Sub : Ui.Blue, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                Rectangle track = new Rectangle(rx, Cfg.Px(38), rightArea - Cfg.Px(16), Cfg.Px(6));
                Gdi.FillRound(g, track, Cfg.Px(3), Color.FromArgb(0xE6, 0xEC, 0xF5));
                double frac = t.Total > 0 ? Math.Min(1.0, (double)t.Done / t.Total) : 0;
                int fw = (int)(track.Width * frac);
                if (fw > 0) Gdi.FillRound(g, new Rectangle(track.X, track.Y, Math.Max(fw, Cfg.Px(6)), track.Height), Cfg.Px(3), Ui.Blue);
            }
            else if (t != null && t.State == DlState.Done)
            {
                TextRenderer.DrawText(g, "已完成 · 校验通过", Fonts.Small, rightRect, Ui.Green, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);
            }
            else if (t != null && t.State == DlState.Skipped)
            {
                TextRenderer.DrawText(g, "已存在 · 跳过", Fonts.Small, rightRect, Ui.Green, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);
            }
            else if (t != null && t.State == DlState.Failed)
            {
                TextRenderer.DrawText(g, "失败：" + t.Error, Fonts.Small, rightRect, Ui.Red, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            else
            {
                TextRenderer.DrawText(g, Selected ? "已选择" : "", Fonts.Small, rightRect, Ui.Blue, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);
            }
        }
    }
}
