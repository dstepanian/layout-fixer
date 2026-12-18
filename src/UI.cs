// LayoutFixer user interface: tray icon, welcome/practice window, settings, fix hint.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

static class Ui
{
    public static Control Invoker;
    public static float Scale = 1f;
    public static readonly Color Accent = Color.FromArgb(194, 65, 12);    // apricot / burnt orange
    public static readonly Color AccentDark = Color.FromArgb(154, 52, 18);
    public static readonly Color Ink = Color.FromArgb(17, 24, 39);
    public static readonly Color Muted = Color.FromArgb(75, 85, 99);
    public static readonly Color Soft = Color.FromArgb(243, 244, 246);
    public static readonly Color Good = Color.FromArgb(22, 163, 74);
    public static readonly Color Bad = Color.FromArgb(220, 38, 38);

    public static bool Hy { get { return Settings.Lang == "hy"; } }
    public static string L(string en, string hy) { return Hy ? hy : en; }
    public static int Px(int v) { return (int)Math.Round(v * Scale); }

    /// <summary>"tap Ctrl twice" / "press Pause", following the trigger chosen in Settings.</summary>
    public static string TwiceEn
    {
        get { string k = Settings.TriggerKey; return k == "Pause" ? "press Pause" : "tap " + k + " twice"; }
    }

    public static string TwiceHy
    {
        get { string k = Settings.TriggerKey; return k == "Pause" ? "սեղմեք Pause" : "երկու անգամ սեղմեք " + k; }
    }

    public static Font F(float size) { return new Font("Segoe UI", size, FontStyle.Regular); }
    public static Font F(float size, FontStyle style) { return new Font("Segoe UI", size, style); }

    public static Label Text(string text, float size, FontStyle style, Color color, int maxWidth)
    {
        Label l = new Label();
        l.Text = text;
        l.Font = F(size, style);
        l.ForeColor = color;
        l.AutoSize = true;
        l.MaximumSize = new Size(maxWidth, 0);
        l.Margin = new Padding(0, 0, 0, Px(6));
        l.UseMnemonic = false;
        return l;
    }

    public static Button Primary(string text)
    {
        Button b = new Button();
        b.Text = text;
        b.Font = F(10.5f, FontStyle.Bold);
        b.ForeColor = Color.White;
        b.BackColor = Accent;
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = AccentDark;
        b.AutoSize = true;
        b.Padding = new Padding(Px(14), Px(4), Px(14), Px(4));
        b.Cursor = Cursors.Hand;
        b.UseMnemonic = false;
        return b;
    }

    public static Button Secondary(string text)
    {
        Button b = Primary(text);
        b.Font = F(10f);
        b.ForeColor = Ink;
        b.BackColor = Color.White;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = Color.FromArgb(209, 213, 219);
        b.FlatAppearance.MouseOverBackColor = Soft;
        return b;
    }

    // ---------- logo ----------
    static GraphicsPath RoundRect(RectangleF r, float rad)
    {
        GraphicsPath p = new GraphicsPath();
        float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static void Glyph(Graphics g, string text, Color color, RectangleF box)
    {
        using (GraphicsPath p = new GraphicsPath())
        using (FontFamily ff = new FontFamily("Segoe UI"))
        {
            p.AddString(text, ff, (int)FontStyle.Bold, 100f, PointF.Empty, StringFormat.GenericTypographic);
            RectangleF b = p.GetBounds();
            float s = Math.Min(box.Width / b.Width, box.Height / b.Height);
            using (Matrix m = new Matrix())
            {
                m.Translate(box.X + (box.Width - b.Width * s) / 2, box.Y + (box.Height - b.Height * s) / 2);
                m.Scale(s, s);
                m.Translate(-b.X, -b.Y);
                p.Transform(m);
            }
            using (SolidBrush br = new SolidBrush(color)) g.FillPath(br, p);
        }
    }

    public static Bitmap Logo(int size, bool paused)
    {
        Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            // "apricot keycap": orange tile, a light key with a dark Ա and an orange A; grey when paused
            float s = size;
            RectangleF r = new RectangleF(0, 0, s, s);
            Color top = paused ? Color.FromArgb(176, 180, 188) : Color.FromArgb(255, 159, 67);
            Color bottom = paused ? Color.FromArgb(120, 126, 136) : Color.FromArgb(234, 88, 12);
            Color side = paused ? Color.FromArgb(75, 85, 99) : Color.FromArgb(154, 52, 18);
            Color dark = paused ? Color.FromArgb(55, 65, 81) : Color.FromArgb(124, 45, 18);
            using (GraphicsPath p = RoundRect(r, s * 0.24f))
            using (LinearGradientBrush br = new LinearGradientBrush(r, top, bottom, 90f))
                g.FillPath(br, p);
            if (size >= 24)
            {
                RectangleF key = new RectangleF(s * 0.16f, s * 0.14f, s * 0.68f, s * 0.66f);
                using (GraphicsPath p = RoundRect(new RectangleF(key.X, key.Y + s * 0.07f, key.Width, key.Height), s * 0.13f))
                using (SolidBrush b = new SolidBrush(side)) g.FillPath(b, p);
                using (GraphicsPath p = RoundRect(key, s * 0.13f))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 251, 245))) g.FillPath(b, p);
                Glyph(g, "Ա", dark, new RectangleF(key.X + key.Width * 0.12f, key.Y + key.Height * 0.14f, key.Width * 0.46f, key.Height * 0.5f));
                Glyph(g, "A", bottom, new RectangleF(key.X + key.Width * 0.56f, key.Y + key.Height * 0.48f, key.Width * 0.32f, key.Height * 0.36f));
            }
            else
            {
                Glyph(g, "Ա", Color.White, new RectangleF(s * 0.16f, s * 0.14f, s * 0.68f, s * 0.72f));
            }
        }
        return bmp;
    }

    public static Icon LogoIcon(int size, bool paused)
    {
        using (Bitmap b = Logo(size, paused)) return Icon.FromHandle(b.GetHicon());
    }

    /// <summary>Writes a multi-size .ico (PNG entries) for the exe.</summary>
    public static void WriteIco(string path)
    {
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
        byte[][] pngs = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++)
            using (Bitmap b = Logo(sizes[i], false))
            using (MemoryStream ms = new MemoryStream()) { b.Save(ms, ImageFormat.Png); pngs[i] = ms.ToArray(); }

        using (BinaryWriter w = new BinaryWriter(File.Create(path)))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                w.Write((byte)0); w.Write((byte)0);
                w.Write((short)1); w.Write((short)32);
                w.Write(pngs[i].Length); w.Write(offset);
                offset += pngs[i].Length;
            }
            foreach (byte[] p in pngs) w.Write(p);
        }
    }

    public static Panel Header(string title, string subtitle, int width, Action onLangToggle)
    {
        Panel h = new Panel();
        h.BackColor = Accent;
        h.Width = width;
        h.Height = Px(92);
        h.Margin = Padding.Empty;

        PictureBox logo = new PictureBox();
        logo.Image = Logo(Px(56), false);
        logo.Size = new Size(Px(56), Px(56));
        logo.Location = new Point(Px(24), Px(18));
        h.Controls.Add(logo);

        Label t = Text(title, 18f, FontStyle.Bold, Color.White, width);
        t.Location = new Point(Px(94), Px(16));
        h.Controls.Add(t);

        Label s = Text(subtitle, 10f, FontStyle.Regular, Color.FromArgb(255, 237, 213), width - Px(110));
        s.Location = new Point(Px(96), Px(54));
        h.Controls.Add(s);

        if (onLangToggle != null)
        {
            LinkLabel lang = new LinkLabel();
            lang.Text = Hy ? "English" : "Հայերեն";
            lang.Font = F(9.5f, FontStyle.Bold);
            lang.LinkColor = Color.White;
            lang.ActiveLinkColor = Color.FromArgb(254, 215, 170);
            lang.LinkBehavior = LinkBehavior.HoverUnderline;
            lang.AutoSize = true;
            lang.BackColor = Color.Transparent;
            lang.LinkClicked += delegate { onLangToggle(); };
            h.Controls.Add(lang);
            lang.Location = new Point(width - lang.PreferredWidth - Px(16), Px(12));
            lang.BringToFront();
        }
        return h;
    }
}

/// <summary>Small "ENG → ՀԱՅ" bubble shown next to the caret after a fix. Never takes focus.</summary>
class HintForm : Form
{
    public HintForm(string text)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Ui.Ink;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Label l = new Label();
        l.AutoSize = true;
        l.Text = text;
        l.ForeColor = Color.White;
        l.Font = Ui.F(10.5f, FontStyle.Bold);
        l.Padding = new Padding(Ui.Px(10), Ui.Px(4), Ui.Px(10), Ui.Px(5));
        l.UseMnemonic = false;
        Controls.Add(l);
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 /* NOACTIVATE */ | 0x80 /* TOOLWINDOW */ | 0x8 /* TOPMOST */ | 0x20 /* TRANSPARENT */;
            return cp;
        }
    }

    static HintForm current;

    public static void ShowAt(string text, Point p, int ms)
    {
        if (current != null && !current.IsDisposed) current.Close();
        HintForm f = new HintForm(text);
        current = f;
        f.Opacity = 0.94;
        f.Location = new Point(-5000, -5000);
        f.Show();
        Size s = f.Size;
        Rectangle wa = Screen.FromPoint(p).WorkingArea;
        int x = Math.Max(wa.Left, Math.Min(p.X, wa.Right - s.Width));
        int y = p.Y + s.Height > wa.Bottom ? p.Y - s.Height - Ui.Px(30) : p.Y;
        f.Location = new Point(x, y);
        using (GraphicsPath gp = new GraphicsPath())
        {
            int r = Ui.Px(8) * 2;
            gp.AddArc(0, 0, r, r, 180, 90);
            gp.AddArc(s.Width - r, 0, r, r, 270, 90);
            gp.AddArc(s.Width - r, s.Height - r, r, r, 0, 90);
            gp.AddArc(0, s.Height - r, r, r, 90, 90);
            gp.CloseFigure();
            f.Region = new Region(gp);
        }
        Timer t = new Timer();
        t.Interval = ms;
        t.Tick += delegate { t.Stop(); t.Dispose(); if (!f.IsDisposed) f.Close(); };
        t.Start();
    }
}

/// <summary>First-run window: explains the idea, shows live examples, has a practice box.</summary>
class WelcomeForm : Form
{
    readonly bool installMode;
    public bool InstallRequested;
    CheckBox chkStartup;

    public WelcomeForm(bool installMode)
    {
        this.installMode = installMode;
        Text = "LayoutFixer";
        Icon = Ui.LogoIcon(32, false);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.White;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = Ui.F(10f);
        Build();
    }

    void Build()
    {
        SuspendLayout();
        Controls.Clear();
        int W = Ui.Px(580);
        int inner = W - Ui.Px(48);

        FlowLayoutPanel root = new FlowLayoutPanel();
        root.FlowDirection = FlowDirection.TopDown;
        root.WrapContents = false;
        root.AutoSize = true;
        root.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        root.Margin = Padding.Empty;
        root.Padding = Padding.Empty;

        root.Controls.Add(Ui.Header("LayoutFixer",
            Ui.L("Fixes text typed in the wrong keyboard language", "Սխալ լեզվով տպված տեքստի ուղղիչ"),
            W, delegate { Settings.Lang = Ui.Hy ? "en" : "hy"; Build(); }));

        FlowLayoutPanel body = new FlowLayoutPanel();
        body.FlowDirection = FlowDirection.TopDown;
        body.WrapContents = false;
        body.AutoSize = true;
        body.Margin = Padding.Empty;
        body.Padding = new Padding(Ui.Px(24), Ui.Px(18), Ui.Px(24), Ui.Px(6));

        body.Controls.Add(Ui.Text(Ui.L("Forgot to switch the language and typed this?",
                                       "Մոռացել եք փոխել լեզուն ու տպել այսպե՞ս"),
                                  11f, FontStyle.Regular, Ui.Ink, inner));

        Control ex = Examples(inner);
        if (ex != null) body.Controls.Add(ex);

        string key = Settings.TriggerKey;
        bool pause = key == "Pause";
        Label big = Ui.Text(pause ? Ui.L("Just press Pause", "Պարզապես սեղմեք Pause")
                                  : Ui.L("Just tap " + key + " twice, quickly", "Պարզապես արագ սեղմեք " + key + " երկու անգամ"),
                            15f, FontStyle.Bold, Ui.Accent, inner);
        big.Margin = new Padding(0, Ui.Px(10), 0, Ui.Px(2));
        body.Controls.Add(big);
        body.Controls.Add(Ui.Text(Ui.L("The text gets fixed and the keyboard language switches by itself.",
                                       "Տեքստը կուղղվի, իսկ ստեղնաշարի լեզուն ինքնաբերաբար կփոխվի։"),
                                  10f, FontStyle.Regular, Ui.Muted, inner));

        System.Collections.Generic.List<string> tips = new System.Collections.Generic.List<string>();
        tips.Add(pause ? Ui.L("Press Pause again to undo.", "Կրկին սեղմեք Pause՝ հետ վերադարձնելու համար։")
                       : Ui.L("Tap " + key + " twice again to undo.", "Եվս երկու անգամ " + key + "՝ հետ վերադարձնելու համար։"));
        tips.Add(Ui.L("For text typed earlier: select it, then " + Ui.TwiceEn + ".",
                      "Ավելի վաղ տպած տեքստի համար՝ նշեք այն, ապա " + Ui.TwiceHy + "։"));
        tips.Add(Ui.L("Copied text (a message, a web page): copy it, " + Ui.TwiceEn + " with nothing selected, then paste.",
                      "Պատճենված տեքստ (նամակ, կայքէջ)՝ պատճենեք, առանց որևէ բան նշելու " + Ui.TwiceHy + ", ապա տեղադրեք։"));
        if (!pause && Settings.PauseKey) tips.Add(Ui.L("The Pause key works too.", "Կարող եք նաև սեղմել Pause ստեղնը։"));
        Label tipsLabel = Ui.Text("•  " + string.Join("\n•  ", tips.ToArray()), 10f, FontStyle.Regular, Ui.Ink, inner);
        tipsLabel.Margin = new Padding(0, Ui.Px(6), 0, Ui.Px(12));
        body.Controls.Add(tipsLabel);

        // practice box
        Label tryTitle = Ui.Text(Ui.L("Try it here", "Փորձեք այստեղ"), 11f, FontStyle.Bold, Ui.Ink, inner);
        tryTitle.Margin = new Padding(0, 0, 0, Ui.Px(2));
        body.Controls.Add(tryTitle);
        body.Controls.Add(Ui.Text(Ui.L("Type a word in the \"wrong\" language, then " + Ui.TwiceEn + ".",
                                       "Տպեք մի բառ «սխալ» լեզվով, ապա " + Ui.TwiceHy + "։"),
                                  9.5f, FontStyle.Regular, Ui.Muted, inner));
        TextBox practice = new TextBox();
        practice.Multiline = true;
        practice.Font = Ui.F(13f);
        practice.Width = inner;
        practice.Height = Ui.Px(64);
        practice.BorderStyle = BorderStyle.FixedSingle;
        practice.BackColor = Color.FromArgb(249, 250, 251);
        practice.Margin = new Padding(0, 0, 0, Ui.Px(12));
        body.Controls.Add(practice);

        if (!Fixer.HasLang(Fixer.LANG_HY) || !Fixer.HasLang(Fixer.LANG_EN))
            body.Controls.Add(MissingLayoutPanel(inner));

        body.Controls.Add(Ui.Text(Ui.L("Private: nothing you type is saved or sent anywhere. Only your last few typed words are kept in memory so they can be fixed.",
                                       "Գաղտնիություն․ ծրագիրը ոչինչ չի պահպանում և ոչ մի տեղ չի ուղարկում։ Այն միայն հիշում է վերջին տպածը, որպեսզի կարողանա ուղղել։"),
                                  8.5f, FontStyle.Regular, Color.FromArgb(107, 114, 128), inner));
        root.Controls.Add(body);

        // footer
        Panel footer = new Panel();
        footer.BackColor = Ui.Soft;
        footer.Width = W;
        footer.Height = Ui.Px(64);
        footer.Margin = Padding.Empty;

        chkStartup = new CheckBox();
        chkStartup.Text = Ui.L("Start automatically with Windows", "Ավտոմատ գործարկել Windows-ի հետ");
        chkStartup.Font = Ui.F(10f);
        chkStartup.AutoSize = true;
        chkStartup.Checked = installMode || Settings.StartWithWindows;
        chkStartup.Enabled = installMode || Installer.IsRunningInstalled;
        footer.Controls.Add(chkStartup);
        chkStartup.Location = new Point(Ui.Px(24), (footer.Height - chkStartup.PreferredSize.Height) / 2);

        Button go = Ui.Primary(installMode ? Ui.L("Install", "Տեղադրել") : Ui.L("Got it", "Լավ, հասկացա"));
        go.Click += delegate { OnGo(); };
        footer.Controls.Add(go);
        Size ps = go.PreferredSize;
        go.Size = ps;
        go.Location = new Point(W - ps.Width - Ui.Px(24), (footer.Height - ps.Height) / 2);
        AcceptButton = go;
        root.Controls.Add(footer);

        Controls.Add(root);
        ResumeLayout(true);
    }

    Control Examples(int width)
    {
        LayoutMap hy = Fixer.FindLang(Fixer.LANG_HY), en = Fixer.FindLang(Fixer.LANG_EN);
        if (hy == null || en == null) return null;

        TableLayoutPanel t = new TableLayoutPanel();
        t.ColumnCount = 3;
        t.AutoSize = true;
        t.BackColor = Ui.Soft;
        t.Padding = new Padding(Ui.Px(14), Ui.Px(8), Ui.Px(14), Ui.Px(8));
        t.Margin = new Padding(0, Ui.Px(4), 0, Ui.Px(4));
        t.MinimumSize = new Size(width, 0);
        string[] samples = { "Hello, how are you?", "Բարև, ինչպե՞ս ես" };
        foreach (string good in samples)
        {
            string wrong = Fixer.ConvertText(good);
            if (wrong == good) continue;
            Label w = Ui.Text(wrong, 12.5f, FontStyle.Strikeout, Ui.Bad, width / 2);
            Label a = Ui.Text("  →  ", 12.5f, FontStyle.Bold, Ui.Muted, width);
            Label g = Ui.Text(good, 12.5f, FontStyle.Bold, Ui.Good, width / 2);
            t.Controls.Add(w); t.Controls.Add(a); t.Controls.Add(g);
        }
        return t;
    }

    Control MissingLayoutPanel(int width)
    {
        FlowLayoutPanel p = new FlowLayoutPanel();
        p.FlowDirection = FlowDirection.TopDown;
        p.AutoSize = true;
        p.WrapContents = false;
        p.BackColor = Color.FromArgb(254, 243, 199);
        p.Padding = new Padding(Ui.Px(12), Ui.Px(8), Ui.Px(12), Ui.Px(8));
        p.Margin = new Padding(0, 0, 0, Ui.Px(12));
        p.MinimumSize = new Size(width, 0);
        string msg = !Fixer.HasLang(Fixer.LANG_HY)
            ? Ui.L("No Armenian keyboard is installed on this computer, so there is nothing to switch to yet.",
                   "Այս համակարգչում հայերեն ստեղնաշար տեղադրված չէ, ուստի դեռ փոխարկելու բան չկա։")
            : Ui.L("No English keyboard is installed on this computer.",
                   "Այս համակարգչում անգլերեն ստեղնաշար տեղադրված չէ։");
        p.Controls.Add(Ui.Text(msg, 9.5f, FontStyle.Regular, Color.FromArgb(120, 53, 15), width - Ui.Px(24)));
        LinkLabel add = new LinkLabel();
        add.Text = Ui.L("Open language settings, add the keyboard, then restart LayoutFixer",
                        "Բացել լեզվի կարգավորումները, ավելացնել ստեղնաշարը և վերագործարկել LayoutFixer-ը");
        add.AutoSize = true;
        add.MaximumSize = new Size(width - Ui.Px(24), 0);
        add.Font = Ui.F(9.5f, FontStyle.Bold);
        add.LinkClicked += delegate { try { Process.Start("ms-settings:regionlanguage"); } catch { } };
        p.Controls.Add(add);
        return p;
    }

    void OnGo()
    {
        if (installMode)
        {
            try
            {
                Installer.Install(chkStartup.Checked);
                InstallRequested = true;
                Close();
            }
            catch (Exception e)
            {
                MessageBox.Show(this, Ui.L("Could not install: ", "Չհաջողվեց տեղադրել՝ ") + e.Message, "LayoutFixer",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        else
        {
            Settings.FirstRunDone = true;
            if (chkStartup.Enabled) Settings.StartWithWindows = chkStartup.Checked;
            Close();
        }
    }
}

class SettingsForm : Form
{
    public SettingsForm()
    {
        Text = "LayoutFixer";
        Icon = Ui.LogoIcon(32, false);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.White;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = Ui.F(10f);
        Build();
    }

    void Build()
    {
        SuspendLayout();
        Controls.Clear();
        int W = Ui.Px(480);
        int inner = W - Ui.Px(48);

        FlowLayoutPanel root = new FlowLayoutPanel();
        root.FlowDirection = FlowDirection.TopDown;
        root.WrapContents = false;
        root.AutoSize = true;
        root.Margin = Padding.Empty;

        root.Controls.Add(Ui.Header(Ui.L("Settings", "Կարգավորումներ"), "LayoutFixer " + Program.VersionText, W,
            delegate { Settings.Lang = Ui.Hy ? "en" : "hy"; Build(); }));

        FlowLayoutPanel body = new FlowLayoutPanel();
        body.FlowDirection = FlowDirection.TopDown;
        body.WrapContents = false;
        body.AutoSize = true;
        body.Margin = Padding.Empty;
        body.Padding = new Padding(Ui.Px(24), Ui.Px(16), Ui.Px(24), Ui.Px(8));

        body.Controls.Add(Section(Ui.L("How to fix", "Ինչպես ուղղել"), inner));
        body.Controls.Add(Check(Ui.L("Double-tap Ctrl", "Երկու անգամ սեղմելով Ctrl"), Settings.DoubleCtrl,
                                delegate (bool v) { Settings.DoubleCtrl = v; }));
        CheckBox shift = Check(Ui.L("Double-tap Shift", "Երկու անգամ սեղմելով Shift"),
                               Settings.DoubleShift, delegate (bool v) { Settings.DoubleShift = v; });
        shift.Margin = new Padding(0, 0, 0, 0);
        body.Controls.Add(shift);
        Label shiftNote = Ui.Text(Ui.L("Pressing Shift 5 times opens Windows' Sticky Keys prompt.",
                                       "5 անգամ սեղմելիս Shift-ը բացում է Windows-ի Sticky Keys պատուհանը։"),
                                  8.5f, FontStyle.Regular, Color.FromArgb(107, 114, 128), inner - Ui.Px(60));
        shiftNote.Margin = new Padding(Ui.Px(18), 0, 0, Ui.Px(6));
        body.Controls.Add(shiftNote);
        body.Controls.Add(Check(Ui.L("Pause key", "Pause ստեղնով"), Settings.PauseKey,
                                delegate (bool v) { Settings.PauseKey = v; }));

        body.Controls.Add(Section(Ui.L("Options", "Ընտրանքներ"), inner));
        body.Controls.Add(Check(Ui.L("Show a small hint when text is fixed", "Ուղղելիս ցույց տալ փոքր հուշում"), Settings.ShowHint,
                                delegate (bool v) { Settings.ShowHint = v; }));
        CheckBox startup = Check(Ui.L("Start automatically with Windows", "Ավտոմատ գործարկել Windows-ի հետ"), Settings.StartWithWindows,
                                 delegate (bool v) { Settings.StartWithWindows = v; });
        startup.Enabled = Installer.IsRunningInstalled;
        body.Controls.Add(startup);

        if (Fixer.HasLang(Fixer.LANG_HY) && Fixer.HasLang(Fixer.LANG_RU))
        {
            body.Controls.Add(Section(Ui.L("Convert English text to", "Անգլերեն տեքստը փոխել՝"), inner));
            ComboBox target = new ComboBox();
            target.DropDownStyle = ComboBoxStyle.DropDownList;
            target.Font = Ui.F(10f);
            target.Width = Ui.Px(200);
            target.Items.Add(Ui.L("Armenian", "Հայերենի"));
            target.Items.Add(Ui.L("Russian", "Ռուսերենի"));
            target.SelectedIndex = Settings.EnglishTarget == Fixer.LANG_RU ? 1 : 0;
            target.SelectedIndexChanged += delegate { Settings.EnglishTarget = target.SelectedIndex == 1 ? Fixer.LANG_RU : Fixer.LANG_HY; };
            target.Margin = new Padding(0, 0, 0, Ui.Px(8));
            body.Controls.Add(target);
        }

        LinkLabel guide = new LinkLabel();
        guide.Text = Ui.L("Open the guide and practice", "Բացել ուղեցույցը և փորձել");
        guide.Font = Ui.F(10f, FontStyle.Bold);
        guide.AutoSize = true;
        guide.Margin = new Padding(0, Ui.Px(12), 0, Ui.Px(8));
        guide.LinkClicked += delegate { Program.Tray.ShowWelcome(); };
        body.Controls.Add(guide);

        Label copy = Ui.Text("© 2026 David Stepanian · MIT License", 8.5f, FontStyle.Regular, Color.FromArgb(107, 114, 128), inner);
        copy.Margin = new Padding(0, Ui.Px(4), 0, Ui.Px(4));
        body.Controls.Add(copy);
        root.Controls.Add(body);

        Panel footer = new Panel();
        footer.BackColor = Ui.Soft;
        footer.Width = W;
        footer.Height = Ui.Px(60);
        footer.Margin = Padding.Empty;

        Button close = Ui.Primary(Ui.L("Close", "Փակել"));
        close.Click += delegate { Close(); };
        footer.Controls.Add(close);
        close.Size = close.PreferredSize;
        close.Location = new Point(W - close.Width - Ui.Px(24), (footer.Height - close.Height) / 2);
        AcceptButton = close;
        CancelButton = close;

        if (Installer.IsRunningInstalled)
        {
            Button un = Ui.Secondary(Ui.L("Uninstall", "Ապատեղադրել"));
            un.Click += delegate { Program.Tray.UninstallAndExit(this); };
            footer.Controls.Add(un);
            un.Size = un.PreferredSize;
            un.Location = new Point(Ui.Px(24), (footer.Height - un.Height) / 2);
        }
        root.Controls.Add(footer);

        Controls.Add(root);
        ResumeLayout(true);
    }

    Label Section(string text, int width)
    {
        Label l = Ui.Text(text, 9.5f, FontStyle.Bold, Ui.Muted, width);
        l.Margin = new Padding(0, Ui.Px(8), 0, Ui.Px(4));
        return l;
    }

    CheckBox Check(string text, bool value, Action<bool> onChange)
    {
        CheckBox c = new CheckBox();
        c.Text = text;
        c.Font = Ui.F(10f);
        c.AutoSize = true;
        c.Checked = value;
        c.Margin = new Padding(0, 0, 0, Ui.Px(4));
        c.CheckedChanged += delegate { onChange(c.Checked); };
        return c;
    }
}

class TrayApp : ApplicationContext
{
    NotifyIcon tray;
    Icon iconOn, iconOff;
    WelcomeForm welcome;
    SettingsForm settings;
    readonly bool installMode;

    public TrayApp(bool installMode, bool justInstalled)
    {
        this.installMode = installMode;
        Ui.Invoker = new Control();
        IntPtr force = Ui.Invoker.Handle; // create the handle on the UI thread

        Fixer.Fixed = delegate (LayoutMap from, LayoutMap to, Point p, FixKind kind)
        {
            string langs = from.ShortName + "  →  " + to.ShortName;
            string text; int ms;
            if (kind == FixKind.Replaced)
            {
                if (!Settings.ShowHint) return;
                text = "✓  " + langs; ms = 1300;
            }
            else if (kind == FixKind.CopiedReadOnly)
            {
                // always shown: the person needs to know the result is on the clipboard
                text = "✓  " + langs + "   " + Ui.L("Copied - paste with Ctrl+V", "Պատճենվեց՝ տեղադրեք Ctrl+V-ով");
                ms = 3500;
            }
            else
            {
                text = "✓  " + Ui.L("Copied text fixed: ", "Պատճենված տեքստն ուղղվեց՝ ") + langs + "   " + Ui.L("paste with Ctrl+V", "տեղադրեք Ctrl+V-ով");
                ms = 3500;
            }
            try { Ui.Invoker.BeginInvoke((Action)delegate { HintForm.ShowAt(text, p, ms); }); } catch { }
        };

        if (installMode)
        {
            // running from Downloads etc.: show the welcome with an Install button, no tray yet
            welcome = new WelcomeForm(true);
            welcome.FormClosed += delegate
            {
                if (welcome.InstallRequested) Program.LaunchInstalledAndExit();
                else ExitThread();
            };
            welcome.Show();
            return;
        }

        int small = SystemInformation.SmallIconSize.Width;
        iconOn = Ui.LogoIcon(small, false);
        iconOff = Ui.LogoIcon(small, true);
        tray = new NotifyIcon();
        tray.Icon = iconOn;
        tray.Visible = true;
        tray.MouseClick += delegate (object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowSettings(); };
        RefreshTexts();
        Settings.Changed += delegate { Ui.Invoker.BeginInvoke((Action)RefreshTexts); };

        if (justInstalled)
            tray.ShowBalloonTip(10000, Ui.L("LayoutFixer is running", "LayoutFixer-ն աշխատում է"),
                Ui.L("To fix text typed in the wrong language, " + Ui.TwiceEn + ". The icon is near the clock (it may be under ^).",
                     "Սխալ լեզվով տպածն ուղղելու համար " + Ui.TwiceHy + "։ Պատկերակը ժամացույցի մոտ է (կարող է լինել ^ նշանի տակ)։"),
                ToolTipIcon.Info);
        else if (!Settings.FirstRunDone)
            ShowWelcome();
    }

    void RefreshTexts()
    {
        if (tray == null) return;
        string tip = Fixer.Enabled
            ? Ui.L("LayoutFixer - " + Ui.TwiceEn + " to fix", "LayoutFixer - " + Ui.TwiceHy + "՝ ուղղելու համար")
            : Ui.L("LayoutFixer - paused", "LayoutFixer - դադարեցված է");
        tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        tray.Icon = Fixer.Enabled ? iconOn : iconOff;

        ContextMenuStrip menu = new ContextMenuStrip();
        menu.Font = Ui.F(10f);
        ToolStripItem guide = menu.Items.Add(Ui.L("How to use", "Ինչպես օգտագործել"), null, delegate { ShowWelcome(); });
        menu.Items.Add(Ui.L("Fix copied text", "Ուղղել պատճենված տեքստը"), null, delegate { Fixer.FixClipboard(); });
        menu.Items.Add(Ui.L("Settings", "Կարգավորումներ"), null, delegate { ShowSettings(); });
        menu.Items.Add(Fixer.Enabled ? Ui.L("Pause", "Դադարեցնել") : Ui.L("Resume", "Վերսկսել"), null,
            delegate { Fixer.Enabled = !Fixer.Enabled; RefreshTexts(); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Ui.L("Exit", "Դուրս գալ"), null, delegate { Quit(); });
        ContextMenuStrip old = tray.ContextMenuStrip;
        tray.ContextMenuStrip = menu;
        if (old != null) old.Dispose();
    }

    public void ShowWelcome()
    {
        if (welcome == null || welcome.IsDisposed)
        {
            welcome = new WelcomeForm(false);
            welcome.FormClosed += delegate { RefreshTexts(); };
            welcome.Show();
        }
        welcome.Activate();
    }

    public void ShowSettings()
    {
        if (settings == null || settings.IsDisposed)
        {
            settings = new SettingsForm();
            settings.FormClosed += delegate { RefreshTexts(); };
            settings.Show();
        }
        settings.Activate();
    }

    public void UninstallAndExit(IWin32Window owner)
    {
        if (MessageBox.Show(owner, Ui.L("Remove LayoutFixer from this computer?", "Հեռացնե՞լ LayoutFixer-ը այս համակարգչից"),
                "LayoutFixer", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        Installer.Uninstall();
        MessageBox.Show(owner, Ui.L("LayoutFixer was removed.", "LayoutFixer-ը հեռացվեց։"), "LayoutFixer");
        Quit();
    }

    public void Quit()
    {
        if (tray != null) { tray.Visible = false; tray.Dispose(); }
        Fixer.RemoveHooks();
        ExitThread();
    }
}
