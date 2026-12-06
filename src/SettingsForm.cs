// ShotCopy - スクリーンショットにその場で書き込み、コピーして貼り付けるツール
// Copyright (c) 2026 karukaze
// SPDX-License-Identifier: MIT
// Released under the MIT License. See the LICENSE file for details.
//
// 設定画面
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ShotCopy
{
    // クリックしてキーを押すと、その組み合わせを登録する入力欄
    class HotkeyBox : TextBox
    {
        public HotkeySpec Value = HotkeySpec.None;
        public HotkeyBox()
        {
            ReadOnly = true;
            BackColor = Color.White;
            Cursor = Cursors.Hand;
            ShortcutsEnabled = false;
            TextAlign = HorizontalAlignment.Center;
            Width = Ui.S(210);
            ShowValue();
        }
        public void SetValue(HotkeySpec v) { Value = v; ShowValue(); }
        void ShowValue() { Text = Value.ToString(); }
        protected override void OnEnter(EventArgs e) { base.OnEnter(e); BackColor = Color.FromArgb(255, 252, 225); Text = "キーを押してください"; }
        protected override void OnLeave(EventArgs e) { base.OnLeave(e); BackColor = Color.White; errorTip.Hide(this); ShowValue(); }

        static uint ModsOf(Keys mods)
        {
            uint m = 0;
            if ((mods & Keys.Control) != 0) m |= 2;
            if ((mods & Keys.Alt) != 0) m |= 1;
            if ((mods & Keys.Shift) != 0) m |= 4;
            return m;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode, mods = keyData & Keys.Modifiers;
            if ((key == Keys.Tab || key == Keys.Escape || key == Keys.Enter) && mods == Keys.None) return base.ProcessCmdKey(ref msg, keyData);
            if ((key == Keys.Back || key == Keys.Delete) && mods == Keys.None) { SetValue(HotkeySpec.None); return true; }
            if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu || key == Keys.LWin || key == Keys.RWin)
            {
                Text = new HotkeySpec(ModsOf(mods), Keys.None).IsNone && mods != Keys.None
                    ? string.Join("+", PartsOf(mods)) + "+..." : "キーを押してください";
                return true;
            }
            TrySet(new HotkeySpec(ModsOf(mods), key));
            return true;
        }

        // 登録してよい組み合わせか（だめなら理由を返す）
        public static string Check(HotkeySpec h)
        {
            if (h.IsNone) return null;
            int mods = ((h.Mods & 1) != 0 ? 1 : 0) + ((h.Mods & 2) != 0 ? 1 : 0) + ((h.Mods & 4) != 0 ? 1 : 0);
            bool fkey = h.Key >= Keys.F1 && h.Key <= Keys.F24;
            bool prt = h.Key == Keys.PrintScreen;
            if (Blocked(h)) return h + " は Windows やよく使うアプリの操作と重なるため使えません。別の組み合わせにしてください。";
            if (prt) return mods == 0 ? "PrintScreen は単独では使えません（Windows が先に受け取るため）。一覧の「Ctrl+PrintScreen」か「Shift+PrintScreen」を選んでください。" : null;
            if (fkey && mods == 0) return "F キーは Ctrl・Alt・Shift のどれかと組み合わせてください。";
            if (!fkey && mods < 2) return "Ctrl・Alt・Shift のうち2つ以上と組み合わせてください。";
            return null;
        }

        // Windows やよく使うアプリのショートカット（どこでも効かなくなると困るもの）
        static bool Blocked(HotkeySpec h)
        {
            uint C = 2, A = 1, S = 4;
            var list = new[] {
                new HotkeySpec(C | A, Keys.Delete), new HotkeySpec(C | S, Keys.Escape), new HotkeySpec(A, Keys.F4), new HotkeySpec(C, Keys.F4),
                new HotkeySpec(S, Keys.F10), new HotkeySpec(A, Keys.PrintScreen), new HotkeySpec(C | A, Keys.Tab), new HotkeySpec(C | S, Keys.Tab),
                new HotkeySpec(C | S, Keys.Z), new HotkeySpec(C | S, Keys.V), new HotkeySpec(C | S, Keys.C), new HotkeySpec(C | S, Keys.T),
                new HotkeySpec(C | S, Keys.N), new HotkeySpec(C | S, Keys.S), new HotkeySpec(C | S, Keys.I), new HotkeySpec(C | S, Keys.Delete),
                new HotkeySpec(C | S, Keys.Left), new HotkeySpec(C | S, Keys.Right), new HotkeySpec(C | S, Keys.Up), new HotkeySpec(C | S, Keys.Down),
                new HotkeySpec(C | A, Keys.Left), new HotkeySpec(C | A, Keys.Right), new HotkeySpec(C | A, Keys.Up), new HotkeySpec(C | A, Keys.Down) };
            foreach (var b in list) if (b.SameAs(h)) return true;
            return false;
        }

        public string LastError;
        readonly ToolTip errorTip = new ToolTip();
        void TrySet(HotkeySpec h)
        {
            string err = Check(h);
            LastError = err;
            if (err != null)
            {
                // 欄には短く出し、理由は欄の下の吹き出しで最後まで読めるようにする
                Text = "× 使えない組み合わせです";
                BackColor = Color.FromArgb(255, 232, 232);
                errorTip.Show(err, this, 0, Height + Ui.S(2), 5000);
                return;
            }
            errorTip.Hide(this);
            BackColor = Focused ? Color.FromArgb(255, 252, 225) : Color.White;
            SetValue(h);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) errorTip.Dispose();
            base.Dispose(disposing);
        }

        static string[] PartsOf(Keys mods)
        {
            var p = new List<string>();
            if ((mods & Keys.Control) != 0) p.Add("Ctrl");
            if ((mods & Keys.Alt) != 0) p.Add("Alt");
            if ((mods & Keys.Shift) != 0) p.Add("Shift");
            return p.ToArray();
        }

        // PrintScreen は押したときではなく、離したときにしか届かない
        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.PrintScreen) { TrySet(new HotkeySpec(ModsOf(e.Modifiers), Keys.PrintScreen)); e.Handled = true; }
            base.OnKeyUp(e);
        }
    }

    // ショートカットを一覧から選ぶ欄。PrintScreen は一覧から選ぶ（欄で PrintScreen を押すと Windows の切り取りツールが先に開くため）。
    // 「ほかのキーにする...」を選んだときだけ、キーを押して登録する入力欄を出す
    class ShortcutPicker : FlowLayoutPanel
    {
        readonly ComboBox list = new ComboBox();
        readonly HotkeyBox box = new HotkeyBox();
        static readonly HotkeySpec CtrlPrt = new HotkeySpec(2, Keys.PrintScreen), ShiftPrt = new HotkeySpec(4, Keys.PrintScreen);
        const int IdxCtrl = 0, IdxShift = 1, IdxOther = 2, IdxNone = 3;
        bool updating;
        readonly HotkeySpec initial;   // 初期設定（「範囲を選んで撮る」は Ctrl+PrintScreen、ほかは「なし」）
        // 設定画面の一覧（▾）はすべてこの幅にそろえる
        public static int ListWidth { get { return Ui.S(215); } }

        public ShortcutPicker(bool primary)
        {
            initial = primary ? CtrlPrt : HotkeySpec.None;
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; WrapContents = false; Margin = new Padding(0);
            list.DropDownStyle = ComboBoxStyle.DropDownList;
            // 一覧（▾）は文字の大きさが決まったあとで高くなる。そのとき入れ物の高さも合わせないと、
            // 一覧の下のふちが切れて見える（GitHub の Issue #1）
            list.SizeChanged += delegate { MinimumSize = new Size(0, list.Margin.Top + list.Height + list.Margin.Bottom); };
            list.Items.Add("Ctrl+PrintScreen" + (primary ? "（初期設定）" : ""));
            list.Items.Add("Shift+PrintScreen");
            list.Items.Add("ほかのキーにする...");
            list.Items.Add(primary ? "なし" : "なし（初期設定）");
            list.Width = ListWidth;
            list.Margin = new Padding(3, Ui.S(4), 3, 3);
            box.Width = Ui.S(165);
            box.Margin = new Padding(Ui.S(6), Ui.S(4), 3, 3);
            box.Visible = false;
            list.SelectedIndexChanged += delegate
            {
                if (updating) return;
                int i = list.SelectedIndex;
                box.Visible = i == IdxOther;
                if (i == IdxCtrl) box.SetValue(CtrlPrt);
                else if (i == IdxShift) box.SetValue(ShiftPrt);
                else if (i == IdxNone) box.SetValue(HotkeySpec.None);
                else { box.SetValue(HotkeySpec.None); box.Focus(); }
            };
            Controls.Add(list);
            Controls.Add(box);
        }

        public HotkeySpec Value { get { return box.Value; } }

        public void SetValue(HotkeySpec v)
        {
            updating = true;
            box.SetValue(v);
            int i = v.IsNone ? IdxNone : v.SameAs(CtrlPrt) ? IdxCtrl : v.SameAs(ShiftPrt) ? IdxShift : IdxOther;
            list.SelectedIndex = i;
            box.Visible = i == IdxOther;
            updating = false;
        }

        public void ResetToDefault() { SetValue(initial); }
    }

    // 保存先を見せる、角の丸い枠。長い場所は「\」の区切りで2行に分ける
    class PathBox : Control
    {
        public PathBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); FitHeight(); Invalidate(); }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); FitHeight(); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); FitHeight(); }

        // 1行で入るときは低く、2行に分けるときは高くする
        void FitHeight()
        {
            if (Width <= 0) return;
            int h;
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) h = Ui.S(Fits(g, Text, Width - Ui.S(24)) ? 36 : 54);
            if (Height != h) Height = h;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.Setup(g);
            g.Clear(Parent != null ? Parent.BackColor : Color.White);
            using (var b = new SolidBrush(Color.FromArgb(244, 245, 248))) Ui.FillRound(g, b, new Rectangle(0, 0, Width - 1, Height - 1), Ui.S(10));
            var area = new Rectangle(Ui.S(12), 0, Width - Ui.S(24), Height);
            Color ink = Color.FromArgb(30, 30, 30);
            const TextFormatFlags one = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            if (Fits(g, Text, area.Width)) { TextRenderer.DrawText(g, Text, Font, area, ink, one); return; }
            // 1行目に入る、いちばん後ろの「\」で分ける
            int cut = -1;
            for (int i = 0; i < Text.Length; i++)
                if (Text[i] == '\\' && Fits(g, Text.Substring(0, i + 1), area.Width)) cut = i + 1;
            if (cut <= 0) { TextRenderer.DrawText(g, Text, Font, area, ink, one | TextFormatFlags.PathEllipsis); return; }
            int h = Height / 2;
            TextRenderer.DrawText(g, Text.Substring(0, cut), Font, new Rectangle(area.Left, Ui.S(4), area.Width, h - Ui.S(2)), ink, one);
            TextRenderer.DrawText(g, Text.Substring(cut), Font, new Rectangle(area.Left, h - Ui.S(1), area.Width, h - Ui.S(2)), ink, one | TextFormatFlags.EndEllipsis);
        }

        bool Fits(Graphics g, string s, int width)
        {
            return TextRenderer.MeasureText(g, s, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width <= width;
        }
    }

    // 角の丸いボタン（ほかの画面と同じ、やわらかい形）。Primary は青い主ボタン
    class RoundButton : Button
    {
        public bool Primary;
        bool hover, down;
        static readonly Font TextFont = new Font("Yu Gothic UI", 10f, FontStyle.Bold);   // 細いと読みにくいので太字

        public RoundButton(string text)
        {
            Text = text;
            Font = TextFont;
            AutoSize = true;
            MinimumSize = new Size(Ui.S(96), Ui.S(34));
            Padding = new Padding(Ui.S(6), 0, Ui.S(6), 0);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Ui.Setup(g);
            g.Clear(Parent != null ? Parent.BackColor : Color.White);
            var r = new Rectangle(1, 1, Width - 3, Height - 3);
            Color fill = Primary ? (hover || down ? Color.FromArgb(18, 78, 140) : Ui.Accent)
                                 : down ? Color.FromArgb(228, 228, 232) : hover ? Color.FromArgb(240, 240, 243) : Color.White;
            using (var b = new SolidBrush(fill)) Ui.FillRound(g, b, r, Ui.S(8));
            if (!Primary) using (var p = new Pen(Color.FromArgb(200, 200, 205), 1)) Ui.DrawRound(g, p, r, Ui.S(8));
            // キーで選んでいるときは、内側に線を出す
            if (Focused && ShowFocusCues)
                using (var p = new Pen(Primary ? Color.White : Ui.Accent, 1)) Ui.DrawRound(g, p, Rectangle.Inflate(r, -Ui.S(3), -Ui.S(3)), Ui.S(6));
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Primary ? Color.White : Color.FromArgb(20, 20, 20),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    class SettingsForm : Form
    {
        readonly TrayContext tray;
        readonly ShortcutPicker keySelect = new ShortcutPicker(true), keyFull = new ShortcutPicker(false),
            keyWindow = new ShortcutPicker(false), keyTimer = new ShortcutPicker(false), keyLast = new ShortcutPicker(false);
        readonly CheckBox autoStart = new CheckBox();
        readonly CheckBox autoSave = new CheckBox();
        readonly CheckBox quickCopy = new CheckBox();
        readonly ComboBox toastBox = new ComboBox();
        readonly CheckBox timerCursor = new CheckBox();
        readonly PathBox folderLabel = new PathBox();
        string folder;
        readonly Font headFont = new Font("Yu Gothic UI", 10.5f, FontStyle.Bold);
        readonly Font noteFont = new Font("Yu Gothic UI", 9.5f);
        readonly Font titleFont = new Font("Yu Gothic UI", 14f, FontStyle.Bold);
        readonly ToolTip tips = new ToolTip { InitialDelay = 200 };   // マウスを乗せたときの説明（早めに出す）
        Bitmap appImage;

        public SettingsForm(TrayContext owner)
        {
            tray = owner;
            Text = "ShotCopy の設定";
            Icon = AppIcon.Large;
            Font = new Font("Yu Gothic UI", 10f);
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(Ui.S(18), Ui.S(8), Ui.S(18), Ui.S(14));

            keySelect.SetValue(Settings.HotkeySelect);
            keyFull.SetValue(Settings.HotkeyFull);
            keyWindow.SetValue(Settings.HotkeyWindow);
            keyTimer.SetValue(Settings.HotkeyTimer);
            keyLast.SetValue(Settings.HotkeyLast);

            // 上にタブ、まん中に選んだタブの中身、下に「保存」「キャンセル」
            var t = new TableLayoutPanel();
            t.AutoSize = true; t.ColumnCount = 1; t.Dock = DockStyle.Fill;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            // --- 基本：撮るショートカットと起動 ---
            var basic = NewPage();
            int row = 0;
            AddHead(basic, ref row, "スクリーンショットを撮る");
            AddKeyRow(basic, ref row, "ショートカット", keySelect);
            AddNote(basic, ref row, "ノートパソコンで動かないときは、Fn キーも一緒に押します。\nトレイのアイコンのクリックでも撮れます。");
            AddHead(basic, ref row, "範囲を選んだあと");
            quickCopy.Text = "書き込みの画面を出さずに、すぐコピーする";
            quickCopy.Checked = Settings.QuickCopy;
            AddCheck(basic, ref row, quickCopy, InitialText(Settings.DefaultQuickCopy));
            AddNote(basic, ref row, "書き込みたいときは、右下の案内の「書き込む」か、\nトレイのメニューの「最後の画像を書き直す」を押します。\nCtrl を押しながら選ぶと、その1回だけ逆の動きになります。");
            AddHead(basic, ref row, "起動");
            autoStart.Text = "パソコンを起動したら、ShotCopy も自動で起動する";
            autoStart.Checked = Settings.AutoStart;
            AddCheck(basic, ref row, autoStart);

            // --- 保存：保存先と、コピーしたあと ---
            var save = NewPage();
            row = 0;
            AddHead(save, ref row, "画像の保存先");
            folder = Settings.SaveFolder;
            folderLabel.Size = new Size(Ui.S(520), Ui.S(36));
            folderLabel.Margin = new Padding(3, Ui.S(6), Ui.S(8), Ui.S(4));
            ShowFolder();
            save.Controls.Add(folderLabel, 0, row);
            save.SetColumnSpan(folderLabel, 3);
            row++;
            var folderButtons = new FlowLayoutPanel();
            folderButtons.AutoSize = true; folderButtons.WrapContents = false; folderButtons.Margin = new Padding(0, Ui.S(3), 0, 0);
            var change = new RoundButton("変更...");
            var open = new RoundButton("開く");
            change.Click += delegate { PickFolder(); };
            open.Click += delegate
            {
                try { Directory.CreateDirectory(folder); Process.Start("explorer.exe", "\"" + folder + "\""); } catch { }
            };
            var reset = new RoundButton("標準に戻す");
            reset.Click += delegate { folder = Settings.DefaultSaveFolder; ShowFolder(); };
            tips.SetToolTip(reset, "保存先だけを、初期設定（ピクチャ ＞ ShotCopy）に戻します");
            folderButtons.Controls.Add(change);
            folderButtons.Controls.Add(open);
            folderButtons.Controls.Add(reset);
            save.Controls.Add(folderButtons, 0, row);
            save.SetColumnSpan(folderButtons, 3);
            row++;
            autoSave.Text = "コピーと同時に保存する";
            autoSave.Checked = Settings.AutoSave;
            AddCheck(save, ref row, autoSave, InitialText(Settings.DefaultAutoSave));
            AddHead(save, ref row, "コピーしたあとの案内");
            toastBox.Items.Add("なし（出さない）");
            for (int s = 1; s <= 10; s++) toastBox.Items.Add(s + "秒" + (s == Settings.DefaultToastSeconds ? "（初期設定）" : ""));
            toastBox.SelectedIndex = Math.Max(0, Math.Min(10, Settings.ToastSeconds));
            AddListRow(save, ref row, "表示する時間", toastBox);
            AddNote(save, ref row, "「なし」でも、トレイのメニューの「最後の画像を保存」「最後の画像を書き直す」が使えます。");

            // --- 撮り方：タイマーと、撮り方ごとのショートカット ---
            var how = NewPage();
            row = 0;
            AddHead(how, ref row, "タイマーで撮る");
            timerCursor.Text = "マウスの矢印も写す";
            timerCursor.Checked = Settings.TimerCursor;
            AddCheck(how, ref row, timerCursor, InitialText(Settings.DefaultTimerCursor));
            AddNote(how, ref row, "秒数は、範囲を選ぶ画面の上の、時計の横の ▾ で選びます（次回も同じ秒数になります。初期設定は" + Settings.DefaultTimerSeconds + "秒）。");
            AddHead(how, ref row, "撮り方ごとのショートカット（必要なときだけ）");
            AddKeyRow(how, ref row, "画面全体を撮る", keyFull);
            AddKeyRow(how, ref row, "いま使っているウィンドウを撮る", keyWindow);
            AddKeyRow(how, ref row, "タイマーで撮る", keyTimer);
            AddKeyRow(how, ref row, "前回と同じ範囲で撮る", keyLast);

            // --- このアプリ：バージョンと、使い方などのリンク ---
            var about = NewPage();
            row = 0;
            // アイコンの右に、名前と版・作成者
            var head = new FlowLayoutPanel();
            head.AutoSize = true; head.WrapContents = false; head.Margin = new Padding(0, Ui.S(12), 0, 0);
            var logo = new PictureBox();
            logo.Size = new Size(Ui.S(64), Ui.S(64)); logo.SizeMode = PictureBoxSizeMode.Zoom; logo.Margin = new Padding(0, 0, Ui.S(14), 0);
            using (var icon = AppIcon.Load(new Size(256, 256))) appImage = icon.ToBitmap();
            logo.Image = appImage;
            var titles = new TableLayoutPanel();
            titles.AutoSize = true; titles.ColumnCount = 1; titles.Anchor = AnchorStyles.Left; titles.Margin = new Padding(0);
            var name = new Label(); name.Text = "ShotCopy " + AppIcon.Version; name.AutoSize = true; name.Font = titleFont; name.Margin = new Padding(0);
            var by = new Label(); by.Text = "作成：" + AppIcon.Author + " ・ MIT ライセンス"; by.AutoSize = true; by.Font = noteFont;
            by.ForeColor = Color.FromArgb(80, 80, 80); by.Margin = new Padding(1, Ui.S(4), 0, 0);
            titles.Controls.Add(name, 0, 0); titles.Controls.Add(by, 0, 1);
            head.Controls.Add(logo); head.Controls.Add(titles);
            about.Controls.Add(head, 0, row);
            about.SetColumnSpan(head, 3);
            row++;
            var links = new FlowLayoutPanel();
            links.AutoSize = true; links.FlowDirection = FlowDirection.TopDown; links.WrapContents = false;
            links.Margin = new Padding(0, Ui.S(18), 0, 0);
            links.Controls.Add(MakeLink("使い方", delegate { AppIcon.OpenHelp(); }));
            links.Controls.Add(MakeLink("紹介ページ", delegate { AppIcon.OpenUrl(AppIcon.IntroUrl); }));
            links.Controls.Add(MakeLink("GitHub のページ", delegate { AppIcon.OpenUrl(AppIcon.RepoUrl); }));
            links.Controls.Add(MakeLink("新しい版を見る", delegate { AppIcon.OpenUrl(AppIcon.ReleasesUrl); }));
            if (AppIcon.SponsorUrl.Length > 0) links.Controls.Add(MakeLink("応援する", delegate { AppIcon.OpenUrl(AppIcon.SponsorUrl); }));
            about.Controls.Add(links, 0, row);
            about.SetColumnSpan(links, 3);

            pages = new[] { basic, save, how, about };
            var strip = new FlowLayoutPanel();
            strip.AutoSize = true; strip.WrapContents = false; strip.Margin = new Padding(0, Ui.S(2), 0, 0);
            string[] names = { "基本", "コピーと保存", "撮り方", "このアプリ" };
            tabs = new Button[names.Length];
            for (int i = 0; i < names.Length; i++) { tabs[i] = MakeTab(names[i], i); strip.Controls.Add(tabs[i]); }
            var line = new Panel();
            line.Height = 1; line.BackColor = Color.FromArgb(220, 220, 224); line.Dock = DockStyle.Fill; line.Margin = new Padding(0);
            var host = new Panel();
            host.Margin = new Padding(0);
            foreach (var page in pages) host.Controls.Add(page);

            // --- 下：左に「初期設定に戻す」、右に「保存」「キャンセル」 ---
            var bottom = new TableLayoutPanel();
            bottom.AutoSize = true; bottom.ColumnCount = 2; bottom.Dock = DockStyle.Fill;
            bottom.Margin = new Padding(0, Ui.S(18), 0, 0);
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var defaults = new RoundButton("初期設定に戻す");
            defaults.Anchor = AnchorStyles.Left;
            defaults.Margin = new Padding(0, 3, 3, 3);
            defaults.Click += delegate { ResetToDefaults(); };
            tips.SetToolTip(defaults, "自動起動のほかを、初期設定に戻します。「保存」で決まります。");
            var buttons = new FlowLayoutPanel();
            buttons.AutoSize = true; buttons.WrapContents = false; buttons.Anchor = AnchorStyles.Right;
            buttons.Margin = new Padding(0);
            var okBtn = new RoundButton("保存"); okBtn.Primary = true;
            var cancel = new RoundButton("キャンセル");
            okBtn.Click += delegate { SaveAndClose(); };
            cancel.Click += delegate { Close(); };
            buttons.Controls.Add(okBtn);
            buttons.Controls.Add(cancel);
            bottom.Controls.Add(defaults, 0, 0);
            bottom.Controls.Add(buttons, 1, 0);

            t.Controls.Add(strip, 0, 0);
            t.Controls.Add(line, 0, 1);
            t.Controls.Add(host, 0, 2);
            t.Controls.Add(bottom, 0, 3);
            Controls.Add(t);
            CancelButton = cancel;
            Shown += delegate { okBtn.Focus(); };
            table = t;
            Load += delegate
            {
                // どのタブでも窓の大きさが変わらないように、いちばん大きいタブに合わせる
                int w = Ui.S(590), h = 0;
                foreach (var page in pages)
                {
                    Size need = page.GetPreferredSize(Size.Empty);
                    w = Math.Max(w, need.Width); h = Math.Max(h, need.Height);
                }
                host.Size = new Size(w, h);
                folderLabel.Width = w - folderLabel.Margin.Horizontal;   // 保存先の枠は、上の線と右端をそろえる
                SelectTab(0);
                FitToScreen();
            };
        }

        TableLayoutPanel[] pages;
        Button[] tabs;
        int currentTab;

        static TableLayoutPanel NewPage()
        {
            var p = new TableLayoutPanel();
            p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink; p.ColumnCount = 3; p.Margin = new Padding(0);
            for (int i = 0; i < 3; i++) p.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            return p;
        }

        // タブのボタン：選んでいるものは青い文字と下線
        Button MakeTab(string text, int index)
        {
            var b = new Button();
            b.Text = text; b.Font = headFont; b.AutoSize = true;
            b.MinimumSize = new Size(Ui.S(86), Ui.S(38));
            b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(240, 240, 243);
            b.BackColor = Color.White; b.Cursor = Cursors.Hand;
            b.Margin = new Padding(0, 0, Ui.S(4), 0);
            b.Click += delegate { SelectTab(index); };
            b.Paint += delegate(object s, PaintEventArgs e)
            {
                if (index == currentTab)
                    using (var br = new SolidBrush(Ui.Accent)) e.Graphics.FillRectangle(br, Ui.S(8), b.Height - Ui.S(3), b.Width - Ui.S(16), Ui.S(3));
            };
            return b;
        }

        void SelectTab(int index)
        {
            currentTab = index;
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].Visible = i == index;
                tabs[i].ForeColor = i == index ? Ui.Accent : Color.FromArgb(80, 80, 80);
                tabs[i].Invalidate();
            }
        }

        TableLayoutPanel table;

        // 画面に収まらないときは、高さを画面に合わせてスクロールできるようにする
        void FitToScreen()
        {
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            if (!AutoSize) { AutoScroll = false; table.Dock = DockStyle.Fill; AutoSize = true; }
            PerformLayout();
            if (Height > wa.Height - Ui.S(20))
            {
                AutoSize = false;
                table.Dock = DockStyle.None; table.AutoSize = true;
                AutoScroll = true;
                Size = new Size(Width + SystemInformation.VerticalScrollBarWidth, wa.Height - Ui.S(20));
            }
            if (Bottom > wa.Bottom) Location = new Point(Location.X, Math.Max(wa.Top + Ui.S(10), wa.Bottom - Height - Ui.S(10)));
        }

        LinkLabel MakeLink(string text, Action click)
        {
            var l = new LinkLabel();
            l.Text = text; l.AutoSize = true; l.Font = noteFont;
            // タブの青とそろえ、下線はマウスを乗せたときだけ
            l.LinkColor = Ui.Accent; l.VisitedLinkColor = Ui.Accent; l.ActiveLinkColor = Color.FromArgb(18, 78, 140);
            l.LinkBehavior = LinkBehavior.HoverUnderline;
            l.Margin = new Padding(3, 0, Ui.S(10), Ui.S(6));
            l.LinkClicked += delegate { click(); };
            return l;
        }

        void AddHead(TableLayoutPanel t, ref int row, string text)
        {
            var l = new Label();
            l.Text = text; l.AutoSize = true; l.Font = headFont;
            l.Margin = new Padding(0, Ui.S(row == 0 ? 6 : 18), 0, Ui.S(2));
            t.Controls.Add(l, 0, row);
            t.SetColumnSpan(l, 3);
            row++;
        }

        // initial があれば、チェックの右に灰色の小さな字で初期設定（「初期設定はオフ」など）を並べる
        void AddCheck(TableLayoutPanel t, ref int row, CheckBox box, string initial = null)
        {
            box.AutoSize = true;
            box.Margin = new Padding(3, Ui.S(6), 3, 0);
            Control item = box;
            if (initial != null)
            {
                var line = new FlowLayoutPanel();
                line.AutoSize = true; line.WrapContents = false; line.Margin = new Padding(0);
                var l = new Label();
                l.Text = initial; l.AutoSize = true; l.Font = noteFont;
                l.ForeColor = Color.FromArgb(105, 105, 105);   // 説明文より少し薄く。白い背景でも読める濃さ
                l.Anchor = AnchorStyles.Left;
                l.Margin = new Padding(Ui.S(8), Ui.S(6), 3, 0);
                line.Controls.Add(box);
                line.Controls.Add(l);
                item = line;
            }
            t.Controls.Add(item, 0, row);
            t.SetColumnSpan(item, 3);
            row++;
        }

        static string InitialText(bool on) { return on ? "初期設定はオン" : "初期設定はオフ"; }

        bool resetHidden;   // 「初期設定に戻す」を押した（「保存」のとき、画面に出ていない値も戻す）

        // 画面の中の値を初期設定にする。決まるのは「保存」を押したとき（「キャンセル」なら今の設定のまま）
        void ResetToDefaults()
        {
            keySelect.ResetToDefault(); keyFull.ResetToDefault(); keyWindow.ResetToDefault(); keyTimer.ResetToDefault(); keyLast.ResetToDefault();
            folder = Settings.DefaultSaveFolder; ShowFolder();
            autoSave.Checked = Settings.DefaultAutoSave;
            quickCopy.Checked = Settings.DefaultQuickCopy;
            toastBox.SelectedIndex = Settings.DefaultToastSeconds;
            timerCursor.Checked = Settings.DefaultTimerCursor;
            resetHidden = true;
        }

        void AddListRow(TableLayoutPanel t, ref int row, string label, ComboBox list)
        {
            var l = new Label();
            l.Text = label; l.AutoSize = true; l.Anchor = AnchorStyles.Left;
            l.Margin = new Padding(3, Ui.S(6), Ui.S(14), 3); l.MinimumSize = new Size(LabelWidth, 0);
            t.Controls.Add(l, 0, row);
            list.DropDownStyle = ComboBoxStyle.DropDownList;
            list.Width = ShortcutPicker.ListWidth;
            list.Margin = new Padding(3, Ui.S(4), 3, 3);
            t.Controls.Add(list, 1, row);
            t.SetColumnSpan(list, 2);
            row++;
        }

        void AddNote(TableLayoutPanel t, ref int row, string text, bool muted = true)
        {
            var l = new Label();
            l.Text = text; l.AutoSize = true; l.Font = noteFont;
            l.MaximumSize = new Size(Ui.S(470), 0);
            l.ForeColor = muted ? Color.FromArgb(80, 80, 80) : Color.FromArgb(45, 45, 45);
            l.Margin = new Padding(3, Ui.S(6), 3, 0);
            t.Controls.Add(l, 0, row);
            t.SetColumnSpan(l, 3);
            row++;
        }

        // 項目名の幅（一覧の左端を、どの見出しの中でもそろえるため）
        static int LabelWidth { get { return Ui.S(165); } }

        void AddKeyRow(TableLayoutPanel t, ref int row, string label, ShortcutPicker picker)
        {
            var l = new Label();
            l.Text = label; l.AutoSize = true; l.Anchor = AnchorStyles.Left;
            l.MinimumSize = new Size(LabelWidth, 0);
            l.Margin = new Padding(3, Ui.S(6), Ui.S(14), 3);
            t.Controls.Add(l, 0, row);
            t.Controls.Add(picker, 1, row);
            t.SetColumnSpan(picker, 2);
            row++;
        }

        // 保存先は全部の場所を見せる（どこに保存されるかを確かめられるように）。入りきらないときのためにマウスを乗せても出る
        void ShowFolder()
        {
            folderLabel.Text = folder;
            tips.SetToolTip(folderLabel, folder);
        }

        void PickFolder()
        {
            const string title = "画像の保存先を選んでください";
            try
            {
                // エクスプローラーと同じ形の画面で選ぶ（左の一覧が使え、上の欄に場所を貼り付けることもできる）
                string picked = FolderPicker.Pick(Handle, title, folder);
                if (picked != null) { folder = picked; ShowFolder(); }
                return;
            }
            catch { }   // 使えないときは、下の簡単な画面で選ぶ
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = title;
                dlg.ShowNewFolderButton = true;
                if (Directory.Exists(folder)) dlg.SelectedPath = folder;
                if (dlg.ShowDialog(this) == DialogResult.OK) { folder = dlg.SelectedPath; ShowFolder(); }
            }
        }

        void SaveAndClose()
        {
            // 同じキーを2つの撮り方に使っていないか（念のため、使えない組み合わせも再確認）
            var specs = new[] { keySelect.Value, keyFull.Value, keyWindow.Value, keyTimer.Value, keyLast.Value };
            foreach (var s in specs)
            {
                string err = HotkeyBox.Check(s);
                if (err != null) { SelectTab(s.SameAs(keySelect.Value) ? 0 : 2); MessageBox.Show(this, err, "ShotCopy", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            }
            for (int i = 0; i < specs.Length; i++)
                for (int j = i + 1; j < specs.Length; j++)
                    if (!specs[i].IsNone && specs[i].SameAs(specs[j]))
                    {
                        SelectTab(i == 0 ? 0 : 2);
                        MessageBox.Show(this, specs[i] + " が2か所で使われています。別の組み合わせにしてください。", "ShotCopy",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

            var old = new[] { Settings.HotkeySelect, Settings.HotkeyFull, Settings.HotkeyWindow, Settings.HotkeyTimer, Settings.HotkeyLast };
            Settings.HotkeySelect = specs[0]; Settings.HotkeyFull = specs[1]; Settings.HotkeyWindow = specs[2]; Settings.HotkeyTimer = specs[3]; Settings.HotkeyLast = specs[4];
            if (tray != null)
            {
                string failed = tray.ApplyHotkeys();
                tray.SuspendHotkeys();   // 画面を閉じるまでは止めておく（閉じたら改めて登録）
                if (failed.Length > 0)
                {
                    string text = failed + " はほかのアプリが使用中のため設定できませんでした。別の組み合わせにしてください。";
                    if (failed.Contains("PrintScreen"))
                    {
                        string[] apps = PrintScreenKey.RunningCandidates();
                        if (apps.Length > 0)
                            text += "\n\nPrintScreen を使うことがある次のアプリが起動しています。このアプリの設定で PrintScreen を使わないようにすると、ShotCopy で使えるようになる可能性があります。\n・" +
                                string.Join("\n・", apps);
                    }
                    MessageBox.Show(this, text, "ShotCopy", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    Settings.HotkeySelect = old[0]; Settings.HotkeyFull = old[1]; Settings.HotkeyWindow = old[2]; Settings.HotkeyTimer = old[3]; Settings.HotkeyLast = old[4];
                    return;
                }
            }
            Settings.SaveFolder = folder;
            Settings.AutoSave = autoSave.Checked;
            Settings.QuickCopy = quickCopy.Checked;
            Settings.ToastSeconds = Math.Max(0, toastBox.SelectedIndex);
            Settings.TimerCursor = timerCursor.Checked;
            if (resetHidden) Settings.ResetHiddenToDefaults();
            if (!Settings.Save())
                MessageBox.Show(this, "設定をファイルに保存できませんでした。\n" +
                    "いまの設定は ShotCopy を終了するまで使えますが、次に起動したときは前の設定に戻ります。\n\n" +
                    "保存する場所：" + Settings.FilePath + "\n理由：" + Settings.LastSaveError, "ShotCopy", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            try { Settings.AutoStart = autoStart.Checked; }
            catch (Exception ex)
            {
                MessageBox.Show(this, "「パソコンを起動したら、ShotCopy も自動で起動する」を設定できませんでした。\n" +
                    "職場などのパソコンでは、管理の設定で止められていることがあります。ほかの設定は保存しています。\n\n理由：" + ex.Message,
                    "ShotCopy", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { headFont.Dispose(); noteFont.Dispose(); titleFont.Dispose(); tips.Dispose(); if (appImage != null) appImage.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
