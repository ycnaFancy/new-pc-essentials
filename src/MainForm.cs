using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace DshLauncher
{
    internal sealed class MainForm : Form
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        static readonly Color SideBg = Color.FromArgb(0xF9, 0xFA, 0xFC);
        static readonly Color ContentBg = Color.FromArgb(0xF6, 0xF8, 0xFB);

        int page = 0;
        Panel side, content;
        PoseBox mascot;
        Label lblTitle, lblSub;
        NavButton[] navs;
        PoseBox logo;

        // page 0
        Panel pageDownload;
        Panel pcard, aboutCard;
        Panel listPanel;
        TextBox searchBox;
        Label lblSelCount, lblListEmpty, lblDir;
        Button btnDir, btnSelectAll, btnStart, btnReflush;
        CheckBox chkRemember;
        List<AppRow> rows = new List<AppRow>();
        List<AppItem> items = new List<AppItem>();
        bool loadingList;
        string curCat = "";
        Panel chipPanel;
        string curDir;
        bool downloading;
        volatile bool cancelFlag;
        DateTime lastUiTick;
        public static bool TestMode;
        public static string TestDownloadDir = "";

        // page 1
        Panel pagePrompt;
        Panel promptLock, promptUnlock;
        TextBox tbUsername;
        Button btnUnlock, btnOpenRepo, btnCopy, btnReload;
        Label lblUnlockMsg;
        TextBox tbPrompt;
        string unlockedLogin = "";
        string promptText = "";

        // page 2
        Panel pageAbout;
        PoseBox aboutPose;
        Label lblUpdateMsg;
        Button btnCheckUpdate, btnSwitchSkin, btnOpenRepo2, btnOpenDataDir;

        public MainForm()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            Cfg.ExeDir = dir;
            Ini.File = Path.Combine(dir, "essentials.ini");
            Net.Init();

            string skin = Ini.Get("skin", "deepy");
            if (skin != "clawd") skin = "deepy";

            Text = Cfg.AppName + " " + Cfg.Ver;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Cfg.Px(1120), Cfg.Px(720));
            MinimumSize = new Size(Cfg.Px(960), Cfg.Px(620));
            BackColor = Ui.Page;
            Font = Fonts.Body;
            DoubleBuffered = true;
            UiKit.ApplyIcon(this, skin);

            // 左侧边栏
            side = new Panel();
            side.Dock = DockStyle.Left;
            side.Width = Cfg.Px(216);
            side.BackColor = SideBg;
            side.Paint += delegate (object s, PaintEventArgs pe)
            {
                using (Pen p = new Pen(Ui.Hair)) pe.Graphics.DrawLine(p, side.Width - 1, 0, side.Width - 1, side.Height);
            };
            Controls.Add(side);

            logo = new PoseBox(Cfg.Px(44));
            logo.Skin = skin; logo.State = "happy"; logo.Bg = SideBg;
            logo.Location = new Point(Cfg.Px(18), Cfg.Px(22));
            logo.Reload();
            side.Controls.Add(logo);

            Label brand = new Label();
            brand.AutoSize = false;
            brand.Text = Cfg.AppName;
            brand.Font = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Bold);
            brand.ForeColor = Ui.Ink;
            brand.BackColor = SideBg;
            brand.Location = new Point(Cfg.Px(70), Cfg.Px(22));
            brand.Size = new Size(Cfg.Px(140), Cfg.Px(24));
            side.Controls.Add(brand);

            Label ver = new Label();
            ver.AutoSize = false;
            ver.Text = "v" + Cfg.Ver;
            ver.Font = Fonts.Small;
            ver.ForeColor = Ui.Sub;
            ver.BackColor = SideBg;
            ver.Location = new Point(Cfg.Px(71), Cfg.Px(48));
            ver.Size = new Size(Cfg.Px(100), Cfg.Px(18));
            side.Controls.Add(ver);

            string[] navTexts = new string[] { "挑选下载", "装机提示词", "关于与更新" };
            navs = new NavButton[navTexts.Length];
            for (int i = 0; i < navTexts.Length; i++)
            {
                NavButton nb = new NavButton(i, navTexts[i]);
                nb.Location = new Point(Cfg.Px(12), Cfg.Px(96) + i * Cfg.Px(46));
                nb.Size = new Size(Cfg.Px(192), Cfg.Px(38));
                nb.Selected += delegate (object s, EventArgs e) { SwitchPage(((NavButton)s).Index); };
                side.Controls.Add(nb);
                navs[i] = nb;
            }

            mascot = new PoseBox(Cfg.Px(148));
            mascot.Skin = skin; mascot.State = "idle-laptop"; mascot.Bg = SideBg;
            mascot.Reload();
            mascot.Location = new Point(Cfg.Px(30), side.Height - Cfg.Px(210));
            side.Controls.Add(mascot);

            Label foot = new Label();
            foot.AutoSize = false;
            foot.Text = "下载目录自己定 · 只下载安装包";
            foot.Font = Fonts.Small;
            foot.ForeColor = Ui.Sub;
            foot.BackColor = SideBg;
            foot.TextAlign = ContentAlignment.MiddleCenter;
            foot.Location = new Point(0, side.Height - Cfg.Px(38));
            foot.Size = new Size(Cfg.Px(216), Cfg.Px(28));
            side.Controls.Add(foot);

            // 右侧内容区
            content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = ContentBg;
            Controls.Add(content);
            content.BringToFront();

            // 顶栏
            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = Cfg.Px(88);
            top.BackColor = Ui.Page;
            top.Paint += delegate (object s, PaintEventArgs pe)
            {
                using (Pen p = new Pen(Ui.Hair)) pe.Graphics.DrawLine(p, 0, top.Height - 1, top.Width, top.Height - 1);
            };
            content.Controls.Add(top);

            lblTitle = new Label();
            lblTitle.AutoSize = false;
            lblTitle.Font = Fonts.Title;
            lblTitle.ForeColor = Ui.Ink;
            lblTitle.BackColor = Ui.Page;
            lblTitle.Location = new Point(Cfg.Px(28), Cfg.Px(16));
            lblTitle.Size = new Size(Cfg.Px(520), Cfg.Px(32));
            lblTitle.Text = "挑选下载";
            top.Controls.Add(lblTitle);

            lblSub = new Label();
            lblSub.AutoSize = false;
            lblSub.Font = Fonts.Body;
            lblSub.ForeColor = Ui.Sub;
            lblSub.BackColor = Ui.Page;
            lblSub.Location = new Point(Cfg.Px(29), Cfg.Px(52));
            lblSub.Size = new Size(Cfg.Px(720), Cfg.Px(22));
            lblSub.Text = "来自仓库最新 Release 的安装包 · 只负责下载，不自动安装";
            top.Controls.Add(lblSub);

            BuildDownloadPage();
            BuildPromptPage();
            BuildAboutPage();

            // 初次打开：记住目录，但首次为空
            string saved = Ini.Get("dlDir", "");
            if (!string.IsNullOrEmpty(saved)) { curDir = saved; SetDirLabel(); }

            SwitchPage(0);
            Load += delegate
            {
                if (TestMode) return;
                LoadReleases();
                StartUpdateCheck();
            };
        }

        void StyleGhost(Button b)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Ui.BtnBorder;
            b.BackColor = Ui.Page;
            b.ForeColor = Ui.Grey;
            b.Font = Fonts.Body;
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            b.FlatAppearance.MouseOverBackColor = Ui.HoverBg;
            b.FlatAppearance.MouseDownBackColor = Ui.PressBg;
        }

        void StylePrimary(Button b)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = Ui.Blue;
            b.ForeColor = Color.White;
            b.Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(0x1F, 0x63, 0xD6);
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(0x1A, 0x55, 0xBB);
        }

        // ==================== 页面 0：挑选下载 ====================
        void BuildDownloadPage()
        {
            pageDownload = new Panel();
            pageDownload.Dock = DockStyle.Fill;
            pageDownload.BackColor = ContentBg;
            content.Controls.Add(pageDownload);

            // 目录条
            Panel dirCard = new Panel();
            dirCard.BackColor = Ui.Page;
            dirCard.Location = new Point(Cfg.Px(24), Cfg.Px(102));
            dirCard.Size = new Size(Cfg.Px(860), Cfg.Px(56));
            dirCard.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            dirCard.Paint += delegate (object s, PaintEventArgs pe)
            {
                Gdi.StrokeRound(pe.Graphics, new Rectangle(0, 0, dirCard.Width - 1, dirCard.Height - 1), Cfg.Px(10), Ui.Hair, Math.Max(1f, Cfg.Dpi / 96f));
            };
            pageDownload.Controls.Add(dirCard);

            Label dl = new Label();
            dl.Text = "下载目录";
            dl.AutoSize = false;
            dl.Font = Fonts.Card;
            dl.ForeColor = Ui.Ink;
            dl.BackColor = Ui.Page;
            dl.Location = new Point(Cfg.Px(16), Cfg.Px(17));
            dl.Size = new Size(Cfg.Px(70), Cfg.Px(22));
            dirCard.Controls.Add(dl);

            lblDir = new Label();
            lblDir.Text = "未设置 —— 下载前请先选择保存安装包的文件夹";
            lblDir.AutoSize = false;
            lblDir.Font = Fonts.Body;
            lblDir.ForeColor = Ui.Sub;
            lblDir.BackColor = Ui.Page;
            lblDir.AutoEllipsis = true;
            lblDir.Location = new Point(Cfg.Px(92), Cfg.Px(18));
            lblDir.Size = new Size(Cfg.Px(600), Cfg.Px(22));
            lblDir.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            dirCard.Controls.Add(lblDir);

            btnDir = new Button();
            btnDir.Text = "选择目录…";
            StyleGhost(btnDir);
            btnDir.Location = new Point(dirCard.Width - Cfg.Px(112), Cfg.Px(11));
            btnDir.Size = new Size(Cfg.Px(98), Cfg.Px(34));
            btnDir.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnDir.Click += delegate { PickDir(); };
            dirCard.Controls.Add(btnDir);

            // 工具条：搜索 + 全选 + 刷新
            Panel bar = new Panel();
            bar.Location = new Point(Cfg.Px(24), Cfg.Px(170));
            bar.Size = new Size(Cfg.Px(860), Cfg.Px(38));
            bar.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            bar.BackColor = ContentBg;
            pageDownload.Controls.Add(bar);

            searchBox = new TextBox();
            searchBox.BorderStyle = BorderStyle.FixedSingle;
            searchBox.Font = Fonts.Body;
            searchBox.ForeColor = Ui.Ink;
            searchBox.Location = new Point(0, Cfg.Px(6));
            searchBox.Size = new Size(Cfg.Px(260), Cfg.Px(26));
            searchBox.TextChanged += delegate { FillRows(); };
            bar.Controls.Add(searchBox);

            Label hint = new Label();
            hint.Text = "搜索软件名 / 版本 / 分类";
            hint.AutoSize = true;
            hint.Font = Fonts.Small;
            hint.ForeColor = Ui.Sub;
            hint.BackColor = ContentBg;
            hint.Location = new Point(Cfg.Px(270), Cfg.Px(11));
            bar.Controls.Add(hint);

            btnSelectAll = new Button();
            btnSelectAll.Text = "全选";
            StyleGhost(btnSelectAll);
            btnSelectAll.Font = Fonts.Small;
            btnSelectAll.Size = new Size(Cfg.Px(70), Cfg.Px(30));
            btnSelectAll.Click += delegate { ToggleSelectAll(); };
            btnSelectAll.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnSelectAll.Location = new Point(bar.Width - Cfg.Px(244), Cfg.Px(2));
            bar.Controls.Add(btnSelectAll);

            btnReflush = new Button();
            btnReflush.Text = "刷新清单";
            StyleGhost(btnReflush);
            btnReflush.Font = Fonts.Small;
            btnReflush.Size = new Size(Cfg.Px(84), Cfg.Px(30));
            btnReflush.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnReflush.Location = new Point(bar.Width - Cfg.Px(166), Cfg.Px(2));
            btnReflush.Click += delegate { LoadReleases(); };
            bar.Controls.Add(btnReflush);

            lblSelCount = new Label();
            lblSelCount.Text = "已选 0 项";
            lblSelCount.AutoSize = false;
            lblSelCount.Font = Fonts.Small;
            lblSelCount.ForeColor = Ui.Sub;
            lblSelCount.BackColor = ContentBg;
            lblSelCount.TextAlign = ContentAlignment.MiddleRight;
            lblSelCount.Location = new Point(bar.Width - Cfg.Px(470), Cfg.Px(8));
            lblSelCount.Size = new Size(Cfg.Px(200), Cfg.Px(22));
            lblSelCount.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            bar.Controls.Add(lblSelCount);

            // 分类标签行
            chipPanel = new Panel();
            chipPanel.Location = new Point(Cfg.Px(24), Cfg.Px(214));
            chipPanel.Size = new Size(Cfg.Px(860), Cfg.Px(32));
            chipPanel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            chipPanel.BackColor = ContentBg;
            pageDownload.Controls.Add(chipPanel);

            // 列表
            listPanel = new Panel();
            listPanel.Location = new Point(Cfg.Px(24), Cfg.Px(252));
            listPanel.Size = new Size(Cfg.Px(860), Cfg.Px(380));
            listPanel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            listPanel.BackColor = ContentBg;
            listPanel.AutoScroll = true;
            listPanel.Paint += delegate (object s, PaintEventArgs pe) { };
            pageDownload.Controls.Add(listPanel);

            lblListEmpty = new Label();
            lblListEmpty.Text = "正在从仓库拉取最新软件清单…";
            lblListEmpty.AutoSize = false;
            lblListEmpty.TextAlign = ContentAlignment.MiddleCenter;
            lblListEmpty.Font = Fonts.Body;
            lblListEmpty.ForeColor = Ui.Sub;
            lblListEmpty.BackColor = ContentBg;
            lblListEmpty.Location = new Point(Cfg.Px(24), Cfg.Px(320));
            lblListEmpty.Size = new Size(Cfg.Px(860), Cfg.Px(60));
            lblListEmpty.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            pageDownload.Controls.Add(lblListEmpty);

            // 底部操作栏
            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = Cfg.Px(74);
            bottom.BackColor = Ui.Page;
            bottom.Paint += delegate (object s, PaintEventArgs pe) { using (Pen p = new Pen(Ui.Hair)) pe.Graphics.DrawLine(p, 0, 0, bottom.Width, 0); };
            pageDownload.Controls.Add(bottom);

            chkRemember = new CheckBox();
            chkRemember.Text = "记住这个目录（下次自动带入）";
            chkRemember.AutoSize = true;
            chkRemember.Font = Fonts.Small;
            chkRemember.ForeColor = Ui.Sub;
            chkRemember.BackColor = Ui.Page;
            chkRemember.Location = new Point(Cfg.Px(28), Cfg.Px(26));
            bottom.Controls.Add(chkRemember);

            btnStart = new Button();
            btnStart.Text = "开始下载";
            StylePrimary(btnStart);
            btnStart.Size = new Size(Cfg.Px(170), Cfg.Px(44));
            btnStart.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnStart.Location = new Point(bottom.Width - Cfg.Px(194), Cfg.Px(15));
            btnStart.Click += delegate { OnStartClick(); };
            bottom.Controls.Add(btnStart);
        }

        void SetDirLabel()
        {
            if (string.IsNullOrEmpty(curDir)) lblDir.Text = "未设置 —— 下载前请先选择保存安装包的文件夹";
            else { lblDir.Text = curDir; lblDir.ForeColor = Ui.Ink; }
        }

        void PickDir()
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "选择安装包的保存目录";
                dlg.ShowNewFolderButton = true;
                if (!string.IsNullOrEmpty(curDir) && Directory.Exists(curDir)) dlg.SelectedPath = curDir;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    curDir = dlg.SelectedPath;
                    SetDirLabel();
                    if (chkRemember.Checked) Ini.Set("dlDir", curDir);
                }
            }
        }

        void LoadReleases()
        {
            if (loadingList) return;
            loadingList = true;
            lblListEmpty.Visible = true;
            lblListEmpty.Text = "正在从仓库拉取最新软件清单…";
            btnReflush.Enabled = false;
            Thread th = new Thread(delegate ()
            {
                string err = "";
                List<AppItem> got = new List<AppItem>();
                try
                {
                    int status;
                    string txt = Net.ServerGet("/api/releases", 30000, out status);
                    Dictionary<string, object> o = Net.ParseJson(txt);
                    if (o == null || !Net.Bool(o, "ok"))
                    {
                        err = o != null ? Net.Str(o, "message") : ("服务返回异常 HTTP " + status);
                    }
                    else
                    {
                        object[] arr = o.ContainsKey("releases") ? o["releases"] as object[] : null;
                        if (arr != null)
                        {
                            foreach (object r in arr)
                            {
                                Dictionary<string, object> d = r as Dictionary<string, object>;
                                if (d == null) continue;
                                AppItem it = AppItem.FromRelease(d);
                                if (!string.IsNullOrEmpty(it.AssetName)) got.Add(it);
                            }
                        }
                        if (got.Count == 0) err = "仓库暂时没有可用附件";
                    }
                }
                catch (Exception ex) { err = "网络异常：" + ex.Message; }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        loadingList = false;
                        btnReflush.Enabled = true;
                        if (err.Length > 0) { lblListEmpty.Text = "加载失败：" + err + "\n点「刷新清单」重试"; return; }
                        items = got;
                        lblListEmpty.Text = "";
                        lblListEmpty.Visible = false;
                        RebuildChips();
                        FillRows();
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        void FillRows()
        {
            foreach (AppRow r in rows) { r.Toggled -= RowToggled; listPanel.Controls.Remove(r); r.Dispose(); }
            rows.Clear();
            string q = (searchBox.Text ?? "").Trim().ToLowerInvariant();
            int top = 0;
            int rowH = Cfg.Px(62);
            foreach (AppItem it in items)
            {
                if (curCat.Length > 0 && it.Category != curCat) continue;
                if (q.Length > 0 && !((it.Name ?? "").ToLowerInvariant().Contains(q)
                    || (it.Version ?? "").ToLowerInvariant().Contains(q)
                    || (it.Tag ?? "").ToLowerInvariant().Contains(q)
                    || (it.Category ?? "").ToLowerInvariant().Contains(q)
                    || (it.Desc ?? "").ToLowerInvariant().Contains(q)
                    || (it.AssetName ?? "").ToLowerInvariant().Contains(q))) continue;
                AppRow row = new AppRow(it);
                row.Location = new Point(0, top);
                row.Size = new Size(listPanel.ClientSize.Width - Cfg.Px(20), rowH - Cfg.Px(4));
                row.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                row.Selected = selected.Contains(it.Tag);
                row.Toggled += RowToggled;
                listPanel.Controls.Add(row);
                rows.Add(row);
                top += rowH;
            }
            if (items.Count > 0 && rows.Count == 0)
            {
                lblListEmpty.Text = "没有匹配的软件，换个分类或清空搜索词试试";
                lblListEmpty.Visible = true;
            }
            if (rows.Count > 0) lblListEmpty.Visible = false;
            UpdateSelCount();
        }

        // 依据当前清单重建分类标签行（全部 + 有内容的分类）
        void RebuildChips()
        {
            if (chipPanel == null) return;
            chipPanel.SuspendLayout();
            List<Control> old = new List<Control>();
            foreach (Control c in chipPanel.Controls) old.Add(c);
            chipPanel.Controls.Clear();
            foreach (Control c in old) c.Dispose();

            List<string> cats = new List<string>();
            foreach (string c in AppItem.CategoryOrder)
                foreach (AppItem it in items) if (it.Category == c) { cats.Add(c); break; }
            if (curCat.Length > 0 && !cats.Contains(curCat)) curCat = "";

            int x = 0;
            int h = Cfg.Px(28);
            int gap = Cfg.Px(8);
            AddChip("全部", "", x, h); x += ChipW("全部") + gap;
            foreach (string c in cats) { AddChip(c, c, x, h); x += ChipW(c) + gap; }
            chipPanel.ResumeLayout();
        }

        int ChipW(string text)
        {
            using (Graphics g = CreateGraphics())
            {
                SizeF sz = g.MeasureString(text, Fonts.Small);
                return (int)Math.Ceiling(sz.Width) + Cfg.Px(26);
            }
        }

        void AddChip(string text, string key, int x, int h)
        {
            ChipButton c = new ChipButton(text, key);
            c.Font = Fonts.Small;
            c.Active = curCat == key;
            c.Location = new Point(x, Cfg.Px(2));
            c.Size = new Size(ChipW(text), h);
            c.Picked += delegate (object s, EventArgs e)
            {
                curCat = ((ChipButton)s).Key;
                foreach (Control cc in chipPanel.Controls)
                {
                    ChipButton cb = cc as ChipButton;
                    if (cb != null) cb.SetActive(cb.Key == curCat);
                }
                FillRows();
            };
            chipPanel.Controls.Add(c);
        }

        HashSet<string> selected = new HashSet<string>();

        void RowToggled(object sender, EventArgs e)
        {
            if (downloading) return;
            AppRow row = (AppRow)sender;
            if (selected.Contains(row.Item.Tag)) selected.Remove(row.Item.Tag);
            else selected.Add(row.Item.Tag);
            row.SetSelected(selected.Contains(row.Item.Tag));
            UpdateSelCount();
        }

        void ToggleSelectAll()
        {
            if (downloading) return;
            bool all = true;
            foreach (AppRow r in rows) if (!selected.Contains(r.Item.Tag)) { all = false; break; }
            foreach (AppRow r in rows)
            {
                if (all) selected.Remove(r.Item.Tag); else selected.Add(r.Item.Tag);
                r.SetSelected(selected.Contains(r.Item.Tag));
            }
            UpdateSelCount();
        }

        void UpdateSelCount()
        {
            // 已选数按全量清单统计（切换分类/搜索后勾选不会丢）；当前显示数单独给出
            int n = 0;
            foreach (AppItem it in items) if (selected.Contains(it.Tag)) n++;
            if (rows.Count != items.Count)
                lblSelCount.Text = "已选 " + n + " 项 / 当前 " + rows.Count + " 项（共 " + items.Count + " 项）";
            else
                lblSelCount.Text = "已选 " + n + " 项 / 共 " + items.Count + " 项";
        }

        void OnStartClick()
        {
            if (downloading) { cancelFlag = true; btnStart.Enabled = false; btnStart.Text = "正在取消…"; return; }
            List<AppItem> chosen = new List<AppItem>();
            foreach (AppItem it in items) if (selected.Contains(it.Tag)) chosen.Add(it);
            if (chosen.Count == 0) { MessageBox.Show(this, "请先勾选至少一款软件。", Cfg.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            if (string.IsNullOrEmpty(curDir)) { MessageBox.Show(this, "请先点击上方「选择目录…」指定安装包的保存位置。", Cfg.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            try { if (!Directory.Exists(curDir)) Directory.CreateDirectory(curDir); }
            catch (Exception ex) { MessageBox.Show(this, "无法创建目录：" + ex.Message, Cfg.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            try
            {
                string probe = Path.Combine(curDir, ".essentials-wtest");
                File.WriteAllText(probe, "1"); File.Delete(probe);
            }
            catch { MessageBox.Show(this, "该目录不可写，请换一个目录。", Cfg.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (chkRemember.Checked) Ini.Set("dlDir", curDir);

            List<DlTask> tasks = new List<DlTask>();
            foreach (AppItem it in chosen) tasks.Add(new DlTask { Item = it });
            Dictionary<string, AppRow> map = new Dictionary<string, AppRow>();
            foreach (AppRow r in rows) if (selected.Contains(r.Item.Tag)) map[r.Item.Tag] = r;

            downloading = true;
            cancelFlag = false;
            btnStart.Text = "取消下载";
            btnStart.BackColor = Ui.Red;
            btnSelectAll.Enabled = false; btnDir.Enabled = false; btnReflush.Enabled = false;
            foreach (AppRow r in rows) r.Locked = true;
            string dir = curDir;

            Action<DlTask> upd = delegate (DlTask t)
            {
                try
                {
                    DateTime now = DateTime.UtcNow;
                    bool final = t.State == DlState.Done || t.State == DlState.Failed || t.State == DlState.Skipped;
                    if (!final && (now - lastUiTick).TotalMilliseconds < 120) return;
                    if (!final && t.Done == 0 && t.Status.StartsWith("等待")) return;
                    BeginInvoke((MethodInvoker)delegate
                    {
                        lastUiTick = DateTime.UtcNow;
                        AppRow r;
                        if (map.TryGetValue(t.Item.Tag, out r)) { r.Task = t; r.Invalidate(); }
                    });
                }
                catch { }
            };

            Thread th = new Thread(delegate ()
            {
                try { DownloadManager.Run(tasks, dir, upd, delegate { return cancelFlag; }); }
                catch (Exception ex) { MessageBox.Show("下载过程出现异常：" + ex.Message); }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        downloading = false;
                        btnStart.Enabled = true;
                        btnStart.Text = "开始下载";
                        btnStart.BackColor = Ui.Blue;
                        btnSelectAll.Enabled = true; btnDir.Enabled = true; btnReflush.Enabled = true;
                        foreach (AppRow r in rows) { r.Locked = false; r.Invalidate(); }
                        int ok = 0, fail = 0, skip = 0;
                        foreach (DlTask t in tasks)
                        {
                            if (t.State == DlState.Done) ok++;
                            else if (t.State == DlState.Failed) fail++;
                            else if (t.State == DlState.Skipped) skip++;
                        }
                        if (cancelFlag) lblSub.Text = "已取消：完成 " + ok + " 项，失败 " + fail + " 项，跳过 " + skip + " 项 · 已完成文件在 " + dir;
                        else lblSub.Text = "下载结束：成功 " + ok + " 项，失败 " + fail + " 项，跳过（已存在）" + skip + " 项 · 文件在 " + dir;
                        cancelFlag = false;
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        // ==================== 页面 1：装机提示词 ====================
        void BuildPromptPage()
        {
            pagePrompt = new Panel();
            pagePrompt.Dock = DockStyle.Fill;
            pagePrompt.BackColor = ContentBg;
            content.Controls.Add(pagePrompt);

            promptLock = new Panel();
            promptLock.BackColor = Ui.Page;
            promptLock.Size = new Size(Cfg.Px(560), Cfg.Px(360));
            promptLock.Anchor = AnchorStyles.None;
            promptLock.Paint += delegate (object s, PaintEventArgs pe)
            {
                Gdi.StrokeRound(pe.Graphics, new Rectangle(0, 0, promptLock.Width - 1, promptLock.Height - 1), Cfg.Px(10), Ui.Hair, Math.Max(1f, Cfg.Dpi / 96f));
            };
            pagePrompt.Controls.Add(promptLock);

            PoseBox pose = new PoseBox(Cfg.Px(76));
            pose.Skin = "deepy"; pose.State = "thinking"; pose.Location = new Point((promptLock.Width - Cfg.Px(76)) / 2, Cfg.Px(24)); pose.Reload();
            pose.Bg = Ui.Page;
            promptLock.Controls.Add(pose);

            Label t1 = new Label();
            t1.AutoSize = false; t1.Text = "给 AI 的一键装机提示词 · 已上锁";
            t1.Font = Fonts.Head; t1.ForeColor = Ui.Ink; t1.BackColor = Ui.Page; t1.TextAlign = ContentAlignment.MiddleCenter;
            t1.Location = new Point(0, Cfg.Px(108)); t1.Size = new Size(promptLock.Width, Cfg.Px(26));
            promptLock.Controls.Add(t1);

            Label t2 = new Label();
            t2.AutoSize = false;
            t2.Text = "整段提示词可以交给任意能执行终端命令的 AI 助手，让它照着仓库清单帮你逐款下载、校验并安装。\n给仓库点亮一颗 Star 即可解锁，解锁后会在本机记住你的用户名。";
            t2.Font = Fonts.Body; t2.ForeColor = Ui.Sub; t2.BackColor = Ui.Page; t2.TextAlign = ContentAlignment.MiddleCenter;
            t2.Location = new Point(Cfg.Px(40), Cfg.Px(142)); t2.Size = new Size(promptLock.Width - Cfg.Px(80), Cfg.Px(48));
            promptLock.Controls.Add(t2);

            tbUsername = new TextBox();
            tbUsername.BorderStyle = BorderStyle.FixedSingle;
            tbUsername.Font = new Font("Microsoft YaHei UI", 10.5f);
            tbUsername.Location = new Point(Cfg.Px(90), Cfg.Px(206));
            tbUsername.Size = new Size(Cfg.Px(240), Cfg.Px(28));
            promptLock.Controls.Add(tbUsername);

            btnUnlock = new Button();
            btnUnlock.Text = "校验 Star 并解锁";
            StylePrimary(btnUnlock);
            btnUnlock.Font = Fonts.Body;
            btnUnlock.Location = new Point(Cfg.Px(340), Cfg.Px(204));
            btnUnlock.Size = new Size(Cfg.Px(130), Cfg.Px(32));
            btnUnlock.Click += delegate { DoUnlock(); };
            promptLock.Controls.Add(btnUnlock);

            btnOpenRepo = new Button();
            btnOpenRepo.Text = "去仓库点 Star ↗";
            StyleGhost(btnOpenRepo);
            btnOpenRepo.Font = Fonts.Small;
            btnOpenRepo.Location = new Point(Cfg.Px(90), Cfg.Px(250));
            btnOpenRepo.Size = new Size(Cfg.Px(136), Cfg.Px(30));
            btnOpenRepo.Click += delegate { OpenUrl("https://github.com/" + Cfg.Repo); };
            promptLock.Controls.Add(btnOpenRepo);

            Label t3 = new Label();
            t3.AutoSize = false; t3.Text = "仓库：" + Cfg.Repo; t3.Font = Fonts.Small; t3.ForeColor = Ui.Sub; t3.BackColor = Ui.Page;
            t3.Location = new Point(Cfg.Px(238), Cfg.Px(256)); t3.Size = new Size(Cfg.Px(250), Cfg.Px(20));
            promptLock.Controls.Add(t3);

            lblUnlockMsg = new Label();
            lblUnlockMsg.AutoSize = false; lblUnlockMsg.Text = ""; lblUnlockMsg.Font = Fonts.Small; lblUnlockMsg.ForeColor = Ui.Red; lblUnlockMsg.BackColor = Ui.Page; lblUnlockMsg.TextAlign = ContentAlignment.MiddleCenter;
            lblUnlockMsg.Location = new Point(Cfg.Px(40), Cfg.Px(296)); lblUnlockMsg.Size = new Size(promptLock.Width - Cfg.Px(80), Cfg.Px(36));
            promptLock.Controls.Add(lblUnlockMsg);

            // 解锁后的全局提示词面板
            promptUnlock = new Panel();
            promptUnlock.Dock = DockStyle.Fill;
            promptUnlock.BackColor = ContentBg;
            promptUnlock.Visible = false;
            pagePrompt.Controls.Add(promptUnlock);

            Panel pcard = new Panel();
            pcard.BackColor = Ui.Page;
            pcard.Location = new Point(Cfg.Px(24), Cfg.Px(102));
            pcard.Size = new Size(Cfg.Px(860), Cfg.Px(560));
            pcard.Paint += delegate (object s, PaintEventArgs pe)
            {
                Gdi.StrokeRound(pe.Graphics, new Rectangle(0, 0, pcard.Width - 1, pcard.Height - 1), Cfg.Px(10), Ui.Hair, Math.Max(1f, Cfg.Dpi / 96f));
            };
            promptUnlock.Controls.Add(pcard);

            Label ph = new Label();
            ph.AutoSize = true; ph.Text = "已解锁 ✓ 整段复制后丢给你的 AI 助手即可"; ph.Font = Fonts.Card; ph.ForeColor = Ui.Green; ph.BackColor = Ui.Page;
            ph.Location = new Point(Cfg.Px(18), Cfg.Px(14));
            pcard.Controls.Add(ph);

            btnCopy = new Button();
            btnCopy.Text = "复制全文";
            StylePrimary(btnCopy);
            btnCopy.Font = Fonts.Body;
            btnCopy.Size = new Size(Cfg.Px(112), Cfg.Px(32));
            btnCopy.Location = new Point(pcard.Width - Cfg.Px(126), Cfg.Px(10));
            btnCopy.Click += delegate
            {
                if (!string.IsNullOrEmpty(promptText)) { try { Clipboard.SetText(promptText); btnCopy.Text = "已复制 ✓"; } catch { MessageBox.Show(this, "剪贴板被占用，请稍后再试", Cfg.AppName); } }
            };
            pcard.Controls.Add(btnCopy);

            btnReload = new Button();
            btnReload.Text = "重新向服务器拉取";
            StyleGhost(btnReload);
            btnReload.Font = Fonts.Small;
            btnReload.Size = new Size(Cfg.Px(136), Cfg.Px(32));
            btnReload.Location = new Point(pcard.Width - Cfg.Px(272), Cfg.Px(10));
            btnReload.Click += delegate { FetchPrompt(true); };
            pcard.Controls.Add(btnReload);

            tbPrompt = new TextBox();
            tbPrompt.Multiline = true;
            tbPrompt.ReadOnly = true;
            tbPrompt.WordWrap = true;
            tbPrompt.ScrollBars = ScrollBars.Vertical;
            tbPrompt.Font = new Font("Microsoft YaHei UI", 9.5f);
            tbPrompt.BackColor = Ui.LogBg;
            tbPrompt.ForeColor = Ui.Ink;
            tbPrompt.Location = new Point(Cfg.Px(18), Cfg.Px(56));
            tbPrompt.Size = new Size(Cfg.Px(824), Cfg.Px(486));
            pcard.Controls.Add(tbPrompt);
            this.pcard = pcard;
        }

        void DoUnlock()
        {
            string name = (tbUsername.Text ?? "").Trim().TrimStart('@');
            if (name.Length == 0) { lblUnlockMsg.ForeColor = Ui.Red; lblUnlockMsg.Text = "请填写你的 GitHub 用户名"; return; }
            btnUnlock.Enabled = false; btnUnlock.Text = "校验中…"; lblUnlockMsg.ForeColor = Ui.Sub; lblUnlockMsg.Text = "正在向服务器确认 Star 状态…";
            Thread th = new Thread(delegate ()
            {
                string err = "";
                string login = "";
                try
                {
                    string body = "{\"username\":" + Net.Quote(name) + ",\"clientId\":" + Net.Quote(Cfg.ClientId) + "}";
                    int status;
                    string resp = Net.ServerPost("/api/star/check", body, 30000, out status);
                    Dictionary<string, object> o = Net.ParseJson(resp);
                    if (o == null) err = "服务返回异常 HTTP " + status;
                    else if (!Net.Bool(o, "ok")) err = Net.Str(o, "message");
                    else login = Net.Str(o, "login");
                }
                catch (Exception ex) { err = "网络异常：" + ex.Message; }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        btnUnlock.Enabled = true; btnUnlock.Text = "校验 Star 并解锁";
                        if (err.Length > 0) { lblUnlockMsg.ForeColor = Ui.Red; lblUnlockMsg.Text = err; return; }
                        unlockedLogin = login;
                        Ini.Set("unlockedLogin", login);
                        ShowUnlocked();
                        FetchPrompt(false);
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        void ShowUnlocked()
        {
            promptLock.Visible = false;
            promptUnlock.Visible = true;
            promptUnlock.BringToFront();
        }

        void FetchPrompt(bool notify)
        {
            string login = unlockedLogin;
            if (string.IsNullOrEmpty(login)) return;
            btnCopy.Enabled = false;
            Thread th = new Thread(delegate ()
            {
                string err = "";
                string text = "";
                try
                {
                    int status;
                    string resp = Net.ServerPost("/api/prompt", "{\"username\":" + Net.Quote(login) + "}", 30000, out status);
                    Dictionary<string, object> o = Net.ParseJson(resp);
                    if (o == null) err = "服务返回异常 HTTP " + status;
                    else if (!Net.Bool(o, "ok")) err = Net.Str(o, "message");
                    else text = Net.Str(o, "prompt");
                }
                catch (Exception ex) { err = "网络异常：" + ex.Message; }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        btnCopy.Enabled = true;
                        if (err.Length > 0) { if (notify) MessageBox.Show(this, err, Cfg.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning); tbPrompt.Text = "（拉取失败：" + err + "）\r\n点「重新向服务器拉取」重试。"; return; }
                        promptText = text;
                        tbPrompt.Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n");
                        btnCopy.Text = "复制全文";
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        // ==================== 页面 2：关于与更新 ====================
        void BuildAboutPage()
        {
            pageAbout = new Panel();
            pageAbout.Dock = DockStyle.Fill;
            pageAbout.BackColor = ContentBg;
            content.Controls.Add(pageAbout);

            Panel card = new Panel();
            card.BackColor = Ui.Page;
            card.Location = new Point(Cfg.Px(24), Cfg.Px(102));
            card.Size = new Size(Cfg.Px(860), Cfg.Px(520));
            card.Paint += delegate (object s, PaintEventArgs pe)
            {
                Gdi.StrokeRound(pe.Graphics, new Rectangle(0, 0, card.Width - 1, card.Height - 1), Cfg.Px(10), Ui.Hair, Math.Max(1f, Cfg.Dpi / 96f));
            };
            pageAbout.Controls.Add(card);
            aboutCard = card;

            aboutPose = new PoseBox(Cfg.Px(90));
            aboutPose.Bg = Ui.Page;
            aboutPose.Location = new Point(Cfg.Px(24), Cfg.Px(22));
            aboutPose.Reload();
            card.Controls.Add(aboutPose);

            Label nm = new Label();
            nm.AutoSize = false; nm.Text = Cfg.AppName + "  v" + Cfg.Ver; nm.Font = Fonts.Head; nm.ForeColor = Ui.Ink; nm.BackColor = Ui.Page;
            nm.Location = new Point(Cfg.Px(132), Cfg.Px(26)); nm.Size = new Size(Cfg.Px(400), Cfg.Px(28));
            card.Controls.Add(nm);

            Label desc = new Label();
            desc.AutoSize = false;
            desc.Text = "Windows 新机开荒软件推荐合集 · 挑选 → 下载 → 校验。\r\n只下载安装包，不替用户运行安装器；安装建议见提示词页。";
            desc.Font = Fonts.Body; desc.ForeColor = Ui.Sub; desc.BackColor = Ui.Page;
            desc.Location = new Point(Cfg.Px(133), Cfg.Px(58)); desc.Size = new Size(Cfg.Px(660), Cfg.Px(48));
            card.Controls.Add(desc);

            Panel line = new Panel(); line.BackColor = Ui.Hair; line.Location = new Point(Cfg.Px(24), Cfg.Px(126)); line.Size = new Size(card.Width - Cfg.Px(48), 1); line.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            card.Controls.Add(line);

            Label vTitle = new Label(); vTitle.AutoSize = true; vTitle.Text = "版本更新"; vTitle.Font = Fonts.Card; vTitle.ForeColor = Ui.Ink; vTitle.BackColor = Ui.Page;
            vTitle.Location = new Point(Cfg.Px(24), Cfg.Px(146)); card.Controls.Add(vTitle);

            lblUpdateMsg = new Label();
            lblUpdateMsg.AutoSize = false; lblUpdateMsg.Text = "点击右侧按钮检查新版本（读取仓库 essentials-app Release）。"; lblUpdateMsg.Font = Fonts.Body; lblUpdateMsg.ForeColor = Ui.Sub; lblUpdateMsg.BackColor = Ui.Page;
            lblUpdateMsg.Location = new Point(Cfg.Px(24), Cfg.Px(176)); lblUpdateMsg.Size = new Size(Cfg.Px(520), Cfg.Px(44));
            card.Controls.Add(lblUpdateMsg);

            btnCheckUpdate = new Button();
            btnCheckUpdate.Text = "检查更新";
            StyleGhost(btnCheckUpdate);
            btnCheckUpdate.Size = new Size(Cfg.Px(110), Cfg.Px(34));
            btnCheckUpdate.Location = new Point(Cfg.Px(24), Cfg.Px(232));
            btnCheckUpdate.Click += delegate { ManualCheckUpdate(); };
            card.Controls.Add(btnCheckUpdate);

            Panel line2 = new Panel(); line2.BackColor = Ui.Hair; line2.Location = new Point(Cfg.Px(24), Cfg.Px(290)); line2.Size = new Size(card.Width - Cfg.Px(48), 1); line2.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            card.Controls.Add(line2);

            Label sTitle = new Label(); sTitle.AutoSize = true; sTitle.Text = "吉祥物皮肤"; sTitle.Font = Fonts.Card; sTitle.ForeColor = Ui.Ink; sTitle.BackColor = Ui.Page;
            sTitle.Location = new Point(Cfg.Px(24), Cfg.Px(310)); card.Controls.Add(sTitle);

            btnSwitchSkin = new Button();
            btnSwitchSkin.Text = "当前：Deepy（点击切换）";
            StyleGhost(btnSwitchSkin);
            btnSwitchSkin.Size = new Size(Cfg.Px(230), Cfg.Px(34));
            btnSwitchSkin.Location = new Point(Cfg.Px(24), Cfg.Px(344));
            btnSwitchSkin.Click += delegate
            {
                string cur = Ini.Get("skin", "deepy");
                string next = cur == "clawd" ? "deepy" : "clawd";
                Ini.Set("skin", next);
                btnSwitchSkin.Text = "当前：" + (next == "clawd" ? "Clawd" : "Deepy") + "（点击切换）";
                aboutPose.Skin = next; aboutPose.State = "happy"; aboutPose.Reload();
                logo.Skin = next; logo.State = "happy"; logo.Reload();
            };
            card.Controls.Add(btnSwitchSkin);

            Label dTitle = new Label(); dTitle.AutoSize = true; dTitle.Text = "仓库与数据"; dTitle.Font = Fonts.Card; dTitle.ForeColor = Ui.Ink; dTitle.BackColor = Ui.Page;
            dTitle.Location = new Point(Cfg.Px(24), Cfg.Px(410)); card.Controls.Add(dTitle);

            btnOpenRepo2 = new Button();
            btnOpenRepo2.Text = "打开 GitHub 仓库 ↗";
            StyleGhost(btnOpenRepo2);
            btnOpenRepo2.Size = new Size(Cfg.Px(170), Cfg.Px(34));
            btnOpenRepo2.Location = new Point(Cfg.Px(24), Cfg.Px(444));
            btnOpenRepo2.Click += delegate { OpenUrl("https://github.com/" + Cfg.Repo); };
            card.Controls.Add(btnOpenRepo2);

            btnOpenDataDir = new Button();
            btnOpenDataDir.Text = "打开程序所在目录";
            StyleGhost(btnOpenDataDir);
            btnOpenDataDir.Size = new Size(Cfg.Px(160), Cfg.Px(34));
            btnOpenDataDir.Location = new Point(Cfg.Px(204), Cfg.Px(444));
            btnOpenDataDir.Click += delegate { try { Process.Start("explorer.exe", "\"" + Cfg.ExeDir + "\""); } catch { } };
            card.Controls.Add(btnOpenDataDir);
        }

        void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }

        void ManualCheckUpdate()
        {
            btnCheckUpdate.Enabled = false;
            lblUpdateMsg.ForeColor = Ui.Sub;
            lblUpdateMsg.Text = "正在检查更新…";
            Thread th = new Thread(delegate ()
            {
                string err = "";
                string[] found = null;
                try { found = Updater.Check(out err); }
                catch (Exception ex) { err = ex.Message; }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        btnCheckUpdate.Enabled = true;
                        if (err.Length > 0) { lblUpdateMsg.ForeColor = Ui.Sub; lblUpdateMsg.Text = err == "no_release" ? "仓库尚未发布客户端 Release（" + Cfg.UpdateTag + "）。" : "检查失败：" + err; return; }
                        if (found == null) { lblUpdateMsg.ForeColor = Ui.Green; lblUpdateMsg.Text = "已是最新版本（v" + Cfg.Ver + "）。"; return; }
                        lblUpdateMsg.ForeColor = Ui.Ink;
                        lblUpdateMsg.Text = "发现新版本 v" + found[0] + "，正在准备下载并更新…";
                        DoUpdate(found[0], found[1]);
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        void DoUpdate(string ver, string url)
        {
            Thread th = new Thread(delegate ()
            {
                string err = "";
                try
                {
                    string path = Updater.Download(url, delegate (long d, long total)
                    {
                        try
                        {
                            int pct = total > 0 ? (int)(d * 100 / total) : 0;
                            BeginInvoke((MethodInvoker)delegate { lblUpdateMsg.Text = "正在下载新版本 v" + ver + "：" + pct + "%"; });
                        }
                        catch { }
                    });
                    Updater.InstallAndRestart(path);
                }
                catch (Exception ex) { err = ex.Message; }
                if (err.Length > 0)
                {
                    try { BeginInvoke((MethodInvoker)delegate { lblUpdateMsg.ForeColor = Ui.Red; lblUpdateMsg.Text = "更新失败：" + err + "，可手动去仓库 Release 下载新版。"; btnCheckUpdate.Enabled = true; }); } catch { }
                }
            });
            th.IsBackground = true;
            th.Start();
        }

        void StartUpdateCheck()
        {
            Thread th = new Thread(delegate ()
            {
                try
                {
                    string err;
                    string[] found = Updater.Check(out err);
                    if (found == null) return;
                    BeginInvoke((MethodInvoker)delegate
                    {
                        lblUpdateMsg.ForeColor = Ui.Ink;
                        lblUpdateMsg.Text = "发现新版本 v" + found[0] + "，正在准备下载并更新…";
                        DoUpdate(found[0], found[1]);
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        // ==================== 页面切换 ====================
        void SwitchPage(int idx)
        {
            page = idx;
            for (int i = 0; i < navs.Length; i++) navs[i].SetActive(i == idx);
            pageDownload.Visible = idx == 0;
            pagePrompt.Visible = idx == 1;
            pageAbout.Visible = idx == 2;
            if (idx == 0)
            {
                lblTitle.Text = "挑选下载";
                lblSub.Text = "来自仓库最新 Release 的安装包 · 只负责下载，不自动安装";
            }
            else if (idx == 1)
            {
                lblTitle.Text = "装机提示词";
                lblSub.Text = "把整段提示词交给你的 AI 助手，让它照着清单帮你下载、校验并安装";
            }
            else
            {
                lblTitle.Text = "关于与更新";
                lblSub.Text = "版本信息、自更新与界面皮肤";
            }
            if (idx == 1)
            {
                string savedLogin = Ini.Get("unlockedLogin", "");
                if (!string.IsNullOrEmpty(savedLogin))
                {
                    // 再次进页：先用本机记住的用户名展示受限内容，需要服务器重新确认
                    unlockedLogin = savedLogin;
                    ShowUnlocked();
                    FetchPrompt(false);
                }
            }
            LayoutPage();
        }

        void LayoutPage()
        {
            int top = Cfg.Px(88);
            int w = content.ClientSize.Width, h = content.ClientSize.Height - top;
            if (page == 1)
            {
                // 只用锚点居中：首次可见时重算居中位置
                promptLock.Location = new Point(Math.Max(0, (content.ClientSize.Width - promptLock.Width) / 2), top + Math.Max(0, (h - promptLock.Height) / 2));
                ResizeCard(pcard, content.ClientSize.Width - Cfg.Px(48), content.ClientSize.Height - top - Cfg.Px(24), 24, top + Cfg.Px(10));
                if (tbPrompt != null)
                {
                    tbPrompt.Location = new Point(Cfg.Px(18), Cfg.Px(56));
                    tbPrompt.Size = new Size(pcard.Width - Cfg.Px(36), pcard.Height - Cfg.Px(74));
                }
                if (btnCopy != null) btnCopy.Location = new Point(pcard.Width - Cfg.Px(126), Cfg.Px(10));
                if (btnReload != null) btnReload.Location = new Point(pcard.Width - Cfg.Px(272), Cfg.Px(10));
            }
            else if (page == 2)
            {
                ResizeCard(aboutCard, content.ClientSize.Width - Cfg.Px(48), content.ClientSize.Height - top - Cfg.Px(24), 24, top + Cfg.Px(10));
            }
        }

        void ResizeCard(Panel card, int w, int h, int x, int y)
        {
            if (card == null) return;
            if (w < Cfg.Px(400)) w = Cfg.Px(400);
            if (h < Cfg.Px(300)) h = Cfg.Px(300);
            card.Location = new Point(Cfg.Px(x), Cfg.Px(y));
            card.Size = new Size(w, h);
            card.Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (side != null && mascot != null) mascot.Location = new Point(Cfg.Px(30), side.Height - Cfg.Px(210));
            if (promptLock != null) promptLock.Location = new Point(Math.Max(0, (content.ClientSize.Width - promptLock.Width) / 2), Cfg.Px(88) + Math.Max(0, (content.ClientSize.Height - Cfg.Px(88) - promptLock.Height) / 2));
            if (listPanel != null)
            {
                foreach (AppRow r in rows) r.Width = Math.Max(Cfg.Px(200), listPanel.ClientSize.Width - Cfg.Px(20));
            }
            if (content != null) LayoutPage();
        }
    }
}
