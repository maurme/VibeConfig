using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

static class Program
{
    [STAThread]
    static void Main()
    {
        AppBrand.SetIdentity();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}

static class AppBrand
{
    [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern int SetCurrentProcessExplicitAppUserModelID(string appId);
    public static void SetIdentity()
    {
        try { SetCurrentProcessExplicitAppUserModelID("Hoshinima.VibeConfig"); } catch { }
    }
    public static Icon LoadIcon(int size)
    {
        using (Stream stream = typeof(AppBrand).Assembly.GetManifestResourceStream("VibeConfig.Icon"))
        {
            if (stream != null)
                using (var icon = new Icon(stream, size, size)) return (Icon)icon.Clone();
        }
        return System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    }
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
    static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    public static void ApplyWindowIcons(Form form, Icon small, Icon large)
    {
        if (!form.IsHandleCreated) return;
        if (small != null) SendMessage(form.Handle, 0x0080, IntPtr.Zero, small.Handle);
        if (large != null) SendMessage(form.Handle, 0x0080, new IntPtr(1), large.Handle);
    }
}

sealed class MainForm : Form
{
    Icon brandSmall, brandLarge;
    readonly string root = AppDomain.CurrentDomain.BaseDirectory;
    readonly TextBox gameBox = new TextBox();
    readonly Panel gameFrame = new Panel();
    readonly Panel fpsTrack = new BufferedPage();
    readonly SkinButton browse = new SkinButton();
    readonly Label pathLabel = new HudLabel();
    string GamePath { get { return gameBox.Text.Trim().TrimEnd('\\'); } }
    readonly CheckBox[] boxes;
    readonly Label status = new HudLabel();
    readonly Label title = new HudLabel();
    readonly Label subtitle = new HudLabel();
    readonly Label locDesc = new HudLabel();
    readonly Panel[] pages = new Panel[7];
    readonly SkinButton[] nav = new SkinButton[7];
    readonly Label[] pageDesc = new Label[7];
    readonly string[] sections =
    {
        "Производительность",
        "Графика",
        "Интерфейс",
        "Локализация и HUD",
        "Бинды",
        "Эффекты",
        "Программа"
    };
    int openSection;
    readonly SkinButton repair = new SkinButton();
    readonly SkinButton rollback = new SkinButton();
    readonly SkinButton install = new SkinButton();
    readonly SkinButton clearModules = new SkinButton();
    readonly Label moduleSummary = new HudLabel();
    readonly SkinButton updateButton = new SkinButton();
    readonly System.Windows.Forms.Timer updateTimer = new System.Windows.Forms.Timer();
    bool updateAvailable, updateProbeRunning, updateBusy;
    readonly System.Windows.Forms.Timer operationDoneTimer = new System.Windows.Forms.Timer();
    bool fileOperationBusy;
    readonly SkinButton themeButton = new SkinButton();
    readonly Panel left = new BufferedPage();
    readonly Panel right = new BufferedPage();
    readonly Panel locPanel = new HudPanel();
    readonly SkinCombo locScheme = new SkinCombo();
    readonly SkinCheck locStages = new SkinCheck();
    readonly SkinRadio locEquipText = new SkinRadio();
    readonly SkinRadio locEquipIcons = new SkinRadio();
    readonly SkinCheck locWeaponIcons = new SkinCheck();
    readonly SkinCheck locEngineFont = new SkinCheck();
    readonly SkinCheck locGroupDim = new SkinCheck();
    readonly SkinCheck locAltShadow = new SkinCheck();
    readonly string[] locSchemeIds = { "hoshinima", "vanilla", "original", "greyscale", "turquoise", "darkblue", "egirl", "lazer-green", "lazer-grey", "lazer-dark", "writch" };
    readonly string[] locSchemeNames =
    {
        "HOSHINIMA",
        "Vanilla, зелёный и красный",
        "Original, синий и оранжевый",
        "Greyscale",
        "Бирюза и пурпур",
        "Тёмно-синий и тёмно-красный",
        "E-girl",
        "Lazer, зелёный и красный",
        "Lazer, серый и белый",
        "Lazer, тёмно-синий и тёмно-красный",
        "Writch, иконки"
    };
    readonly string[] keys = { "perf", "gfx", "login", "ui", "loc", "bind", "fx" };
    readonly string[] titles =
    {
        "Производительность",
        "Графика",
        "Чёрный экран входа",
        "Прозрачный интерфейс",
        "Локализация и HUD",
        "Дополнительные бинды",
        "Без вспышки и рэгдоллов"
    };
    readonly string[] hints =
    {
        "Стриминг выключен. FPS, память и GC выбираются ниже",
        "Набор графики и уровень качества внутри него",
        "Чёрный вход, нового персонажа создать нельзя",
        "Прозрачные панели и экран экипировки",
        "Нажмите, чтобы открыть настройки",
        "Автобег, удержание приседа, выглядывания и прицела",
        "Вспышка, частицы, гильзы и рэгдоллы выключены"
    };
    readonly SkinRadio ram16 = new SkinRadio();
    readonly SkinRadio ram32 = new SkinRadio();
    readonly SkinRadio gc60 = new SkinRadio();
    readonly SkinRadio gc0 = new SkinRadio();
    readonly SkinRadio fpsUnlock = new SkinRadio();
    readonly SkinRadio fpsCustom = new SkinRadio();
    readonly TrackBar fpsSlider = new TrackBar();
    readonly Label fpsValue = new HudLabel();
    readonly TextBox fpsEdit = new TextBox();
    bool fpsEditing;
    bool fpsEditCancel;
    readonly SkinCombo gfxPack = new SkinCombo();
    readonly QualitySteps gfxQuality = new QualitySteps();
    readonly Label gfxQualityLabel = new HudLabel();
    readonly Label gfxFixedQuality = new HudLabel();
    readonly string[] gfxPackIds = { "hoshinima", "flaws", "lazer-mix", "lazer-low", "lazer-high", "writch" };
    readonly string[] gfxPackNames =
    {
        "HOSHINIMA — low poly",
        "Flaws",
        "Lazer Mix",
        "Lazer Low",
        "Lazer High",
        "Writch"
    };
    readonly string[] gfxQualityNames =
    {
        "Минимальная",
        "Низкая",
        "Средняя",
        "Высокая",
        "Максимум"
    };
    readonly Label presetLabel = new HudLabel();
    readonly SkinCombo presetBox = new SkinCombo();
    readonly SkinButton savePreset = new SkinButton();
    readonly SkinButton deletePreset = new SkinButton();
    const string BuiltinPreset = "HOSHINIMA";
    const string CustomPreset = "Свой набор";
    bool applyingPreset;
    bool presetDirty;
    Look look = Look.ById("normal");
    bool aurora;
    readonly System.Windows.Forms.Timer rainTimer = new System.Windows.Forms.Timer();
    readonly Stopwatch rainClock = new Stopwatch();
    readonly Font rainFont = new Font("Consolas", 10, FontStyle.Regular);
    Bitmap rainFrame;
    double rainFrameSeconds = -1;
    readonly Dictionary<string, Color> customColors = new Dictionary<string, Color>();

    public MainForm()
    {
        Text = "VibeConfig";
        try
        {
            brandSmall = AppBrand.LoadIcon(16);
            brandLarge = AppBrand.LoadIcon(32);
            Icon = brandLarge;
            HandleCreated += (s, e) => AppBrand.ApplyWindowIcons(this, brandSmall, brandLarge);
            Shown += (s, e) => AppBrand.ApplyWindowIcons(this, brandSmall, brandLarge);
            Disposed += (s, e) => { if (brandSmall != null) brandSmall.Dispose(); if (brandLarge != null) brandLarge.Dispose(); };
        }
        catch { }
        Width = 1080;
        Height = 860;
        MinimumSize = new Size(980, 760);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10);
        DoubleBuffered = true;

        title.Text = "VibeConfig";
        title.Font = new Font("Segoe UI", 22, FontStyle.Bold);
        title.Left = 28;
        title.Top = 22;
        title.AutoSize = true;
        subtitle.Text = "Слева раздел, справа его настройки и описание";
        subtitle.Left = 30;
        subtitle.Top = 64;
        subtitle.AutoSize = true;

        pathLabel.Text = "Папка игры";
        pathLabel.Left = 30;
        pathLabel.Top = 98;
        pathLabel.AutoSize = true;
        gameFrame.Left = 24;
        gameFrame.Top = 120;
        gameFrame.Width = 760;
        gameFrame.Height = 32;
        gameFrame.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        gameFrame.Paint += (s, e) => PaintField(gameFrame, e);
        gameFrame.Resize += (s, e) => Skin.Clip(gameFrame);
        gameBox.Left = 10;
        gameBox.Top = 6;
        gameBox.Width = 740;
        gameBox.Height = 22;
        gameBox.BorderStyle = BorderStyle.None;
        gameBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        gameBox.Text = LoadGamePath();
        gameFrame.Controls.Add(gameBox);
        browse.Text = "Обзор";
        browse.Width = 110;
        browse.Height = 28;
        browse.Top = 120;
        browse.FlatStyle = FlatStyle.Flat;
        browse.FlatAppearance.BorderSize = 0;
        browse.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        browse.Click += (s, e) => BrowseGame();

        presetLabel.Text = "Пресет";
        presetLabel.Left = 30;
        presetLabel.Top = 158;
        presetLabel.AutoSize = true;
        presetBox.Left = 24;
        presetBox.Top = 180;
        presetBox.Width = 280;
        presetBox.Height = 30;
        presetBox.DropDownStyle = ComboBoxStyle.DropDownList;
        presetBox.SelectedIndexChanged += (s, e) => OnPresetSelected();
        savePreset.Text = "Сохранить";
        savePreset.Left = 316;
        savePreset.Top = 178;
        savePreset.Width = 120;
        savePreset.Height = 30;
        savePreset.FlatStyle = FlatStyle.Flat;
        savePreset.FlatAppearance.BorderSize = 0;
        savePreset.Click += (s, e) => SaveCurrentPreset();
        deletePreset.Text = "Удалить";
        deletePreset.Left = 444;
        deletePreset.Top = 178;
        deletePreset.Width = 110;
        deletePreset.Height = 30;
        deletePreset.FlatStyle = FlatStyle.Flat;
        deletePreset.FlatAppearance.BorderSize = 0;
        deletePreset.Click += (s, e) => DeleteSelectedPreset();

        themeButton.Text = "Персонализация";
        themeButton.Width = 160;
        themeButton.Height = 36;
        themeButton.FlatStyle = FlatStyle.Flat;
        themeButton.FlatAppearance.BorderSize = 0;
        themeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        themeButton.Click += (s, e) => OpenPersonalization();

        left.Left = 24;
        left.Top = 222;
        left.Width = 220;
        left.Height = 470;
        left.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;

        boxes = new CheckBox[titles.Length];
        for (int i = 0; i < titles.Length; i++)
        {
            boxes[i] = new SkinCheck();
            boxes[i].Text = titles[i];
            boxes[i].Checked = true;
            boxes[i].Tag = i;
            boxes[i].CheckedChanged += (s, e) =>
            {
                UpdateModuleControls();
                MarkCustomIfNeeded();
            };
        }
        boxes[1].CheckedChanged += (s, e) => UpdateGraphicsEnabled();

        for (int i = 0; i < sections.Length; i++)
        {
            int section = i;
            nav[i] = new SkinButton();
            nav[i].Text = sections[i];
            nav[i].Left = 8;
            nav[i].Top = 8 + i * 46;
            nav[i].Width = 204;
            nav[i].Height = 40;
            nav[i].Click += (s, e) => OpenSection(section);
            left.Controls.Add(nav[i]);
        }

        clearModules.Left = 8;
        clearModules.Top = 334;
        clearModules.Width = 204;
        clearModules.Height = 32;
        clearModules.Click += (s, e) => ToggleAllModules();
        left.Controls.Add(clearModules);
        moduleSummary.Left = 8;
        moduleSummary.Top = 374;
        moduleSummary.Width = 204;
        moduleSummary.Height = 24;
        moduleSummary.TextAlign = ContentAlignment.MiddleCenter;
        left.Controls.Add(moduleSummary);

        right.Left = 260;
        right.Top = 222;
        right.Width = 774;
        right.Height = 470;
        right.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        BuildPages();

        install.Text = "Установить выбранное";
        install.Accent = true;
        install.Left = 24;
        install.Top = 596;
        install.Width = 240;
        install.Height = 42;
        install.FlatStyle = FlatStyle.Flat;
        install.FlatAppearance.BorderSize = 0;
        install.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        install.Click += (s, e) => Install();

        rollback.Text = "Откатить изменения VibeConfig";
        rollback.Height = install.Height;
        rollback.Anchor = install.Anchor;
        rollback.Click += (s, e) => ChangeFiles(true);

        repair.Text = "Восстановить оригинальные файлы (Repair)";
        repair.Height = install.Height;
        repair.Anchor = install.Anchor;
        repair.Click += (s, e) => OpenRepair();

        updateButton.Text = "Обновить";
        updateButton.Accent = true;
        updateButton.Visible = false;
        updateButton.Top = 596;
        updateButton.Width = 220;
        updateButton.Height = 42;
        updateButton.FlatStyle = FlatStyle.Flat;
        updateButton.FlatAppearance.BorderSize = 0;
        updateButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        updateButton.Click += (s, e) => CheckUpdate();

        status.Left = deletePreset.Right + 16;
        status.Top = deletePreset.Top;
        status.Height = deletePreset.Height;
        status.TextAlign = ContentAlignment.MiddleLeft;
        status.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

        Controls.Add(title);
        Controls.Add(subtitle);
        Controls.Add(pathLabel);
        Controls.Add(gameFrame);
        Controls.Add(browse);
        Controls.Add(presetLabel);
        Controls.Add(presetBox);
        Controls.Add(savePreset);
        Controls.Add(deletePreset);
        Controls.Add(themeButton);
        Controls.Add(left);
        Controls.Add(right);
        right.Paint += (s, e) => PaintCard(right, e);
        right.Resize += (s, e) => Skin.Clip(right);
        left.Paint += (s, e) => PaintCard(left, e);
        left.Resize += (s, e) => Skin.Clip(left);
        Controls.Add(install);
        Controls.Add(rollback);
        Controls.Add(repair);
        Controls.Add(updateButton);
        Controls.Add(status);

        Resize += (s, e) => LayoutChrome();
        LayoutChrome();
        LoadLook();
        ApplyTheme();
        EnsureBuiltinPreset();
        RefreshPresetList(LoadLastPreset());
        UpdateGraphicsHint();
        UpdateGraphicsEnabled();
        UpdateModuleControls();
        OpenSection(0);
        Shown += (s, e) =>
        {
            Skin.WindowLook(this, look.Id == "hoshinima");
            UpdateRain();
            RecoverInterrupted();
            updateTimer.Interval = 180000;
            updateTimer.Tick += (sender, args) => ProbeUpdate();
            updateTimer.Start();
            ProbeUpdate();
        };
        operationDoneTimer.Interval = 3000;
        operationDoneTimer.Tick += (s, e) =>
        {
            operationDoneTimer.Stop();
            ResetOperationLabels();
        };
        FormClosed += (s, e) =>
        {
            updateTimer.Stop(); updateTimer.Dispose();
            operationDoneTimer.Stop(); operationDoneTimer.Dispose();
        };
        rainTimer.Interval = 40;
        rainTimer.Tick += (s, e) => {
            rainFrameSeconds = -1;
            InvalidateHudBackground();
        };
        VisibleChanged += (s, e) => UpdateRain();
        Resize += (s, e) => UpdateRain();
        Disposed += (s, e) => { rainTimer.Dispose(); rainFont.Dispose(); if (rainFrame != null) rainFrame.Dispose(); };
    }

    void LayoutChrome()
    {
        themeButton.Left = ClientSize.Width - themeButton.Width - 24;
        themeButton.Top = 28;
        browse.Left = ClientSize.Width - browse.Width - 24;
        gameFrame.Width = browse.Left - gameFrame.Left - 12;
        gameBox.Width = gameFrame.Width - 20;
        left.Height = ClientSize.Height - 308;
        left.Width = 220;
        foreach (Control navButton in left.Controls)
            navButton.Width = left.Width - 16;
        right.Left = 260;
        right.Width = ClientSize.Width - 284;
        right.Height = left.Height;
        for (int i = 0; i < pages.Length; i++)
        {
            if (pages[i] == null) continue;
            pages[i].Width = right.Width - 4;
            pages[i].Height = right.Height - 4;
            if (pageDesc[i] != null)
                pageDesc[i].Width = pages[i].Width - 36;
        }
        locScheme.Width = Math.Max(220, locPanel.Width - 40);
        gfxQuality.Width = Math.Max(100, right.Width - 40);
        gfxFixedQuality.Width = gfxQuality.Width;
        locDesc.Width = Math.Max(220, locPanel.Width - 40);
        locDesc.Top = 384;
        fpsTrack.Width = Math.Max(180, right.Width - 180);
        fpsValue.Left = fpsTrack.Left + fpsTrack.Width + 8;
        fpsEdit.Left = fpsValue.Left;
        install.Top = ClientSize.Height - 62;
        rollback.Top = repair.Top = updateButton.Top = install.Top;
        const int gap = 8;
        int available = ClientSize.Width - 2 * install.Left - (updateAvailable ? 3 : 2) * gap;
        install.Width = available * (updateAvailable ? 20 : 28) / 100;
        rollback.Left = install.Right + gap;
        rollback.Width = available * (updateAvailable ? 26 : 32) / 100;
        repair.Left = rollback.Right + gap;
        repair.Width = updateAvailable ? available * 34 / 100 : ClientSize.Width - repair.Left - install.Left;
        updateButton.Left = repair.Right + gap;
        updateButton.Width = Math.Max(0, ClientSize.Width - updateButton.Left - install.Left);
        status.Width = ClientSize.Width - status.Left - 24;
    }

    void ApplyTheme()
    {
        Color back = LookColor("back", look.Back);
        Color panel = look.Panel;
        Color text = LookColor("text", look.Text);
        Color mute = LookColor("mute", look.Mute);
        Color accent = LookColor("accent", look.Accent);
        Color card = look.Card;
        Color field = look.Field;
        Color hover = LookColor("hover", look.Hover);
        Color press = LookColor("press", look.Press);

        Font ui = new Font(look.FontName, 10);
        Font = ui;
        ApplyFont(this, ui);
        bool hud = look.Id == "hoshinima";
        title.Font = new Font(hud ? "Bahnschrift" : look.FontName, 22, FontStyle.Bold);
        title.Text = hud ? "HOSHINIMA // HUD" : "VibeConfig";
        subtitle.Text = hud ? "CONFIG CONTROL / APB RELOADED" : "Слева раздел, справа его настройки и описание";
        Skin.WindowLook(this, hud);

        BackColor = back;
        ForeColor = text;
        title.BackColor = subtitle.BackColor = status.BackColor = pathLabel.BackColor = presetLabel.BackColor = back;
        title.ForeColor = text;
        subtitle.ForeColor = mute;
        status.ForeColor = mute;
        left.BackColor = card;
        moduleSummary.BackColor = card;
        moduleSummary.ForeColor = mute;
        right.BackColor = panel;
        locDesc.ForeColor = mute;
        for (int i = 0; i < pageDesc.Length; i++)
            if (pageDesc[i] != null) pageDesc[i].ForeColor = mute;

        themeButton.Text = "Персонализация";
        StyleButton(themeButton, card, text, hover, press);
        StyleButton(browse, card, text, hover, press);
        StyleButton(repair, card, text, hover, press);
        StyleButton(rollback, card, text, hover, press);
        StyleButton(updateButton, card, text, hover, press);
        StyleButton(savePreset, card, text, hover, press);
        StyleButton(deletePreset, card, text, hover, press);
        pathLabel.ForeColor = mute;
        presetLabel.ForeColor = mute;
        gameFrame.BackColor = field;
        gameBox.BackColor = field;
        gameBox.ForeColor = text;
        gameBox.BorderStyle = BorderStyle.None;
        presetBox.BackColor = field;
        presetBox.ForeColor = text;
        gfxPack.BackColor = field;
        gfxPack.ForeColor = text;
        gfxQuality.BackColor = field;
        gfxQuality.ForeColor = text;
        install.BackColor = accent;
        install.ForeColor = Color.White;
        install.FlatAppearance.MouseOverBackColor = hover;
        install.FlatAppearance.MouseDownBackColor = press;

        foreach (Control navButton in left.Controls)
        {
            var button = navButton as SkinButton;
            if (button == null) continue;
            button.Accent = button == nav[openSection];
            StyleButton(button, card, text, hover, press);
        }
        for (int i = 0; i < pages.Length; i++)
        {
            if (pages[i] == null) continue;
            pages[i].BackColor = panel;
            ThemeChildren(pages[i], panel, field, text, mute);
        }
        fpsEdit.BackColor = field;
        fpsEdit.ForeColor = text;
        Skin.Set(back, panel, card, field, text, mute, accent, LookColor("line", look.Line), hover, press, look.Square, hud);
        rainFrameSeconds = -1;
        StyleCombo(presetBox);
        StyleCombo(gfxPack);
        StyleCombo(locScheme);
        RefreshSkin(this);
        UpdateRain();
        Invalidate();
    }

    void StyleCombo(ComboBox combo)
    {
        combo.FlatStyle = FlatStyle.Flat;
        combo.DrawMode = DrawMode.OwnerDrawFixed;
        combo.ItemHeight = 22;
        combo.DrawItem -= DrawComboItem;
        combo.DrawItem += DrawComboItem;
    }

    void DrawComboItem(object sender, DrawItemEventArgs e)
    {
        var combo = (ComboBox)sender;
        if (e.Index < 0) return;
        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        Color back = selected ? Skin.Accent : Skin.Field;
        Color text = selected ? Color.White : Skin.Text;
        using (var brush = new SolidBrush(back))
            e.Graphics.FillRectangle(brush, e.Bounds);
        TextRenderer.DrawText(e.Graphics, combo.Items[e.Index].ToString(), combo.Font, e.Bounds, text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
    }

    void RefreshSkin(Control parent)
    {
        if (parent is SkinButton || parent is SkinCombo || parent == gameFrame || parent == right || parent == left)
            Skin.Clip(parent);
        parent.Invalidate();
        foreach (Control child in parent.Controls) RefreshSkin(child);
    }

    void InvalidateHudBackground()
    {
        Invalidate();
        left.Invalidate();
        if (pages[openSection] != null) pages[openSection].Invalidate();
        InvalidateHudChildren(this);
    }

    void InvalidateHudChildren(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            if (!child.Visible) continue;
            if (child is HudLabel || child is SkinButton || child is SkinCheck || child is SkinRadio || child is HudPanel || child == fpsTrack)
                child.Invalidate();
            if (child.HasChildren) InvalidateHudChildren(child);
        }
    }

    void PaintField(Panel panel, PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(panel.Parent != null ? panel.Parent.BackColor : Skin.Back);
        Rectangle bounds = new Rectangle(0, 0, panel.Width - 1, panel.Height - 1);
        using (var path = Skin.Round(bounds, Skin.Radius))
        using (var brush = new SolidBrush(Skin.Field))
        using (var pen = new Pen(Skin.Line))
        {
            e.Graphics.FillPath(brush, path);
            e.Graphics.DrawPath(pen, path);
        }
    }

    void PaintFpsTrack(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (!PaintHudControlBackground(fpsTrack, e.Graphics))
            e.Graphics.Clear(fpsTrack.Parent != null ? fpsTrack.Parent.BackColor : Skin.Panel);
        int y = fpsTrack.Height / 2;
        int leftX = 8;
        int rightX = fpsTrack.Width - 8;
        using (var pen = new Pen(Skin.Line, 4))
            e.Graphics.DrawLine(pen, leftX, y, rightX, y);
        float t = (fpsSlider.Value - fpsSlider.Minimum) / (float)(fpsSlider.Maximum - fpsSlider.Minimum);
        int x = leftX + (int)((rightX - leftX) * t);
        Color fill = fpsTrack.Enabled ? Skin.Accent : Skin.Mute;
        using (var pen = new Pen(fill, 4))
            e.Graphics.DrawLine(pen, leftX, y, x, y);
        using (var brush = new SolidBrush(fill))
            e.Graphics.FillEllipse(brush, x - 7, y - 7, 14, 14);
    }

    void SetFpsFromTrack(int x)
    {
        if (!boxes[0].Checked || !fpsCustom.Checked || !fpsTrack.Enabled) return;
        int leftX = 8;
        int rightX = Math.Max(leftX + 1, fpsTrack.Width - 8);
        float t = (x - leftX) / (float)(rightX - leftX);
        if (t < 0) t = 0;
        if (t > 1) t = 1;
        int fps = fpsSlider.Minimum + (int)Math.Round(t * (fpsSlider.Maximum - fpsSlider.Minimum));
        fpsSlider.Value = fps;
        fpsTrack.Invalidate();
    }

    void PaintCard(Panel panel, PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (var background = new SolidBrush(panel.Parent != null ? panel.Parent.BackColor : Skin.Back))
            e.Graphics.FillRectangle(background, panel.ClientRectangle);
        Rectangle bounds = new Rectangle(0, 0, panel.Width - 1, panel.Height - 1);
        using (var path = Skin.Round(bounds, Skin.Radius))
        using (var brush = new SolidBrush(panel.BackColor))
        using (var pen = new Pen(Skin.Line))
        {
            e.Graphics.FillPath(brush, path);
            if (look.Id == "hoshinima" && aurora && panel == left)
            {
                GraphicsState saved = e.Graphics.Save();
                e.Graphics.SetClip(path, CombineMode.Intersect);
                PaintRainLayer(panel, e.Graphics);
                e.Graphics.Restore(saved);
            }
            e.Graphics.DrawPath(pen, path);
        }
    }

    Color LookColor(string key, Color fallback)
    {
        Color value;
        return customColors.TryGetValue(key, out value) ? value : fallback;
    }

    void StyleButton(Button button, Color back, Color text, Color hover, Color press)
    {
        button.BackColor = back;
        button.ForeColor = text;
        button.FlatAppearance.MouseOverBackColor = hover;
        button.FlatAppearance.MouseDownBackColor = press;
        button.FlatAppearance.BorderSize = look.Square ? 1 : 0;
        button.FlatAppearance.BorderColor = LookColor("line", look.Line);
    }

    void ApplyFont(Control parent, Font font)
    {
        foreach (Control child in parent.Controls)
        {
            if (child != title && !(child is Label && "title".Equals(child.Tag))) child.Font = font;
            if (child.HasChildren) ApplyFont(child, font);
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        if (look.Id == "hoshinima")
        {
            if (aurora) PaintRainLayer(this, e.Graphics);
            using (var pen = new Pen(Color.FromArgb(150, LookColor("accent", look.Accent))))
                e.Graphics.DrawLine(pen, 26, 86, Math.Max(26, ClientSize.Width - 26), 86);
            return;
        }
        if (!aurora) return;
        Color accent = LookColor("accent", look.Accent);
        Color back = LookColor("back", look.Back);
        using (var brush = new SolidBrush(Color.FromArgb(38, accent)))
            e.Graphics.FillEllipse(brush, -80, -60, 280, 220);
        using (var brush = new SolidBrush(Color.FromArgb(28, look.Line)))
            e.Graphics.FillEllipse(brush, Width - 260, Height - 220, 320, 240);
        using (var brush = new SolidBrush(Color.FromArgb(22, accent)))
            e.Graphics.FillEllipse(brush, Width / 2 - 40, 40, 180, 140);
        using (var pen = new Pen(Color.FromArgb(30, back)))
            e.Graphics.DrawEllipse(pen, 40, Height - 180, 160, 120);
    }

    void UpdateRain()
    {
        if (IsDisposed || Disposing) return;
        bool active = look.Id == "hoshinima" && aurora && Visible && WindowState != FormWindowState.Minimized;
        if (active) { rainClock.Start(); rainTimer.Start(); }
        else { rainTimer.Stop(); rainClock.Stop(); }
    }

    void PaintRain(Graphics g, Size size, int seed)
    {
        if (size.Width < 16 || size.Height < 16) return;
        const string glyphs = "0123456789ABCDEF:/<>[]{}+-";
        const int step = 17, tail = 12;
        double seconds = rainFrameSeconds;
        Color red = LookColor("accent", look.Accent);
        for (int i = 0; i < Math.Min(27, size.Width / 37); i++)
        {
            int x = 9 + i * 37 + (i * 13 + seed) % 14;
            double speed = 39 + (i * 17 + seed) % 54;
            int cycle = size.Height + tail * step;
            float head = (float)((seconds * speed + (i * 79 + seed * 29)) % cycle);
            for (int j = 0; j < tail; j++)
            {
                float y = head - j * step;
                if (y < -step || y > size.Height) continue;
                int alpha = j == 0 ? 104 : Math.Max(3, 67 - j * 6);
                int glyph = (int)(Math.Floor((seconds * speed + i * 79 + seed * 29) / step) - j + 1000 + i * 7) % glyphs.Length;
                using (var brush = new SolidBrush(Color.FromArgb(alpha, j == 0 ? Color.FromArgb(207, 174, 177) : red)))
                    g.DrawString(glyphs[glyph < 0 ? glyph + glyphs.Length : glyph].ToString(), rainFont, brush, x, y);
            }
        }
    }

    void PaintRainLayer(Control surface, Graphics g)
    {
        if (ClientSize.Width < 16 || ClientSize.Height < 16) return;
        if (rainFrame == null || rainFrame.Size != ClientSize)
        {
            if (rainFrame != null) rainFrame.Dispose();
            rainFrame = new Bitmap(ClientSize.Width, ClientSize.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            rainFrameSeconds = -1;
        }
        if (rainFrameSeconds < 0)
        {
            rainFrameSeconds = rainClock.Elapsed.TotalSeconds;
            using (Graphics frame = Graphics.FromImage(rainFrame))
            {
                frame.Clear(Color.Transparent);
                PaintRain(frame, ClientSize, 0);
            }
        }
        int x = 0, y = 0;
        for (Control current = surface; current != null && current != this; current = current.Parent)
        { x += current.Left; y += current.Top; }
        g.DrawImageUnscaled(rainFrame, -x, -y);
    }

    internal bool PaintHudControlBackground(Control surface, Graphics g)
    {
        if (look.Id != "hoshinima") return false;
        Color background = surface.Parent == null ? BackColor : surface.Parent.BackColor;
        if (background.A != 255) background = Skin.Panel;
        using (var brush = new SolidBrush(background)) g.FillRectangle(brush, surface.ClientRectangle);
        if (aurora) PaintRainLayer(surface, g);
        return true;
    }

    void OpenPersonalization()
    {
        using (var dialog = new PersonalizeForm(this))
            dialog.ShowDialog(this);
    }

    internal Look CurrentLook { get { return look; } }
    internal bool AuroraOn { get { return aurora; } }
    internal Color CurrentColor(string key)
    {
        if (key == "back") return LookColor("back", look.Back);
        if (key == "line") return LookColor("line", look.Line);
        if (key == "hover") return LookColor("hover", look.Hover);
        if (key == "press") return LookColor("press", look.Press);
        if (key == "accent") return LookColor("accent", look.Accent);
        if (key == "text") return LookColor("text", look.Text);
        return LookColor("mute", look.Mute);
    }

    internal void ChooseStyle(string id)
    {
        look = Look.ById(id);
        customColors.Clear();
        aurora = look.AuroraDefault;
        SaveLook();
        ApplyTheme();
    }

    internal void ChooseColor(string key, Color color)
    {
        customColors[key] = color;
        SaveLook();
        ApplyTheme();
    }

    internal void ResetColors()
    {
        customColors.Clear();
        SaveLook();
        ApplyTheme();
    }

    internal void ChooseAurora(bool on)
    {
        aurora = on;
        SaveLook();
        rainFrameSeconds = -1;
        UpdateRain();
        InvalidateHudBackground();
    }

    void LoadLook()
    {
        string path = Path.Combine(root, "theme.txt");
        if (!File.Exists(path))
        {
            aurora = look.AuroraDefault;
            return;
        }
        bool auroraSeen = false;
        foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
        {
            int split = line.IndexOf('=');
            if (split <= 0) continue;
            string key = line.Substring(0, split).Trim();
            string value = line.Substring(split + 1).Trim();
            if (key == "style") look = Look.ById(value);
            else if (key == "aurora")
            {
                aurora = value == "1";
                auroraSeen = true;
            }
            else
            {
                Color color;
                if (TryParseColor(value, out color)) customColors[key] = color;
            }
        }
        if (!auroraSeen) aurora = look.AuroraDefault;
    }

    void SaveLook()
    {
        var lines = new List<string>();
        lines.Add("style=" + look.Id);
        lines.Add("aurora=" + (aurora ? "1" : "0"));
        foreach (KeyValuePair<string, Color> pair in customColors)
            lines.Add(pair.Key + "=" + pair.Value.R + "," + pair.Value.G + "," + pair.Value.B);
        File.WriteAllLines(Path.Combine(root, "theme.txt"), lines.ToArray(), Encoding.UTF8);
    }

    static bool TryParseColor(string value, out Color color)
    {
        color = Color.Empty;
        string[] parts = value.Split(',');
        if (parts.Length != 3) return false;
        int r, g, b;
        if (!int.TryParse(parts[0], out r) || !int.TryParse(parts[1], out g) || !int.TryParse(parts[2], out b)) return false;
        if (r < 0 || r > 255 || g < 0 || g > 255 || b < 0 || b > 255) return false;
        color = Color.FromArgb(r, g, b);
        return true;
    }

    void ThemeChildren(Control parent, Color card, Color field, Color text, Color mute)
    {
        foreach (Control child in parent.Controls)
        {
            child.BackColor = child is ComboBox ? field : card;
            child.ForeColor = child is Label ? mute : text;
            if (child is RadioButton) child.ForeColor = text;
            if (child is TrackBar) child.BackColor = card;
            if (child.HasChildren) ThemeChildren(child, card, field, text, mute);
        }
    }

    void OpenSection(int section)
    {
        openSection = section;
        for (int i = 0; i < pages.Length; i++)
        {
            if (pages[i] != null) pages[i].Visible = i == section;
            if (nav[i] != null) nav[i].Accent = i == section;
        }
        ShowSectionDescription(section);
        ApplyTheme();
    }

    void ShowSectionDescription(int section)
    {
        if (pageDesc[section] == null) return;
        pageDesc[section].Text = SectionDescription(section);
        if (section == 3) locDesc.Text = SectionDescription(3);
    }

    void ShowDetail(string heading, string body)
    {
        if (pageDesc[openSection] == null) return;
        pageDesc[openSection].Text = heading + "\r\n\r\n" + body;
    }

    string SectionDescription(int section)
    {
        if (section == 0)
            return "Этот раздел выключает стриминг текстур и освещения, чтобы мир не подгружался рывками.\r\n\r\nНиже выбираются объём памяти, сборщик мусора и лимит FPS. Наведите на пункт, чтобы увидеть, что он делает.";
        if (section == 1)
            return GraphicsDescription() + "\r\n\r\nНаведите на набор, чтобы увидеть подробности.";
        if (section == 2)
            return "Чёрный экран входа заменяет обычную сцену логина и ускоряет вход. С него нельзя создать нового персонажа.\r\n\r\nПрозрачный интерфейс убирает фон панелей и экрана экипировки. Кнопки и списки остаются на месте.\r\n\r\nНаведите на пункт, чтобы увидеть, что он делает.";
        if (section == 3)
            return "Этот раздел ставит локализацию и HUD. Ниже выбираются цветовая схема и отдельные пункты. Наведите на пункт, чтобы увидеть, что он делает.";
        if (section == 4)
            return "Добавляет автобег, удержание приседа, выглядывания и удержание прицела.\r\n\r\nРаскладка пишется в файлы управления игры. Остальные клавиши этот раздел не трогает.";
        if (section == 5)
            return "Выключает вспышку выстрела, частицы вспышки и гильзы.\r\n\r\nТакже убирает рэгдоллы игроков и NPC и анимации смерти. Тело после смерти перестаёт падать отдельной моделью.";
        return "Здесь настраивается оформление самой программы: стиль, цвета и фон. На игру этот раздел не влияет.";
    }

    string ModuleDescription(int index)
    {
        if (index == 0)
            return "Выключает стриминг текстур и освещения, чтобы мир не подгружался рывками.\r\n\r\nПамять задаёт размер кэша и пулов текстур. 16 ГБ оставляет меньший кэш. 32 ГБ держит больше текстур в памяти.\r\n\r\nGC 60 раз в минуту чистит память и оставляет редакторы внешности. GC 0 убирает эти фризы, но кастомизация в Social перестаёт открываться.\r\n\r\nFPS без лимита снимает потолок кадров. Свой FPS ограничивает игру выбранным числом от 30 до 999. Сглаживание кадров при этом выключается.";
        if (index == 1)
            return GraphicsDescription();
        if (index == 2)
            return "Ставит чёрный экран входа вместо обычной сцены логина. Вход проходит быстрее.\r\n\r\nС этого экрана нельзя создать нового персонажа. Для создания персонажа этот раздел нужно выключить и поставить конфиг заново.";
        if (index == 3)
            return "Делает панели интерфейса и экран экипировки прозрачными. Мир за меню остаётся видимым.\r\n\r\nСами кнопки и списки остаются на месте, меняется только фон окон.";
        if (index == 5)
            return "Добавляет автобег, удержание приседа, выглядывания и удержание прицела.\r\n\r\nРаскладка пишется в файлы управления игры. Остальные клавиши этот раздел не трогает.";
        return "Выключает вспышку выстрела, частицы вспышки и гильзы.\r\n\r\nТакже убирает рэгдоллы игроков и NPC и анимации смерти. Тело после смерти перестаёт падать отдельной моделью.";
    }

    string GraphicsDescription()
    {
        string pack = SelectedGraphicsPack();
        string text;
        if (pack == "flaws") text = "Flaws оставляет стандартных персонажей и машины. Вид зависит от выбранного качества.";
        else if (pack == "lazer-mix") text = "Lazer Mix держит баланс между миром, персонажами и машинами.";
        else if (pack == "lazer-low") text = "Lazer Low ставит самые простые машины и упрощённый вид.";
        else if (pack == "lazer-high") text = "Lazer High оставляет более детальный мир.";
        else if (pack == "writch") text = "Writch использует clay-модели, low poly с контуром и свои уровни качества.";
        else text = "HOSHINIMA ставит low poly: простой мир, персонажи остаются читаемыми, символы видно. Дополнительно выключаются туман, свечение, тени и декали.";
        if (pack == "hoshinima") return text + "\r\n\r\nАвторский вариант фиксирован: автоматически используется уровень 3 (средний). Остальные уровни изменяют задуманный вид.";
        return text + "\r\n\r\nДоступны пять уровней из файла набора. Выберите нужный уровень одним нажатием.";
    }

    void ShowLocDescription(string key)
    {
        if (key == "scheme") locDesc.Text = "Меняет цвета HUD, чата и названий. Схема HOSHINIMA оставляет текущие цвета пресета. Остальные схемы берут цвета Flaws, Lazer или Writch.";
        else if (key == "stages") locDesc.Text = "Пишет номер и тип стадии прямо в названии миссии, например [5:VIP]. Так видно этап, не открывая описание задания.";
        else if (key == "equip") locDesc.Text = "Текст оставляет в названии миссии слова вроде Spray Can. Иконки заменяют этот текст картинками нужного снаряжения.";
        else if (key == "weapon") locDesc.Text = "В списке категорий оружия показывает иконку класса вместо одного только названия.";
        else if (key == "font") locDesc.Text = "Переключает локализацию на шрифт движка. Текст HUD и названий рисуется Engine Font вместо стандартного шрифта интерфейса.";
        else if (key == "dim") locDesc.Text = "Затемняет статусы группы сверху слева: READY, NOT READY и похожие надписи. Для этого также включается непрозрачность оверлея.";
        else if (key == "alt") locDesc.Text = "Ставит набор AltShadow: более компактный HUD, иконки, текст камеры смерти и упрощённые маркеры целей.";
        else locDesc.Text = SectionDescription(3);
    }

    Panel NewPage(int section)
    {
        var page = new BufferedPage();
        page.Paint += (s, e) => { if (look.Id == "hoshinima" && aurora) PaintRainLayer(page, e.Graphics); };
        page.Left = 2;
        page.Top = 2;
        page.Width = 770;
        page.Height = 466;
        page.Visible = false;
        page.MouseEnter += (s, e) => ShowSectionDescription(section);
        pages[section] = page;
        right.Controls.Add(page);
        return page;
    }

    Label PageTitle(Panel page, string text)
    {
        var label = new HudLabel();
        label.Text = text;
        label.Left = 18;
        label.Top = 16;
        label.Width = 700;
        label.Height = 28;
        label.Font = new Font("Segoe UI", 14, FontStyle.Bold);
        label.Tag = "title";
        page.Controls.Add(label);
        return label;
    }

    Label PageDesc(Panel page, int section, int top)
    {
        var label = section == 3 ? locDesc : new HudLabel();
        label.Left = 18;
        label.Top = top;
        label.Width = 700;
        label.Height = 130;
        label.Tag = "hint";
        pageDesc[section] = label;
        if (label.Parent != page) page.Controls.Add(label);
        return label;
    }

    void BuildPages()
    {
        Panel perf = NewPage(0);
        PageTitle(perf, "Производительность");
        boxes[0].Left = 18;
        boxes[0].Top = 54;
        boxes[0].Width = 420;
        boxes[0].MouseEnter += (s, e) => ShowDetail("Производительность", "Выключает стриминг текстур и освещения, чтобы мир и свет не подгружались рывками во время игры.");
        perf.Controls.Add(boxes[0]);

        var ramLabel = new HudLabel();
        ramLabel.Text = "Память";
        ramLabel.Left = 18;
        ramLabel.Top = 92;
        ramLabel.AutoSize = true;
        ramLabel.Tag = "hint";
        ram16.Text = "16 ГБ";
        ram16.Checked = true;
        ram16.Left = 18;
        ram16.Top = 116;
        ram16.Width = 100;
        ram16.CheckedChanged += (s, e) => MarkCustomIfNeeded();
        ram16.MouseEnter += (s, e) => ShowDetail("16 ГБ", "Профиль для 16 ГБ оперативки. Игра держит меньший кэш и меньшие пулы текстур, чтобы не упираться в память.");
        ram32.Text = "32 ГБ";
        ram32.Left = 130;
        ram32.Top = 116;
        ram32.Width = 100;
        ram32.CheckedChanged += (s, e) => MarkCustomIfNeeded();
        ram32.MouseEnter += (s, e) => ShowDetail("32 ГБ", "Профиль для 32 ГБ оперативки. Игра держит больший кэш и большие пулы текстур, поэтому в памяти остаётся больше мира.");
        perf.Controls.Add(ramLabel);
        AddRadioGroup(perf, 116, ram16, ram32);

        var gcLabel = new HudLabel();
        gcLabel.Text = "Сборщик мусора";
        gcLabel.Left = 18;
        gcLabel.Top = 154;
        gcLabel.AutoSize = true;
        gcLabel.Tag = "hint";
        gc60.Text = "GC 60";
        gc60.Checked = true;
        gc60.Left = 18;
        gc60.Top = 178;
        gc60.Width = 100;
        gc60.CheckedChanged += (s, e) => MarkCustomIfNeeded();
        gc60.MouseEnter += (s, e) => ShowDetail("GC 60", "Сборщик мусора срабатывает раз в 60 секунд. Редакторы внешности открываются, но раз в минуту возможен короткий фриз.");
        gc0.Text = "GC 0";
        gc0.Left = 130;
        gc0.Top = 178;
        gc0.Width = 100;
        gc0.CheckedChanged += (s, e) => MarkCustomIfNeeded();
        gc0.MouseEnter += (s, e) => ShowDetail("GC 0", "Сборщик мусора выключен. Пропадают фризы раз в минуту, но кастомизация персонажа в Social перестаёт открываться.");
        perf.Controls.Add(gcLabel);
        AddRadioGroup(perf, 178, gc60, gc0);

        var fpsLabel = new HudLabel();
        fpsLabel.Text = "FPS";
        fpsLabel.Left = 18;
        fpsLabel.Top = 216;
        fpsLabel.AutoSize = true;
        fpsLabel.Tag = "hint";
        fpsUnlock.Text = "Без лимита";
        fpsUnlock.Checked = true;
        fpsUnlock.Left = 18;
        fpsUnlock.Top = 240;
        fpsUnlock.Width = 130;
        fpsUnlock.CheckedChanged += (s, e) =>
        {
            UpdateFpsControls();
            MarkCustomIfNeeded();
        };
        fpsUnlock.MouseEnter += (s, e) => ShowDetail("FPS без лимита", "Снимает ограничение кадров. В конфиг пишется MaxClientFrameRate=0, сглаживание кадров выключается.");
        fpsCustom.Text = "Свой FPS";
        fpsCustom.Left = 160;
        fpsCustom.Top = 240;
        fpsCustom.Width = 120;
        fpsCustom.CheckedChanged += (s, e) =>
        {
            UpdateFpsControls();
            MarkCustomIfNeeded();
        };
        fpsCustom.MouseEnter += (s, e) => ShowDetail("Свой FPS", "Ограничивает игру выбранным числом кадров от 30 до 999. Ползунок двигает значение, число справа можно нажать и ввести вручную.");
        fpsSlider.Visible = false;
        fpsSlider.Minimum = 30;
        fpsSlider.Maximum = 999;
        fpsSlider.TickStyle = TickStyle.None;
        fpsSlider.SmallChange = 1;
        fpsSlider.LargeChange = 10;
        fpsSlider.Value = 144;
        fpsSlider.ValueChanged += (s, e) =>
        {
            UpdateFpsControls();
            fpsTrack.Invalidate();
            MarkCustomIfNeeded();
        };
        fpsTrack.Left = 18;
        fpsTrack.Top = 274;
        fpsTrack.Width = 420;
        fpsTrack.Height = 24;
        fpsTrack.Cursor = Cursors.Hand;
        fpsTrack.Paint += (s, e) => PaintFpsTrack(e);
        fpsTrack.MouseDown += (s, e) => SetFpsFromTrack(e.X);
        fpsTrack.MouseMove += (s, e) => { if (e.Button == MouseButtons.Left) SetFpsFromTrack(e.X); };
        fpsTrack.MouseEnter += (s, e) => ShowDetail("Свой FPS", "Ограничивает игру выбранным числом кадров от 30 до 999. Ползунок двигает значение, число справа можно нажать и ввести вручную.");
        fpsValue.Left = 450;
        fpsValue.Top = 276;
        fpsValue.Width = 110;
        fpsValue.Height = 22;
        fpsValue.Tag = "hint";
        fpsValue.Cursor = Cursors.Hand;
        fpsValue.Click += (s, e) => BeginFpsEdit();
        fpsValue.MouseEnter += (s, e) => ShowDetail("Свой FPS", "Число можно нажать, ввести значение от 30 до 999 и подтвердить Enter. Меньше 30 станет 30, больше 999 станет 999. Escape отменяет ввод.");
        fpsEdit.Left = 450;
        fpsEdit.Top = 274;
        fpsEdit.Width = 70;
        fpsEdit.Height = 22;
        fpsEdit.Visible = false;
        fpsEdit.BorderStyle = BorderStyle.FixedSingle;
        fpsEdit.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                ApplyFpsEdit();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                CancelFpsEdit();
                e.SuppressKeyPress = true;
            }
        };
        fpsEdit.LostFocus += (s, e) =>
        {
            if (fpsEditCancel)
            {
                fpsEditCancel = false;
                return;
            }
            if (fpsEditing) ApplyFpsEdit();
        };
        perf.Controls.Add(fpsLabel);
        AddRadioGroup(perf, 240, fpsUnlock, fpsCustom);
        perf.Controls.Add(fpsSlider);
        perf.Controls.Add(fpsTrack);
        perf.Controls.Add(fpsValue);
        perf.Controls.Add(fpsEdit);
        PageDesc(perf, 0, 320);
        UpdateFpsControls();

        Panel gfx = NewPage(1);
        PageTitle(gfx, "Графика");
        boxes[1].Left = 18;
        boxes[1].Top = 54;
        boxes[1].Width = 420;
        boxes[1].MouseEnter += (s, e) => ShowDetail("Графика", "Ставит выбранный набор графики и качество. Набор меняет модели и упрощение мира, качество меняет детализацию внутри этого набора.");
        gfx.Controls.Add(boxes[1]);
        var packLabel = new HudLabel();
        packLabel.Text = "Набор";
        packLabel.Left = 18;
        packLabel.Top = 96;
        packLabel.AutoSize = true;
        packLabel.Tag = "hint";
        gfxPack.Left = 18;
        gfxPack.Top = 120;
        gfxPack.Width = 280;
        gfxPack.Height = 28;
        gfxPack.DropDownStyle = ComboBoxStyle.DropDownList;
        gfxPack.FlatStyle = FlatStyle.Flat;
        foreach (string name in gfxPackNames) gfxPack.Items.Add(name);
        gfxPack.SelectedIndex = 0;
        gfxPack.SelectedIndexChanged += (s, e) =>
        {
            UpdateGraphicsHint();
            UpdateGraphicsEnabled();
            MarkCustomIfNeeded();
        };
        gfxPack.MouseEnter += (s, e) => ShowDetail("Набор графики", GraphicsDescription());
        gfxQualityLabel.Text = "Уровень качества";
        gfxQualityLabel.Left = 18;
        gfxQualityLabel.Top = 164;
        gfxQualityLabel.AutoSize = true;
        gfxQualityLabel.Tag = "hint";
        gfxQuality.Left = 18;
        gfxQuality.Top = 188;
        gfxQuality.Width = 700;
        gfxQuality.Height = 38;
        gfxQuality.SetLabels(gfxQualityNames);
        gfxQuality.SelectedIndex = 2;
        gfxQuality.SelectedIndexChanged += (s, e) => { UpdateGraphicsHint(); MarkCustomIfNeeded(); };
        gfxFixedQuality.Left = 18;
        gfxFixedQuality.Top = 174;
        gfxFixedQuality.Width = 700;
        gfxFixedQuality.Height = 38;
        gfxFixedQuality.Text = "✓  Авторская настройка  /  Дополнительный выбор качества не нужен";
        gfxFixedQuality.Tag = "hint";
        gfx.Controls.Add(packLabel);
        gfx.Controls.Add(gfxPack);
        gfx.Controls.Add(gfxQualityLabel);
        gfx.Controls.Add(gfxQuality);
        gfx.Controls.Add(gfxFixedQuality);
        PageDesc(gfx, 1, 246);

        Panel ui = NewPage(2);
        PageTitle(ui, "Интерфейс");
        boxes[2].Left = 18;
        boxes[2].Top = 58;
        boxes[2].Width = 420;
        boxes[2].MouseEnter += (s, e) => ShowDetail("Чёрный экран входа", "Ставит чёрный экран входа вместо обычной сцены логина. Вход проходит быстрее. С этого экрана нельзя создать нового персонажа.");
        boxes[3].Left = 18;
        boxes[3].Top = 94;
        boxes[3].Width = 420;
        boxes[3].MouseEnter += (s, e) => ShowDetail("Прозрачный интерфейс", "Делает панели интерфейса и экран экипировки прозрачными. Мир за меню остаётся видимым. Сами кнопки и списки остаются на месте.");
        ui.Controls.Add(boxes[2]);
        ui.Controls.Add(boxes[3]);
        PageDesc(ui, 2, 150);

        BuildLocPanel();

        Panel bind = NewPage(4);
        PageTitle(bind, "Бинды");
        boxes[5].Left = 18;
        boxes[5].Top = 58;
        boxes[5].Width = 420;
        boxes[5].MouseEnter += (s, e) => ShowDetail("Дополнительные бинды", "Добавляет автобег, удержание приседа, выглядывания и удержание прицела. Раскладка пишется в файлы управления игры.");
        bind.Controls.Add(boxes[5]);
        PageDesc(bind, 4, 110);

        Panel fx = NewPage(5);
        PageTitle(fx, "Эффекты");
        boxes[6].Left = 18;
        boxes[6].Top = 58;
        boxes[6].Width = 420;
        boxes[6].MouseEnter += (s, e) => ShowDetail("Без вспышки и рэгдоллов", "Выключает вспышку выстрела, частицы вспышки, гильзы, рэгдоллы игроков и NPC и анимации смерти.");
        fx.Controls.Add(boxes[6]);
        PageDesc(fx, 5, 110);

        Panel program = NewPage(6);
        PageTitle(program, "Программа");
        var lookButton = new SkinButton();
        lookButton.Text = "Открыть персонализацию";
        lookButton.Left = 18;
        lookButton.Top = 58;
        lookButton.Width = 240;
        lookButton.Height = 40;
        lookButton.Click += (s, e) => OpenPersonalization();
        lookButton.MouseEnter += (s, e) => ShowDetail("Персонализация", "Открывает стили оформления программы: обычный, терминал и другие. Там же задаются свои цвета и фон. Выбор запоминается.");
        program.Controls.Add(lookButton);
        PageDesc(program, 6, 120);
    }

    void BuildLocPanel()
    {
        locPanel.Left = 2;
        locPanel.Top = 2;
        locPanel.Visible = false;
        locPanel.AutoScroll = true;
        locPanel.MouseEnter += (s, e) => ShowLocDescription("module");
        pages[3] = locPanel;
        pageDesc[3] = locDesc;
        right.Controls.Add(locPanel);

        var titleLabel = new HudLabel();
        titleLabel.Text = "Локализация и HUD";
        titleLabel.Left = 18;
        titleLabel.Top = 16;
        titleLabel.AutoSize = true;
        titleLabel.Font = new Font("Segoe UI", 14, FontStyle.Bold);
        titleLabel.Tag = "title";

        boxes[4].Left = 18;
        boxes[4].Top = 52;
        boxes[4].Width = 420;
        boxes[4].MouseEnter += (s, e) => ShowDetail("Локализация и HUD", "Ставит локализацию и HUD выбранной схемы. Без этой галочки файлы локализации при установке не меняются.");

        var schemeLabel = new HudLabel();
        schemeLabel.Text = "Цветовая схема";
        schemeLabel.Left = 18;
        schemeLabel.Top = 88;
        schemeLabel.AutoSize = true;
        schemeLabel.Tag = "hint";

        locScheme.Left = 18;
        locScheme.Top = 112;
        locScheme.Width = 320;
        locScheme.Height = 30;
        locScheme.DropDownStyle = ComboBoxStyle.DropDownList;
        foreach (string name in locSchemeNames) locScheme.Items.Add(name);
        locScheme.SelectedIndex = 0;
        locScheme.SelectedIndexChanged += (s, e) => MarkCustomIfNeeded();

        locStages.Text = "Стадии прямо в названии миссии";
        locStages.Left = 18;
        locStages.Top = 156;
        locStages.Width = 420;
        locStages.Checked = true;
        locStages.CheckedChanged += (s, e) => MarkCustomIfNeeded();

        var equipLabel = new HudLabel();
        equipLabel.Text = "Снаряжение в названии миссии";
        equipLabel.Left = 18;
        equipLabel.Top = 190;
        equipLabel.AutoSize = true;
        equipLabel.Tag = "hint";

        locEquipText.Text = "Текст";
        locEquipText.Left = 18;
        locEquipText.Top = 214;
        locEquipText.Width = 120;
        locEquipText.Checked = true;
        locEquipText.CheckedChanged += (s, e) => MarkCustomIfNeeded();
        locEquipIcons.Text = "Иконки";
        locEquipIcons.Left = 150;
        locEquipIcons.Top = 214;
        locEquipIcons.Width = 120;
        locEquipIcons.CheckedChanged += (s, e) => MarkCustomIfNeeded();

        locWeaponIcons.Text = "Иконки категорий оружия";
        locWeaponIcons.Left = 18;
        locWeaponIcons.Top = 252;
        locWeaponIcons.Width = 420;
        locWeaponIcons.CheckedChanged += (s, e) => MarkCustomIfNeeded();

        locEngineFont.Text = "Шрифт движка вместо стандартного";
        locEngineFont.Left = 18;
        locEngineFont.Top = 284;
        locEngineFont.Width = 420;
        locEngineFont.CheckedChanged += (s, e) => MarkCustomIfNeeded();

        locGroupDim.Text = "Затемнение статусов группы";
        locGroupDim.Left = 18;
        locGroupDim.Top = 316;
        locGroupDim.Width = 420;
        locGroupDim.CheckedChanged += (s, e) => MarkCustomIfNeeded();

        locAltShadow.Text = "Набор AltShadow: компактный HUD, иконки, маркеры";
        locAltShadow.Left = 18;
        locAltShadow.Top = 348;
        locAltShadow.Width = 480;
        locAltShadow.CheckedChanged += (s, e) => MarkCustomIfNeeded();

        locDesc.Left = 18;
        locDesc.Top = 384;
        locDesc.Width = 500;
        locDesc.Height = 110;
        locDesc.Tag = "hint";
        ShowLocDescription("module");

        locScheme.MouseEnter += (s, e) => ShowLocDescription("scheme");
        locStages.MouseEnter += (s, e) => ShowLocDescription("stages");
        locEquipText.MouseEnter += (s, e) => ShowLocDescription("equip");
        locEquipIcons.MouseEnter += (s, e) => ShowLocDescription("equip");
        locWeaponIcons.MouseEnter += (s, e) => ShowLocDescription("weapon");
        locEngineFont.MouseEnter += (s, e) => ShowLocDescription("font");
        locGroupDim.MouseEnter += (s, e) => ShowLocDescription("dim");
        locAltShadow.MouseEnter += (s, e) => ShowLocDescription("alt");

        locPanel.Controls.Add(titleLabel);
        locPanel.Controls.Add(boxes[4]);
        locPanel.Controls.Add(schemeLabel);
        locPanel.Controls.Add(locScheme);
        locPanel.Controls.Add(locStages);
        locPanel.Controls.Add(equipLabel);
        locPanel.Controls.Add(locEquipText);
        locPanel.Controls.Add(locEquipIcons);
        locPanel.Controls.Add(locWeaponIcons);
        locPanel.Controls.Add(locEngineFont);
        locPanel.Controls.Add(locGroupDim);
        locPanel.Controls.Add(locAltShadow);
        locPanel.Controls.Add(locDesc);
    }

    string PresetDir { get { return Path.Combine(root, "Presets"); } }

    string PresetPath(string name)
    {
        return Path.Combine(PresetDir, name + ".ini");
    }

    void EnsureBuiltinPreset()
    {
        Directory.CreateDirectory(PresetDir);
        string path = PresetPath(BuiltinPreset);
        if (!File.Exists(path))
            WritePresetFile(path, BuiltinSettings());
    }

    Dictionary<string, string> BuiltinSettings()
    {
        var data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string key in keys) data[key] = "1";
        data["ram"] = "16";
        data["gc"] = "60";
        data["fps"] = "0";
        data["gfxpack"] = "hoshinima";
        data["gfxquality"] = "3";
        data["locscheme"] = "hoshinima";
        data["locstages"] = "1";
        data["locequip"] = "text";
        data["locweapon"] = "0";
        data["locfont"] = "0";
        data["locdim"] = "0";
        data["localt"] = "0";
        return data;
    }

    Dictionary<string, string> CurrentSettings()
    {
        var data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < keys.Length; i++)
            data[keys[i]] = boxes[i].Checked ? "1" : "0";
        data["ram"] = ram32.Checked ? "32" : "16";
        data["gc"] = gc0.Checked ? "0" : "60";
        data["fps"] = SelectedFps().ToString();
        data["gfxpack"] = SelectedGraphicsPack();
        data["gfxquality"] = SelectedGraphicsQuality().ToString();
        data["locscheme"] = SelectedLocScheme();
        data["locstages"] = locStages.Checked ? "1" : "0";
        data["locequip"] = locEquipIcons.Checked ? "icons" : "text";
        data["locweapon"] = locWeaponIcons.Checked ? "1" : "0";
        data["locfont"] = locEngineFont.Checked ? "1" : "0";
        data["locdim"] = locGroupDim.Checked ? "1" : "0";
        data["localt"] = locAltShadow.Checked ? "1" : "0";
        return data;
    }

    void WritePresetFile(string path, Dictionary<string, string> data)
    {
        var lines = new List<string>();
        foreach (string key in keys)
            lines.Add(key + "=" + (data.ContainsKey(key) ? data[key] : "0"));
        lines.Add("ram=" + (data.ContainsKey("ram") ? data["ram"] : "16"));
        lines.Add("gc=" + (data.ContainsKey("gc") ? data["gc"] : "60"));
        lines.Add("fps=" + (data.ContainsKey("fps") ? data["fps"] : "0"));
        lines.Add("gfxpack=" + (data.ContainsKey("gfxpack") ? data["gfxpack"] : "hoshinima"));
        lines.Add("gfxquality=" + (data.ContainsKey("gfxquality") ? data["gfxquality"] : "3"));
        lines.Add("locscheme=" + (data.ContainsKey("locscheme") ? data["locscheme"] : "hoshinima"));
        lines.Add("locstages=" + (data.ContainsKey("locstages") ? data["locstages"] : "1"));
        lines.Add("locequip=" + (data.ContainsKey("locequip") ? data["locequip"] : "text"));
        lines.Add("locweapon=" + (data.ContainsKey("locweapon") ? data["locweapon"] : "0"));
        lines.Add("locfont=" + (data.ContainsKey("locfont") ? data["locfont"] : "0"));
        lines.Add("locdim=" + (data.ContainsKey("locdim") ? data["locdim"] : "0"));
        lines.Add("localt=" + (data.ContainsKey("localt") ? data["localt"] : "0"));
        File.WriteAllLines(path, lines.ToArray(), Encoding.UTF8);
    }

    Dictionary<string, string> ReadPresetFile(string path)
    {
        var data = BuiltinSettings();
        if (!File.Exists(path)) return data;
        foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            data[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
        }
        return data;
    }

    bool IsOn(Dictionary<string, string> data, string key)
    {
        string value;
        if (!data.TryGetValue(key, out value)) return false;
        value = value.Trim();
        return value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase) || value.Equals("yes", StringComparison.OrdinalIgnoreCase);
    }

    void ApplySettings(Dictionary<string, string> data)
    {
        applyingPreset = true;
        try
        {
            for (int i = 0; i < keys.Length; i++)
                boxes[i].Checked = IsOn(data, keys[i]);
            string ram;
            bool use32 = data.TryGetValue("ram", out ram) && ram.Trim() == "32";
            ram32.Checked = use32;
            ram16.Checked = !use32;
            string gc;
            bool useGc0 = data.TryGetValue("gc", out gc) && gc.Trim() == "0";
            gc0.Checked = useGc0;
            gc60.Checked = !useGc0;
            ApplyFpsSetting(data);
            string pack;
            data.TryGetValue("gfxpack", out pack);
            SelectGraphicsPack(pack);
            string quality;
            int level = 3;
            if (data.TryGetValue("gfxquality", out quality)) int.TryParse(quality, out level);
            if (level < 1 || level > 5) level = 3;
            gfxQuality.SelectedIndex = NormalizeGraphicsQuality(SelectedGraphicsPack(), level) - 1;
            ApplyLocSettings(data);
            UpdateGraphicsHint();
            UpdateGraphicsEnabled();
        }
        finally
        {
            applyingPreset = false;
        }
    }

    bool MatchesSettings(Dictionary<string, string> data)
    {
        Dictionary<string, string> current = CurrentSettings();
        foreach (string key in keys)
        {
            if (IsOn(current, key) != IsOn(data, key)) return false;
        }
        string leftRam, rightRam;
        current.TryGetValue("ram", out leftRam);
        data.TryGetValue("ram", out rightRam);
        if ((leftRam ?? "16") != (string.IsNullOrEmpty(rightRam) ? "16" : rightRam.Trim())) return false;
        string leftGc, rightGc;
        current.TryGetValue("gc", out leftGc);
        data.TryGetValue("gc", out rightGc);
        if ((leftGc ?? "60") != (string.IsNullOrEmpty(rightGc) ? "60" : rightGc.Trim())) return false;
        string leftFps, rightFps;
        current.TryGetValue("fps", out leftFps);
        data.TryGetValue("fps", out rightFps);
        if ((leftFps ?? "0") != (string.IsNullOrEmpty(rightFps) ? "0" : rightFps.Trim())) return false;
        string leftPack, rightPack, leftQuality, rightQuality;
        current.TryGetValue("gfxpack", out leftPack);
        data.TryGetValue("gfxpack", out rightPack);
        current.TryGetValue("gfxquality", out leftQuality);
        data.TryGetValue("gfxquality", out rightQuality);
        if (!string.Equals(leftPack ?? "hoshinima", string.IsNullOrEmpty(rightPack) ? "hoshinima" : rightPack.Trim(), StringComparison.OrdinalIgnoreCase)) return false;
        int leftLevel, rightLevel;
        if (!Int32.TryParse(leftQuality, out leftLevel)) leftLevel = 3;
        if (!Int32.TryParse(rightQuality, out rightLevel)) rightLevel = 3;
        if (NormalizeGraphicsQuality(leftPack, leftLevel) != NormalizeGraphicsQuality(rightPack, rightLevel)) return false;
        string[] locKeys = { "locscheme", "locstages", "locequip", "locweapon", "locfont", "locdim", "localt" };
        string[] locDefaults = { "hoshinima", "1", "text", "0", "0", "0", "0" };
        for (int i = 0; i < locKeys.Length; i++)
        {
            string leftLoc, rightLoc;
            current.TryGetValue(locKeys[i], out leftLoc);
            data.TryGetValue(locKeys[i], out rightLoc);
            string leftValue = string.IsNullOrEmpty(leftLoc) ? locDefaults[i] : leftLoc.Trim();
            string rightValue = string.IsNullOrEmpty(rightLoc) ? locDefaults[i] : rightLoc.Trim();
            if (!string.Equals(leftValue, rightValue, StringComparison.OrdinalIgnoreCase)) return false;
        }
        return true;
    }

    List<string> ListPresetNames()
    {
        var names = new List<string>();
        names.Add(BuiltinPreset);
        if (!Directory.Exists(PresetDir)) return names;
        string[] files = Directory.GetFiles(PresetDir, "*.ini");
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);
        foreach (string file in files)
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (string.IsNullOrEmpty(name)) continue;
            if (name.Equals(BuiltinPreset, StringComparison.OrdinalIgnoreCase)) continue;
            if (name.Equals(CustomPreset, StringComparison.OrdinalIgnoreCase)) continue;
            names.Add(name);
        }
        return names;
    }

    void RefreshPresetList(string select)
    {
        applyingPreset = true;
        try
        {
            presetBox.Items.Clear();
            foreach (string name in ListPresetNames())
                presetBox.Items.Add(name);
            presetBox.Items.Add(CustomPreset);
            if (string.IsNullOrEmpty(select) || !presetBox.Items.Contains(select))
                select = BuiltinPreset;
            presetBox.SelectedItem = select;
        }
        finally
        {
            applyingPreset = false;
        }
        if (select != CustomPreset)
            LoadPreset(select);
        else
        {
            presetDirty = true;
            savePreset.Text = "Сохранить *";
            UpdateDeleteEnabled();
        }
    }

    void OnPresetSelected()
    {
        if (applyingPreset) return;
        string name = presetBox.SelectedItem as string;
        if (string.IsNullOrEmpty(name) || name == CustomPreset)
        {
            presetDirty = true;
            savePreset.Text = "Сохранить *";
            UpdateDeleteEnabled();
            return;
        }
        LoadPreset(name);
    }

    void LoadPreset(string name)
    {
        EnsureBuiltinPreset();
        Dictionary<string, string> data = name.Equals(BuiltinPreset, StringComparison.OrdinalIgnoreCase) && !File.Exists(PresetPath(name))
            ? BuiltinSettings()
            : ReadPresetFile(PresetPath(name));
        ApplySettings(data);
        SaveLastPreset(name);
        presetDirty = false;
        savePreset.Text = "Сохранить";
        UpdateDeleteEnabled();
        status.Text = "Загружен пресет " + name + ".";
    }

    void MarkCustomIfNeeded()
    {
        if (applyingPreset) return;
        string name = presetBox.SelectedItem as string;
        if (string.IsNullOrEmpty(name)) return;
        presetDirty = name == CustomPreset || !MatchesSettings(ReadPresetFile(PresetPath(name)));
        savePreset.Text = presetDirty ? "Сохранить *" : "Сохранить";
        UpdateDeleteEnabled();
        if (presetDirty)
            status.Text = name == CustomPreset || name.Equals(BuiltinPreset, StringComparison.OrdinalIgnoreCase)
                ? "Настройки изменены. Сохраните новый или обновите пользовательский пресет."
                : "Пресет «" + name + "» изменён. Сохраните изменения или отдельную копию.";
        else status.Text = "Настройки совпадают с пресетом «" + name + "».";
    }

    void UpdateDeleteEnabled()
    {
        string name = presetBox.SelectedItem as string;
        deletePreset.Enabled = !string.IsNullOrEmpty(name)
            && name != CustomPreset
            && !name.Equals(BuiltinPreset, StringComparison.OrdinalIgnoreCase);
    }

    void SaveCurrentPreset()
    {
        List<string> existing = ListPresetNames();
        existing.RemoveAll(n => n.Equals(BuiltinPreset, StringComparison.OrdinalIgnoreCase));
        using (var dialog = new NamePrompt(look, existing, presetBox.SelectedItem as string))
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try { SaveNamedPreset(dialog.PresetName, dialog.OverwriteExisting, prompt =>
                MessageBox.Show(this, prompt, "Пресет", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes); }
            catch (Exception ex) { status.Text = "Пресет не сохранён: " + ex.Message; MessageBox.Show(this, status.Text, "Пресет", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
    }

    internal bool SaveNamedPreset(string requested, bool overwrite, Func<string, bool> confirm)
    {
        string name = CleanPresetName(requested);
        if (String.IsNullOrEmpty(name) || name == "." || name == ".." || name.EndsWith("."))
            throw new IOException("Укажите допустимое название пресета.");
        if (name.Equals(BuiltinPreset, StringComparison.OrdinalIgnoreCase) || name.Equals(CustomPreset, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Это имя зарезервировано. Выберите другое название.");
        Directory.CreateDirectory(PresetDir);
        foreach (string existing in ListPresetNames())
            if (String.Equals(existing, name, StringComparison.OrdinalIgnoreCase)) { name = existing; break; }
        string path = PresetPath(name);
        bool exists = File.Exists(path);
        if (overwrite && !exists) throw new IOException("Выбранный пресет больше не существует.");
        if (!overwrite && exists) throw new IOException("Такой пресет уже есть. Выберите режим обновления.");
        if (overwrite && !confirm("Сохранить изменения в пресет «" + name + "»?")) return false;
        string temporary = Path.Combine(PresetDir, ".save-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            WritePresetFile(temporary, CurrentSettings());
            if (overwrite) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
        RefreshPresetList(name);
        status.Text = "Пресет «" + name + "» " + (overwrite ? "обновлён." : "сохранён.");
        return true;
    }

    void DeleteSelectedPreset()
    {
        string name = presetBox.SelectedItem as string;
        if (string.IsNullOrEmpty(name) || name == CustomPreset) return;
        if (name.Equals(BuiltinPreset, StringComparison.OrdinalIgnoreCase))
        {
            status.Text = "Пресет HOSHINIMA удалить нельзя.";
            return;
        }
        if (MessageBox.Show(this, "Удалить пресет " + name + "?", "Пресет", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        string path = PresetPath(name);
        if (File.Exists(path)) File.Delete(path);
        RefreshPresetList(BuiltinPreset);
        status.Text = "Пресет " + name + " удалён.";
    }

    static string CleanPresetName(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        name = name.Trim();
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c.ToString(), "");
        if (name.Length > 40) name = name.Substring(0, 40).Trim();
        return name;
    }

    string LoadLastPreset()
    {
        string saved = ReadText("lastpreset.txt");
        if (string.IsNullOrEmpty(saved)) return BuiltinPreset;
        if (saved.Equals(CustomPreset, StringComparison.OrdinalIgnoreCase)) return CustomPreset;
        if (saved.Equals(BuiltinPreset, StringComparison.OrdinalIgnoreCase)) return BuiltinPreset;
        return File.Exists(PresetPath(saved)) ? saved : BuiltinPreset;
    }

    void SaveLastPreset(string name)
    {
        if (string.IsNullOrEmpty(name) || name == CustomPreset) return;
        File.WriteAllText(Path.Combine(root, "lastpreset.txt"), name, Encoding.UTF8);
    }

    void Install()
    {
        ChangeFiles(false);
    }

    void PreparePreset(string game)
    {
        if (boxes[0].Checked) ApplyPerformance(game, ram32.Checked, gc0.Checked, SelectedFps());
        if (boxes[1].Checked) ApplyGraphics(game);
        if (boxes[0].Checked) ApplyMemory(game, ram32.Checked);
        if (boxes[2].Checked) ApplyLogin(game, true);
        if (boxes[3].Checked) ApplyUi(game);
        if (boxes[4].Checked) ApplyLocalization(game);
        if (boxes[5].Checked) ApplyBinds(game);
        if (boxes[6].Checked) ApplyFx(game);
    }

    bool ConfirmFiles(string message)
    {
        return MessageBox.Show(this, message, "VibeConfig", MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }

    void FileError(Exception ex)
    {
        status.Text = "Операция остановлена.";
        MessageBox.Show(this, ex.Message, "VibeConfig", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    void RecoverInterrupted()
    {
        try
        {
            foreach (string path in GameBackup.Interrupted())
            {
                try
                {
                    using (var backup = new GameBackup(path))
                        if (backup.Recover(ConfirmFiles))
                            status.Text = "Незавершённая операция обработана. Проверьте состояние файлов.";
                }
                catch (Exception ex) { FileError(ex); }
            }
        }
        catch (Exception ex) { FileError(ex); }
    }

    void OpenRepair()
    {
        if (fileOperationBusy || updateBusy) return;
        try
        {
            var start = GameBackup.RepairLauncher(GamePath);
            using (Process launcher = Process.Start(start))
            {
                if (launcher == null) throw new IOException("Не удалось запустить " + start.FileName);
            }
            status.Text = "Для проверки файлов нажмите Repair в лаунчере.";
            MessageBox.Show(this, "В официальном лаунчере APB нажмите Repair и дождитесь окончания проверки. " +
                "Результат восстановления покажет лаунчер.", "VibeConfig — Repair",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { FileError(ex); }
    }

    void ResetOperationLabels()
    {
        install.Text = "Установить выбранное";
        rollback.Text = "Откатить изменения VibeConfig";
    }

    void ReportFileProgress(SkinButton button, string detail)
    {
        if (IsDisposed) return;
        status.Text = detail;
        button.Text = detail;
        // Force the actual stage to be painted without pumping input events.
        status.Refresh();
        button.Refresh();
    }

    void ChangeFiles(bool restore)
    {
        if (fileOperationBusy || updateBusy) return;
        fileOperationBusy = true;
        operationDoneTimer.Stop();
        ResetOperationLabels();
        SkinButton operationButton = restore ? rollback : install;
        bool completed = false;
        install.Enabled = rollback.Enabled = repair.Enabled = updateButton.Enabled = false;
        try
        {
            ReportFileProgress(operationButton, "Проверка файлов...");
            using (var backup = new GameBackup(GamePath))
            {
                if (backup.Recover(ConfirmFiles))
                {
                    status.Text = "Незавершённая операция обработана. Повторите выбор.";
                    return;
                }
                string result = backup.Run(restore, boxes[4].Checked, PreparePreset, ConfirmFiles,
                    detail => ReportFileProgress(operationButton, detail));
                if (result == null)
                {
                    status.Text = "Операция отменена.";
                    return;
                }
                if (restore)
                {
                    completed = true;
                    status.Text = "Откат файлов завершён.";
                    MessageBox.Show(this, result + "\nЗадача и ярлык APB не восстанавливаются.",
                        "VibeConfig", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                try
                {
                    completed = true;
                    ReportFileProgress(operationButton, "Настройка запуска...");
                    File.WriteAllText(Path.Combine(root, "gamepath.txt"), backup.Game, Encoding.UTF8);
                    UpdateShortcut(backup.Game, boxes[4].Checked);
                    status.Text = "Готово. Запускайте игру ярлыком APB Reloaded на рабочем столе.";
                }
                catch (Exception ex)
                {
                    FileError(new IOException("Файлы успешно применены. Ошибка сохранения пути или обновления ярлыка:\n" + ex.Message));
                    status.Text = "Файлы применены.";
                }
            }
        }
        catch (Exception ex) { FileError(ex); }
        finally
        {
            fileOperationBusy = false;
            rollback.Enabled = repair.Enabled = updateButton.Enabled = true;
            UpdateModuleControls();
            ResetOperationLabels();
            if (completed)
            {
                operationButton.Text = restore ? "Восстановлено ✓" : "Файлы установлены ✓";
                operationDoneTimer.Start();
            }
        }
    }

    void ApplyPerformance(string game, bool ram32, bool gcOff, int fps)
    {
        string gcValue = gcOff ? "TimeBetweenPurgingPendingKillObjects=0" : "TimeBetweenPurgingPendingKillObjects=60";
        string fpsValueLine = "MaxClientFrameRate=" + fps;
        Patch(Path.Combine(game, @"Engine\Config\BaseEngine.ini"), line =>
        {
            line = Replace(line, "MaxClientFrameRate=", fpsValueLine);
            line = Replace(line, "bUseTextureStreaming=", "bUseTextureStreaming=False");
            line = Replace(line, "bUseLightingTextureStreaming=", "bUseLightingTextureStreaming=False");
            line = Replace(line, "TimeBetweenPurgingPendingKillObjects=", gcValue);
            line = Replace(line, "MaxOverallCacheSize=", ram32 ? "MaxOverallCacheSize=4096" : "MaxOverallCacheSize=30");
            line = Replace(line, "MaxStaleCacheSize=", ram32 ? "MaxStaleCacheSize=1024" : "MaxStaleCacheSize=10");
            line = Replace(line, "PoolSize=", ram32 ? "PoolSize=400" : "PoolSize=140");
            line = Replace(line, "SizeOfPermanentObjectPool=", ram32 ? "SizeOfPermanentObjectPool=67108864" : "SizeOfPermanentObjectPool=31457280");
            line = Replace(line, "SizeOfStaticMapPoolClient=", ram32 ? "SizeOfStaticMapPoolClient=188743680" : "SizeOfStaticMapPoolClient=94371840");
            return line;
        });
        SetKey(Path.Combine(game, @"APBGame\Config\APBEngine.ini"), "MaxClientFrameRate=", fpsValueLine);
        SetKey(Path.Combine(game, @"APBGame\Config\APBEngine.ini"), "SmoothFrameRate=", "SmoothFrameRate=False");
        SetKey(Path.Combine(game, @"APBGame\Config\APBEngine.ini"), "TimeBetweenPurgingPendingKillObjects=", gcValue);
        SetKey(Path.Combine(game, @"APBGame\Config\APBEngine.ini"), "m_bUseDiskCache=", "m_bUseDiskCache=True");
        SetKey(Path.Combine(game, @"APBGame\Config\DefaultEngine.ini"), "m_bUseDiskCache=", "m_bUseDiskCache=True");
        string machine = Path.Combine(game, @"APBGame\Config\APBMachineOptions.ini");
        if (File.Exists(machine))
            SetKey(machine, "SmoothFrameRate=", "SmoothFrameRate=False");
    }

    int SelectedFps()
    {
        if (!fpsCustom.Checked) return 0;
        int fps = fpsSlider.Value;
        if (fps < 30) fps = 30;
        if (fps > 999) fps = 999;
        return fps;
    }

    void ApplyFpsSetting(Dictionary<string, string> data)
    {
        string raw;
        int fps = 0;
        if (data.TryGetValue("fps", out raw)) int.TryParse(raw.Trim(), out fps);
        if (fps <= 0)
        {
            fpsUnlock.Checked = true;
            fpsCustom.Checked = false;
        }
        else
        {
            if (fps < 30) fps = 30;
            if (fps > 999) fps = 999;
            fpsSlider.Value = fps;
            fpsCustom.Checked = true;
            fpsUnlock.Checked = false;
        }
        UpdateFpsControls();
    }

    void UpdateFpsControls()
    {
        bool on = boxes[0].Checked;
        bool custom = on && fpsCustom.Checked;
        fpsSlider.Enabled = custom;
        fpsTrack.Enabled = custom;
        fpsValue.Enabled = custom;
        fpsTrack.Invalidate();
        fpsValue.Cursor = custom ? Cursors.Hand : Cursors.Default;
        if (!custom && fpsEditing) CancelFpsEdit();
        if (!fpsEditing)
            fpsValue.Text = fpsCustom.Checked ? (fpsSlider.Value + " FPS") : "без лимита";
    }

    void BeginFpsEdit()
    {
        if (!boxes[0].Checked || !fpsCustom.Checked || fpsEditing) return;
        fpsEditing = true;
        fpsEditCancel = false;
        fpsEdit.Text = fpsSlider.Value.ToString();
        fpsEdit.Visible = true;
        fpsValue.Visible = false;
        fpsEdit.Focus();
        fpsEdit.SelectAll();
    }

    void ApplyFpsEdit()
    {
        if (!fpsEditing) return;
        int fps;
        string raw = (fpsEdit.Text ?? "").Trim().ToUpperInvariant().Replace("FPS", "").Trim();
        if (int.TryParse(raw, out fps))
        {
            if (fps < 30) fps = 30;
            if (fps > 999) fps = 999;
            fpsSlider.Value = fps;
        }
        fpsEditing = false;
        fpsEdit.Visible = false;
        fpsValue.Visible = true;
        UpdateFpsControls();
        MarkCustomIfNeeded();
    }

    void CancelFpsEdit()
    {
        if (!fpsEditing) return;
        fpsEditCancel = true;
        fpsEditing = false;
        fpsEdit.Visible = false;
        fpsValue.Visible = true;
        UpdateFpsControls();
    }

    void ApplyMemory(string game, bool ram32)
    {
        string[] engineFiles =
        {
            Path.Combine(game, @"APBGame\Config\APBEngine.ini"),
            Path.Combine(game, @"APBGame\Config\DefaultEngine.ini"),
            Path.Combine(game, @"APBGame\Config\APBCompat.ini")
        };
        foreach (string path in engineFiles)
        {
            if (!File.Exists(path)) continue;
            bool compat = path.EndsWith("APBCompat.ini", StringComparison.OrdinalIgnoreCase);
            Patch(path, line =>
            {
                line = Replace(line, "MaxOverallCacheSize=", ram32 ? "MaxOverallCacheSize=4096" : "MaxOverallCacheSize=30");
                line = Replace(line, "MaxStaleCacheSize=", ram32 ? "MaxStaleCacheSize=1024" : "MaxStaleCacheSize=10");
                line = Replace(line, "PoolSize=", ram32 ? "PoolSize=400" : "PoolSize=140");
                line = Replace(line, "GarbageCollectionMemoryCeilingGb=", ram32 ? "GarbageCollectionMemoryCeilingGb=20" : "GarbageCollectionMemoryCeilingGb=9.9");
                line = Replace(line, "nMaxMemoryCacheEntryCount=", ram32 ? (compat ? "nMaxMemoryCacheEntryCount=500" : "nMaxMemoryCacheEntryCount=400") : (compat ? "nMaxMemoryCacheEntryCount=250" : "nMaxMemoryCacheEntryCount=120"));
                line = Replace(line, "MaxMemoryUsedByTextureStreaming=", ram32 ? "MaxMemoryUsedByTextureStreaming=1073741824" : "MaxMemoryUsedByTextureStreaming=314572800");
                line = Replace(line, "MaxMemoryUsedByTexturePool=", ram32 ? "MaxMemoryUsedByTexturePool=536870912" : (compat ? "MaxMemoryUsedByTexturePool=200000000" : "MaxMemoryUsedByTexturePool=150000000"));
                line = Replace(line, "MaxMemoryUsedByMeshStreaming=", ram32 ? "MaxMemoryUsedByMeshStreaming=536870912" : (compat ? "MaxMemoryUsedByMeshStreaming=157286400" : "MaxMemoryUsedByMeshStreaming=104857600"));
                line = Replace(line, "fCAM_MemoryThresholdNormal=", ram32 ? "fCAM_MemoryThresholdNormal=120000" : "fCAM_MemoryThresholdNormal=60000");
                line = Replace(line, "fCAM_MemoryThresholdCritical=", ram32 ? "fCAM_MemoryThresholdCritical=160000" : "fCAM_MemoryThresholdCritical=75000");
                return line;
            });
        }
    }

    void ApplyGraphics(string game)
    {
        string pack = SelectedGraphicsPack();
        int quality = SelectedGraphicsQuality();
        string source = pack == "hoshinima"
            ? Path.Combine(root, @"APBGame\Config\APBCompat.ini")
            : Path.Combine(root, "Graphics", pack, "APBCompat.ini");
        if (!File.Exists(source))
            throw new Exception("Не найден файл графики: " + pack);
        ApplyGraphicsPack(game, source, pack, quality);
    }

    internal static void ApplyGraphicsPack(string game, string source, string pack, int quality)
    {
        quality = NormalizeGraphicsQuality(pack, quality);
        File.Copy(source, Path.Combine(game, @"APBGame\Config\APBCompat.ini"), true);
        bool potato = pack == "hoshinima";
        Patch(Path.Combine(game, @"APBGame\Config\APBMachineOptions.ini"), line =>
        {
            line = Replace(line, "VideoQuality=", "VideoQuality=" + quality);
            if (!potato) return line;
            line = Replace(line, "AllowFog=", "AllowFog=False");
            line = Replace(line, "Bloom=", "Bloom=False");
            line = Replace(line, "HighQualityBloom=", "HighQualityBloom=False");
            line = Replace(line, "DynamicShadows=", "DynamicShadows=False");
            line = Replace(line, "bAllowStaticDecals=", "bAllowStaticDecals=False");
            line = Replace(line, "bAllowBlobShadows=", "bAllowBlobShadows=False");
            return line;
        });
    }

    string SelectedGraphicsPack()
    {
        int index = gfxPack.SelectedIndex;
        if (index < 0 || index >= gfxPackIds.Length) return "hoshinima";
        return gfxPackIds[index];
    }

    int SelectedGraphicsQuality()
    {
        return NormalizeGraphicsQuality(SelectedGraphicsPack(), gfxQuality.SelectedIndex + 1);
    }

    internal static int NormalizeGraphicsQuality(string pack, int level)
    {
        if (String.IsNullOrWhiteSpace(pack) || String.Equals(pack.Trim(), "hoshinima", StringComparison.OrdinalIgnoreCase)) return 3;
        return level >= 1 && level <= 5 ? level : 3;
    }

    void SelectGraphicsPack(string pack)
    {
        if (string.IsNullOrEmpty(pack)) pack = "hoshinima";
        for (int i = 0; i < gfxPackIds.Length; i++)
        {
            if (gfxPackIds[i].Equals(pack.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                gfxPack.SelectedIndex = i;
                return;
            }
        }
        gfxPack.SelectedIndex = 0;
    }

    void UpdateGraphicsEnabled()
    {
        bool on = boxes[1].Checked;
        bool fixedQuality = SelectedGraphicsPack() == "hoshinima";
        gfxPack.Enabled = on;
        gfxQuality.Enabled = on && !fixedQuality;
        gfxQuality.Visible = !fixedQuality;
        gfxQualityLabel.Visible = !fixedQuality;
        gfxFixedQuality.Visible = fixedQuality;
        gfxFixedQuality.Enabled = on;
    }

    // WinForms groups radio buttons by their parent. Each independent option
    // needs its own container, otherwise choosing GC can deselect RAM or FPS.
    void AddRadioGroup(Panel page, int top, params SkinRadio[] radios)
    {
        var group = new HudPanel { Left = 0, Top = top, Width = 600, Height = 26 };
        foreach (var radio in radios)
        {
            radio.Top -= top;
            group.Controls.Add(radio);
        }
        page.Controls.Add(group);
    }

    void UpdateModuleControls()
    {
        bool performance = boxes[0].Checked;
        foreach (Control child in new Control[] { ram16, ram32, gc60, gc0, fpsUnlock, fpsCustom })
            child.Enabled = performance;
        UpdateFpsControls();
        UpdateGraphicsEnabled();
        bool localization = boxes[4].Checked;
        foreach (Control child in new Control[] { locScheme, locStages, locEquipText, locEquipIcons,
            locWeaponIcons, locEngineFont, locGroupDim, locAltShadow })
            child.Enabled = localization;

        int count = 0;
        foreach (var box in boxes) if (box.Checked) count++;
        moduleSummary.Text = "Выбрано модулей: " + count + "/" + boxes.Length;
        clearModules.Text = count == 0 ? "Выбрать всё" : "Снять все галочки";
        install.Enabled = count > 0 && !fileOperationBusy && !updateBusy;
        if (nav[0] == null) return;
        int[] map = { 0, 1, 2, 4, 5, 6 };
        for (int i = 0; i < map.Length; i++)
        {
            string state = boxes[map[i]].Checked ? "✓ " : "○ ";
            if (i == 2)
                state = boxes[2].Checked && boxes[3].Checked ? "✓ " :
                    (boxes[2].Checked || boxes[3].Checked ? "½ " : "○ ");
            nav[i].Text = state + sections[i];
            nav[i].Invalidate();
        }
    }

    void ToggleAllModules()
    {
        bool selectAll = true;
        foreach (var box in boxes) if (box.Checked) { selectAll = false; break; }
        foreach (var box in boxes) box.Checked = selectAll;
        UpdateModuleControls();
    }

    void UpdateGraphicsHint()
    {
        if (openSection == 1) ShowSectionDescription(1);
    }

    void ApplyLogin(string game, bool black)
    {
        string map = black ? "UIDistrict_DistrictSelect.apb" : "APBLoginLevel.apb";
        foreach (string name in new[] { "APBEngine.ini", "DefaultEngine.ini" })
        {
            string path = Path.Combine(game, @"APBGame\Config", name);
            if (!File.Exists(path)) continue;
            Patch(path, line =>
            {
                if (line.StartsWith("Map=") && (line.Contains("APBLoginLevel") || line.Contains("UIDistrict_DistrictSelect")))
                    return "Map=" + map;
                if (line.StartsWith("LocalMap=") && (line.Contains("APBLoginLevel") || line.Contains("UIDistrict_DistrictSelect")))
                    return "LocalMap=" + map;
                return line;
            });
        }
    }

    void ApplyUi(string game)
    {
        File.Copy(Path.Combine(root, @"APBGame\Config\DefaultUI.ini"), Path.Combine(game, @"APBGame\Config\DefaultUI.ini"), true);
        File.Copy(Path.Combine(root, @"APBGame\Config\APBUI.ini"), Path.Combine(game, @"APBGame\Config\APBUI.ini"), true);
    }

    void ApplyLocalization(string game)
    {
        string ger = Path.Combine(game, @"APBGame\Localization\GER");
        string source = Path.Combine(root, @"APBGame\Localization\GER");
        Directory.CreateDirectory(ger);
        foreach (string file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(ger, Path.GetFileName(file)), true);

        string scheme = SelectedLocScheme();
        if (scheme != "hoshinima") ExtractLocZip(Path.Combine(root, "LocPacks", "schemes", scheme + ".zip"), ger);
        if (locEngineFont.Checked) ExtractLocZip(Path.Combine(root, "LocPacks", "schemes", "enginefont.zip"), ger);
        if (locAltShadow.Checked) ExtractLocZip(Path.Combine(root, "LocPacks", "altshadow.zip"), ger);

        foreach (string name in new[] { "WeaponItemTypes.GER", "VehicleItemTypes.GER", "ChatMessageCategories.GER", "StreetName.GER" })
        {
            string from = Path.Combine(source, name);
            if (File.Exists(from)) File.Copy(from, Path.Combine(ger, name), true);
        }

        if (scheme != "hoshinima" || !locStages.Checked || locEquipIcons.Checked || locEngineFont.Checked || locAltShadow.Checked)
            WriteMissionTitles(ger);

        if (locWeaponIcons.Checked)
        {
            string icons = Path.Combine(root, "LocPacks", "addons", locEngineFont.Checked ? "weapon-icons-engine.GER" : "weapon-icons.GER");
            if (File.Exists(icons)) File.Copy(icons, Path.Combine(ger, "ShopUIFilters.GER"), true);
        }
        if (locGroupDim.Checked)
        {
            string dim = Path.Combine(root, "LocPacks", "addons", "group-dim.GER");
            if (File.Exists(dim)) File.Copy(dim, Path.Combine(ger, "HudGroupStates.GER"), true);
            string ui = Path.Combine(game, @"APBGame\Config\DefaultUI.ini");
            if (File.Exists(ui)) SetKey(ui, "OverlaySceneAlphaModulation=", "OverlaySceneAlphaModulation=1");
        }
    }

    void ExtractLocZip(string zip, string ger)
    {
        if (!File.Exists(zip)) throw new Exception("Не найден пакет локализации: " + Path.GetFileName(zip));
        string temp = Path.Combine(Path.GetDirectoryName(ger), Guid.NewGuid().ToString("N"));
        try
        {
            ZipFile.ExtractToDirectory(zip, temp);
            foreach (string file in Directory.GetFiles(temp, "*.*", SearchOption.AllDirectories))
                File.Copy(file, Path.Combine(ger, Path.GetFileName(file)), true);
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    void WriteMissionTitles(string ger)
    {
        string addon = Path.Combine(root, "LocPacks", "addons");
        string stagesFile = Path.Combine(addon, locEngineFont.Checked ? "stages-engine.GER" : "stages-text.GER");
        string iconsFile = Path.Combine(addon, locEngineFont.Checked ? "icons-engine.GER" : "icons-vanilla.GER");
        string[] stages = File.ReadAllLines(stagesFile, Encoding.Default);
        string[] icons = File.ReadAllLines(iconsFile, Encoding.Default);
        var stageByKey = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in stages)
        {
            int eq = line.IndexOf('=');
            if (eq > 0) stageByKey[line.Substring(0, eq)] = line.Substring(eq + 1);
        }
        var output = new List<string>();
        string[] sourceLines = locEquipIcons.Checked ? icons : stages;
        foreach (string line in sourceLines)
        {
            int eq = line.IndexOf('=');
            if (eq <= 0 || !line.EndsWith("MissionTitle", StringComparison.OrdinalIgnoreCase) && line.IndexOf("_MissionTitle=", StringComparison.OrdinalIgnoreCase) < 0)
            {
                output.Add(line);
                continue;
            }
            string key = line.Substring(0, eq);
            string value = line.Substring(eq + 1);
            string stageLine;
            string stage = "";
            if (stageByKey.TryGetValue(key, out stageLine))
            {
                int start = stageLine.IndexOf('[');
                int end = stageLine.IndexOf(']', start + 1);
                if (start >= 0 && end > start) stage = stageLine.Substring(start, end - start + 1) + " ";
            }
            if (!locStages.Checked) value = StripStage(value);
            else if (locEquipIcons.Checked && stage.Length > 0 && value.IndexOf(stage.Trim(), StringComparison.Ordinal) < 0)
                value = InsertStage(value, stage);
            output.Add(key + "=" + value);
        }
        File.WriteAllLines(Path.Combine(ger, "MissionTemplates.GER"), output.ToArray(), Encoding.Default);
    }

    static string StripStage(string value)
    {
        int start = value.IndexOf('[');
        int end = start >= 0 ? value.IndexOf(']', start + 1) : -1;
        if (start < 0 || end < 0) return value;
        string inside = value.Substring(start + 1, end - start - 1);
        if (inside.IndexOf(':') < 0) return value;
        int remove = end + 1;
        if (remove < value.Length && value[remove] == ' ') remove++;
        return value.Remove(start, remove - start);
    }

    static string InsertStage(string value, string stage)
    {
        int colorEnd = value.IndexOf('>');
        if (colorEnd < 0) return stage + value;
        return value.Substring(0, colorEnd + 1) + stage + value.Substring(colorEnd + 1);
    }

    string SelectedLocScheme()
    {
        int index = locScheme.SelectedIndex;
        if (index < 0 || index >= locSchemeIds.Length) return "hoshinima";
        return locSchemeIds[index];
    }

    void ApplyLocSettings(Dictionary<string, string> data)
    {
        string scheme;
        data.TryGetValue("locscheme", out scheme);
        int index = 0;
        for (int i = 0; i < locSchemeIds.Length; i++)
            if (string.Equals(locSchemeIds[i], scheme, StringComparison.OrdinalIgnoreCase)) index = i;
        locScheme.SelectedIndex = index;
        locStages.Checked = !data.ContainsKey("locstages") || IsOn(data, "locstages");
        string equip;
        data.TryGetValue("locequip", out equip);
        bool icons = string.Equals(equip, "icons", StringComparison.OrdinalIgnoreCase);
        locEquipIcons.Checked = icons;
        locEquipText.Checked = !icons;
        locWeaponIcons.Checked = IsOn(data, "locweapon");
        locEngineFont.Checked = IsOn(data, "locfont");
        locGroupDim.Checked = IsOn(data, "locdim");
        locAltShadow.Checked = IsOn(data, "localt");
    }

    void ApplyBinds(string game)
    {
        Directory.CreateDirectory(Path.Combine(game, @"APBGame\Localization\INT"));
        File.Copy(Path.Combine(root, @"APBGame\Config\DefaultInput.ini"), Path.Combine(game, @"APBGame\Config\DefaultInput.ini"), true);
        File.Copy(Path.Combine(root, @"APBGame\Config\Default-FRA-Input.ini"), Path.Combine(game, @"APBGame\Config\Default-FRA-Input.ini"), true);
        File.Copy(Path.Combine(root, @"APBGame\Localization\INT\Options.int"), Path.Combine(game, @"APBGame\Localization\INT\Options.int"), true);
    }

    void ApplyFx(string game)
    {
        foreach (string name in new[] { "APBGame.ini", "DefaultGame.ini" })
        {
            Patch(Path.Combine(game, @"APBGame\Config", name), line =>
            {
                line = Replace(line, "m_bEnableMuzzleFlash=", "m_bEnableMuzzleFlash=false");
                line = Replace(line, "m_bParticleMuzzleFlash=", "m_bParticleMuzzleFlash=false");
                line = Replace(line, "m_bEnableMagazineCasings=", "m_bEnableMagazineCasings=false");
                line = Replace(line, "m_nMaxDeadRagDollPawns=", "m_nMaxDeadRagDollPawns=0");
                line = Replace(line, "m_bDeathAnimations=", "m_bDeathAnimations=false");
                line = Replace(line, "m_cfg_nMaxNumberOfNPCRagdolls=", "m_cfg_nMaxNumberOfNPCRagdolls=0");
                line = Replace(line, "m_cfg_nHardMaxNumberOfNPCRagdolls=", "m_cfg_nHardMaxNumberOfNPCRagdolls=0");
                return line;
            });
        }
    }

    void UpdateShortcut(string game, bool localization)
    {
        string exe = Path.Combine(game, @"Binaries\APB.exe");
        string arguments = localization ? "-language=1031 -nomovies -nosplash" : "-nomovies -nosplash";
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string lnk = Path.Combine(desktop, "APB Reloaded.lnk");
        string target = exe;
        string shortcutArgs = arguments;
        try
        {
            string script =
                "$a = New-ScheduledTaskAction -Execute $env:APB_EXE -Argument $env:APB_ARGS -WorkingDirectory $env:APB_DIR; " +
                "$p = New-ScheduledTaskPrincipal -UserId $env:USERNAME -LogonType Interactive -RunLevel Highest; " +
                "$s = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero); " +
                "Register-ScheduledTask -TaskName 'APB Reloaded' -Action $a -Principal $p -Settings $s -Force | Out-Null";
            var start = new ProcessStartInfo("powershell.exe", "-NoProfile -Command \"" + script + "\"");
            start.CreateNoWindow = true;
            start.UseShellExecute = false;
            start.EnvironmentVariables["APB_EXE"] = exe;
            start.EnvironmentVariables["APB_ARGS"] = arguments;
            start.EnvironmentVariables["APB_DIR"] = Path.Combine(game, "Binaries");
            Process task = Process.Start(start);
            task.WaitForExit();
            if (task.ExitCode == 0)
            {
                target = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
                shortcutArgs = "/run /tn \"APB Reloaded\"";
            }
        }
        catch
        {
        }
        Type t = Type.GetTypeFromProgID("WScript.Shell");
        object shell = Activator.CreateInstance(t);
        object shortcut = t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
        Type st = shortcut.GetType();
        st.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { target });
        st.InvokeMember("Arguments", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { shortcutArgs });
        st.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { Path.Combine(game, "Binaries") });
        st.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { exe + ",0" });
        st.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, shortcut, null);
    }

    internal static string NewerRelease(string installed, string tag)
    {
        string latest = (tag ?? "").Trim().TrimStart('v', 'V');
        Version parsedCurrent, parsedLatest;
        if (!Version.TryParse(installed, out parsedCurrent) || !Version.TryParse(latest, out parsedLatest)) return null;
        return CompareVersion(latest, installed) > 0 ? latest : null;
    }

    void ShowUpdateAvailable(string latest)
    {
        updateAvailable = !String.IsNullOrEmpty(latest);
        updateButton.Text = updateAvailable ? "Обновить до " + latest : "Обновить";
        updateButton.Accent = true;
        updateButton.Visible = updateAvailable;
        LayoutChrome();
        updateButton.Invalidate();
    }

    void ProbeUpdate()
    {
        if (updateBusy || fileOperationBusy || updateProbeRunning || IsDisposed) return;
        updateProbeRunning = true;
        System.Threading.ThreadPool.QueueUserWorkItem(delegate(object unused)
        {
            string latest = null;
            try
            {
                EnableTls();
                string repo = ReadText("github.txt").Trim();
                string current = ReadText("version.txt");
                if (System.Text.RegularExpressions.Regex.IsMatch(repo, @"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$"))
                    latest = NewerRelease(current, LatestReleaseTag(repo));
            }
            catch { /* Offline, missing release, or invalid metadata: keep hidden. */ }
            try
            {
                if (!IsDisposed && IsHandleCreated)
                    BeginInvoke((Action)delegate
                    {
                        updateProbeRunning = false;
                        if (!updateBusy && !fileOperationBusy && !IsDisposed) ShowUpdateAvailable(latest);
                    });
            }
            catch (InvalidOperationException) { /* Window closed during request. */ }
        });
    }

    void CheckUpdate()
    {
        if (updateBusy || fileOperationBusy) return;
        updateBusy = true;
        try
        {
            updateButton.Enabled = false;
            EnableTls();
            status.Text = "Проверяю обновления на GitHub...";
            Application.DoEvents();
            string repo = ReadText("github.txt");
            if (string.IsNullOrEmpty(repo) || repo.IndexOf('/') < 0)
                throw new Exception("В github.txt нет адреса репозитория.");
            string current = ReadText("version.txt");
            if (string.IsNullOrEmpty(current)) current = "1.0.0";
            string tag = LatestReleaseTag(repo.Trim());
            string latest = NewerRelease(current, tag);
            if (latest == null)
            {
                ShowUpdateAvailable(null);
                status.Text = "Установлена последняя версия " + current + ".";
                return;
            }
            string url = "https://github.com/" + repo.Trim() + "/releases/download/" + tag + "/VibeConfig.zip";
            if (MessageBox.Show(this, "Доступна версия " + latest + ". Скачать и установить?", "Обновление", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                status.Text = "Обновление " + latest + " пропущено.";
                return;
            }
            status.Text = "Скачиваю " + latest + "...";
            Application.DoEvents();
            string temp = Path.Combine(Path.GetTempPath(), "vibeconfig-update");
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
            Directory.CreateDirectory(temp);
            string zip = Path.Combine(temp, "update.zip");
            using (var client = new WebClient())
            {
                client.Headers.Add("User-Agent", "VibeConfig");
                client.DownloadFile(url, zip);
            }
            if (!File.Exists(zip) || new FileInfo(zip).Length < 1000)
                throw new Exception("GitHub не отдал файл обновления.");
            string extracted = Path.Combine(temp, "files");
            ZipFile.ExtractToDirectory(zip, extracted);
            string source = extracted;
            if (Directory.GetFiles(source).Length == 0)
            {
                string[] dirs = Directory.GetDirectories(source);
                if (dirs.Length == 1) source = dirs[0];
            }
            string bat = Path.Combine(temp, "apply.cmd");
            string destination = root.TrimEnd('\\');
            File.WriteAllText(bat,
                "@echo off\r\n" +
                ":wait\r\n" +
                "tasklist /FI \"PID eq " + Process.GetCurrentProcess().Id + "\" | find \"" + Process.GetCurrentProcess().Id + "\" >nul\r\n" +
                "if not errorlevel 1 (\r\n" +
                "  timeout /t 1 /nobreak >nul\r\n" +
                "  goto wait\r\n" +
                ")\r\n" +
                "xcopy /E /Y /I \"" + source + "\\*\" \"" + destination + "\\\" >nul\r\n" +
                "start \"\" \"" + Application.ExecutablePath + "\"\r\n",
                Encoding.Default);
            Process.Start(new ProcessStartInfo("cmd.exe", "/c \"" + bat + "\"") { CreateNoWindow = true, UseShellExecute = false });
            Application.Exit();
        }
        catch (Exception ex)
        {
            ShowUpdateAvailable(null);
            status.Text = UpdateError(ex);
        }
        finally
        {
            updateBusy = false;
            updateButton.Enabled = true;
        }
    }

    static void EnableTls()
    {
        // .NET 4.0 defaults to TLS 1.0. GitHub requires TLS 1.2 (3072).
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)768 | (SecurityProtocolType)192;
    }

    string ReadText(string name)
    {
        string path = Path.Combine(root, name);
        return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8).Trim() : "";
    }

    static string LatestReleaseTag(string repo)
    {
        HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://github.com/" + repo + "/releases/latest");
        req.UserAgent = "VibeConfig";
        req.AllowAutoRedirect = false;
        req.Timeout = 20000;
        HttpWebResponse resp = null;
        try
        {
            resp = (HttpWebResponse)req.GetResponse();
        }
        catch (WebException ex)
        {
            resp = ex.Response as HttpWebResponse;
            if (resp == null) throw;
        }
        using (resp)
        {
            string location = resp.Headers["Location"];
            if (string.IsNullOrEmpty(location))
                throw new Exception("GitHub не вернул адрес последнего релиза.");
            int slash = location.LastIndexOf('/');
            if (slash < 0 || slash == location.Length - 1)
                throw new Exception("Не удалось прочитать версию последнего релиза.");
            return location.Substring(slash + 1);
        }
    }

    static string UpdateError(Exception ex)
    {
        WebException web = ex as WebException;
        if (web == null && ex.InnerException is WebException)
            web = (WebException)ex.InnerException;
        HttpWebResponse resp = web == null ? null : web.Response as HttpWebResponse;
        if (resp != null && (int)resp.StatusCode == 403)
            return "GitHub временно отклонил проверку обновления. Попробуйте ещё раз позже.";
        if (resp != null && (int)resp.StatusCode == 404)
            return "На GitHub не найден релиз VibeConfig.";
        return ex.Message;
    }

    static int CompareVersion(string left, string right)
    {
        string[] a = left.Split('.');
        string[] b = right.Split('.');
        int count = Math.Max(a.Length, b.Length);
        for (int i = 0; i < count; i++)
        {
            int x, y;
            int.TryParse(i < a.Length ? a[i] : "0", out x);
            int.TryParse(i < b.Length ? b[i] : "0", out y);
            if (x != y) return x.CompareTo(y);
        }
        return 0;
    }

    void BrowseGame()
    {
        using (var dialog = new FolderBrowserDialog())
        {
            dialog.Description = "Выберите папку APB Reloaded";
            dialog.ShowNewFolderButton = false;
            if (Directory.Exists(GamePath)) dialog.SelectedPath = GamePath;
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            gameBox.Text = dialog.SelectedPath;
            status.Text = IsGameFolder(GamePath)
                ? "Папка игры выбрана."
                : "В этой папке нет Binaries\\APB.exe.";
        }
    }

    string LoadGamePath()
    {
        string saved = Path.Combine(root, "gamepath.txt");
        if (File.Exists(saved))
        {
            string remembered = File.ReadAllText(saved, Encoding.UTF8).Trim();
            if (IsGameFolder(remembered)) return remembered;
        }
        foreach (string candidate in FindGameFolders())
            if (IsGameFolder(candidate)) return candidate;
        return @"C:\SteamLibrary\steamapps\common\APB Reloaded";
    }

    static bool IsGameFolder(string path)
    {
        return !string.IsNullOrEmpty(path) && File.Exists(Path.Combine(path, @"Binaries\APB.exe"));
    }

    static System.Collections.Generic.IEnumerable<string> FindGameFolders()
    {
        string[] roots =
        {
            @"C:\SteamLibrary",
            @"D:\SteamLibrary",
            @"E:\SteamLibrary",
            @"C:\Program Files (x86)\Steam",
            @"C:\Program Files\Steam"
        };
        foreach (string library in roots)
            yield return Path.Combine(library, @"steamapps\common\APB Reloaded");

        string[] vdfs =
        {
            @"C:\Program Files (x86)\Steam\config\libraryfolders.vdf",
            @"C:\Program Files\Steam\config\libraryfolders.vdf"
        };
        foreach (string vdf in vdfs)
        {
            if (!File.Exists(vdf)) continue;
            foreach (string line in File.ReadAllLines(vdf))
            {
                int mark = line.IndexOf("\"path\"", StringComparison.OrdinalIgnoreCase);
                if (mark < 0) continue;
                int first = line.IndexOf('"', mark + 6);
                int second = first < 0 ? -1 : line.IndexOf('"', first + 1);
                int third = second < 0 ? -1 : line.IndexOf('"', second + 1);
                int fourth = third < 0 ? -1 : line.IndexOf('"', third + 1);
                if (third < 0 || fourth < 0) continue;
                string folder = line.Substring(third + 1, fourth - third - 1).Replace("\\\\", "\\");
                yield return Path.Combine(folder, @"steamapps\common\APB Reloaded");
            }
        }
    }

    static string Replace(string line, string prefix, string value)
    {
        return line.StartsWith(prefix) ? value : line;
    }

    static void SetKey(string path, string prefix, string value)
    {
        if (!File.Exists(path)) return;
        Patch(path, line => Replace(line, prefix, value));
    }

    static void Patch(string path, Func<string, string> edit)
    {
        string[] lines = File.ReadAllLines(path, Encoding.Default);
        for (int i = 0; i < lines.Length; i++) lines[i] = edit(lines[i]);
        File.WriteAllLines(path, lines, Encoding.Default);
    }
}

// Only staged files reach Apply*. The on-disk journal is published before touching APB.
sealed class GameBackup : IDisposable
{
    const string Config = @"APBGame\Config";
    const string Loc = @"APBGame\Localization";
    const string Ger = Loc + @"\GER";
    const string Int = Loc + @"\INT";
    const string Exe = @"Binaries\APB.exe";
    const string Missing = "-";
    const string Folder = "DIR";
    static readonly string[] targets = {
        @"Engine\Config\BaseEngine.ini", Int + @"\Options.int",
        Config + @"\APBEngine.ini", Config + @"\DefaultEngine.ini",
        Config + @"\APBMachineOptions.ini", Config + @"\APBCompat.ini",
        Config + @"\DefaultUI.ini", Config + @"\APBUI.ini",
        Config + @"\DefaultInput.ini", Config + @"\Default-FRA-Input.ini",
        Config + @"\APBGame.ini", Config + @"\DefaultGame.ini", Loc, Int, Ger
    };
    static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
    static readonly string Home = Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), @"VibeConfig\Backups");
    public readonly string Game;
    readonly string store;
    readonly string stateFile;
    readonly string original;
    readonly FileStream gate;

    // '-' means absent, DIR means directory, otherwise the value is SHA-256.
    sealed class Index : SortedDictionary<string, string>
    {
        public string ExeHash, OriginalHash, Pending, SnapshotHash, PlanHash;
        public string Date = DateTime.UtcNow.ToString("o");
        public Index() : base(Names) { }

        public string At(string name)
        {
            string value;
            return TryGetValue(name, out value) ? value : Missing;
        }
    }

    static string Hex(byte[] bytes)
    {
        return BitConverter.ToString(bytes).Replace("-", "");
    }

    static string Digest(string text)
    {
        using (var sha = SHA256.Create()) return Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(text)));
    }

    static string Hash(string file)
    {
        using (var stream = File.OpenRead(file))
        using (var sha = SHA256.Create()) return Hex(sha.ComputeHash(stream));
    }

    static bool Exists(string path)
    {
        try
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Ссылка или точка подключения: " + path);
            return true;
        }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }

    static void CheckParents(string path)
    {
        for (var dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
            Exists(dir.FullName);
    }

    static string CheckedPath(string root, string name)
    {
        string path = Path.Combine(root, name);
        CheckParents(Path.GetDirectoryName(path));
        Exists(path);
        return path;
    }

    static string Value(string root, string name)
    {
        string path = CheckedPath(root, name);
        if (!Exists(path)) return Missing;
        return (File.GetAttributes(path) & FileAttributes.Directory) != 0 ? Folder : Hash(path);
    }

    static void Require(bool ok, string path)
    {
        if (!ok) throw new IOException("Не прошла проверка целостности или изменён путь: " + path);
    }

    static void ValidateName(string name)
    {
        if (Array.IndexOf(targets, name) >= 0) return;
        Require(name.StartsWith(Ger + "\\", StringComparison.OrdinalIgnoreCase), name);
        foreach (string part in name.Split('\\'))
            Require(part.Length > 0 && part.TrimEnd(' ', '.') == part &&
                part.IndexOfAny(Path.GetInvalidFileNameChars()) < 0, name);
    }

    #if VIBECONFIG_TESTS
    // This injection is compiled exclusively into VersionGuardTests.exe.
    internal static string FixtureGamePath;
    internal static string FixtureRunningProcess;
    #endif

    static string RunningGameProcess(string game)
    {
        #if VIBECONFIG_TESTS
        if (FixtureGamePath != null && String.Equals(game, FixtureGamePath, StringComparison.OrdinalIgnoreCase))
            return FixtureRunningProcess;
        #endif
        foreach (string processName in new[] { "APB", "APBLauncher", "APBLauncherUAC" })
        {
            Process[] running = Process.GetProcessesByName(processName);
            foreach (Process process in running) process.Dispose();
            if (running.Length > 0) return processName;
        }
        return null;
    }

    static void CheckGame(string game)
    {
        CheckParents(game);
        if (game.Length < 3 || !File.Exists(CheckedPath(game, Exe)))
            throw new IOException("Выберите папку APB Reloaded с Binaries\\APB.exe.");
        string processName = RunningGameProcess(game);
        if (processName != null)
            throw new IOException("Сначала закройте APB Reloaded и официальный лаунчер APB (" + processName + ").");
    }

    // Patches.xml is the launcher's local client-version marker, not proof that
    // every file was successfully installed. Pair it with the executable hash.
    static string BuildIdentity(string game)
    {
        string patches = CheckedPath(game, "Patches.xml");
        if (!File.Exists(patches))
            throw new IOException("Не удалось определить версию APB: нет Patches.xml. Откройте официальный лаунчер и дождитесь проверки файлов.");
        var settings = new System.Xml.XmlReaderSettings {
            DtdProcessing = System.Xml.DtdProcessing.Prohibit, XmlResolver = null
        };
        Version version = null;
        using (var reader = System.Xml.XmlReader.Create(patches, settings))
        {
            while (reader.Read())
            {
                if (reader.NodeType != System.Xml.XmlNodeType.Element || reader.Depth != 1 ||
                    reader.Name != "Patch" || reader.GetAttribute("Name") != "Client") continue;
                Version parsed;
                if (!Version.TryParse(reader.GetAttribute("Version"), out parsed) || version != null)
                    throw new IOException("Некорректная версия клиента в Patches.xml.");
                version = parsed;
            }
        }
        if (version == null) throw new IOException("В Patches.xml отсутствует версия клиента APB.");
        return "VC2:" + version.ToString() + ":" + Value(game, Exe);
    }

    static string ValidateGame(string path)
    {
        if (String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) ||
            path.StartsWith(@"\\") || path.Length < 3 || path[1] != ':' || path[2] != '\\')
            throw new IOException("Укажите полный локальный путь к APB Reloaded.");
        string game = Path.GetFullPath(path).TrimEnd('\\');
        CheckGame(game);
        return game;
    }

    public static ProcessStartInfo RepairLauncher(string path)
    {
        string game = ValidateGame(path);
        string launcher = CheckedPath(game, @"Launcher\APBLauncher.exe");
        if (!File.Exists(launcher))
            throw new FileNotFoundException("В выбранной папке отсутствует лаунчер APB:\n" + launcher);
        return new ProcessStartInfo(launcher) {
            WorkingDirectory = Path.GetDirectoryName(launcher),
            UseShellExecute = true
        };
    }

    public GameBackup(string path)
    {
        Game = ValidateGame(path);
        string id = Digest(Game.ToUpperInvariant()).Substring(0, 32);
        store = Path.Combine(Home, id);
        original = Path.Combine(store, "original");
        stateFile = Path.Combine(store, "state");
        Require(!Names.Equals(Home, Game) && !Home.StartsWith(Game + "\\", StringComparison.OrdinalIgnoreCase) &&
            !Game.StartsWith(Home + "\\", StringComparison.OrdinalIgnoreCase), Home);
        CheckParents(Home);
        Directory.CreateDirectory(Home);
        gate = new FileStream(CheckedPath(Home, id + ".lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
    }

    public void Dispose() { gate.Dispose(); }

    string ArchiveStore()
    {
        CheckParents(store);
        string archive = store + ".archive-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss") + "-" + Guid.NewGuid().ToString("N");
        Directory.Move(store, archive);
        // The per-installation lock remains held; the old data is never deleted.
        gate.SetLength(0);
        gate.Flush(true);
        return archive;
    }

    // An atomic state replacement is the commit point, including for recovery.
    static string Save(string file, string game, Index index)
    {
        var body = new StringBuilder();
        body.AppendLine(String.Join("|", "VC1", game, index.Date, index.ExeHash,
            index.OriginalHash, index.Pending, index.SnapshotHash, index.PlanHash));
        foreach (var item in index)
            body.AppendLine(item.Key + "|" + item.Value);
        string payload = body.ToString();
        string checksum = Digest(payload);
        string temp = file + "." + Guid.NewGuid().ToString("N");
        using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            byte[] bytes = Encoding.UTF8.GetBytes(checksum + "\n" + payload);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }
        if (Exists(file)) File.Replace(temp, file, null);
        else File.Move(temp, file);
        return checksum;
    }

    static Index Read(string file, string game, string checksum)
    {
        CheckParents(file);
        string text = File.ReadAllText(file, Encoding.UTF8);
        int split = text.IndexOf('\n');
        Require(split == 64, file);
        string payload = text.Substring(split + 1);
        string digest = Digest(payload);
        Require(digest == text.Substring(0, split) && (checksum == null || checksum == digest), file);
        using (var reader = new StringReader(payload))
        {
            string[] fields = reader.ReadLine().Split('|');
            Require(fields.Length == 8 && fields[0] == "VC1" && Names.Equals(fields[1], game), file);
            var index = new Index { Date = fields[2], ExeHash = fields[3], OriginalHash = fields[4],
                Pending = fields[5], SnapshotHash = fields[6], PlanHash = fields[7] };
            if (index.Pending.Length > 0) Guid.ParseExact(index.Pending, "N");
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                string[] parts = line.Split('|');
                Require(parts.Length == 2, file);
                ValidateName(parts[0]);
                index.Add(parts[0], parts[1]);
            }
            return index;
        }
    }

    static void ScanGer(string root, string name, Index index)
    {
        foreach (string path in Directory.GetFileSystemEntries(Path.Combine(root, name)))
        {
            string child = Path.Combine(name, Path.GetFileName(path));
            ValidateName(child);
            index.Add(child, Value(root, child));
            if (index[child] == Folder) ScanGer(root, child, index);
        }
    }

    static Index Scan(string root)
    {
        var index = new Index();
        foreach (string name in targets)
        {
            string value = Value(root, name);
            bool dir = name == Ger || name == Loc || name == Int;
            Require(value == Missing || (value == Folder) == dir, Path.Combine(root, name));
            index.Add(name, value);
        }
        if (index[Ger] == Folder) ScanGer(root, Ger, index);
        return index;
    }

    static void Copy(string source, string target, string hash, Action onCreated = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        using (var input = File.OpenRead(source))
        using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            if (onCreated != null) onCreated();
            input.CopyTo(output);
            output.Flush(true);
        }
        Require(Hash(target) == hash, target);
    }

    static void Verify(string root, Index index)
    {
        foreach (var item in index)
            Require(Value(root, item.Key) == item.Value, Path.Combine(root, item.Key));
    }

    string Capture(string folder, Index index)
    {
        Directory.CreateDirectory(folder);
        foreach (var item in index)
        {
            string dest = Path.Combine(folder, item.Key);
            if (item.Value == Folder) Directory.CreateDirectory(dest);
            else if (item.Value != Missing) Copy(CheckedPath(Game, item.Key), dest, item.Value);
        }
        string digest = Save(Path.Combine(folder, "manifest"), Game, index);
        LoadSnapshot(folder, digest);
        return digest;
    }

    Index LoadSnapshot(string folder, string digest)
    {
        var index = Read(Path.Combine(folder, "manifest"), Game, digest);
        foreach (string name in targets) Require(index.ContainsKey(name), folder);
        Verify(folder, index);
        return index;
    }

    public static IEnumerable<string> Interrupted()
    {
        if (!Directory.Exists(Home)) yield break;
        CheckParents(Home);
        foreach (string dir in Directory.GetDirectories(Home))
        {
            if (Path.GetFileName(dir).Length != 32) continue;
            string file = CheckedPath(dir, "state");
            if (!Exists(file)) continue;
            string[] header;
            using (var reader = File.OpenText(file))
            {
                reader.ReadLine();
                header = (reader.ReadLine() ?? "").Split('|');
            }
            // Recovery replaces this journal, so release the read handle before yielding.
            if (header.Length == 8 && header[5].Length > 0 &&
                Read(file, header[1], null).Pending.Length > 0)
                yield return header[1];
        }
    }

    public bool Recover(Func<string, bool> confirm)
    {
        CheckParents(store);
        if (!Exists(store)) return false;
        Index state = Read(stateFile, Game, null);
        if (String.IsNullOrEmpty(state.Pending)) return false;
        if (!confirm("Обнаружена незавершённая операция в " + Game +
            ".\nВосстановить состояние перед ней? Задача и ярлык не меняются."))
            throw new IOException("Завершите восстановление перед следующей операцией.");
        string snapshot = Path.Combine(store, state.Pending, "before");
        Index before = LoadSnapshot(snapshot, state.SnapshotHash);
        string currentExe = BuildIdentity(Game);
        if (currentExe != before.ExeHash)
        {
            if (!confirm("Версия APB изменилась или резервная копия создана старой версией VibeConfig. " +
                "Откат поверх другой сборки заблокирован.\n" +
                "Сначала выполните Repair в официальном лаунчере и закройте его.\n" +
                "Если Repair уже завершён, архивировать старый журнал без изменения игровых файлов?"))
                throw new IOException("Восстановление отложено. Снимок сохранён: " + snapshot);
            CheckGame(Game);
            Require(BuildIdentity(Game) == currentExe, "Версия APB изменилась повторно");
            Index obsoletePlan = Read(Path.Combine(store, state.Pending, "plan"), Game, state.PlanHash);
            foreach (string key in obsoletePlan.Keys) CleanTemporary(key, state.Pending);
            ArchiveStore();
            return true;
        }
        Undo(state, currentExe);
        return true;
    }

    void Undo(Index state, string expectedExe)
    {
        string transaction = Path.Combine(store, state.Pending);
        string snapshot = Path.Combine(transaction, "before");
        Index before = LoadSnapshot(snapshot, state.SnapshotHash);
        Index plan = Read(Path.Combine(transaction, "plan"), Game, state.PlanHash);
        CheckGame(Game);
        Require(BuildIdentity(Game) == expectedExe, "Во время операции изменилась версия APB");
        // A failed or interrupted write can leave a mixture of old and new files.
        // Never replace a third version produced by another program.
        var errors = new List<string>();
        foreach (string key in Ordered(plan, before))
        {
            try
            {
                CleanTemporary(key, state.Pending);
                string current = Value(Game, key);
                if (current == before.At(key)) continue;
                Require(current == plan[key], key);
                WriteChange(snapshot, key, current, before.At(key), state.Pending);
            }
            catch (Exception ex) { errors.Add(key + ": " + ex.Message); }
        }
        if (errors.Count > 0) throw new IOException("Снимок: " + snapshot + "\n" + String.Join("\n", errors.ToArray()));
        state.Pending = state.SnapshotHash = state.PlanHash = null;
        Save(stateFile, Game, state);
    }

    // Create parent directories first. Remove empty directories last, deepest first.
    static IEnumerable<string> Ordered(Index changes, Index desired)
    {
        var remove = new List<string>();
        foreach (string name in changes.Keys)
        {
            if (desired.At(name) == Folder) yield return name;
            else if (desired.At(name) == Missing) remove.Add(name);
            else yield return name;
        }
        remove.Reverse();
        foreach (string name in remove) yield return name;
    }

    // Per-transaction temporary files are deterministic and can be recovered
    // even when the process ended before reaching its finally block.
    string TemporaryPath(string name, string transactionId)
    {
        Guid.ParseExact(transactionId, "N");
        ValidateName(name);
        string target = CheckedPath(Game, name);
        return Path.Combine(Path.GetDirectoryName(target),
            "VibeConfig-" + transactionId + "-" + Digest(name.ToUpperInvariant()).Substring(0, 16) + ".tmp");
    }

    void CleanTemporary(string name, string transactionId)
    {
        string path = TemporaryPath(name, transactionId);
        if (!Exists(path)) return;
        Require((File.GetAttributes(path) & FileAttributes.Directory) == 0, path);
        File.Delete(path);
        Require(!Exists(path), path);
    }

    void WriteChange(string source, string name, string from, string to, string transactionId)
    {
        CheckGame(Game);
        string file = CheckedPath(Game, name);
        Require(Value(Game, name) == from, file);
        if (to == Folder)
        {
            Require(from == Missing, file);
            Directory.CreateDirectory(file);
        }
        else if (to == Missing)
        {
            Require(from != Missing, file);
            if (from == Folder)
            {
                if (Directory.GetFileSystemEntries(file).Length != 0) return;
                Directory.Delete(file);
            }
            else File.Delete(file);
        }
        else
        {
            Require(from != Folder && Directory.Exists(Path.GetDirectoryName(file)), file);
            string temp = TemporaryPath(name, transactionId);
            Require(!Exists(temp), temp);
            bool created = false;
            try
            {
                Copy(CheckedPath(source, name), temp, to, delegate { created = true; });
                Require(Value(Game, name) == from, file);
                if (from == Missing) File.Move(temp, file);
                else File.Replace(temp, file, null);
            }
            finally { if (created && Exists(temp)) CleanTemporary(name, transactionId); }
        }
        Require(Value(Game, name) == to, file);
    }

    string Stage(string transaction, string snapshot, Index before, Action<string> apply)
    {
        string stage = Path.Combine(transaction, "stage");
        Directory.CreateDirectory(Path.Combine(stage, Config));
        Directory.CreateDirectory(Path.Combine(stage, @"Engine\Config"));
        foreach (var item in before)
        {
            if (item.Key.StartsWith(Ger + "\\", StringComparison.OrdinalIgnoreCase) ||
                item.Value == Folder || item.Value == Missing) continue;
            Copy(Path.Combine(snapshot, item.Key), Path.Combine(stage, item.Key), item.Value);
        }
        apply(stage);
        return stage;
    }

    static Index InstallPlan(Index before, Index staged, Index state, Index baseline, bool localization)
    {
        var plan = new Index();
        foreach (var item in staged)
        {
            if (item.Value == Missing || item.Value == before.At(item.Key)) continue;
            Require(item.Value != Folder || before.At(item.Key) == Missing, item.Key);
            plan.Add(item.Key, item.Value);
        }
        // Keep unrelated GER entries, including user subdirectories, across presets.
        if (localization)
            foreach (var item in state)
                if (item.Key.StartsWith(Ger + "\\", StringComparison.OrdinalIgnoreCase) &&
                    item.Value != Missing && baseline.At(item.Key) == Missing &&
                    before.At(item.Key) == item.Value && staged.At(item.Key) == Missing)
                    plan[item.Key] = Missing;
        return plan;
    }

    static Index RestorePlan(Index before, Index baseline, Index state, List<string> skipped)
    {
        var plan = new Index();
        foreach (var item in state)
        {
            string key = item.Key;
            string old = baseline.At(key);
            string current = before.At(key);
            if (current == old) continue;
            if (old == Missing && current != item.Value)
            {
                skipped.Add(key);
                continue;
            }
            plan.Add(key, old);
            // An external launcher can remove an entire language folder.
            if (old != Missing && key.StartsWith(Loc + "\\", StringComparison.OrdinalIgnoreCase))
            {
                if (before.At(Loc) == Missing) plan[Loc] = Folder;
                if (key == Ger || key == Int) continue;
                string parent = key.StartsWith(Ger + "\\", StringComparison.OrdinalIgnoreCase) ? Ger : Int;
                if (before.At(parent) == Missing && baseline.At(parent) == Folder)
                    plan[parent] = Folder;
            }
        }
        return plan;
    }

    public string Run(bool restore, bool localization, Action<string> prepare, Func<string, bool> confirm, Action<string> report = null)
    {
        if (report != null) report("Проверка файлов...");
        CheckGame(Game);
        CheckParents(store);
        if (!Exists(store) && (restore || gate.Length > 0))
            throw new IOException("Для этой папки APB нет исходной копии.\n" + store);
        Index state = null;
        Index baseline = null;
        if (Exists(store))
        {
            state = Read(stateFile, Game, null);
            if (!String.IsNullOrEmpty(state.Pending))
                throw new IOException("Сначала завершите восстановление.");
            baseline = LoadSnapshot(original, state.OriginalHash);
            if (restore && state.Count == 0) throw new IOException("Нет изменений VibeConfig для отката.");
        }
        Index before = Scan(Game);
        before.ExeHash = BuildIdentity(Game);
        if (state != null && (before.ExeHash != state.ExeHash || before.ExeHash != baseline.ExeHash))
        {
            if (restore)
                throw new IOException("Откат заблокирован: резервная копия относится к другой или неизвестной сборке APB.\n" +
                    "Используйте Repair в официальном лаунчере. Старая копия сохранена: " + original);
            if (!confirm("Версия APB изменилась или прежняя копия не содержит информации о сборке.\n" +
                "Сначала выполните Repair в официальном лаунчере, чтобы получить актуальные оригинальные файлы.\n" +
                "Если Repair уже завершён и лаунчер закрыт, создать новую исходную копию текущих файлов? " +
                "Прежняя резервная копия будет архивирована.")) return null;
            CheckGame(Game);
            Require(BuildIdentity(Game) == before.ExeHash, "Версия APB изменилась повторно");
            ArchiveStore();
            state = null;
            baseline = null;
            before = Scan(Game);
            before.ExeHash = BuildIdentity(Game);
        }
        if (state == null)
        {
            if (report != null) report("Исходная копия...");
            string init = store + "." + Guid.NewGuid().ToString("N");
            state = new Index { ExeHash = before.ExeHash };
            state.OriginalHash = Capture(Path.Combine(init, "original"), before);
            Save(Path.Combine(init, "state"), Game, state);
            Directory.Move(init, store);
            baseline = LoadSnapshot(original, state.OriginalHash);
        }

        if (gate.Length == 0)
        {
            gate.WriteByte(1);
            gate.Flush(true);
        }
        string id = Guid.NewGuid().ToString("N");
        string transaction = Path.Combine(store, id);
        string snapshot = Path.Combine(transaction, "before");
        if (report != null) report("Резервная копия...");
        string snapshotHash = Capture(snapshot, before);
        string stage = Path.Combine(transaction, "stage");
        try
        {
            if (report != null) report(restore ? "Подготовка отката..." : "Подготовка пресета...");
            string source = restore ? original : Stage(transaction, snapshot, before, prepare);
            return Commit(restore, localization, confirm, state, baseline, before, id, source, snapshotHash, report);
        }
        finally
        {
            // The staged preset is disposable. Keep both verified snapshots and the journal.
            try
            {
                CheckParents(stage);
                if (Directory.Exists(stage)) Directory.Delete(stage, true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    string Commit(bool restore, bool localization, Func<string, bool> confirm, Index state,
        Index baseline, Index before, string id, string source, string snapshotHash, Action<string> report)
    {
        string transaction = Path.Combine(store, id);
        string snapshot = Path.Combine(transaction, "before");
        var skipped = new List<string>();
        Index plan = restore ? RestorePlan(before, baseline, state, skipped)
            : InstallPlan(before, Scan(source), state, baseline, localization);
        var conflicts = new List<string>();
        foreach (string key in state.Keys)
            if (before.At(key) != state[key]) conflicts.Add(key);
        foreach (string key in plan.Keys)
        {
            if (before.At(key) == baseline.At(key)) continue;
            if (state.ContainsKey(key) && state[key] != Missing) continue;
            if (baseline.At(key) == Missing && before.At(key) != Folder)
                throw new IOException("После создания копии появился сторонний файл. Сохраните его отдельно: " + key);
            conflicts.Add(key);
        }
        if (restore && !confirm("Откатить изменения VibeConfig в папке\n" + Game +
            "?\n" + original + "\nИсходная копия от " + DateTime.Parse(baseline.Date, System.Globalization.CultureInfo.InvariantCulture).ToLocalTime() +
            ". Будут возвращены изменённые файлы и удалены созданные VibeConfig.\nЗадача и ярлык APB не меняются."))
            return null;
        if (before.ExeHash != state.ExeHash || before.ExeHash != baseline.ExeHash || conflicts.Count > 0)
        {
            string details = String.Join("\n", conflicts.GetRange(0, Math.Min(8, conflicts.Count)).ToArray());
            if (!confirm("APB или файлы конфигурации изменились после копирования. Возможна другая версия игры.\n" +
                details + "\nСнимок текущих файлов:\n" + snapshot + "\n" +
                (restore ? "Отдельно подтвердите восстановление старой копии поверх текущих файлов." :
                "Применить пресет поверх текущих файлов? Исходная копия останется прежней.")))
                return null;
        }

        // Confirm both the data and the live preconditions after any modal dialogs.
        if (report != null) report("Проверка плана...");
        string planHash = Save(Path.Combine(transaction, "plan"), Game, plan);
        Read(Path.Combine(transaction, "plan"), Game, planHash);
        LoadSnapshot(snapshot, snapshotHash);
        LoadSnapshot(original, state.OriginalHash);
        Verify(source, plan);
        CheckGame(Game);
        Require(BuildIdentity(Game) == before.ExeHash, "Версия APB изменилась перед применением");
        foreach (string key in plan.Keys)
        {
            Require(Value(Game, key) == before.At(key), key);
            // The journal owns only these previously nonexistent names.
            Require(!Exists(TemporaryPath(key, id)), key);
        }

        state.Pending = id;
        state.SnapshotHash = snapshotHash;
        state.PlanHash = planHash;
        Save(stateFile, Game, state);
        try
        {
            Index journal = Read(stateFile, Game, null);
            Require(journal.Pending == id && journal.PlanHash == planHash && journal.SnapshotHash == snapshotHash, stateFile);
            var next = new Index { OriginalHash = state.OriginalHash, ExeHash = before.ExeHash };
            if (!restore)
                foreach (var item in state) next.Add(item.Key, item.Value);
            int processed = 0;
            if (report != null) report("Запись 0/" + plan.Count);
            foreach (string key in Ordered(plan, plan))
            {
                WriteChange(source, key, before.At(key), plan[key], id);
                if (!restore) next[key] = plan[key];
                processed++;
                if (report != null) report("Запись " + processed + "/" + plan.Count);
            }
            if (report != null) report("Проверка результата...");
            CheckGame(Game);
            Require(BuildIdentity(Game) == before.ExeHash, "Версия APB изменилась во время применения");
            foreach (var item in plan)
            {
                if (item.Value == Missing && before.At(item.Key) == Folder) continue;
                Require(Value(Game, item.Key) == item.Value, item.Key);
            }
            Save(stateFile, Game, next);
        }
        catch (Exception failure)
        {
            if (report != null) report("Автоматический откат...");
            try { Undo(state, before.ExeHash); }
            catch (Exception recovery)
            {
                throw new IOException("Ошибка операции: " + failure.Message +
                    "\nНе удалось завершить автоматический откат: " + recovery.Message +
                    "\nСнимок сохранён: " + snapshot + "\nПовторите восстановление при запуске.", recovery);
            }
            throw new IOException("Предыдущее состояние восстановлено.\n" + failure.Message, failure);
        }
        return skipped.Count == 0 ? "Операция завершена." :
            "Сохранены файлы, изменённые другими программами:\n" + String.Join("\n", skipped.ToArray());
    }
}

sealed class NamePrompt : Form
{
    readonly TextBox box = new TextBox();
    readonly SkinCombo existing = new SkinCombo();
    readonly SkinRadio replace = new SkinRadio();
    readonly SkinRadio create = new SkinRadio();
    public bool OverwriteExisting { get { return replace.Checked; } }
    public string PresetName
    {
        get { return replace.Checked ? existing.SelectedItem as string : box.Text; }
    }

    public NamePrompt(Look look, List<string> names, string selected)
    {
        Text = "Сохранить пресет";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(420, 244);
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        Font = new Font(look.FontName, 10);

        replace.Text = "Обновить существующий пресет";
        replace.SetBounds(18, 16, 384, 24);
        existing.SetBounds(18, 46, 384, 30);
        foreach (string name in names) existing.Items.Add(name);
        if (names.Count > 0) existing.SelectedIndex = 0;
        create.Text = "Сохранить как новый";
        create.SetBounds(18, 100, 384, 24);

        box.Left = 18;
        box.Top = 132;
        box.Width = 384;
        box.Height = 28;

        var ok = new SkinButton();
        ok.Text = "Сохранить";
        ok.Left = 188;
        ok.Top = 192;
        ok.Width = 110;
        ok.Height = 32;
        ok.Accent = true;
        ok.DialogResult = DialogResult.OK;
        ok.FlatStyle = FlatStyle.Flat;
        ok.FlatAppearance.BorderSize = 0;

        var cancel = new SkinButton();
        cancel.Text = "Отмена";
        cancel.Left = 304;
        cancel.Top = 192;
        cancel.Width = 98;
        cancel.Height = 32;
        cancel.DialogResult = DialogResult.Cancel;
        cancel.FlatStyle = FlatStyle.Flat;
        cancel.FlatAppearance.BorderSize = 0;

        Color back = look.Back;
        Color text = look.Text;
        Color mute = look.Mute;
        Color card = look.Card;
        Color field = look.Field;
        Color accent = look.Accent;

        BackColor = back;
        ForeColor = text;
        box.BackColor = field;
        box.ForeColor = text;
        box.BorderStyle = BorderStyle.FixedSingle;
        ok.BackColor = accent;
        ok.ForeColor = Color.White;
        cancel.BackColor = card;
        cancel.ForeColor = text;

        AcceptButton = ok;
        CancelButton = cancel;
        Controls.Add(replace);
        Controls.Add(existing);
        Controls.Add(create);
        Controls.Add(box);
        Controls.Add(ok);
        Controls.Add(cancel);
        existing.BackColor = field;
        existing.ForeColor = text;
        replace.ForeColor = create.ForeColor = text;
        replace.BackColor = create.BackColor = back;
        replace.Enabled = names.Count > 0;
        if (selected != null && names.Contains(selected))
        {
            existing.SelectedItem = selected;
            replace.Checked = true;
        }
        else create.Checked = true;
        Action refresh = () => { existing.Enabled = replace.Checked; box.Enabled = create.Checked; ok.Enabled = replace.Checked ? existing.SelectedIndex >= 0 : !String.IsNullOrWhiteSpace(box.Text); };
        replace.CheckedChanged += (s, e) => refresh();
        create.CheckedChanged += (s, e) => refresh();
        existing.SelectedIndexChanged += (s, e) => refresh();
        box.TextChanged += (s, e) => refresh();
        Shown += (s, e) => { Skin.WindowLook(this, look.Id == "hoshinima"); if (create.Checked) box.Focus(); else existing.Focus(); };
        refresh();
    }
}

sealed class Look
{
    public string Id;
    public string Name;
    public Color Back;
    public Color Panel;
    public Color Card;
    public Color Field;
    public Color Text;
    public Color Mute;
    public Color Accent;
    public Color Line;
    public Color Hover;
    public Color Press;
    public Color Preview;
    public string FontName;
    public bool Square;
    public bool AuroraDefault;

    public static Look ById(string id)
    {
        foreach (Look look in All())
            if (look.Id == id) return look;
        return All()[0];
    }

    public static Look[] All()
    {
        return new Look[]
        {
            Make("normal", "Обычный", "Segoe UI", false, false,
                C(16,18,22), C(28,31,38), C(36,40,48), C(22,24,30), C(236,238,242), C(156,164,176), C(255,122,48), C(58,64,76), C(48,54,64), C(64,70,82), C(12,13,16)),
            Make("hoshinima", "HOSHINIMA", "Segoe UI", false, true,
                C(3,3,4), C(9,9,11), C(9,9,11), C(5,5,6), C(202,202,207), C(146,146,152), C(247,45,52), C(91,91,98), C(25,11,13), C(45,12,15), C(3,3,4)),
            Make("terminal", "Терминал", "Consolas", true, false,
                C(6,10,8), C(10,16,12), C(14,22,16), C(4,8,6), C(196,232,196), C(110,160,120), C(72,220,112), C(28,52,34), C(20,40,26), C(28,64,38), C(4,8,6)),
            Make("dock", "Плавающий док", "Segoe UI", false, true,
                C(14,16,24), C(22,26,38), C(30,34,48), C(16,18,28), C(232,236,244), C(150,158,176), C(88,140,255), C(48,56,78), C(40,48,70), C(56,66,92), C(10,12,18)),
            Make("tiling", "Тайлинг", "Segoe UI", false, false,
                C(18,16,12), C(28,24,18), C(38,32,22), C(22,18,12), C(244,236,220), C(176,160,132), C(232,168,64), C(72,60,36), C(56,46,28), C(78,62,34), C(14,12,8)),
            Make("white-road", "Белая дорога", "Segoe UI", false, true,
                C(244,240,230), C(250,247,240), C(236,230,216), C(255,252,246), C(48,42,32), C(120,108,88), C(184,148,64), C(214,204,180), C(226,216,192), C(210,196,164), C(232,226,214)),
            Make("ruby", "Рубин", "Segoe UI", false, true,
                C(36,10,18), C(52,14,26), C(68,18,32), C(28,8,14), C(255,230,234), C(196,140,154), C(220,48,78), C(96,28,44), C(84,22,38), C(112,30,48), C(24,6,12)),
            Make("win98", "Windows 98", "Tahoma", true, false,
                C(192,192,192), C(212,208,200), C(192,192,192), C(255,255,255), C(0,0,0), C(64,64,64), C(0,0,128), C(128,128,128), C(180,180,180), C(160,160,160), C(160,160,160)),
            Make("win7", "Windows 7", "Segoe UI", false, true,
                C(28,68,118), C(40,88,146), C(52,102,160), C(24,56,98), C(255,255,255), C(196,216,236), C(120,180,230), C(78,124,176), C(64,112,168), C(86,136,190), C(20,52,92)),
            Make("win7-dark", "Windows 7 (тёмная)", "Segoe UI", false, true,
                C(14,24,38), C(20,34,52), C(28,44,66), C(12,20,32), C(232,240,248), C(150,170,190), C(90,160,210), C(42,64,88), C(34,54,76), C(48,72,98), C(10,18,28)),
            Make("win11-light", "Windows 11 (светлая)", "Segoe UI", false, false,
                C(243,243,243), C(255,255,255), C(249,249,249), C(255,255,255), C(26,26,26), C(96,96,96), C(0,103,192), C(220,220,220), C(232,232,232), C(214,214,214), C(230,230,230)),
            Make("win11-dark", "Windows 11 (тёмная)", "Segoe UI", false, false,
                C(32,32,32), C(43,43,43), C(50,50,50), C(28,28,28), C(255,255,255), C(180,180,180), C(96,180,255), C(70,70,70), C(62,62,62), C(78,78,78), C(24,24,24)),
            Make("oxid", "Oxid", "Segoe UI", false, true,
                C(18,24,28), C(28,36,42), C(36,46,54), C(16,22,26), C(226,236,240), C(150,168,176), C(120,196,188), C(52,70,78), C(42,60,68), C(58,80,88), C(12,18,22)),
            Make("sakura", "Сакура", "Segoe UI", false, true,
                C(255,236,242), C(255,246,249), C(255,228,236), C(255,250,252), C(70,36,50), C(150,96,116), C(220,80,130), C(236,196,210), C(248,214,224), C(236,188,204), C(250,220,230)),
            Make("lagoon", "Лагуна", "Segoe UI", false, true,
                C(8,36,40), C(12,48,54), C(16,60,66), C(6,28,32), C(220,245,242), C(140,186,180), C(48,190,180), C(28,84,88), C(20,70,74), C(32,96,98), C(6,26,30))
        };
    }

    static Look Make(string id, string name, string font, bool square, bool aurora,
        Color back, Color panel, Color card, Color field, Color text, Color mute, Color accent, Color line, Color hover, Color press, Color preview)
    {
        var look = new Look();
        look.Id = id;
        look.Name = name;
        look.FontName = font;
        look.Square = square;
        look.AuroraDefault = aurora;
        look.Back = back;
        look.Panel = panel;
        look.Card = card;
        look.Field = field;
        look.Text = text;
        look.Mute = mute;
        look.Accent = accent;
        look.Line = line;
        look.Hover = hover;
        look.Press = press;
        look.Preview = preview;
        return look;
    }

    static Color C(int r, int g, int b)
    {
        return Color.FromArgb(r, g, b);
    }
}

sealed class PersonalizeForm : Form
{
    readonly MainForm owner;
    readonly Panel styles = new Panel();
    readonly Label colorsTitle = new Label();
    readonly SkinButton reset = new SkinButton();
    readonly SkinCheck aurora = new SkinCheck();
    readonly SkinButton close = new SkinButton();
    readonly string[] colorKeys = { "back", "line", "hover", "press", "accent", "text", "mute" };
    readonly string[] colorNames = { "Фон", "Линии", "Наведение", "Нажатие", "Акцент", "Текст", "Подписи" };
    readonly Panel[] swatches = new Panel[7];
    readonly Label[] swatchNames = new Label[7];

    public PersonalizeForm(MainForm owner)
    {
        this.owner = owner;
        Text = "Персонализация";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(760, 760);
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        AutoScroll = true;

        var title = new Label();
        title.Text = "Персонализация";
        title.Left = 24;
        title.Top = 18;
        title.AutoSize = true;
        title.Font = new Font(owner.CurrentLook.FontName, 18, FontStyle.Bold);
        title.Tag = "title";

        var subtitle = new Label();
        subtitle.Text = "Стиль программы, свои цвета и фон";
        subtitle.Left = 26;
        subtitle.Top = 52;
        subtitle.AutoSize = true;
        subtitle.Tag = "mute";

        styles.Left = 20;
        styles.Top = 84;
        styles.Width = 720;
        styles.Height = 408;

        colorsTitle.Text = "Свои цвета";
        colorsTitle.Left = 26;
        colorsTitle.Top = 504;
        colorsTitle.AutoSize = true;
        colorsTitle.Font = new Font(owner.CurrentLook.FontName, 12, FontStyle.Bold);

        for (int i = 0; i < colorKeys.Length; i++)
        {
            int index = i;
            var swatch = new Panel();
            swatch.Left = 28 + i * 100;
            swatch.Top = 540;
            swatch.Width = 36;
            swatch.Height = 36;
            swatch.Cursor = Cursors.Hand;
            swatch.Click += (s, e) => PickColor(index);
            swatch.Paint += (s, e) =>
            {
                using (var pen = new Pen(owner.CurrentColor("line")))
                    e.Graphics.DrawRectangle(pen, 0, 0, swatch.Width - 1, swatch.Height - 1);
            };
            swatches[i] = swatch;

            var name = new Label();
            name.Text = colorNames[i];
            name.Left = 16 + i * 100;
            name.Top = 580;
            name.Width = 88;
            name.Height = 20;
            name.TextAlign = ContentAlignment.TopCenter;
            name.Tag = "mute";
            swatchNames[i] = name;
        }

        reset.Text = "Вернуть цвета стиля";
        reset.Left = 24;
        reset.Top = 616;
        reset.Width = 200;
        reset.Height = 32;
        reset.FlatStyle = FlatStyle.Flat;
        reset.FlatAppearance.BorderSize = 0;
        reset.Click += (s, e) => { owner.ResetColors(); PaintLook(); };

        aurora.Text = "Фон «Аврора»";
        aurora.Left = 24;
        aurora.Top = 664;
        aurora.Width = 220;
        aurora.Height = 24;
        aurora.Checked = owner.AuroraOn;
        aurora.CheckedChanged += (s, e) => owner.ChooseAurora(aurora.Checked);

        close.Text = "Закрыть";
        close.Left = 636;
        close.Top = 708;
        close.Width = 100;
        close.Height = 32;
        close.FlatStyle = FlatStyle.Flat;
        close.FlatAppearance.BorderSize = 0;
        close.Click += (s, e) => Close();

        Controls.Add(title);
        Controls.Add(subtitle);
        Controls.Add(styles);
        Controls.Add(colorsTitle);
        for (int i = 0; i < swatches.Length; i++)
        {
            Controls.Add(swatches[i]);
            Controls.Add(swatchNames[i]);
        }
        Controls.Add(reset);
        Controls.Add(aurora);
        Controls.Add(close);
        BuildStyles();
        PaintLook();
        Shown += (s, e) => Skin.WindowLook(this, owner.CurrentLook.Id == "hoshinima");
    }

    void BuildStyles()
    {
        styles.Controls.Clear();
        Look[] all = Look.All();
        for (int i = 0; i < all.Length; i++)
        {
            Look item = all[i];
            int col = i % 4;
            int row = i / 4;
            var card = new Panel();
            card.Left = col * 178;
            card.Top = row * 100;
            card.Width = 168;
            card.Height = 94;
            card.Cursor = Cursors.Hand;
            card.Tag = item.Id;
            card.Paint += (s, e) => PaintStyleCard(card, e);
            card.Click += (s, e) =>
            {
                owner.ChooseStyle(item.Id);
                aurora.Checked = owner.AuroraOn;
                PaintLook();
                styles.Invalidate(true);
            };

            var name = new Label();
            name.Text = item.Name;
            name.Left = 4;
            name.Top = 70;
            name.Width = 160;
            name.Height = 20;
            name.TextAlign = ContentAlignment.TopCenter;
            name.BackColor = item.Panel;
            name.ForeColor = item.Text;
            name.Click += (s, e) =>
            {
                owner.ChooseStyle(item.Id);
                aurora.Checked = owner.AuroraOn;
                PaintLook();
                styles.Invalidate(true);
            };
            card.Controls.Add(name);
            styles.Controls.Add(card);
        }
    }

    void PaintStyleCard(Panel card, PaintEventArgs e)
    {
        Look item = Look.ById((string)card.Tag);
        bool selected = owner.CurrentLook.Id == item.Id;
        e.Graphics.Clear(item.Panel);
        using (var bar = new SolidBrush(item.Card))
            e.Graphics.FillRectangle(bar, 10, 10, 148, 18);
        using (var line = new SolidBrush(item.Mute))
        {
            e.Graphics.FillRectangle(line, 16, 16, 70, 4);
            e.Graphics.FillRectangle(line, 16, 36, 110, 4);
        }
        using (var track = new SolidBrush(item.Line))
            e.Graphics.FillRectangle(track, 16, 48, 136, 10);
        using (var a = new SolidBrush(item.Accent))
            e.Graphics.FillEllipse(a, 22, 49, 8, 8);
        using (var b = new SolidBrush(item.Mute))
        {
            e.Graphics.FillEllipse(b, 36, 49, 8, 8);
            e.Graphics.FillEllipse(b, 50, 49, 8, 8);
        }
        using (var pen = new Pen(selected ? owner.CurrentColor("accent") : item.Line, selected ? 3 : 1))
            e.Graphics.DrawRectangle(pen, 1, 1, card.Width - 3, card.Height - 3);
    }

    void PickColor(int index)
    {
        using (var dialog = new ColorDialog())
        {
            dialog.Color = owner.CurrentColor(colorKeys[index]);
            dialog.FullOpen = true;
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                owner.ChooseColor(colorKeys[index], dialog.Color);
                PaintLook();
            }
        }
    }

    void PaintLook()
    {
        Look look = owner.CurrentLook;
        Font = new Font(look.FontName, 10);
        BackColor = owner.CurrentColor("back");
        ForeColor = owner.CurrentColor("text");
        styles.BackColor = look.Panel;
        colorsTitle.ForeColor = owner.CurrentColor("text");
        reset.BackColor = look.Card;
        reset.ForeColor = owner.CurrentColor("text");
        close.Accent = true;
        close.BackColor = owner.CurrentColor("accent");
        close.ForeColor = Color.White;
        aurora.ForeColor = owner.CurrentColor("text");
        aurora.BackColor = owner.CurrentColor("back");
        aurora.Text = look.Id == "hoshinima" ? "Цифровой дождь" : "Фон «Аврора»";
        foreach (Control child in Controls)
        {
            if (child is Label)
            {
                if ((string)child.Tag == "title") child.ForeColor = owner.CurrentColor("text");
                else if ((string)child.Tag == "mute") child.ForeColor = owner.CurrentColor("mute");
            }
        }
        for (int i = 0; i < swatches.Length; i++)
        {
            swatches[i].BackColor = owner.CurrentColor(colorKeys[i]);
            swatchNames[i].ForeColor = owner.CurrentColor("mute");
            swatchNames[i].BackColor = owner.CurrentColor("back");
        }
        styles.Invalidate(true);
        Skin.Set(owner.CurrentColor("back"), look.Panel, look.Card, look.Field, owner.CurrentColor("text"), owner.CurrentColor("mute"), owner.CurrentColor("accent"), owner.CurrentColor("line"), owner.CurrentColor("hover"), owner.CurrentColor("press"), look.Square, look.Id == "hoshinima");
        Skin.WindowLook(this, Skin.Hud);
        Skin.Clip(reset);
        Skin.Clip(close);
        reset.Invalidate();
        close.Invalidate();
        aurora.Invalidate();
    }
}

sealed class QualitySteps : HudPanel
{
    readonly SkinButton[] choices = new SkinButton[5];
    readonly string[] labels = { "Минимальная", "Низкая", "Средняя", "Высокая", "Максимум" };
    int selected = 2;
    public event EventHandler SelectedIndexChanged;
    public QualitySteps()
    {
        DoubleBuffered = true;
        for (int i = 0; i < choices.Length; i++)
        {
            int index = i;
            var button = new SkinButton { TabStop = true, TabIndex = i };
            button.Click += (s, e) => SelectedIndex = index;
            button.KeyDown += (s, e) => {
                if (e.KeyCode != Keys.Left && e.KeyCode != Keys.Right) return;
                SelectedIndex = Math.Max(0, Math.Min(4, index + (e.KeyCode == Keys.Right ? 1 : -1)));
                choices[SelectedIndex].Focus();
                e.Handled = true; e.SuppressKeyPress = true;
            };
            choices[i] = button;
            Controls.Add(button);
        }
        RefreshChoices();
    }
    public int SelectedIndex
    {
        get { return selected; }
        set {
            int next = Math.Max(0, Math.Min(4, value));
            if (next == selected) return;
            selected = next;
            RefreshChoices();
            if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
        }
    }
    public void SetLabels(string[] names)
    {
        for (int i = 0; i < labels.Length && i < names.Length; i++) labels[i] = names[i];
        RefreshChoices();
    }
    void RefreshChoices()
    {
        for (int i = 0; i < choices.Length; i++)
        {
            choices[i].Accent = i == selected;
            choices[i].Text = (i == selected ? "✓ " : "") + labels[i];
            choices[i].AccessibleName = labels[i] + (i == selected ? ", выбрано" : "");
            choices[i].Invalidate();
        }
    }
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (choices == null || choices[0] == null) return;
        const int gap = 4;
        int usable = Math.Max(5, Width - gap * 4);
        int x = 0;
        for (int i = 0; i < choices.Length; i++)
        {
            if (choices[i] == null) continue;
            int width = usable * (i + 1) / 5 - usable * i / 5;
            choices[i].SetBounds(x, 0, width, Height);
            x += width + gap;
        }
    }
}

sealed class BufferedPage : Panel
{
    public BufferedPage()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    protected override CreateParams CreateParams
    {
        get { CreateParams p = base.CreateParams; p.Style |= 0x02000000; return p; }
    }
}

// Draw only the shared background tile, never invoke the parent's painting code.
class HudPanel : Panel
{
    public HudPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    protected override CreateParams CreateParams
    {
        get { CreateParams p = base.CreateParams; p.Style |= 0x02000000; return p; }
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (!Skin.DrawHudBackground(this, e.Graphics)) base.OnPaintBackground(e);
    }
}

sealed class HudLabel : Label
{
    public HudLabel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (!Skin.DrawHudBackground(this, e.Graphics)) base.OnPaintBackground(e);
    }
}

// Only hovered HUD controls animate; the timers are idle otherwise.
sealed class HudMotion : IDisposable
{
    readonly Control control;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    bool hovering;
    float value;
    public float Amount { get { return Skin.Hud && control.Enabled ? value : 0; } }
    public HudMotion(Control control)
    {
        this.control = control;
        timer.Interval = 16;
        timer.Tick += (s, e) => Step();
        control.MouseEnter += (s, e) => { hovering = true; Start(); };
        control.MouseLeave += (s, e) => { hovering = false; Start(); };
        control.EnabledChanged += (s, e) => Start();
        control.GotFocus += (s, e) => control.Invalidate();
        control.LostFocus += (s, e) => control.Invalidate();
        control.Disposed += (s, e) => Dispose();
    }
    void Start()
    {
        if (!Skin.Hud || !control.Enabled) { value = 0; timer.Stop(); control.Invalidate(); return; }
        timer.Start();
    }
    internal void Step()
    {
        if (!Skin.Hud || !control.Enabled || control.IsDisposed)
        { value = 0; timer.Stop(); return; }
        float target = hovering ? 1f : 0f;
        value = Math.Max(0f, Math.Min(1f, value + (hovering ? 0.095f : -0.11f)));
        if (Math.Abs(value - target) < 0.001f) timer.Stop();
        control.Invalidate();
    }
    public void Dispose() { timer.Stop(); timer.Dispose(); }
}

static class Skin
{
    public static Color Back = Color.FromArgb(16, 18, 22);
    public static Color Panel = Color.FromArgb(28, 31, 38);
    public static Color Card = Color.FromArgb(36, 40, 48);
    public static Color Field = Color.FromArgb(22, 24, 30);
    public static Color Text = Color.White;
    public static Color Mute = Color.Gray;
    public static Color Accent = Color.FromArgb(255, 122, 48);
    public static Color Line = Color.FromArgb(58, 64, 76);
    public static Color Hover = Color.FromArgb(48, 54, 64);
    public static Color Press = Color.FromArgb(64, 70, 82);
    public static bool Square;
    public static bool Hud;
    public static int Radius { get { return Square ? 0 : 8; } }

    public static bool DrawHudBackground(Control control, Graphics graphics)
    {
        if (!Hud) return false;
        var form = control.FindForm() as MainForm;
        return form != null && form.PaintHudControlBackground(control, graphics);
    }

    public static void Set(Color back, Color panel, Color card, Color field, Color text, Color mute, Color accent, Color line, Color hover, Color press, bool square, bool hud = false)
    {
        Back = back;
        Panel = panel;
        Card = card;
        Field = field;
        Text = text;
        Mute = mute;
        Accent = accent;
        Line = line;
        Hover = hover;
        Press = press;
        Square = square;
        Hud = hud;
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void WindowLook(Form form, bool hud)
    {
        if (!form.IsHandleCreated) return;
        try
        {
            int dark = hud ? 1 : 0;
            if (DwmSetWindowAttribute(form.Handle, 20, ref dark, 4) != 0)
                DwmSetWindowAttribute(form.Handle, 19, ref dark, 4);
            int caption = hud ? 0x00040404 : -1;
            int captionText = hud ? 0x00cfcaca : -1;
            DwmSetWindowAttribute(form.Handle, 35, ref caption, 4);
            DwmSetWindowAttribute(form.Handle, 36, ref captionText, 4);
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
    }

    public static void Clip(Control control)
    {
        if (control.Width <= 2 || control.Height <= 2) return;
        if (Square || (Hud && control is SkinButton))
        {
            control.Region = null;
            return;
        }
        using (var path = Round(new Rectangle(0, 0, control.Width, control.Height), Radius))
            control.Region = new Region(path);
    }

    public static GraphicsPath Round(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        if (radius <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }
        int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void Reticle(Graphics g, Rectangle bounds, float amount, bool compact)
    {
        if (amount <= 0.001f || bounds.Width < 6 || bounds.Height < 6) return;
        float eased = 1f - (1f - amount) * (1f - amount);
        int gap = (int)Math.Round(eased * (compact ? 1 : 4));
        bounds.Inflate(-gap, -gap);
        int length = Math.Max(2, Math.Min(compact ? 4 : 10, Math.Min(bounds.Width, bounds.Height) / 3));
        using (var pen = new Pen(Color.FromArgb((int)(80 + eased * 175), Accent), compact ? 1.2f : 1.7f))
        {
            int x = bounds.Left, y = bounds.Top, r = bounds.Right, b = bounds.Bottom;
            g.DrawLines(pen, new Point[] { new Point(x, y + length), new Point(x, y), new Point(x + length, y) });
            g.DrawLines(pen, new Point[] { new Point(r - length, y), new Point(r, y), new Point(r, y + length) });
            g.DrawLines(pen, new Point[] { new Point(x, b - length), new Point(x, b), new Point(x + length, b) });
            g.DrawLines(pen, new Point[] { new Point(r - length, b), new Point(r, b), new Point(r, b - length) });
        }
    }

    internal static Point IndicatorCenter(int height)
    {
        return new Point(10, height / 2);
    }

    internal static Rectangle IndicatorReticle(int height)
    {
        Point center = IndicatorCenter(height);
        int half = Math.Min(9, Math.Max(2, height / 2 - 1));
        return new Rectangle(center.X - half, center.Y - half, half * 2, half * 2);
    }
}

sealed class SkinButton : Button
{
    bool hover;
    bool press;
    public bool Accent;
    readonly HudMotion motion;

    public SkinButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        Cursor = Cursors.Hand;
        motion = new HudMotion(this);
        Resize += (s, e) => Skin.Clip(this);
    }

    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; press = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { press = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { press = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Color parent = Parent != null ? Parent.BackColor : Skin.Back;
        if (!Skin.DrawHudBackground(this, e.Graphics)) e.Graphics.Clear(parent == Color.Transparent ? Skin.Card : parent);
        if (Skin.Hud)
        {
            Rectangle frame = new Rectangle(4, 3, Math.Max(1, Width - 9), Math.Max(1, Height - 7));
            bool active = Enabled && (Accent || Focused);
            if (press && Enabled)
            {
                using (var path = Skin.Round(frame, frame.Height / 2))
                using (var brush = new SolidBrush(Skin.Press)) e.Graphics.FillPath(brush, path);
            }
            Color ink = !Enabled ? Skin.Mute : active ? Skin.Accent : Skin.Text;
            Rectangle label = new Rectangle(10, 0, Math.Max(1, Width - 20), Height);
            TextRenderer.DrawText(e.Graphics, Text, Font, label, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (Enabled && Focused && ShowFocusCues && !hover)
                ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(7, 4, Math.Max(1, Width - 14), Math.Max(1, Height - 8)), Skin.Mute, parent == Color.Transparent ? Skin.Card : parent);
            if (Enabled) Skin.Reticle(e.Graphics, new Rectangle(1, 1, Width - 3, Height - 3), motion.Amount, false);
            return;
        }
        Color fill = Accent ? Skin.Accent : Skin.Card;
        if (!Enabled) fill = Skin.Line;
        else if (press) fill = Accent ? Skin.Press : Skin.Press;
        else if (hover) fill = Accent ? Skin.Hover : Skin.Hover;
        if (Accent && hover && !press) fill = ControlPaint.Light(Skin.Accent);
        if (Accent && press) fill = ControlPaint.Dark(Skin.Accent);
        Rectangle bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Skin.Round(bounds, Skin.Radius))
        using (var brush = new SolidBrush(fill))
        using (var pen = new Pen(Accent ? fill : Skin.Line))
        {
            e.Graphics.FillPath(brush, path);
            e.Graphics.DrawPath(pen, path);
        }
        Color text = !Enabled ? Skin.Mute : (Accent ? Color.White : Skin.Text);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

sealed class SkinCheck : CheckBox
{
    readonly HudMotion motion;
    public SkinCheck()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        AutoSize = false;
        Height = 24;
        Cursor = Cursors.Hand;
        motion = new HudMotion(this);
    }

    protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (!Skin.DrawHudBackground(this, e.Graphics))
            e.Graphics.Clear(Parent != null && Parent.BackColor != Color.Transparent ? Parent.BackColor : Skin.Card);
        Rectangle box = new Rectangle(1, (Height - 16) / 2, 16, 16);
        if (Skin.Hud)
        {
            Point center = Skin.IndicatorCenter(Height);
            if (Checked)
                using (var pen = new Pen(Enabled ? Skin.Accent : Skin.Mute, 1.8f))
                    e.Graphics.DrawLines(pen, new Point[] { new Point(center.X - 5, center.Y), new Point(center.X - 1, center.Y + 4), new Point(center.X + 5, center.Y - 4) });
            else
                using (var pen = new Pen(Enabled ? Skin.Line : Skin.Mute, 1.5f))
                    e.Graphics.DrawLine(pen, center.X - 3, center.Y, center.X + 3, center.Y);
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(24, 0, Math.Max(1, Width - 26), Height), Enabled ? Skin.Text : Skin.Mute, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (Enabled && Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(22, 2, Math.Max(1, Width - 24), Math.Max(1, Height - 4)), Skin.Mute, Skin.Panel);
            if (Enabled) Skin.Reticle(e.Graphics, Skin.IndicatorReticle(Height), motion.Amount, true);
            return;
        }
        using (var path = Skin.Round(box, Skin.Square ? 0 : 4))
        using (var brush = new SolidBrush(Checked ? (Enabled ? Skin.Accent : Skin.Mute) : Skin.Field))
        using (var pen = new Pen(Checked && Enabled ? Skin.Accent : Skin.Line))
        {
            e.Graphics.FillPath(brush, path);
            e.Graphics.DrawPath(pen, path);
        }
        if (Checked)
        {
            using (var pen = new Pen(Color.White, 2))
            {
                e.Graphics.DrawLines(pen, new Point[] { new Point(4, 9), new Point(7, 12), new Point(13, 5) });
            }
        }
        Color text = Enabled ? Skin.Text : Skin.Mute;
        Rectangle textBounds = new Rectangle(24, 0, Width - 26, Height);
        TextRenderer.DrawText(e.Graphics, Text, Font, textBounds, text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

sealed class SkinCombo : ComboBox
{
    public SkinCombo()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        DropDownStyle = ComboBoxStyle.DropDownList;
        FlatStyle = FlatStyle.Flat;
        ItemHeight = 22;
        Resize += (s, e) => Skin.Clip(this);
        DrawItem += (s, e) =>
        {
            if (e.Index < 0) return;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color back = selected ? Skin.Accent : Skin.Field;
            Color text = selected ? Color.White : Skin.Text;
            using (var brush = new SolidBrush(back))
                e.Graphics.FillRectangle(brush, e.Bounds);
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, e.Bounds, text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        };
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x000F || m.Msg == 0x0085 || m.Msg == 0x0317 || m.Msg == 0x0014) DrawFace();
    }

    void DrawFace()
    {
        using (var g = Graphics.FromHwnd(Handle))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Skin.Back);
            Rectangle bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Skin.Round(bounds, Skin.Radius))
            using (var brush = new SolidBrush(Skin.Field))
            using (var pen = new Pen(Skin.Line))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }
            string text = SelectedItem != null ? SelectedItem.ToString() : Text;
            Rectangle textBounds = new Rectangle(8, 0, Width - 28, Height);
            TextRenderer.DrawText(g, text, Font, textBounds, Enabled ? Skin.Text : Skin.Mute, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            Point[] arrow = { new Point(Width - 18, Height / 2 - 2), new Point(Width - 10, Height / 2 - 2), new Point(Width - 14, Height / 2 + 3) };
            using (var brush = new SolidBrush(Skin.Mute))
                g.FillPolygon(brush, arrow);
        }
    }
}

sealed class SkinRadio : RadioButton
{
    readonly HudMotion motion;
    public SkinRadio()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        AutoSize = false;
        Height = 22;
        Cursor = Cursors.Hand;
        motion = new HudMotion(this);
    }

    protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (!Skin.DrawHudBackground(this, e.Graphics))
            e.Graphics.Clear(Parent != null && Parent.BackColor != Color.Transparent ? Parent.BackColor : Skin.Card);
        Rectangle circle = new Rectangle(1, (Height - 14) / 2, 14, 14);
        if (Skin.Hud)
        {
            Point center = Skin.IndicatorCenter(Height);
            if (Checked)
                using (var brush = new SolidBrush(Enabled ? Skin.Accent : Skin.Mute))
                    e.Graphics.FillEllipse(brush, center.X - 4, center.Y - 4, 8, 8);
            else
                using (var brush = new SolidBrush(Enabled ? Skin.Line : Skin.Mute))
                    e.Graphics.FillEllipse(brush, center.X - 2, center.Y - 2, 4, 4);
            TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(20, 0, Math.Max(1, Width - 22), Height), Enabled ? Skin.Text : Skin.Mute, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (Enabled && Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(18, 2, Math.Max(1, Width - 20), Math.Max(1, Height - 4)), Skin.Mute, Skin.Panel);
            if (Enabled) Skin.Reticle(e.Graphics, Skin.IndicatorReticle(Height), motion.Amount, true);
            return;
        }
        using (var brush = new SolidBrush(Skin.Field))
        using (var pen = new Pen(Checked && Enabled ? Skin.Accent : Skin.Line))
        {
            e.Graphics.FillEllipse(brush, circle);
            e.Graphics.DrawEllipse(pen, circle);
        }
        if (Checked)
        {
            using (var brush = new SolidBrush(Enabled ? Skin.Accent : Skin.Mute))
                e.Graphics.FillEllipse(brush, circle.X + 3, circle.Y + 3, 8, 8);
        }
        Color text = Enabled ? Skin.Text : Skin.Mute;
        Rectangle textBounds = new Rectangle(20, 0, Width - 22, Height);
        TextRenderer.DrawText(e.Graphics, Text, Font, textBounds, text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}
