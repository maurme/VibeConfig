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
    readonly SkinButton previewChanges = new SkinButton();
    readonly SkinButton clearModules = new SkinButton();
    readonly Label moduleSummary = new HudLabel();
    readonly SkinButton updateButton = new SkinButton();
    readonly System.Windows.Forms.Timer updateTimer = new System.Windows.Forms.Timer();
    bool updateAvailable, updateProbeRunning, updateBusy;
    readonly System.Windows.Forms.Timer operationDoneTimer = new System.Windows.Forms.Timer();
    bool fileOperationBusy;
    readonly SkinButton themeButton = new SkinButton();
    readonly SkinButton feedbackButton = new SkinButton();
    readonly ToolTip feedbackTip = new ToolTip();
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
    readonly SkinButton locEditorButton = new SkinButton();
    bool locDraftMode;
    string locMenuStyle = "none", locMarketStyle = "none";
    string locIconChoices = "";
    string locStyleChoices = "";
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
    const string PendingReview = "Только просмотр — установка временно недоступна до проверки совместимости и согласования.";
    internal static bool ModuleInstallAllowed(int index, bool visualDraft, string pack = null)
    {
        return index == 0 || (index == 4 && visualDraft) || (index == 1 && String.Equals(pack, "original", StringComparison.OrdinalIgnoreCase));
    }

    internal static void SanitizePresetForSafety(Dictionary<string, string> data)
    {
        string draft;
        bool visual = data.TryGetValue("locdraft", out draft) &&
            (draft == "1" || String.Equals(draft, "true", StringComparison.OrdinalIgnoreCase) || String.Equals(draft, "yes", StringComparison.OrdinalIgnoreCase));
        foreach (string key in new[] { "login", "ui", "bind", "fx" }) data[key] = "0";
        string graphics;
        if (!data.TryGetValue("gfxpack", out graphics) || !String.Equals(graphics, "original", StringComparison.OrdinalIgnoreCase))
            data["gfx"] = "0";
        if (!visual) data["loc"] = "0";
        data["gc"] = "60";
    }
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
        "FPS и память; стриминг оставлен без изменений",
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
    readonly string[] gfxPackIds = { "hoshinima", "flaws", "lazer-mix", "lazer-low", "lazer-high", "writch", "original" };
    readonly string[] gfxPackNames =
    {
        "HOSHINIMA — low poly",
        "Flaws",
        "Lazer Mix",
        "Lazer Low",
        "Lazer High",
        "Writch",
        "Стандартная графика APB"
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

        feedbackButton.Name = "feedbackButton";
        feedbackButton.Text = "!";
        feedbackButton.AccessibleName = "Обратная связь";
        feedbackButton.AccessibleDescription = "Сообщить об ошибке или предложить улучшение";
        feedbackButton.WarningIcon = true;
        feedbackButton.Size = new Size(46, 36);
        feedbackButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        feedbackButton.TabStop = true;
        feedbackButton.Click += (s, e) => OpenFeedback();
        feedbackTip.SetToolTip(feedbackButton, "Обратная связь: сообщить об ошибке или предложить улучшение");
        feedbackTip.AutoPopDelay = 7000;
        previewChanges.Name = "previewChanges";
        previewChanges.Text = "Проверить изменения";
        previewChanges.AccessibleName = "Проверить изменения выбранных модулей";
        previewChanges.Size = new Size(172, 36);
        previewChanges.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        previewChanges.Click += (sender, args) => PreviewSelectedChanges();
        feedbackTip.SetToolTip(previewChanges, "Показывает план выбранных изменений без записи в игру.");
        Disposed += (s, e) => feedbackTip.Dispose();

        left.Left = 24;
        left.Top = 222;
        left.Width = 220;
        left.Height = 470;
        left.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;

        boxes = new CheckBox[titles.Length];
        for (int i = 0; i < titles.Length; i++)
        {
            boxes[i] = new SkinCheck();
            boxes[i].Text = titles[i] + (i == 0 || i == 1 || i == 4 ? "" : " (на проверке)");
            boxes[i].Checked = false;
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

        repair.Text = "Официальный лаунчер / Repair";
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
        Controls.Add(feedbackButton);
        Controls.Add(previewChanges);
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
        feedbackButton.Left = themeButton.Left - feedbackButton.Width - 8;
        feedbackButton.Top = themeButton.Top;
        previewChanges.Left = feedbackButton.Left - previewChanges.Width - 8;
        previewChanges.Top = themeButton.Top;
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
        StyleButton(feedbackButton, card, text, hover, press);
        StyleButton(previewChanges, card, text, hover, press);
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

    void OpenFeedback()
    {
        string version = "";
        try { version = ReadText("version.txt"); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        using (var dialog = new FeedbackDialog(version, openSection, FeedbackLink.OpenInBrowser, Clipboard.SetText))
            dialog.ShowDialog(this);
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
        pageDesc[section].Text = (section >= 1 && section <= 5 && section != 3 && section != 1 ? PendingReview + "\r\n\r\n" : "") + SectionDescription(section);
        if (section == 3) locDesc.Text = SectionDescription(3);
    }

    void ShowDetail(string heading, string body)
    {
        if (pageDesc[openSection] == null) return;
        pageDesc[openSection].Text = heading + "\r\n\r\n" +
            (openSection >= 1 && openSection <= 5 && openSection != 3 && openSection != 1 ? PendingReview + "\r\n\r\n" : "") + body;
    }

    string SectionDescription(int section)
    {
        if (section == 0)
            return "Настройки FPS и памяти. Стриминг текстур и освещения не меняется. GC 0 временно недоступен: может нарушать работу редакторов.";
        if (section == 1)
            return GraphicsDescription() + "\r\n\r\nАвторские наборы пока доступны для просмотра. Для установки выберите стандартную графику APB." ;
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
            return "Память задаёт размер кэша и пулов текстур. FPS настраивает лимит кадров. Стриминг не меняется, сборщик мусора остаётся включённым (GC 60).";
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
        if (pack == "original") return "Стандартный уровень качества APB. Меняется только VideoQuality в [SystemSettings] файла APBMachineOptions.ini. Не копируются графические файлы авторов и не меняются эффекты или туман.";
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
        if (locDraftMode) { locDesc.Text = "Свой набор: включите галочку модуля для точечной записи выбранных косметических элементов. Перед установкой проверьте набор; режим экспериментальный. Откройте «Свой набор», чтобы изменить выбор."; return; }
        string prefix = PendingReview + " Наборы авторов доступны для сравнения. Для точечной установки откройте «Свой набор». ";
        if (key == "scheme") locDesc.Text = "Меняет цвета HUD, чата и названий. Схема HOSHINIMA оставляет текущие цвета пресета. Остальные схемы берут цвета Flaws, Lazer или Writch.";
        else if (key == "stages") locDesc.Text = "Пишет номер и тип стадии прямо в названии миссии, например [5:VIP]. Так видно этап, не открывая описание задания.";
        else if (key == "equip") locDesc.Text = "Текст оставляет в названии миссии слова вроде Spray Can. Иконки заменяют этот текст картинками нужного снаряжения.";
        else if (key == "weapon") locDesc.Text = "В списке категорий оружия показывает иконку класса вместо одного только названия.";
        else if (key == "font") locDesc.Text = "Переключает локализацию на шрифт движка. Текст HUD и названий рисуется Engine Font вместо стандартного шрифта интерфейса.";
        else if (key == "dim") locDesc.Text = "Затемняет статусы группы сверху слева: READY, NOT READY и похожие надписи. Для этого также включается непрозрачность оверлея.";
        else if (key == "alt") locDesc.Text = "Ставит набор AltShadow: более компактный HUD, иконки, текст камеры смерти и упрощённые маркеры целей.";
        else locDesc.Text = SectionDescription(3);
        locDesc.Text = prefix + locDesc.Text;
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
        boxes[0].MouseEnter += (s, e) => ShowDetail("Производительность", ModuleDescription(0));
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
        gc0.Text = "GC 0 (недоступно)";
        gc0.Left = 130;
        gc0.Top = 178;
        gc0.Width = 220;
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
        boxes[1].MouseEnter += (s, e) => ShowDetail("Графика", GraphicsDescription());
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
            UpdateModuleControls();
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

        var locPreviewButton = new SkinButton();
        locPreviewButton.Text = "Что изменится?";
        locPreviewButton.Left = 285;
        locPreviewButton.Top = 12;
        locPreviewButton.Width = 165;
        locPreviewButton.Height = 34;
        locPreviewButton.Click += (s, e) => ShowLocalizationPreview();
        locPreviewButton.MouseEnter += (s, e) => locDesc.Text = "Показывает фактический состав выбранного набора и предупреждает, если в него входят служебные тексты. Файлы игры не изменяются.";

        locEditorButton.Text = "Свой набор";
        locEditorButton.Left = 460;
        locEditorButton.Top = 12;
        locEditorButton.Width = 175;
        locEditorButton.Height = 34;
        locEditorButton.Click += (s, e) => OpenLocalizationEditor();
        locEditorButton.MouseEnter += (s, e) => locDesc.Text = "Создайте свой набор по категориям: выбирайте понятные элементы, проверяйте результат и сохраняйте пресет. Применение отдельно, через главную кнопку установки.";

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
        locPanel.Controls.Add(locPreviewButton);
        locPreviewButton.BringToFront();
        locPanel.Controls.Add(locEditorButton);
        locEditorButton.BringToFront();
    }

    void ShowLocalizationPreview()
    {
        if (locDraftMode)
        {
            OpenLocalizationEditor();
            return;
        }
        try
        {
            var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            var details = new StringBuilder();
            string source = Path.Combine(root, @"APBGame\Localization\GER");
            foreach (string file in Directory.GetFiles(source)) names.Add(Path.GetFileName(file));
            details.AppendLine("Базовый набор: " + names.Count + " файлов (только просмотр; пакет не копируется).");
            string scheme = SelectedLocScheme();
            if (scheme != "hoshinima") AddLocalizationPreviewPack(names, details, Path.Combine(root, "LocPacks", "schemes", scheme + ".zip"));
            if (locEngineFont.Checked) AddLocalizationPreviewPack(names, details, Path.Combine(root, "LocPacks", "schemes", "enginefont.zip"));
            if (locAltShadow.Checked) AddLocalizationPreviewPack(names, details, Path.Combine(root, "LocPacks", "altshadow.zip"));
            if (locWeaponIcons.Checked) { names.Add("ShopUIFilters.GER"); details.AppendLine("Иконки категорий: ShopUIFilters.GER"); }
            if (locGroupDim.Checked) { names.Add("HudGroupStates.GER"); details.AppendLine("Статусы группы: HudGroupStates.GER и параметр DefaultUI.ini"); }
            if (scheme != "hoshinima" || !locStages.Checked || locEquipIcons.Checked || locEngineFont.Checked || locAltShadow.Checked)
            { names.Add("MissionTemplates.GER"); details.AppendLine("Названия миссий: MissionTemplates.GER"); }
            details.AppendLine();
            details.AppendLine("Файлов для анализа (пакет не устанавливается): " + names.Count + " файлов локализации (без учёта совпадающего содержимого).");
            var protectedNames = new List<string>();
            foreach (string name in new[] { "APBSupportPages.GER", "COC.GER", "EULA.GER", "Privacy.GER", "SecurityViolations.GER", "TOS.GER", "PatchNotes.GER" })
                if (names.Contains(name)) protectedNames.Add(name);
            if (protectedNames.Count > 0) details.AppendLine("Внимание: набор включает служебные тексты: " + string.Join(", ", protectedNames.ToArray()) + ".");
            details.AppendLine("Служебные тексты и изменения игровых подсказок требуют отдельной проверки. Набор не означает официальное одобрение.");
            details.AppendLine("Предпросмотр не устанавливает конфиг и не обращается к файлам игры.");
            details.AppendLine();
            foreach (string name in names) details.AppendLine(name);
            using (var dialog = new Form())
            using (var content = new TextBox())
            {
                dialog.Text = "VibeConfig — состав локализации";
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.Size = new Size(680, 540);
                dialog.MinimumSize = new Size(420, 300);
                dialog.ShowInTaskbar = false;
                content.Multiline = true;
                content.ReadOnly = true;
                content.WordWrap = true;
                content.ScrollBars = ScrollBars.Vertical;
                content.Dock = DockStyle.Fill;
                content.Font = new Font("Segoe UI", 10);
                content.BackColor = LookColor("back", look.Back);
                content.ForeColor = LookColor("text", look.Text);
                content.Text = details.ToString();
                dialog.Controls.Add(content);
                dialog.ShowDialog(this);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Не удалось прочитать состав локализации: " + ex.Message, "Локализация — предпросмотр", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    static void AddLocalizationPreviewPack(SortedSet<string> names, StringBuilder details, string path)
    {
        int count = 0;
        using (var archive = ZipFile.OpenRead(path))
            foreach (var entry in archive.Entries)
            {
                string name = Path.GetFileName(entry.FullName);
                if (name.Length == 0) continue;
                names.Add(name);
                count++;
            }
        details.AppendLine("Пакет " + Path.GetFileName(path) + ": " + count + " файлов.");
    }

    // Phase 1: a read-only catalogue of existing resources. It never writes to the game.
    static int LocalizationStyleIndex(string value, bool menu)
    {
        if (string.Equals(value, "altshadow", StringComparison.OrdinalIgnoreCase)) return 1;
        if (menu && string.Equals(value, "writch", StringComparison.OrdinalIgnoreCase)) return 2;
        return 0;
    }

    static string LocalizationStyleId(int index, bool menu)
    {
        if (index == 1) return "altshadow";
        if (menu && index == 2) return "writch";
        return "none";
    }

    string LocalizationStyleArchive(string style)
    {
        if (style == "altshadow") return Path.Combine(root, "LocPacks", "altshadow.zip");
        if (style == "writch") return Path.Combine(root, "LocPacks", "schemes", "writch.zip");
        foreach (string scheme in new[] { "lazer-green", "lazer-dark", "lazer-grey", "original", "darkblue", "egirl", "enginefont", "greyscale", "turquoise", "vanilla" })
            if (style == scheme) return Path.Combine(root, "LocPacks", "schemes", scheme + ".zip");
        return null;
    }

    // The operator sees labels and schematic glyphs, never localization code.
    sealed class VisualLocItem
    {
        public string Id, Title, Glyph, FileName, Section;
        public string[] Keys;
        public bool Market, ExactOnly, PreviewOnly;
        public readonly List<VisualLocIcon> Own = new List<VisualLocIcon>();
        public override string ToString() { return Title; }
    }

    sealed class VisualLocIcon
    {
        public string Id, Caption, Glyph, Author, Tag, ItemId;
        public string[] Keys;
        public bool Market;
    }

    static List<VisualLocItem> VisualLocItems()
    {
        var items = new List<VisualLocItem>();
        string[] menu = {
            "ArmasStore|Магазин ARMAS|▣", "Lobby|Вернуться в лобби|♙",
            "Options|Настройки|⚙", "MusicPlayback|Музыка|♪", "Social|Социальное меню|♧",
            "DistrictMap|Карта района|▦", "CityMap|Выбор района|◎",
            "ProvingGroundsChallengesUI|Испытания|★", "Scoreboard|Таблица результатов|▤",
            "Leaderboard|Рейтинг|★", "UnPledge|Отменить контакт|↩",
            "EnableLFG|Поиск группы|⊕", "Disable LFG|Выключить поиск группы|⊖",
            "Deployment|Экипировка (Inventory)|▣", "Inventory|Шкафчик (Locker)|▧",
            "CharacterInfo|Информация о персонаже|♙", "TeamManagement|Управление кланом|♧",
            "FullChat|Полный чат|▤", "ChatChannelCommands|Команды чата|≡",
            "ConsoleCommands|Команды консоли|≡", "EmoteCommands|Эмоции|☺",
            "ReportPlayer|Жалоба на игрока|⚠", "BugReport|Сообщить об ошибке|⚠",
            "AccountManagement|Управление аккаунтом|⚙", "Help|Помощь|?",
            "KnowledgeBase|База знаний|▤", "Support|Поддержка|?"
        };
        foreach (string def in menu)
        {
            string[] p = def.Split('|');
            items.Add(new VisualLocItem { Id = "menu." + p[0].Replace(" ", "_"), Title = p[1], Glyph = p[2],
                FileName = "HUDPopUpMenuItems.GER", Keys = new[] { "HUDPopUpMenuItems_" + p[0] + "_LocalisationText" } });
        }
        items.Add(new VisualLocItem { Id = "market.time", Title = "Оставшееся время лота", Glyph = "◷", Market = true,
            FileName = "MarketplaceTimeLeft.GER", Keys = new[] { "VeryShort", "Short", "Medium", "Long", "VeryLong" } });
        for (int i = 0; i < items[items.Count - 1].Keys.Length; i++)
            items[items.Count - 1].Keys[i] = "MarketplaceTimeLeft_" + items[items.Count - 1].Keys[i] + "_DisplayString";
        return items;
    }

    sealed class VisualStyleItem
    {
        public string Id, Group, Title, Example, FileName, Section;
        public string[] Keys;
        public bool Text = true, Color = true, PreviewOnly;
        public string AuthorHint;
        public override string ToString() { return Title; }
    }

    static List<VisualStyleItem> VisualStyleItems()
    {
        var rows = new List<VisualStyleItem>();
        foreach (var item in VisualLocItems())
        {
            bool protectedLabel = item.Id == "menu.ReportPlayer" || item.Id == "menu.BugReport" ||
                item.Id == "menu.Support" || item.Id == "menu.Help" || item.Id == "menu.AccountManagement" ||
                item.Id == "menu.KnowledgeBase";
            if (protectedLabel) continue;
            rows.Add(new VisualStyleItem { Id = item.Id, Group = item.Market ? "Торговая площадка" : "Меню и кнопки",
                Title = item.Title, Example = item.Market ? "<<2h" : item.Title, FileName = item.FileName,
                Section = Path.GetFileNameWithoutExtension(item.FileName), Keys = item.Keys, Text = !item.Market });
        }
        // Actual keys checked against the current English reference. Only labels, not stats or commands.
        string[] weapons = {
            "AssaultRifle|Штурмовые винтовки|Assault Rifles|1", "SubMachineGun|Пистолеты-пулемёты|Sub-machine Guns|1",
            "SemiAutoRifle|Винтовки|Rifles|0", "SniperRifle|Снайперские винтовки|High-velocity Rifles|1",
            "Shotgun|Дробовики|Shotguns|1", "HeavyMachineGun|Пулемёты|Light Machine Guns|0",
            "Explosives|Взрывное оружие|Explosive Weapons|1", "CrowdControl|Нелетальное оружие|Less than Lethal|0",
            "Christmas|Новогоднее оружие|Christmas|0"
        };
        foreach (string def in weapons)
        {
            string[] p = def.Split('|');
            var keys = new List<string> { "ShopUIFilters_DeployItemCat_Weapon_" + p[0] + "_Name",
                "ShopUIFilters_ItemSubCat_Weapon_" + p[0] + "_Name" };
            if (p[3] == "1") keys.Add("ShopUIFilters_JokerRewardSubCat_Weapon_" + p[0] + "_Name");
            rows.Add(new VisualStyleItem { Id = "weapon." + p[0], Group = "Категории оружия", Title = p[1], Example = p[2],
                FileName = "ShopUIFilters.GER", Section = "ShopUIFilters", Keys = keys.ToArray() });
        }
        string[] inventory = {
            "Capacity|Вместимость|Capacity", "Character|Персонаж|Character", "Clothing|Одежда|Clothing",
            "Equipment|Улучшения снаряжения|Equipment Upgrades", "FnMod|Модификации|Modifications",
            "Instrument|Инструменты|Instruments", "Outfit|Комплекты одежды|Outfits",
            "RewardPackage|Наборы|Package", "Song|Песни|Songs", "Symbol|Символы|Symbols", "Theme|Темы|Themes",
            "Unlock|Разблокировки|Unlocks", "UsableToken|Расходуемые предметы|Consumable Items",
            "Vehicle|Транспорт|Vehicles", "Weapon|Оружие|Weapons"
        };
        foreach (string def in inventory)
        {
            string[] p = def.Split('|');
            rows.Add(new VisualStyleItem { Id = "inventory." + p[0], Group = "Инвентарь", Title = p[1], Example = p[2],
                FileName = "InventoryItemCategories.GER", Section = "InventoryItemCategories",
                Keys = new[] { "InventoryItemCategories_" + p[0] + "_DisplayName" } });
        }
        string[] itemLabels = {
            "LabelDescription|Описание|Description:", "LabelFiringType|Тип стрельбы|Firing Type:",
            "LabelHealthDamage|Урон здоровью|Health Damage:", "LabelStaminaDamage|Урон выносливости|Stamina Damage:",
            "LabelHardDamage|Урон по объектам|Hard Damage:", "LabelFirearmRange|Дальность|Effective Range:",
            "LabelFirearmRateOfFire|Скорострельность|Rate of Fire:", "LabelReloadSpeed|Скорость перезарядки|Reload Speed:",
            "LabelMobility|Мобильность|Mobility:", "LabelClipsize|Размер магазина|Clip Size:",
            "LabelAmmoCapacity|Боезапас|Ammo Capacity:", "LabelAmmoType|Тип боеприпасов|Ammo Type:",
            "LabelCustomisation|Кастомизация|Customization:", "LabelEffect|Эффект|Effect:",
            "LabelDuration|Длительность|Duration:", "LabelDriveType|Тип привода|Drive Type:",
            "LabelAcceleration|Ускорение|Acceleration:", "LabelTopSpeed|Скорость|Speed:"
        };
        foreach (string def in itemLabels)
        {
            string[] p = def.Split('|');
            rows.Add(new VisualStyleItem { Id = "item." + p[0], Group = "Карточка предмета", Title = p[1], Example = p[2],
                FileName = "APBUserInterface.GER", Section = "ItemView", Keys = new[] { p[0] } });
        }
        string[] chat = {
            "Clan|Чат клана|Clan", "District|Чат района|District", "Group|Чат группы|Group",
            "Officer|Чат офицеров|Officer", "Say|Обычный чат|Say", "Team|Чат команды|Team",
            "Vehicle|Чат машины|Vehicle", "Whisper|Личное сообщение|Whisper", "Yell|Крик|Yell", "Trade|Торговый чат|Trade"
        };
        foreach (string def in chat)
        {
            string[] p = def.Split('|');
            rows.Add(new VisualStyleItem { Id = "chat." + p[0], Group = "Чат", Title = p[1], Example = p[2],
                FileName = "ChatMessageCategories.GER", Section = "ChatMessageCategories",
                Keys = new[] { "ChatMessageCategories_" + p[0] + "_Tag" }, Color = false });
        }
        rows.Add(new VisualStyleItem { Id = "screen.login", Group = "Экраны", Title = "Заголовок экрана входа",
            Example = "APB RELOADED", FileName = "APBUserInterface.GER", Section = "APBLoginScreen", Keys = new[] { "LoginScreenTitle" } });
        rows.Add(new VisualStyleItem { Id = "screen.tutorial", Group = "Экраны", Title = "Заголовок обучения",
            Example = "TUTORIAL", FileName = "APBUserInterface.GER", Section = "Generic", Keys = new[] { "Tutorial" } });
        rows.Add(new VisualStyleItem { Id = "hud.reload", Group = "HUD — только просмотр", Title = "Перезарядка (интерфейс оружия)",
            Example = "RELOAD", FileName = "APBUserInterface.GER", Section = "WeaponHUD", Keys = new[] { "Reload" }, PreviewOnly = true });
        rows.Add(new VisualStyleItem { Id = "hud.reload2", Group = "HUD — только просмотр", Title = "Перезарядка (базовый HUD)",
            Example = "RELOAD!", FileName = "HUD.GER", Section = "Weapon", Keys = new[] { "Reload" }, PreviewOnly = true });
        rows.AddRange(ExtendedVisualRows);
        return rows;
    }

    static List<VisualStyleItem> LoadExtendedVisualRows()
    {
        var rows = new List<VisualStyleItem>();
        string packed =
            "H4sIAAAAAAACA+S9W28kyXIm+Kz9FYl+mHyZbPj9onlikVXV1acuHCa7a/RUML8VE5XMJJJk9ymhHqTRYIEBBthfsP/hYCHtajWz0l/o/kfrHskk88pwD4bX6T46fYoMt2BYxGdu7m7mFzP/x5sFfOto4AgZozyRHEAF9le//J+//OmX/+eX/yv+/P9++edf/4/BL//669/9+g+//N+p8FdHR89PT+5+vpr95Gc388XnVzf+8vzzlb/+9uXzsz3kPaQP7z1czWcfnv/xajq/nvzkPzQ8P5xMrq+m8PktXPov+U+9fNnxwdMzuvXwX+H4H/qr94vJjb3468Gv/3uUxD/9+l//N9/IyzhuMFFBa+mJFlq6HHkNhj/OpxZm88H3x8N9pBqSHE/nN/TD0eISrr9/9hjCv//lX3/5l1//7pc//frff/mnhOGXfxr8+l/j5b/8+vfx95/+47YQuDXBMASSKxYCaG7bhHB8PmBs9asPsKeT65v59EPkyFh+7YELyoKjWioRPx2sy/rwwTev4fpmML6BmftmcHqGD9L7hjZ6Pf7w/fyTX/RTf/9p8Br+1i8ynvlPgxdT+Pk64y/vRBsoDt5qJpRjXljrZKZoTyfTKXz0i03BblJ715gXb/GyZfzm5YqZlJZZaoQhyAYsWZ5cX75Zl+ddqXf1fPlmVz2/5D8bvwl266Ebg7Mfxo9UZpTXn375X42g/zSIsv6fv/zz4Jd/jFXwb/Hf/4zUzAruxOe+0js9facICEsqsdSKW6KMAuQLFIFslWooQqwL89TKNFmVudWrC6QIFRahwI32BCRuk8zHxfzG24vB0fHz8VapD8mM37z8kJjlQ0COUy2YsUpZZQO1rATC4PtzvGzte6m9QkpWBf6djEmCSY20shIEQU6igIqkuivR3qXZJsfff7fFuPfYYOe8DyiazMYV1cHZfzgZvHr16gC1d82m7VbBZsNVAoJwARNiVHSjQIYyeJMw9XtpfUIbNSwz" +
            "e+Wth0odJMYtc4HEaucKM0y4LxfIgf5s814FAf2e+jbgGJPYpIyliilqsO0g50MyriTfv/zeziHPPLPBehyUwp7rDrVyoM/buFdJ+4v7v+juRVNUBSSiCQaWkWzb6+TN2ejox00VXKP1AnA2ufKLu86vYZ1szNx+cP/DJe7OARZ/6Z5KMBpzzAgDaqXUwrBinSB7adV0gjylQkmZt6KTH49DiA6cIsxFE7VYOnQvrZp0aBenTBpKDDMCIUa0xhkTpeuQxic75QrwutX6h1O/uMwXhDcBOHjLNZOSMIUgVxAvXhwNhs9up9PxBSw+DQ/f6EM0S3iRc41544p2kINofAslkHSaC4k5bRPv61cvB1KQh4s+xPc6jaWRYeSXqVXrTxRqFEMhGn4++hsk+AicZUJedh3rhb6hR57QpbfQQjKnHOYOsMU6AM6F1BhE28W+YS0dgxI0FElqAuEWnOWUFaF5tVOugYfk4wlYKuyoFxKU1cA4lOF5tUuogYgWzT7uPp0tDwpWYMkD5YgjwYjhbfJ483IwGjyDa79+2ZsM4r/EsGAVEwUJwmiKlGAykPZV3+VXT67mbuO6VwiJY0Eji/9DNARsHOIqdho4C8Px/PIK7M1WqU8cdzxLLATjNJLCeVAGKABqRzLiXAyGz28Xn2Hqh3sofSJadheFniGJgzFmgWnvLFEee5OL6vvJ7OPUj5756XR4gNonutIZLuosAi+copjFVkSZzQX2xrvbaxjuEipV1qb59qX02bfz8wW4gm6FUBm7FEM4d4K42K1ArmTGNxd+Nh/uEnqUzGjVMA+o85cyDvQDP4HPBf0VIQZcwNqBdcIy7QqFk2Y+9xNrCSljLnSraWjlvDXR2wtMOeEDLcdI9hPrKUIhxqCQM3HkgUBjL6CdV20Yr+YWpp+v0gDt4eZil9C3a5tesGRdYBJ4QAaUIsbHX4gJnw/rBVxOZn4PpQ9gR9fXcDu9WUO2ZJ4PDauAeGxwHAfHjUXt" +
            "5toDkNMpfLz1eyi9TcAmREue+YisosIwwiRVwlNnuMtHdOZ/mk9/8ou9tD73BTRKmK1+1ErHo/rxELjigZN8RO9hsV3spXYu5jcfb2dLIJFp0RqYCIxwH7tDhxQNrdVzNtIymgOTa7/4PNwuVmlFo7tWVO44tbB6eTt7GRmUGIoQG6WzwVMTTQZkaZG0lsPiLqm61MpHR6SIw14gxjEVSAMvBUr3kb6CehQCJUEZwQJ4hLhDoHmrQ7N8/d0a14ujsztfeT+5d8CRc6EDHf3+6PxjoaKlY7UVShQjHN/M7aeD9CoYG9YFFquPXRfzXDujqCdxoGkDeX50PIjD0sNF/7oZOXfqp9JzhWrMoh1LFBeaek65cwJn4h8Mn83d54+3sHDD5WLWoRtV5DO6f0mzOnUI9dH0ZnwBbv5z57XCQ0s/QlLLY2fHqbIWGPXZcjuFm8V8OvWL4XKu+tCNOnq1HAVPF/7a3zRbhAsVBoVgpFPgqJNIGd2+3+we33uIDC9hluDhpRf0yL06arN6TzMjUgidYyUMDggkBIGZUdl13gzf64U6ddtpxOZeimjGOUUpJd4FhPNRkc1CPVTFHizGGLBkNtDgeZDaZqN6++L4dIB3yjVrrHDWkSNODbfe6VhhVnFGirDRnXI9bMV7bXRQOtpV6bQWBMtt+17DFZaNvrRa/7nRgXTayc2YDNJ6oZix3GmE2hA+m85/jh9nL9auevRh75mWKKDiSqCofeAFc6TVaDjWS6t29buviYVjXWjTUsyo4tKnCRIEgjHT/uXjyceLm4eLHr+9YVigOVoJYhzBgiJjMQ6h9ePHK7mP+xb8uHQ5Drhi1PhgjbTWqtYJqvTNK9GPe5f9uFT4lGDmlCECeWOwxqrNUTg+OmXo7mdv3524FQyCQmtmHTKMEmc1F6r1m8fPlz/6mopOzAp2mlNMZRyyIa11MmSZzvjgwfD8wg+ezafz4U65Txij72DmsreYbz9VsvqGCNOeUIaE" +
            "JSzamoiUiWE1rh8g1xBKp8Gei2hvaghYAQ3Kuvbe+B7Qd/D5EqJFONxL61V7O0GTSgsTYkfhKOWcUq2yof3h23ffDnfKvVbasu/rZqBJTMBK7axwLrpAwZcBa6bz9tGqASz0HKIWaiuQwSIEbbiDrD5otBqr1gsVIBUY0owyzUBgBHEI8KFt9u742ZvTEeOD4dFiMf95uFPubQxLfM/B3kwsTDtMzR/iUbRp/Y7Hh3seBRNm0mGJCALlneTYQ65cYx98M9wu9irVzaX7LkIt39ijHWM2+moIc8uZlM7lyuMEFuvyWBb7lMeOhZojgE5q1KknDSRwhBmSTCCNMbGkSHLLjnSX1KsEO/WgIpr50WrhGEBblLZ7tQF79+xsdLT61bvfvuRbYIWi4DFWyGgZTVEBmGR9/+CbH/1sfvnNsmJ2SbVwHVyS/NKFT25d/wbO4FDlrANgHoGxxDpjy+qpMYfJAWrN2iLV5btyumUgNA79AVuKrcae5UlobOdX3m2VqkmkYV9goJno1iospZIeRUcRt0VhOZ5PzefB8AXMBjeNm3B52TgO+8k9Tq2djWOv43+Kvl/BRnSkJQTjpHEkBAgEQxa8b+MocHS6WegRSsOX8aPTLtEvHh7u+FiH+CsPD6fjiCXet0NRw0g0/z0yjnGB8irgeArX1xO7Veq7CqJ9dhk97qIFnmA9iS0mWIkojt6oy8OzetNOuR6mVFVlu3rb+ezZ4duJX198ihYLPDMAnhtuhGGeeorz6m78ckTQZqHP7WKRZZmhvPNckRQoFx4FREHyIKSgYAqk0Ky37hD6lsbDsekiZMZHT1LFdim51k56BSXI3nwiu4S+kR1YovxS/nTZMpn3QXqNCQUVCCDvSySTTtfvEGrUeVe5PDy7JZUvpfr2l3zK3mIkMFEuuBAkw7T1lP1WnZNdQv9KUHxqSBFvjTEy2uMmOB4kKkNFdwn1UJUdcY2eP1Y0eszCA4jYp5UgO9vuqM8qddRn" +
            "5x1bXHywSB5KEMVEcNZgbLRgJK8TezPCmpDNQl/TOufRGPn8MmLKn+K6f6R0buz+weLjZ9wiYMCERAgDV5gXyG0w/A7+FhZufns9PHyjd3neN5ls2/Xg42Wm5g6bqKKPBzXYUlIJ1NIUtEEghAJTqkjYP8zs1A/GcDk8fKN3YS/nqn6I/nXpiU3PhFbSRHvLc8JsmWY9GFxrhCrgCiYMADuKPVVADQbEqdBlkOguoVJ9FdYVVkIRcBwjE6I/jsrq6sEEXCNUaPX/HuwwItNGZ6SJUUKQqG95Uwinb14OiNos9FUDkV1B/5j+uiwAiURMEGMQ0ohHC5QjXwB5zUhbI/QJvWPEImc4KEpib2/BSgm8BNVfD87P3n1/9HbwX0avDt/oFyX+mpv6LWivtI2CsbG+vRPQUTqvHrnTr3zI15SPkExgpbRiHFCgDuOu8nn12K2+28lXlBDHWDPMACMvaJq74x0l9OMjd/qVD/ua8jHIomjOGywkZUIpSrPl8+bTgGwX+5REYfwj4lhKrsB8rG0kqXCmBAndLvaNhJQcAOGcRhdLM66cpM6REiRsu9g3kvKNLA9P5o/2OKjANbI+dm6YSYSLZLBc8t8l9S+Lwq0YhmHqo3+HNBbCU29ULq7R+CTZLcPvbq8vhvcBiVtu94g3viD35M9vIkYfCtG0sjh60ApbENRAN0k/IuVKEv734MAI60EggqQkUkc3hrButbNh+e7eqlI7+Usm0ktjCQSFNfU4ONwZ5KtH71Vp5vnjFVFKOsqoY5w6kjtftRfKq8dvVgBaPAvCLA3KEIy5U4R5T0wp3De3i8vbxYGuZf1mz3D3ro+1zGUJF7QTNjiiTTSwjOwOljx+s3ewxetADmggKVUXD14YFHRezZ6Nj9au+t6ulK2WyqHATPx87YApqlHux/91FP+7N8/Pv3v+w/gAtWdQ+1Mw1fZ1KEqZCywzKiqzQ7Hl5kvo/NX50dtdQv9y+aoxE7hFVlLOgrAC" +
            "FEDeIDx+ezYYvvYfwX4e7iP1KJTx7Na8nTcxy9KuvQIHwgqMhNFcARUpzk/7XtR7IIqjrVLPiGbz68JtS/dPle6dY0goG11JiBfYUuNciRjWRqh1Sg1xdBibnEeaSSfAG8uICaj1RM18Zm+vryfz2eDlws/A+X2kPtDd8frwwL5gi5mUDPmov9RbyYPErbCWi/PD4/nt7GbxefAyftTdeHvwTv+r+PTD3VvSSz68KA58I62xCqfttWmKH7BiebDffKKD4cv51I1Op3Dj3fDwjRpbF9ILEtpHu+0Hx+vQPg1EGLOcYiMlZ1rQNhN6mZ+gmdNYu6yRrqDbNIdURBgwmKSg5IFByMOzjKS+UaiFqcCP84pQFYBhrmi0+6UmBWhebZVq4SlZoCaC+Tj2a8JTNH8RcAmeV9vFelpXNNG4l0P+pgsczWfnGRZaQcp42dbrnrw9H4wGp+OzQbRNRuf++mYfqW/ZROYFJxe89cQyLjQK4CltPb1/DyBV7y6sDWoFZMlty68wjVJU44CYJ9TTaNpngTt/Pj4fnLwbvH13PvihORr8xtsLmE3s9SDhGiw/rfCve7GIFvOPHxLTLRmgLRfg3379h6VdnwAmu/8f489/jqT/sequfGzVjCDg0kkU7SPcUTLvjo8Gb1O28OGbuZmkAO/5f9mjjRiZJ94Z3tFh0Rz2gTTlzmrJDOeY0sBDvrB+PDp79TwWj/YTe9/bkpTjR1hMkoHVuyCM4lFTRODIpfSlvDXn8x7Mz/YTawriWf+SoECUcjb5jMBYdB9bJfHufQqecHt5lc6rbZb6tDkj506R9g8/Xxxtn1mMWDAQRxTidOCeZ8imiXR0f9G3RAoDTgWS7B7nguXRgcRYZwBorF8z/+NmoW8gL6Ir4V1hvFTAWjsFShvqsRbchAw8y3CvD1e9K+k2hi8lz3VJdCCCxtbHJksBQbTlWuf27sGvzhfvEOoIpdBU19JjkBKQA4o1ZoyX4aK7hHq4yoPy" +
            "EA0h2txegHPR72dtPe3zjx9Hr+F2Zi/8YrPQB6rnf7yazq8nP/kP705fvv7wHK5v/GJ0dHszv4Sbif3wZtJM5eR6JG8ms8nHFAJgjVvBZlvQ1FAc3TQPiMe+qm0C83mKRzN6BtPp+mWfs1mnF5+vm+AsDf/EvsCHBkm18FZRpCCAZm0bHZ+/Ob2fklu/7hNQ5FtQIRxpLxUTNo561hjbNnI8f/e6+devakaOJQHnPHUStFWOBeJt6zaayH0wPPH+avCqiTsz3EPpHc8oTZNuTWt/KXn2boq1wxwyIi6lSgAJoIiA0JrJcUccgzef2AFqHUHdgS2fIcliVWwRRpdJieA1OBCOsCB0jgT/MLGfDNhPw+1i/zJ7sYCPXZXrderoGgYddMuS6IdroRU3LA7dgZdJ5kGxNkn9S+gB5VOVaj+nYp0KGnEWhz2tnNGecRxyJDeezX++jh95Odwp998FrwyP8ngiytsU3FsoYbVlvj0SdgPmfC0iyg6hf5U49YvOPXJ6tnuPTJ3xzCFscLBCxuq3heJ5aDfbxDpi6qk/PsCqg4euiWYmYGyUgtiCcka0lciqSKnjNiunTcplZKUkDmPUarq8gFljpS9DPW6W+pqBWnHNN3tdCpzLUPRKmTUaiTYPJ2VjGR5fwOJj0to7V3QvsUa2ltH6HEShq4qNBWosB2KJtYExVQ6V7id+Faj0N7+lWUisnE6nGzQO0rXPVTfCHF95WFx4cMOdchW5PiGWrY2eIRHEYOwkto605jBrAP0Is2V2m+1inXxGZWFfg4rjPYI42itHOCciFEFqYuPsIdWB1iVdCTCFudQSEW2CjE0fSgHSfaRqAIv3MnjqAwLA1BAXgm+fgttCs96H71CrwSzZDgCNE0wtI+m0nG+dEt8HhR6gVqzH7RniL8UcfusdvsJBUM2jw2Al50y05vV48eJoMHx2O52O4wgaventch+1cSfEF0frfXxxkIxtLoUxMlKEeqZS1mcmkPNI" +
            "6QzJ8G+5eLjoVxalqHcjsBQIq2xtBBPEqVKBsmRRE9u6nrkS0f0Onx1CNT1KKgRm2lWLStyv/c8W+1sYZLBOChZNs3Rkk7Zq4mThf54vPg3u1y52KT3unohdzsKnRfPVW667RXR8hE+nSIwNv48b/Ar7AIG9j+OyM8IYJ+K43HY2pXnlIGJYu6oh6fz1L40CxyGahRbFXky1rn/df/dglHZiDZ67yc1kPjtIr4BulCa88ufXjfIKx6qRKe1N9A59NsK003yzVKOufh+HWbVzjJFom1EjtDcUWo3sM/Ry+aNPoaUdaoUunQdK4vgDEmnKCXCCM758MPzD/NPcLw/B7RB6RjRqWOdNVf42rEJuLPOO4eC58tq3t6ktCQ7enb/fT6wt2viOgtkAjQkhQSOLCbNUkjycZ3P7yd8Mt0p9I1vy7TLBLRCz3nFqTez5CTBmS2CtNYl1SiV4f/kH0RkXQfkgEJLBGM1az8DtyH6tNW1TqytdUXtynkjnDUNYgBYidh5ZUNNWRjODyXS4S+h7cDkpOPAqfcBEI+m05jQYAFQIpzkItZfYd73ds/8djTIUCY+EVEoxarmjrQm107Lv/S6djUKfW3aaxeX87XMk+rsKu4A80yjFBmoB8fJifn0z/Tx4cBB2KX2bockJut8r9moWvL0pOjCYwgAisJQDYiQQ5ttOQqQza342eDv67sezgRSkOdfxE1yknNHNaNL6B30f/ojvWb4mJ3F8Ufv4bTWqYEMQ0ZCRgKQ2mrZusr+riXej05evm3nxHUKFjY+PT5M/9Tj6f2w/Dok1EMAhYOQNcRw8zRTT+M3R+w0x3RN6FlPi+3UllK+/qwMdLnYFKWtK8CCjo9B6yu+7kR4Mj28X1364cd3X4vnR1dyms7gfb335DP5+BqXOaPRFhXLMSo1ckIYUiKRZdtsu9ymaD2vIilfhmgyZKnYsKcYhKEVcETK6U66FrHj5jftomAeFvBRaeUxak9d9B9MweraY" +
            "2E/rl1X2QTesMxX4wMNFaYipS0c90lxnk3i8NX30d/P0X+zS165qjBez+c8GptPRC5gsPhfvftrk8fb2xi7A5ge2P8CoYEOeYT5aiCk/IvUMeGvex3thDtLZgO1iTQHfn0XoTUxrxxv64rPvmESbK8di0xAGEA0oCC/b+uVX4/HZCO5/9b3GnPgWpykOmjlpmSVExz4Yt07RLj9+cOS8n20VquAp3BUgpTHecKKdUoCsRToPTzN4rF1Ww1I8klDPGZNBBGHiUKJwa1CKOxinZzQlXY5fNUl5KvYSa6Dc2KH2EF+8YOqdR8DESOWZogzlamQD7ZmfuW2497QqddoBIedgMEVSBU4Q5tG8K0B4MoEZDPeSqtRm53oU1jkCTkXVxSp4ZbNQHqdzA7OPbn453EOoiPDuJQU9DeeaBIQJwxgUw63JDL5/+RBsbP26z5ON378sjzlGtZFgsTPeGaGCELIVyAgjhu5/9wxgp8f/UvBYWXYGzIJ0QgccoXOjmTB50FcpgIa7hCrCWDLfH7DpEDQreNBIIu6RJxp0yIS2ymW/S+gX2l27uy4b3wMChANjQjgPMo7vJAMWvlNWXEdZS+L1xAaGg1FcegccR9cw7/MH3/xhFqU1an5+06QBOXynSj1ljQC/idlKxjyOThEClg7UK85CpoyT4bd+XUVVficyBBOC0kZRGggPvjUO5UpusbPYCl93+E4V+fYT2U5qHtIaEoo9Tew/JYd8/A+9J/4qvWdB9yMYEiAVxEEeU6J00O2w1LLzVP33ncVDfNngHm0ywpUQ3HKvMKfaZ4HdqEJVvQbzgxNipH1wELSLljXz1ubAwVtwcGU4+6NdHVJHI70AalOOG24cJzQL0l8P0ubLu3mkvbSeFfUrBzgOPAW9dd4IEngAbmWOWMiGCAbP/8shcu/C+brJo0IQXFNhKWaWW9O6HaSRAt1qBrR6MyiwaR1B3jEeOypjpbKcZbVsul2xKaXC4Tu91/pXTYiF" +
            "nI/uDGBpo8vtpfUiR0Rsq9ZZ9VovGIsRWJNOQ1rKsaMU0azOj+2p21eP3eq93r9qoi+lBUWIGoYCtohTm2Gw6KXBous4e7jbzAQuNF6QNN4Kwx0KniBug8wCvqHw+quYn2XjvXJWeIqIwNoG1jpllqbKB8f64aKvBd5jXTwPz0JsqVSg6LU7xdpz/6y+eTD8br6Ypd28u5T+4DzlADNgopwzmnKD0nHf9q7oHsh7uL4a7pR7rKVugDSAZ1ISYXTAwdnsumrmANYLvUMpPagsCXFcpq6PO4jVhDKhjAfD08X8Zn4Tv2R4gNqn+p3samDJsSiwEuEQWxYFJpHRILNxLke6+11+B2/0irZjUsH1Z1/ezl6mzZM9TQYVTvFgQoPy3gKVJrq5QeE8gcPCTGZ+bSljP7m/s5bNC+74d1jdYBwB08gEAVppxEwezLMRX7/sfenp+IzvdgVfCh4uOoq783S59j7Koih7NAQlidOIo9SlSR7yq2R7bvHQjSrV1UwtLlG3TjB22uy7lRpWpDWcKCeg0UcgVrICMa3svuEBahUBrdh3G7RTYGbHNOjoDDWZrmw+3rVhe1WsgrDTEC4Mpo6luP8EGJW2NS7cGpK1AW1VrAKsw4kwwqzy4CzxzNiAlNclsMh2sRKs4nR6hqcBwxHBwTiSMjOXwKLbxUqwOnW8IXhrGBZcRJsyMNmamH6J5Y1+uOjxFMmyFb3RBQ1JacOEwhopxrjVOvf7k9V7O732g+MLn8J1HqLXQFdsCRvmDA7ALHY4mmiY5KE8e3E60hvXfab5e3FaUE+xE3dp7cwJTaWyHpt8BINvXsDs4zdrHd8OuWdcd37L7+eMmxSKce+EJQQwCNm6f2xNjqOxnV95t49UR6z5y3U2DiiGU4Yp8SnYNipBdbJd7B1NQZIfZiilxngIaSeCFChvnmt8hjFfeVJ7aZWcqpJ5zYOPl81vBmGAcGtAYUa5ooLniiiasT+mI3jDXUnt3qooMPqh" +
            "eVfRpiwIOpDYbLFM2d0JSJyPeg/ayig7K0SZKtCArSVxTBfBEiSj9V8slL9OJ1wXt7NZWg9+9G4lUX3lFWLOMVIEgw0GGGbQvrXhMaE0a8Vtf1BNcF919VhRxij1BFGPpfUS2ScKrll0zfibauL7qsuwNlqj3nPQJATOsNHk6eJ7lfdH1QT4VdczMWEIWy0p8ppqAz53ACB7RgDydSwD8jTLoHRPtgmCKmulUjK64D60HhdciYPuERH9OiLqEsJvD5P8qReNlUVxEAiEMqMwhXIZrc2Z7dKryqo0xTJF0hMFGoyRSkiUN312fjQmaOO6zyXwhmPhVoDlMyWT/ptPdpjM0sQBVYpo7Syn2mmTL7vB6C7P2j5a77Icdcm+tv7kXul05lE0r0YwxtRxBzZtZ4yqasulvDYlukuvJe2EtzSudEDYBaZobJPBOyTKsD7sT9lP7h/p/aJEF7W4f/hp2rXGhhadnbfCiqhPTCGHSBS55Z2kvUe5Nm5VlHoHFRNac2EZMIckscplbkdZInuYN3wo99/x50W7+P3HmcM0IKGjueEDRhIz0jZ+vJ7/PPqbiZ+6QQp5dRmFCSks1H1Qrbb7fQa8eEjrlD9eGiq1V5IE7KQxqNXWeDO/nd1M1vY97BB6nIi84z36m9tPKdJW6VYImXZ3RSNKGa88tao1w/Y9lrfzxc3Fe399M9xL6x9i8VqkDxyTdFqccRmUNNn19vZ2Bj/dbgBbUSrAKokUaKMmOke4YFEpA+KtKSp2EDSd335qBWy/nwWU6DlpQ7jXANJ46iXJlOz4hR4Mm9Y33EurKdXSyOf7GBSHiY9dvyTYGUqAUgPMtq1kvB29OBro1a8e5fH2xVHBCmTgSnkvOJEWiGA8oKzvHnzzn28n9pNbwM/LpcYD5L5x/X6ajsecx5ZjwYCXWGGtWwWbojESRgfD728vrwbRjprfNKPG4Tt9x2lM7At0XgHXwmiGsHQqREsgH+Jq0N9DqhB8MvIv" +
            "twKM0BY8Dg5xGv04zwtqcGznt5s1d0epBK5oruTQ42VbZJSSEDAISKG7afti1I4smgh7+6mVpLTujJSBlS6AoQF4CMSkrfLFYN/OpweoVcEWueKPM9mSWBdG+ZMnAmPmNIcodaGYoKZY4MtRaR+1ksD3jk1fOrLoQdh/+U631EgFiqRM+yIwl4p20BJygFpNS8jTtaTT5KsEwS3zNug4mnFgShRL62xvj312XrVNnZ0/rUHF54vkRB1XnGiFCW42trbG41qXyOTmZjL7ODi5TbskD96o2OWT3TRLXzowufve9LmFXlURy2I/yyLjrMCGEGIC8xip3MpJQc6HZ/EbU0bt/dQ61ZJ2xC3f8GRJ7mFVlpzrUZaF+bkMxt7E6lBEcUMZUmVVMZ7e3txM/fXwIL1edazeUXDM2BIEjHAMUgJiCuMSsBu2yIpQD97WJqsvXZ4v6jKRiD0l40hrZhV3QYYy6ZBdQk3pkCdKhxQOvNGYNVYiCIZxRo3SZdKhu4Sa0qFPlA4tkw5z3rFgOUXeSC4NgxLpNCZIUpitc21Zf1RXx/oJsMWjiauABoJIIDRomWfjSkHWrurk8+imJ+nBso1O0eP22NkoBKZlCnKRLYLBNz9Ofpp80yQ3OUCtJJr0hgyEv4UMWQpbr7T3lDBNCHc6W7pbs3gbpFoqV3ys2YNBDqQyDilhAMtseMto3dvlSsCKgrkeerww7ptxmBOQWluMBQTqskWz1aBqtqQO4QMOMcm3Z5zg2KTtz9pjjYznRZJpdgbuIVWVUOHeEWSdt1YpzKJ1IrHPnNJMeB6mMlelisDw0yq9OJyQCYYralgIwcfabw1e8yCIaPnAdrGSYBLvTlNAmltsmQnEBq4x17QEndku1kNnOu0uRGCUkwxxrZ2TBIlcdMlI3NDqFaFeIrRlh/20bm2bT5G0FNdcSSkREVQrMMKVSOvBo10j1JPWE2dNd7gUrv4QQzFCBoc4HDDjQ5mkyC6hpqRoL5Lq" +
            "dG5eSRUk1V6JJCzBuCqU1F4v7uDtuvrWj/+WMnoDwUyy6MYQ4lm2eW0HwzO4mriR1sMD1KoGRfMarbO8mMLNES62Jx98bFjBeQaYtC8eNxkojh4u6qdk6RDtp0l0kj/zoYDR2FSsiBdAWGuM+zvw8HBRM9FHfv/og6XSKaU5D9GbEDQPx7PB8GT+cfQcmgn5HVLfyt28IHL3sDg0+rYl4ZNAHYuGk/WBAlM4G+eZt2nb2w6hCsaGd2fjeYtFsZQA2bQFjkRn20snKcuX0vtJiom4Xa4io8S6Gz6KCEdGcpai0gpLtCnDlza43JlP++n18HbdJbQtsZ7j8VXbg2eptcQiqSUH4Jy2BsrarRJyoKpI5apaCrrVp/9t5MBAnIDTijtHEEcSt/td49PJ2wGNRvXGddU5w4I443E4tpwJikArozhT7ebJePx+INnDRR9QXr95+eFt5JfZYu//fH/y3ba5QIWFC8EREjgjzIpMyPezpBvFXuEXZjaklodArXbRUZMq/qa5UJYbEtcKvcJYNubCjXAiulFS0ICsNDIgSgvA0M1CJTAl52pE9IEsIUgHUJY7y3PBLBdB1wq9guno7fLgQWvAYCgj2Htot3TOnx8P+P3v3q33t5FvF7+lea5sopTLYBCOJj/R3lrsHeSBHwyP51fXo2cw88O7I9KH71QR0J17s9Td9Mr0xoKtqVrF6qYcbLQsYl9pTDbwxeRyNI4vSYGXtqHv3vsK4ONLl+8scIK8JEwa5rnRXHhsVC78h8XCLUKlZlC6UhitxRRfCWHOnYrOncxG9mYyndzA7GanVrdv1K/S1RuLom0phwKkwAdcaYUYFT4X+Sks4LJ55WK9ZjfJ9VGvv684ySyyDBOJqAFlEBIqt9pXhs96qY4ql6wNH3q6rHdn0W6S0eQAInw0CRmwEqEMhj+Mj5IX8XF4+EZNUcW3lOUA9VR6nNIoKxx47NpNEdzNVr9Oq636BWaxDRrzYImwXipnMNaZ" +
            "GO/W+tcK9aruCZHW13gUzOWg4AV1XnguMUgNBTLZWas4eKt+B9jPWoW1NBpyREiLEPE2Wukl4lg6HFuEmqpSuOMhDm+UCeAs+VIGk4zjimtgNtv4Gql+5eabpikkrNWGKSmFJB5MMcLdWnwg10daWKOccq0VsUA9ctEsp7k1ulzrf7iup6X4SV1Z8e6VIBkSBhHJjddMEp4vkC0Nf6DUrvaSY4HeY+k5BmAkepwKZCa+5fzBw3WdCk/zCJ2TfUQFTnlYkTaWC2Rcxi7XJZ7NeqtfZ/nayLAxoBl1VIgQQsacYsIgo5W4uL69Hu6Uq6CS68tA2WdzWtmUncs5yK70TI5DjgO1zHqtUtJYninydWdG1nRmZPF0rqRAtHHURmgeI5erRQ+dvKzXycun9fKrx1+/LdkOL6KvTqNcotPKHbRPQB2fjZrzAHe/+15miXw7LCqmp0qjvGGhMShmrBMiuuvQGr3oDvJgeDS7NZPr4UrP95MrCGa0fEOnPiaLVffzfzss2w9jPvnIeA/nFQzDmmiELTDJKebQ2h+8OBoP3n1c+LWrPgPdJa6jxLVgVcdhFnCQ3oOniIX2OafVl99545vFOmgKnQ+LJXBJmJA8YtMZ06fpTZjc/+4bRWEAyuaRwjWQtKkAXDASCyOM1TgP8uCb8ws/+B5mk/hF3yyN04N3ehfL3h2iv80YSilSrAskYE4IAdMaQnUlxeH54tY3DWS4l1anwdxvL87v4R/lUdi17+VVaD9yzryTIg6zTgsfhY4yJX43rm6UetfcQstRCGviABFtRqOpigVdAmYwTEnCDUynw8M3KkFcvaBoEjsd6TDWsuj2M48Zap/fukN1P6TcF6rAKhhLsEYUIW8QAYsDwYIVQFlOYW0TKkH6s3Sk93kvHcM+UJ5238bu0UOmlBrPaO26imxwpzDQa48XhEGOziEQhEALzrR2rbNC88W1v4TYkr/zqXVvFvvKfrxk62ejyLVjEuQ9LAqnSDGP" +
            "PqIH6ZWmFKKO4HzZzP1sshjuofQvoYbxk4W0zqVQTimSsddSMoyQoAa1x8G8l8o7N5kNd8q9yyixLT/ds5dDicstQtQelnKqI6OssQUKdP55Q3uaYu9iiVyfqjcPLEobl6SAeUDcuBAUCyJPNtGEeAbXfqvUt2Q+JK4Fe/OIllg7Yg3y2hmpRS6WdGYmhba6m4feT+4d3R37wilpyomUQVseGKMYLDK5KJskjdvF3lEVpoK0WiNELWLAISDiMMmHM/Uz690eSgVQS84F1SR47HOQgmjgWBU7ndZp7LQ8Ie397zrrH/LD8fzyCmxBDXEhkRfMUy+iLSuFtXlIBsO3/ufBy+m82Ve1h1Yb4Z4zHl+6cTo49dkiOSIJDkE47BwIyxDKlNzSnVkv1JZVDztXdrjlLwc4JT2TEjsBSAsa2jrud6PTl68HUg+OTzaue9lSff56lVXiNdzO7MXe4bRe2j3uhTfEECUN5sBaY0mt8J+tXfUhh+d/vJrOryc/+Q/vIttMpdh6qGhhJDp/GhBEPaAUBSxRLvDB2xfHpwO8S6gghkK/TkrLSBzYuGNMY0pCISiyS6gEqmBSylAkqeOSABMcePvxwS0MdJdQCVRZj7aXQcHJEKGEcYRajoNh1LYtHrwz/jMMjo9OGdq47st4abiNjktW3r0C6myQ8f8Oq9Z46GtfPRiO/eKjTxvFD5F7xdVtNfLA04Wz1FtcCuenUQiOSW5ddNO1p6R1M8CaOEfHW6W+daXTuTvLtUWceR09SElD6/muDQj3/dw+Yg14pNjL3nz6t7207JEIFqNgSRAoCNKaxOVO7umU6cZ1f1lBG65F6VKXTxRmFifOg9Ei7YH3yhgC+cAHw+PPZr74ONxP7FsUy0b2XfSTz729KFog4Txax0YiGaiWUpLAC1CmNYTtch1spZtg49DpopPEorNMQbbPfq+jWBl/u6Qa2HDJMTNgSlMnNUiPTcCoFBXZR6qBihS1M+BApY+GglcK" +
            "t54Y3YWQQhDMblK08sfu1cG55D6+8vbd1XVR0yOeCoMlgPLGIMJad6bvgKP7SHUaYHmK6vWn820ZYqJjQwiSRCKkbGZ39OLZ+7WrHhNsRXYF7TNNa/GgfECesiBaY1rff/LDuc89pL7hFGd+dASzAAan5TJvoTWQ+QOG0WB8sl3sF84qNHuJfh56Oj+/zA4HeNoHdApcaQOmzrjYf3Inom0WUG69jNZrZVSlTnISSj3RvF1F2tIiaqj2TBuR4tNqKBBDE7Fmh1BLHAXZOwG5aHBro0nAjLO8bnD8+m4L77PFHNz1xPnhI3f6GygS92eTq7krGiAensrcNrK9bGWxl9ZQsNR6gzTqKqM1O/bQ3Rqy6mTZgiBxgFHxlxVByCBZGerv5lfTyc2uXtzTe0Vaqg9F0bgenuqkP5IaiwXXAXtAWiOLuklyn/Zs3OtXop20RmKvhKTCUmyscFLaMqzjK1jcwGx4kN5v+yiJNbn9VDddSLtpmQawSkDQVJpu8tmnCxv3asipm4e8PB3KkaGaKyNkq6367NXZ8kePDkZkV+ZTpAfKpnEwtYwLbkOs4zhSGOIzgA6++XEKbvLTPI7hn5Zbzg+QexbG72cfemwthBOio8emkQ402By5ruZW1q57lmDhnAplxAuFguWSS4qV9dkwyMZ1BRikxPVkFlllkBNGqrQ5LR/GWkieQ+Qq4DqF5XEESFrZZwp7r1TsxrKB0o3rCpBKDgYpgaWyDjRPwYFB5cNohpiNUhUov49eiLMgebBIIkpJ9AhaI669Oz4avIXZ/OGiR2cv8kwsS9RAa4YpN9wRh5BsPd+++urBMO2Wub5Ou2r30frMMZ8QNdnzjkarFxRMcmKObDqQaCkCY2lrfOgHNM9ub9JemeE+UoVKu+M9/hThFafgDAQFH5DhQYEhyAafDfP4YjG/9MM9lEqVuGRfYCoq7WPzij+1pOkMI8vHNp/N5pPra3+7UY0b5L5RnhyVzcJtiObhw8qY" +
            "rJRonUHZVoIMRmW7Ch5hWLjBgDoRPUZNDGHGBGyJyVaAl9P5z8OdciXFTsxfzc4v/AksPpV4CMEQbCAdrPIQO+KQD28+dcOdci14KZ5V/xsH/2N7DCwVMEFeGBUVgCCBXb4C3K9r7FD67cJHy7ZfurYRBPHKOC+xtik2lLPtyEbP3w8EEeuXfW0riSwLtpGkvy7MbseTtYEQwbExBx2AZMMdDN9fxNfcjce7xB5FMLpj2ih+zkLC9oCFDTcGR3+fOq0AdBeUTazrgzdqoF16rh3weowCpGqlnCkfnIcueFeu+SP36qEu3UF1iENZ5jdwhkVHLC0fMAWaddKTZgXp0I26raKbvIrzhh18vkXavwkPEYMXAWNChdYBU81Yt0omh2/UqWT6xEqixavaj3VIFTcp/tmz/fJAnHOEM0p44Igq30VFzg6NF2fn9fqBs/PO+tE8XNRfQtA2nQYGgzSlhLXmNFkTRzNrtVns02jquCqGcHBEBhSUogb5gv5/d7Tsf4wsS1e18UyZWWglwSx6P0xAwJopw0oFcXei9RC9T/XvFCTTRvdF6EAJUoZEG0n7QoRkD6XvqiYdqro8bzzljgjMtWaBUSFwqSAOVDWpWtUl+0njQG/BiujLGUIl8qUI6R5K/31Vh8G9dJFBC+Yc84TrYDW1qKS/XuI+UNe0al0XxVcjHCOEhMYIBIquXhlCuh636LF7tZB2CmoEyVaJI5cxVnjuuC7Q8J0KrVWT+WkVQFrhUmJEr4EG7kQhmm3bot/g3PtqrdDOoBAM8UyRiJFzB+2bmu/BNDs1N0q9YjopTvfJVUBMUZQ2oBmhMJRAadoV3kvrGdaBWYUWcCYwheOooSxIKqU2xeDIXloFcMUpOglwE7zTliCUoqEpXgyO7qVVAFe8f0spKbHCPEUPFdwYnm/Afrtru35bz2xtpvKzj8/GOoude8qoRaWVCApQ7Zpp35KKqEpyrmDhmDNgQRsSLAv5U+7fxjH5h9lk" +
            "PrtLl3P4Tv+m+Q9/KAs8KDnzgjKNmXXeYJ7f3L5lg9i4NrOlPH635yb4hETv/Wzpx9hS5bVAXilQghFWJLxtxWcVFb/AWBVMC8GwRJRojSlnqATV3cTNY3qx/0/qTD39mTUkmlIGsOGcUCCB2PZtYMfj08HwD/PLS5i55Va3HUqvK5Lj0wLNoMzH7t0LYeKVdQaXohkcT2/N9UF6z8hGDdeHk1Plmxz28ijedRMtaoSMV8FhCCSpQrHcTiZwOZ+568du9S29FeMnCnAvm2IZWkCWc4+J8lyDia50sQy/87C4uT58o2/5Ldk+UXp7mBTLTmOiA3Pa4BS2JhhULrvGlTxI71tyS8f1aYLb5VEsN8ZYyqltucHaa8Xaj+ztyGd8Fd94ffhG35Jbsn2i6PYwKZadCZRLyqPwCA/gWPvINz4+Orv72eNO4WsLZQe1lk+UhlpFTDBpEAlIeu1QQJADN53fm9hPy9TB+0i9C6LZeFQSh10ZLVmgFAmLLFYuE9f9fqrNYh08JWn2ELGSOmK0QYwTqVwWnmaTzf1V3yjyFrC3Z+t8bFWE2oCIx9K5duej+f7VguB6oQ6ekrBqTDJjFLPGOUctzkdCNgs1kBS0FumZE1gjqyBlpPUW8pHQzUINJJ3CY6w9nb9VFQuWzoNbRw0gpVhrXJvxm6P3dz97DomXeHaNhtc82+2posGDM41UtNGkMOmkRXuEhPSK9U52o1hDgMUdrYqOjoy2E9bCWkJEu73egLjvntYKNfAUdlEk5UHELvZRBIGWuj22yAMAslmohaagmwrIyyBw8FSlahKtOePXANDNQi00BZrGREjDH7faESc5tbIATTS3jsbnR2cnw0PkGgifwfUNLFxRsHCOMfeWRg10lLaGUziFm4swmbnonK1d9p0k74F1hxx2aw+Xmj4iUDAEvIFY+UYHky2NweuzrVI9mYw2A0u05SNTJtrZwRtJCQccVAmmZhPvLqUutr3xjNrmlolmMiCn" +
            "gDmPoHWk28ZE9lBqoyxew0Q89kLCq9jLcoyYbc3HsIZpqyLr1mJxSKpH2Pzl778NQlqXQpTExmk4a89euVGPZLtYtVqLdRZQdMMwcxyYAZHcyhJwdLtYFVynHN0stUojlBMmzYdGoPkAxydbpYpdzvikYDaDByslUggHYmTwNpRg2u5reowqdhhbPz3OilNpNBkWFFLCUx2iCYVCawzPbemQPZTa8iK9yYuUR/HymnsBLiDtuQ2UFcqL7qHUllen3iG6DgZTYyySyboMrs1dPT15P+Jy9auvxevIjsviVFaME02URRxAUu+Jyvr2wfAEPn5Ms8zb5X7RdNopFbzA2DMbtAJpFMYsE9MfFpPr4VapZzyrlEidgDkjsGOKpuMLnmPRepJ3A0rqoAffn5MD1KpAC7WSyGApEI+wMSkaA9eZQMc38b03N/PhHkrPAO38qms9Jl88KqZxiDlDiOWZCprWD9Yu+29qxYMiNsg5qR3jlDaT8CIXCV2/rNFpFCJxDoxWCnljKY/14n07Ei5H4/vfvWIYjVsU7Esmkyav3BN59Pb067cFXQCTxgseHSZhjQm2Nbz96oVNUsWNQt81U5Zg0WouleNUW4adQUGHTCBLBdguVlKzgrygPChmmLQCIwK0dR/XhipulXoHU5ZGESMrYnsHFLtgCMFTkoNlTcMq6FdBTVijpVcpbS0hWkfbM+vr19WqilIVq5RVWhpBuVYycIFtyASySly5VaxkyBTEkuIOS2p4vKAYR/OlDY5f2Nvr67Sz+y6H3j5SH7DueH14YF+wPs0c9ZxaFs0x7EOgbbsfTt+8TCcoogUGV1M/eHk7G+6l9VZf8V/xHhWiWCDYEQxpKYtpaK2s8Vnzr3dPdHxWnrvaq+hfU+40okKY1qW4+I7B8DtYLCaN57ZRqoBn9GwBn3yXuYf7Z7uk1hI6OQ3CRds0iDjuOloilsHZfzgZvHr16gC1npg6eRLeBU2DoB6R2Okgi1QO1j80" +
            "cbs3gG6Saih3N3zUYa4IAeBWWAsM5+B7d3218J/XHN59xBo1eX+2q9T5iD2Q0FJJBdhgglsPrm0g2qjIbWJVmKUhyDnhkoF1gWpGAlCZAbNxFe9+19PLwgpLmVYdBCWo9IgLojPaXTrZeverUqWUbjwNTsiUOddZYzXhnrSp3dmINH2imcyayb7tco87ko+u5rZLwpnmudL4mM1DlRch791BiZEgVFkXJa8NazOjzuAqfvqA8SamqJsnse+Sek91vXxHp4yh7XzKTyGY6HNSwa1BafkN8ZAvte/g50/DXUJdiT1VUiVTJQoHrAJXgKSxGKA1MO+2LNJsYrN8d/BGLWFlrcP9JmKsIYQVMRYZkWY8iUG4XMjkkJBJVSEvNepr7bHoX/QA0hAuZGCeWAaodSpwTcI/RmHcLvxwL62SwEcPs64lGysJsY4LJcHEQZnz1hDUi2XtmjQFtX5dS43yp9UkC0phzYLjIYAJmUjCfOE/LiZXO+Va9fTi7gUlYVd1bP/ecgxYBtCtYWnuoFw3050bhbrKl79Mr4jEGlulXRxHEA1t3vLZi9ORftgwvlXs0QKMnMu3jhsjUaCCRR8KO4p5a86fs+9OBq/HOFlSi2uYJOtqh9KLuX4xv/l4O/vw9rWOPcPtx9xpke3HXt7OXkJJaHtpAAspdeBN+ifdukQ3HhEmoyNpppOfJvPZcJfQt/uSzO/RiYebiwMTPl868um6+eUAo02jrIDXhyWvUv/MeuSRsB5Hs1dJRlvPQW7XVLNMvJdYowo/PEiseCHZBIpskzsDQRz9LCHlUOl+YmWoxXMHhoagqBE+DiOWetN6jHA8OhoPTk/eP1z02MuOj8aRY8HsKqeeCpAQnViwElpTUo7x6MXRYPhi4Wd/GweIrWLvo+ALmMHNxHboAB5hs9lou/Eo3VmRcso48AEJ5eKIZkSRnFcnhvZTq0n98UAp7Z7Bb8vnA80oMT5YD9IjZFVor4O3UdpvYDaxw61S" +
            "X8tcm1pVMlLuPFw4fYsVRL8XpBIiesNBt+b+3hDAcizaodQQC95nJX0peb6wsSKOJFASBLbcMQEUCiVD91DqKEwpMqe1cSmCGYtuaWAyo7s/f3U8GJ6BmbjhdrEPTK/XMOXV7/oTuzZY5oPF7e31U9ubdIpFkSvvPA2OstbFvU1hrxrcNqnvOugWgcBQcEwq5TUTDntsSrHRfaQa2IrbjLbGSe/S/twIkLfvBx8/G58tf/SYOzeyK1E1jLRkTFliQSGNZcYnNx7yfJYWfraKPcMobno7z5bHLth5ONv523m+42NlUQCEMkE6SbXDoLR3RfW37Cp2SRXqsbinEMGpgLy13gkXvSVOS6HRfaQqKlq6ipxmR4WPbY5EL1BbwbKgvTobD9cv+3Zwu7W5Axy6TsHsbz9tGwklZ9GltoFgQpLTlC3PtRZwX6wm1/LRUqQ4KJR5rUHZaGj6EmB0u1hRYUq3sHkUhLZUgyE8mgQkq9+6a8hp1nnmYLif2HMDf+0/+hSI8HmpUjoa0nK/CBYDVdGKRkUQz/3icjK7vR4epFcCelycisEoJSw4oQ3HAnOVY0N8uPtZRSXz25eyOBBBkZAp9JJvzVG83OI8eDs6f3484NvF3qdX3ka+o+YlRVnRHudRlm/QU0xM9ESYDHEo1u0e7oZIBsPxlbejd1dJjw/eqSm35Pe9n8xu/CK9L76uKNQ1Ji6w6AkrobTmJlojZfBPfoKLvbSakJ84BbrDqXQGE4U4VBkhnWVcUUlEmcyaEXmXVFdJOiWnNBY7Gc0NCNGdJYG1bo3fgvV2Pt1Hqq0buDfd6JSakgDVsTtB2KDY6QpECruUtGVmD6m2fvQhswc++ZkL23X2Lzl+igAmEGCvvQiKeYZxqbKQfaS6ykJ6UhbSpXkZ4FyC0UI4BY7rUNi8zna737Ov0P1mZ3tsYVIkK6o4ROeRIaIQQy6gVvvv5YjgdIxpMQl+uF3sc79IsxXhPdzlI3hZuG3k/uly" +
            "d34/h+LzG4xaTFWQWKXQOUYXCXZpA+yS+hbwh/ddI+k6GT0eFxxT1ntGEbWlAOk+UjWAHRJ7cWepQZaR6MIK0r7e/93R+wHn4uGir0n5xDDyK1h+WT1Rlj8SGU99QDJ4AIeDw7mQB9+8mCyubwbPpvO5+6YJWPPIrb7Fsjed8gGkv4ER3aStlFalo6TEOC0szZVy02bWC31LslvMEsuRUpSDEEoardonc1cQmqNa28UamAqC1soQuJaEC2SwQ0RaVITm1U65Bh5SMjnlHXLKYCW5oCCVKsOznijzkVt1UHbKoBkQ1w6Q0cYKLQXWvAzxq11CnXZWYiPvPp0/g0WiEeKCCTQghbFsPekdx8+fr2/mV1d+sXHd5+a7B7YFqowAiBMYO+IY5V64fCCD4X++ndhPbgE/Dw/SKwGMhrnpcqJvh0dhx8w84o5EMRFlhLFKQYm8zi9uU3i44QFqPVl1y8FyiEnxiTtg2CqulfdYGEWCaJ29u1h4l0L1nbzYuO7TlF3xHZ0sbi/fwMcCO90yi72TXkaTzjmkfD6cpSG3Va4Ka68p9yWfUfFOc4+1oZwR50BwEZyXueJ5/mzjuopYzucLe1GwDMyZ9xqDCNwnA7N9UfEBwGZd35Urgiox2u+PV8kUz10pZaU3Wrrsljl+tnFdA1ZXhS1Z1tp5uEuUECQlWMMl8zJgDbY1nOua5JbTElvlKtLsNCehmMQpqqCSzAkdBz9eAO3e+NtDqwaxPIIi8sYFyjWnGkAJ2mrMzeY/JxP64aLXeEoXn68nFuLwe8c9U5MPP/9m0oRnKtktihGwoEFL77jAon2PyOnk7eD0Yj7z65dVxNKwHh0vJpdFw9oBPs9noVRfKBAeu0qNgkbWEtF6LHB8A8bAYDQ4Pn65WejFCTp//SHyKvh+Sa2UzLoU58kG4W3u9799rTcLfX3/eZpAWrXmfK+USmu5BBRtMRx0dMlygZy+erlZ6BVIQe/KNSHeKxxHXk9VRJGL" +
            "4PzlSG2V+sJwAoublyX1YH10Hy0OKFaI9iBas42Nz4+OBxjd/+5x19HR8dnd2k3RTtn4WPkDpbPfTjtmIGjC45hKqWZ5Yor12yDaKVcRW9GZhp2nu1lPPmDqmKPIKcVA0DK5PJgZB+hV5NTJ1BAYG0kNxSyaiYH41mRkK0jNNPXadb+QVpvEiw467TxealkGEk1lwbVlCjttQmavsVPddaq5WwUrZD1isXUzkMgZaA2+tgJxDvYmmSW7hL6192ZuPxX07SbaN5xIEcBb7rFnhYB2qmvnRhWA3YL9I8mCJQQTgTjFOuB2sGfL9cnVRe9bGhLngvlJRxxH0tDojoIXFItMBCl+0N/CIp2y26HUwbSsoeU7ihYjIkLeHGejQRiCVfve4HtEr4/Phsu9XrukKihHkf3Tdnrt4dJxn1e0Fhf3nP4d7PLSwUXfJiqLJ54irH2pmpB9pJpqQnpRk047vKjXsVXhFEtTaBX/c2XSWuvl95HrSe3s7Ul8QQ+Cu2NUulIvgpFcWeSkZYGp9mNCKwE1k8PrhTrdbMc8RNGl8xrTlCJGCSZdILm47nYgbBbrDSEF+xBiT4AsUQGENxpxrqAI06udcj1UBbsRHMIeISqCNlpIj0IoQ/Vql1BzwH9SQy1dpzcgUno1FDgP1ur26HHbohgMf1gYmA3WTpy0/kVN6TXv6nLoRETFd4RoGU14F6Kv3dqeb24f8gVsFPqc1W3mm/JP70oZx3PmhFNOYyCtEwXvj87e3P3sbb/Jz7C4jGbrzE19SZwmyrGlBvNAnQiivZGmj06h1KdTvxg882lj8C6pX1CdfCakLeGeWmGFg+j2WlWMbLkEtp/cP8LiJTBJSEonAgw8Jpw7F7ogpIfINeqwdOOxVzalTQHOmZDGtHtUSyiv5/b2+ma4XewZURODssPatmBIcKkQKG1RiOBEHqq/8dPp/OfB92A/+QdwW9ReMY7uupMOIGmQQKKR5rFBSAZHWhdz0gsHTa6h" +
            "tct+q6wlqdXv37dUVEnjCAdObXSaqMNZqrWKo7Ze6L/5k5LtHyYle3IUCcaUc9xnac8y4db6dY0m/xedwltyMIZaHYLGmknWJvgfXo/oYNjs+P88eAOLz8N9pB53EP7wmm6kSd6/7+9LMZ/ip1dZs0qccmy0I8xriA3VAZI8S7rfJWYXk09pL+YupW/Z3g1rfYh3k1UXCReFeebcMGElFT4Ig4HZPPF+7xfX/vPgxP80mQ730voV8c4wlCeM0nwf6Zn7SbfSLbbbDxdvraXM6jj4IyAWcx20b1tR/PFoPDgmy9EHb5X6ihIYuY6OSen0THAaIccDJ+lQhfCeZkAZvyf3v/sahNLnR36jstycjkkpmDAyHQdIvY/P+/zB8Pnl1WTh7wKq0oP0KvC67ZgDz5EA5YP0goXoiedCHcMfUyjlNN25j9Y3xO52NRbKYhost4wCIlLwXIg/zCY7ENdofUNs+u7rLhBZND2sNsxLaTUXWoZMiEupbhcr1V3+SjU4TbgjhhNLiJCthwxW37+U4HaxUj3ln8yJmmeQjP+Yc9SQ1kNzy0539avnrrxgKF17qmgj9tq4sSOq3OdK06sKiR3E8RZ5LQkmTOgsITfrxWuXPQv738f6LFEACmIHFK1JL0xgNFf20W58PruJcvTD/cTe66N8JwnTBhPpJA9YeYEIKgB3PpkNxvOpa3KpHrzRL8hR52k2ZW10X4GYYIh23ktRAnUxvzVTH93XTztgN2/1Dfek05DJKXEqUKucE9zi1ijK6W1n0QA4Xsx/nq1beHuova8bLV8zuu8WO9l6lsdRNQjkidaM2vY8m1vgVilSD5C/EujSOLEIRwNQE2chWhIGjMgEPbb+6mYVFnYvsR7gZtDsBBcEB8MwhNhdIaxCKIa7pdjb9K8CunR5oNlvn5IQEO+8EK1zuPfgfp6nXXFbxVoQG8urNFpeOg/BHXVIE0Mcx6II2qbyPpCqQuy2cAWxN9aGeAxAQTOly4Bu" +
            "q+0G9SvALVRZsCjgtFAnrTKGM0Ky4DbW+8Z1VWj507QU0xQFNPawyjNuXSacB4dtrVS5iynItcNEgEDjgCmJQyBtLqjlgLVTrj5C5hu1Mq13CesJRoQi1Q7t2Vmyyu0FzG4W/vp6uIfSd7De+Ia7LeBrrynYzhCcNExghkBQD7w1hWGD6LvbDYAPxf72tkfGnRIoH3q6eKZZae6l1oKkAOICEw45kjn3l1frolkr9yqbgwb9l4KH88cdQTB4nQ57a4WZbR9go/yXvfDqol/NyK9FyQTHEPtdx6n22quML1+twG0Wetbt4lW+IJPF6rhTQHm0eCzOgZK6hrWrnkGUHa7h0iGkAAmrZYjDX+vJtx/99RXc/ex/XEhsC0ZvCSZ4RljALCXvaxd/4j+4q4C16zpACqtCSa9NyklFIi6sucyqiodTWlvFOphW7EsSQWOEqTGWcqw9Qq2pkdJ7UkNf/up9cG7YFsy3IGKtFAgUktgxApD1+YMXaZJs9nFN2XaIdaDdvaNQ+TBVFrx1DGOCgrKW5MHc0L71ch1w5epnhUREMWWjL6oUWLFvGvR//fKvv/xjvPxvv/zzL//yy58ii3/+5f/9Kzo6nU9mN4PxNNUZ3ik/CeKL2Zu5WwE9v1h43zBveOM26+Hxh7PWPB5n8e78/ePJLztO2h/SviB1NAtwsMR6FdzeEC85lUR2ytUqiTxFwuTplUS+diXRwIwTNDYhxSnTfm9StZxKojvlapVEnyJh+vRKotuVVM7g/Db+9WRvl1etqmMNY+YFk5x5GY11R4uq+vpmcDK/uduXuUPor7Jf+uhqzc58HBJSIuvCVQVBQwhCEe+jZkdXBLIxHh0/Hw+e//HGz5x3g2ewWPjpfmJ/WFecl4wLjn0IjihNidkCUsEHp8pgji/mi5sNjBuU/gA2bEvRATMiAuRx2AiApA0Fleh+gjT5NHi1mM+uG83cQ+oP34r5Pe+SOWZkqTDOIiSVi7Y0zke5uJwv" +
            "IqLns4+TmY9Gyw6hB4Q/+otVC0y8l6wzjZgDzx6aha/W5TmOog8fAhMoWvkeEd5VxmSXUEvG5AkyJl9fxpjExsq9wdhTBzho0VXGdJdQS8b0CTKmX1/G3MZegtnYYSCwxmFjs2X8DGZuPp1ELw5vXPfXB95zLfNw1h4rt8jWHv7KBrO0YIO3zDsksVHS4Q5VQTauK1QF6SZN8pSq+Oq+C6bECyGMZ0oSi5TsUhV047pCVdBu0qRPqYpyD2Xt0T+Hb0Ik5bEOrYJou2PLlehQlRxtFipUJkePS+XXv4/f+C+//l38uv9eJgGNZSDeGaeDZoRopvMlMJ3/fJMiNa9d9YD9+AIWYG+iDt6zzVOpfQ9+9SETOPVYUE48wUR75Vy+PBcT++nuZ48GSMOwzO5YPvLVZcd4OpoevGYCR0daofyZgme3s9nn6E1O/NRtFnrVyDeT2eRjiin4cj51fnbXTDdFhB5ZjW+yqAmjlOeBe6qhAGBKkXT0E0yj43fhd8o9djqJ8z3j0pkQEgjiQtsgNXGEc5w/OB7DYjC+XQS/WL/stf4i3yXb0h7l4cGv7+hISYJFWGmBeHNKMV+iF3BpfPJszua3M7dT7k9p7jk3jEuVRlIqlDNEICqsVo6TEojX15Prwfhm4Wcfby78bLmecojeY8d694qNNxROVOxn8dVVLFAntYjWjxOSYmeVfaL8yUF6ZfmTp8v/zzCXQQLG2AWrpPaGYmOeKn96kF5Z/vTp8v8zzHNgEXWe+xAMV4YH5/ONtuPp/OYmifboY4Q6eLVL6HcAu+PeMMfFo9jm0/Xl/MRjXfdRiGPdYMI8WBocpnt3feRVz6s9lHoVlBkAs4XH057+Co2pzfncqVBGtQWHCAdhEUHedm9v+2q0ZpXSJ1VH0ezKQR5fZ6akuFaRFelsFXE8KCus4fmTKcfzmb1tsroMGLq8XMXmuz58o8fF0HevRw+vKQq/qSBtj4/WqwygiSyBe7OYT6fRED+a" +
            "XG4Xe7TK7xkf7Usv0xIy1ZMQpKXeeOckE6Kgkc7nzWaMZXSxZI1vE/rE2LBeci5bCth69KubHQin3NEUe4mVRRzp7hJOSVN8dNsP36gm8dbZ94LJyX7sBe6xxS5aDYQpYa3mqKtcyS6hkhxJd839MzgsCqW0OEIjGmyKWV+wwL0t0EOaS2prLvktai5gcBhhpbSzggDp3CPQXUIlOdLumttlsWmLwZ9j1YhGN4Q7xDmNNo5C+zM25NXSIe2ntbWf/ga1X3qsUOy3g2YCKQMmf/7/+HbxUzSf3sBH+NvJzO+Ue12Ti/+lTLT77Cn0WJp1EURs0U46DRrpvUkI96M78eCmnwcvfJoWv/I26vteWn8oUxy+E7iEjwUn6rjTyAUfFICgDHvECgD+NIXF6lev3tuSZwGKYJRPVpmlKHCJdAGK5TsGUUVmfrFd7BXVi2lJhmdjDTaE6+hzG1CgCxYlT96ep67o+fh8cPJu8Pbd+eCH8fNIOZosBnfuRdbf9Io+Mr7ju6f5rXf7//brPyz7mgTw3xqA/xYh/v2v/2PVKC1i2EoKklEnAzPoyZK5/8ymAx/ELy/5017llLgmyhOFhIRJoZgdxbHnQk7Sp6vPi7Q2OxjfXl01uyYiAdK+bn81nX/u9lC/CnZ5OT+GxWLSdCCJ/1Nl6CXVVFmFNebac/z/c/cuPZLkSrrYev5FaHOOLtDdl+/H1are1Y+qU1NZp3tm1TCSxqyYiozIiUdVZ2MWR1eAIEACtNFKEAQJ+gNaXAkDPa4W+gNz/oJ+iUiPR8Yzw+kekeUx51HpNHdaOD8njWZGoxH9mTB8j5NMuWta7Ww4Ln+hLZIq8qQmyGicJo5K7+D0SM5jBzA0qHE2/F4jDKYf26LHRBBBWinyQYXBGufOgV4O6s/qZnqpYeN6Z0Ny+QutsfTJ+g1Oex8tZzYo3hrLNyPXH+AclLven4f9aSKuNoK8h+E1tqp7wuW/+c/Nfy3/2K/VL7Qe3UEY" +
            "h47RQAQ6Y6U8D6Z/Gib6Z2xW6Zwo5h9oC6JPao0RYAxwi0wS2V6rWbzvcZ1m58ETgnUifSZqyqyhFIikjkYPrDU8c7PpODrbz51ws+JpsKFJCQ5eR0qts5zbglCc51WCw2+fj2c32fDeKZ+urXPOmXFB6gAwijlhIjdp/uPB1xfWL9IEMoRB78MYPmM+7GZpbx+8cWJDvD+Z5u1eNRrbLhHqcvtSBJpsRJVGiEhoKVVfBr/4LSnLk/5nnPToZuGEYuCeb2G41XrFR/eZawtGeq0YJkOKOGVJE1TZZuEsqLKmqH6FlQgrIe9i9DI6pRwtkVdrQPLNwllQ5U1R/QoBUTnzP7fUMpAkGh6kKUB1oXAufa+VINilnX4385J52SLwbu3yNYldHo+8JUlw7phEJ6S0NOqA2OJ7sb20830v1gprdoLv9ehbyICFfAatstZr4hkt2Omw+234Xtr5vhdvhTU/wfcq32e2y+FrLBw6LRWPhgTCjQZFbIlilRj0nsH4epT+vQXfn97NJes+8kknsPQL1Q8s+RcrXbsMHj/CWhnUlHLBgsAopdbtkGeHyGdFnrVF/isoaMQIDsmOSAqvoCZoSdshzw+Rz4o8b4v8V1DimLbUcU1iRKIdMFnf1ZuXBL592f+tt9xGQPeRToh45p6YL3gXSpjtyo+PNA8EQk74wamwPATdHGm2j3Q2pFkbpL9G4JngNnoWUAYgJgQBzZHm+0hnQ5q3QfqrSA/Mu/GUcQwtS/KjvkmxubCzXTxtHETmvWRdENscNQ3GacTIiYicxoaNyy7dfsDeewj92eThm+dbWa34F4S4CONzrjJLvWAShGMFrR/j7Xg0ivPdlFvFUw6eNc6l08FG1cffTBaQyYjeKMsjs64pumy7eCZ0WXN0v8YEQGWaXiMJyY5yYKNQzdDl28Uzocubo/sVhH5wjCW10TgBWuQw5Pp+v5cD+LSIXt24PnXY26c539ItVGs1H18iUOJ88M5Tabhy" +
            "SrMSVMfYy8J+/fJ0vp2KaUGeS2si0dxTBc4BQVrQktF42o/9nGVtgH46Hg37fnKAekpT7s279zipv4C2GgjORaVodFJR5gUv0H7GcN0f4OrvaQfAnGlx719Ue3wtknqSEzpQ1EmkeMnqW/+v4fb2rvcTDHMG8knv+13CSZGtuC+ZF++s3qrd+Z3VJzny0mmr8yndzvroolMsNv643++hnO/zslaft2N7qlef8mid5WdLaqmjkhtLrfaKmeZjct93O+eH460+HL/wDxcwRCt9DEmiGkcNsoIPNw7Lj7RZaPex3m7DPQ4Lxke/1ANVHz+KgCRLLZ/7GgkRSopQ31X6GuHz3SKDdTKBt4qn09QqxnO+ZQvcGxXL1942qpcuu21Ufv/nq0dVPQAs5n3VKhApCC/YyLPxEdl28SzflDXFlbX7po++9O290VJGrpIcY/mwKN3ss/Dt4lk+C2+KK2/3WXibofZ1FreBCmuAs/RpdVR5i2zBhx2sQifXr0/3Sd+OxhO8weG3r4tOBJBRc82YZ8Zhjh8tECH964+9p7PxsPdyhoPt4gkN3Mw5M858y3xNGzUf35FnBQmOVzt9hfesIAQmv/i3b+B62I99D9OcHObKj27x8I0Tyob0Exu/UP1A2Ujdz+LxnX0KtYHIIjqhFAsFjurXIxz278Odt4rnGLbVLxT4byjVjgQw+cwZo0VBgop82ml1rlo+VyNrdFvlE/alOeeKcaFOt1GzwUyzUf+RNYB8foym0WsrtLQeDG/4bdhO+TzfhjXGlrX8No9/LhejwUmmpTZBRcWh6bjhO+XzfBveGFve8ts0UNE2an+VAMRAuVSMUsZFVBShvuvn+5vb8Sjn1MhHKC6We/eQTvaRFzzL5OKqUvmnXVV97BFnJQRAJbl1VnqvbPNPwvaSTv1JWBNcWfNP8uhCkEmieCQuGgjeowjQ/JPwvaRTfxLeBFfe/JOUy75Vxa+SsCmiR6uCC0qrHPGD5R90cczu" +
            "VvF0QfZD/xGG1VHy89N2C7M1Wh2YFUmjDxo1WuQFkn04xesxTBddFHtrR6IfvnOyo/qWB6XPj+a9/8mC9DbRgk+KC5UOCUbqYlHbB4N+lTj2PfpRf5C+LLj+oP/7ov0P3T3ZcX5vXv26YDzZsQEfSCnlhASnKVXGk5CEVYHb+scqLVLv+/uLk67azLlexELoCTbMIgIQ4fP+TpKTQhQkgljC//3a1Rm+ROfWLE+AOhNJnGuqo3aWGu9NLEf9+/XLM+DO/xXiLgVRXnjGlQKVNCQKxbjfJDCG08ma+LmnnEUOPTCXNFiwbRU0wVD4ZHxJI6VxyAhtjt73+0hnkR6N8tgvK58W/Lqr5VQIIJpKlfqrE9aK0ALo7/fSziIwvg5aQktmaZrDlEuzWU5uWhutn7I/4wtWbp6X4/zau5TT6UprvCvWBSpyJMF6F51Dh9rKAp/wT6Ph9bdVfqOlFbePdMJGJuYV7wXr+o003PqotETOYmqjjLGgkV++/ftqA8Nmqv1D9NOm4P9p8UVL2hpNCCYwRcDKCLJgCWm1UfrdbJDjNLbLp2vbknNmXObM2qxZbqtv1n/sHe4gSNCOG+cJUYJE1vDbsJ3yeb4Na4wta/ltHj8Eg0iG6aOAyb5HYphr+G34Tvk834Y3xpa3/Dbljq7N2l8lEENaVFERy7XklAVef557g9kL1fcw6D37mIDbJZzwA69YV5wLtq8B8zlLODiuqNfSiIL2TXE0/k9Wf0+ZyK9iWdAKZ4SjlhKMjFpOZf04qDd9Px59+36Ud7NMtkon/D6Z74JtwfmfKLQCahxH9FYhljRrOBr31uN/dinniQj6Np/rWr+NlDGKMm+TYjxoFmlxGzfjJfYSzxZEUdhYprizOtmqTAYRXNBQ2NgPd9stXaecoZmJfWEbnUuSUjPCAgTHY/QFH3SeJ/TZ6DOONwunPXi44lwxLmiW9dRHiyEn8+ISCwyeRUveQ0g274fRl/vGrZNOKD4rthXX" +
            "siC2tXqPH0Al09yKGoIKxCtPeCzF9+oWvgx770b94XQf6fR5ZjPzineB2eyY0CYmhZEjSF2SuXw3ie4+0jmz6daX6QYUoyFHw1nhtEZT1sqcg+aq8gJsFU84IS8YXw3qbK84XPPxz3XXBC0YDETwqFkoyHz5ZhbjIAufxd9T9pU5yzJxs6z0+GmUSAgk2BAlcYRwWrDv/c3s99/TkHs6hk/Y+09fJ3vk99FwCoN/88CdE/ba6jeqn/j1/hfKuu9+Fvv3kxzcuSyjtVFxxURM1m/BufSbKP2M42k2Wv7NQfp5sFvyLxBpjqDPSpsUIpCk39TX3N72p+NR7+loNMmHk9Cd8gmHYcW6MMPHos6jD0IVJaY5XyUN0QFXhjZFlO2UT40oa4DoV0jn4VUEyZAyISMXnEbaEFG+Uz41orwBol/jLPOkkwrI8SD5JC7pCxYA3uF432G7B+mnXQC4/5USwy21U3KCkhmOSXmrvwLwrp9+Lytoq4vTNWfJsmTZdLtqfQPdME0hcuMSCorSgsMe3vUn09HSs7dROCUWmW2hi49FR10QDCHaYHkoyEC/aMYqUm27fIbItflPFBxFkJMFokDCKBiqQ8G61dz6/gFublJTNgondTdUnOeMSxf916s+vqURA3qXzz5RCiUlihUge3OTo3PfDWCa85Nvl0/q66hYV5xpqbtjveqj45uTF4NOPZcGNFz5IBriy3bKZ8KXNcf3q5xmYC2xXlptKAeZhGBDfPlO+Uz48ub4fgXlyHgZFdMQDDBPHTf1A8HfYzL8f1vtAtwqnjCiv2LcYE/gRsUGkf3r1R97DwxKFUxkghmik95asOts4zuw7eJZPgtriitr91kePU5ABcjHoyZxbzGGmP7X7LPw7eJZPgtviitv91ka7IVZr/w1IgQUMq+1I1V4jo/goeDD3ozSfPIcp6MhpDffJZxWEa24r5gXK6Nb1R99wnHSeqIJkZ4K56jV9VX9K8wZEXs5I+jG9QkN" +
            "mIprZlrfdlESnU79R2irkSvC6q+TXL15dW+GbRTOYJMl/vUbJdIwMAw5EcIzE3nBhr+rYf82H/y2atdW+RxNq35ivl2qfkKEmNcnrQ1JjosYfUEixrxUn1gMelWy0O3iKQNOhv3rHNH7/TCmnyhyBCUZls094q1VGClyVtI8DEl+3eRsIYuohH20057pl0fd+6QEFwQMUe20S1NyIIoaLDk85up2NJ3mzrn4e1IRvWBaKpqX1R5/1R6QWyeSkslZ0BRJfX/Z1RQh3M3VmM3C6TrHMxhOMUwy14Lu7wFy4FXM7rJgo7AlbcJBZSXOd/Bvl09oN1asF5wL/R6bVR+9z0QGlOlIZZogJGKa1Bviy3bKZ8KXNcf3K/g9FAskUkO9wiTdHA28Ib58p3wmfHlzfL+G30MJkjN3a2I14ZoKXYTvOEP5ZHidj3WeDfNayX7qibHOP1DxL1jzhsCtMahyYkHrkYuChvb9p7ukYw+vcTzZLp50ynw3xvzMXOI/H49u62/5psJHJj0IKakRnseCLzmb3OKwWsZbfsUdyim/4Ir5r3PmBXn3jONAo9JMRmby7p7ajfwA1+l7Lf+c8HjtimGRmb+o8vgrwFLHQLw2RIJy1nlbiF7v294zmG4WTo3kt4lpgYGG2gvODA9GSxuphQZNGszcVunkjbqa9affZtaT0vwdmipvwEcnqeSeKCnKW/i8D8lgCbuE87Rzwb24qYxFlT5hta4rKHU8lDf1NcJ4ul08TzMr3sWNpMHlnDNEehGE5Kpgj9WqVZXk2C6ep5FzIVXYRiGJ1HkpBaMISavwvLyN72bj2wFuiJt70snbumJdsMk0mVOBCKHTpGQ0AUHLG/kebvuhZ+0eysmbWHG2tmSyTeNQ+7xDwJIISrAGDUyvsN5VF+XTN67iWyBVHQOiOReOa4kOYoMe+n7mXLp4Pkvq4AHqyduZ2RZ4hlAxZjRFYSAIlxT88lZeDWbT6SC94S7l9BJnwbngO3pv" +
            "lI/cSZGPzLZNVJqr2xyztlU8jzSteBdPGTIp80CCZWkUas2t8uWN/BkGmJNMrn/INdrJm3vPu347ee6h0nJmgTIbAqsfyr6+c+z8u8jqN4kEFpJdlpVU4OAMqb9SmhD8vX87hpveB3CDvIVzl3JS43PFvtRje1/x8eO6jAWjrZJMOYnCm/pz1N99eP6tntwvyGyXT7gWDbd5jXG1TlNfjwJqIgjwlDmQmu/rPX/99zmHy7/833/9zzOCf/1LhutvnsLgEwx7P44Gn2GzsDDCr3A6u71v1A51l/LrkxvXT838MM5T0NPRb0/Bf3o2G0+hv7Ec809Haj7Lg2haUuMVjB1c4x5XSNtu9U3vr/9VQi/1jJwYp3Y2nVWyrNoHK6mYN6VLLoCnDktCKPuO7+EzDDcLrb/jn6fVzq9fxfPRaPxiMt1dctpC+HGg8pKxYChNYAXwHn0hVFeilxo4G+RT/fbSWgP3Mwx/XbE7AlmNvEyPgqri3gdNBQXL0ViBsgzVn2H8++watosn64Qsd8LXkFrvklTJCHegKyb7NQhDFDOYVC7OQTcCLQ3YweCu93dXB+nNYaxYdBM9kJ4LH40IFLkTRKm66OHw0++9Nx9ng0HSUt/QXcJphvD4ZjQbY+gIXNZHtAY0B2E1YcKzunD1J+lFoXIcJK1lq9gcqmfj/k1/CIN3OI6jZK8cF3aPgpOQhnlqOdHRoyA8+po4ZXX1GnvP+hM/2iycTIq9H0GYTPfm6X10nFA7HZQMWhjtjADBynB60/80Hm0W2velZ6Ob22QydAGfSFmaFGXEZDRwD9a6Mnyu5tbtYKfcujdd/fnnX/P/OwASszKfpQ6KOYUaDa3biZ6PBtPRsPd0nEbEl7x8uEM42aD7AL/1OyGYLKGKcWYEk4Bas0KsXo5xMhxtlU6G0k+jL+/7oRuiSebtQTEgyhiCA2F8GVJv8i7/IW4XTzLw3vX9p9ltF1CimkbjiXMuCEjDkJOaKL0YfsZr" +
            "mKz+NsdlFXf5bACTSd+/mU384OEozHWLPDtb/mN60//jX/75Pv/sfounoVPoBDmrrdZAoweTdH0ZHRFQE+bXSZN/hoOc8xd73/Y+vH/xd3/3p7f3J589fPsc5vtxTbYr5ijlIhAZuHMSJecoZAnoo7svo0HcuD4tnHOrqgMyIMgYuRUGwZqoudyXEvwgTi8Gk6Rs9Z5/eLZdPK3Z/gzcuD8aYCfUOsockcxZnrqVIdxxW4DYzzha/T1tj7rC0A0zk9HUpwL6oKVRJjJbt0d9/6feq/Hoy+D+ojlCL34bTVezycOO4A84mS6orP6jndAHhbYuBulE0gZpcM7URPoNeP8xWUu9ZzDIQwt6lOkD1BOP5NHs9lI8moEaIzVlghsXrEVmG8P7bDTB4e/wwJ3TCoOVp64Tfidw6IiWNhl3RjPv6k7Fb0dJ567+aY5Orl4XhNWwokE7CjbZD1pJtHX1tbfZYZ8soN6PszH0t4sn+8JXt6PxtCPme7JCXVIbBFfWORK51KVYvUtaPuJ4l9BC+A/jaOwxqQ3j8d1u8O9XAYpwDFICjzpQSCrpvt3/e4F6l0ZxQuUZJnPdj7aLJ/FTXyXjNsC4K35qk9SqHDzFGIIAQYksg+pn+McZjkfbxRP0p+74Fi0nRlHJdLBAfYi1lax3ME2q9LT34VsmNwsndG78mAZd0tk74QkyREGUnEEk1AtvbSFQPzPS+wHHff9xtJfWvlvVX/7oimaENuqEZVAgDDUsal0KanYb9V4xsodysnly06V0GcgCUQQxWOqEASB7kxzVQ7YnfhMHqC0QrqIKH8KZXgjQaT4WXNBsoYZko8p90bl7gb7C/t2o9yJ7OvqjrdIJlq86pLJIYamxlDsX0gzjWKgbGnY1G14P7/BmNuy96Y/hGvdQTjbK16TnFQxGo274QJxwUSqN+cjzEERttXgdqFE/mw27lJNB9+I39N3BLFjubTK0jdYEAzG8rtm1HezS++O78Wg6mqYm" +
            "//HIzZNHxQySoPV3FxxHSCEQhiKZvjTn3I+Y7JT/IT31H9I7pxf9m6ep5/z+adzH6wTp8FOP7qG8wQCDOZbzy8WfXz/0b/CnJOimv/7YH6QyS5Tp4FQQ1W9r8QmFikZQTiGC1jpyrtnDqLA9lNqo8EtBRQA4bWxICiBFakLeN/gQKnwPpTYq4lJQCVYKZanQzhtFOM+BkA+hIvZQaqMiL6aveGmBxGQvCJYEjCGwhcpoNpze9V6nf3OI2UbpIBpX/ekM8jIxDCo8rqZjhE/5CscnBWaVioPJHDmslDSpKWm22mzEs9Ftb/7r65e1Xv/JeIyT6bkbQAQhkDP4YERJ1c5XeI43yayd/rveu9Gg77H3FHKenLulYD9y+2BD03T4cTQczcaLZmLITfyVHmriCae1clHvqLWSSoPGc5fkGi+BiBy9XwwS6SJKwjum0mBIlqqmTKHCApTYsdulGLEuQmS0J6kvARNGE5Ijtgog4sdul0LEuwgRV9agEE4qG4NxiosCiMSx26UQiW5CZHTg0UpprWJa5B0CtSGSx26XQiQ7KbEJEmKTCNIRVaDpqgAidex2KUSqixAxxnlAZXP+TJVzYLgCiPSx26UQ6U6KaxGjlAgUkpbnmJYlEJljt0shMl2EKE1lJBnAaS7TgmhMNnEBRPbY7VKIbBchsoJxcBmkANQI9PEARFcDxNu7nOAl7CfWgePlj13EwEnkDLiwKu9J1UqQQxjM+r4fcMe62KLXQOIKB7HqFKSTqiCmWUkYJS0xzNJIqK6FCDl8owQT2slZO3tIrKZBpL+CMR+xFib08I0STFgnrSqUHEMWIFKApEbLeiOHHb5RhEkn+4lxQTOMkhuhFdfuoMtis+n88I0STHgn+0nkOf+5lIYIRoxhItbBhB2kF0nYTlqS0WmW9wJHFbTlXFpZBxF+kF6ESCcNR0esTdaic5JJ76mSpg4i4iC9CJFOShLCiOXSGW8CR4GC2jqIyIP0IkQ6aRaS" +
            "qJiLioL2yikFvJZeog7SixDR3dRKDKOeWkItE4xKV0sr0QfpRYh00ujToLRAK3WMHjQBKeogYg7SixDppI3HASNL2nx0+cDLNAX7OojYg/QiXb6T+oiL2lOaM15Lb1ClKecAIh8QbhbLYusG3ya5Bh4vx30chsFdd5eRQkz6u/Y+b6+FaN1BR8BG28lBejEonewowbEYY1CMGioiMULVQIUdIpdi0knfgOM0GTfUUs6SnE0FVwMSfohcCgnv5iQcuNbcKGqsEtxJWQMScYhcCkk3l4FSv0gCRUjFY1LXIIgakMhD5FJIurnsE/PhgJoIa5IlTE2oM3DUIXIpJJ3U54PRnEGgQFFRQSQNNSDRh8ilkHRSoQ8ISoIhLAYiUbtQZ8Yxh8ilkHRSo3eBekK8kTZyHoQ/6FFbb7s9RC6FpJMqPRJPpEVDgeSu4sSDkFxNZ8PhHg32nl4ASq7UTRVWR0q8Dcpa54yNkcQ6oLCD9FJQuqmuMcUUQDSaUTDCPazBLhvPD9JLQemmwha0ESYnDheIJGd/qAOKOEgvBaWTKpsnBhwKzoVWLm830nVAkQfppaB0UmkD71RS7qMkaQQpZ/WuTBkNUntwvH55sOlP+9e/5NzQ80N28Rwhs0Iy57iMVGtLuPJ0e8CP+5/xW3d3f1Er3rd6evxkMulPptW8eIZXV55p7yk1IrKoFdVbGnI+B9TNrntX/ziDCucdQs3Q5clo+FAbakcpEUeCsZZ5zjil3m5B/bp//bH3vj/51PsFxmMYTvdQCmPF5xElbV88yKR5B+tsSC+uRbRb8u+HWej7fAj0MqRhh3Cshy/ek5IHVmk7t2lGiGSdOWmS3aqDhu2RswUC2yXUR4VfzKYZHcAaZZJ5ZoywEPjDfYXvEuqjIsmloILWkgDSpuFD0pRJt6Put0AQu4T6qOiLGUHEu9xbDEUHPMoQHh5BcpdQHxVKLqazEA1GawyMUKKs8n4rTCaL994fX9z0ngwGm4Va" +
            "s8PV7BbHp5jPpHKRYsheTIeOBhX2vOd8HlrOA3tIB9/5fhZ7YMH9sb5dGz3Fm8jRRx7T95QiiG2bagcUto9UBydKLhkndCjBepE1uqRvRH4MJ76PVAuni+5PTiINjutgBNAYdtSxHVDEPlIdnNhF9yepk+JKqYySe/TEWXIEJ7mPVAuni+5PSVmjnnlCjDfeI5P2CE5qH6kOTo8bbtgGk2CkNpQxwpjgMZ+fvonJu/4Q4fZ2gL2XML5JpuQOodZc/GqMQwh4itlYRW9FQM84186A3A6ufY/gP/ae4t1oGHrTj9h7NYbPeIhc6+3fjSbT5wjTj6d4/2xEoWEmiiTVLEildt4/6S1LrWGzdEwN/ACfcDSb/nrRwxS9ViF1RwrWSgdRxcMAsa1SXYD0Zct7lFYKT6IUioJX+jBAfKtUFyB70QAlSS9psrQkIGFWMnIYILFVqgsQpZeMEIBLIp9IQkJSrKTxD4wxuVWqjdBlKwvWW1ARmWKaM8nd1iC7GmD/+uO0N4q915CmlIWEPkA+htl7nPgZXk7KmGjzObpMIDWEcUW3F1r3wsAOkWui083Yaya8AqJiSFYvakZkDST4IXJNJOzFJNFxgpgo0xQVjMtRx6YGOuIQuSY6lF2y4OEkpAkLRMiHcbmcw7oGZPIQuS5k8lIMFlTUEua0lZEwD2Y7jv1qihDuKgw2ro+vPcbZ5Cwrj6nf8/TWhClNBaGabsWZfxjDcJJzgacp9moAd8mm2kOqZah8gMmnfLLwo8VTL6eDpEEQa6INRmH0gm8N819g3BsNe0+G0/63ye6KsT/t7yfWW6lMVZY1TmGSCcUcEuqoUFJp5UHtff3tNy976eXT/eH1Kd7ZaZZeFBxg1KAcycdZ/09VZ0w98//5l//tr3+pOKX++i//ez6LbnRb/f9d1ZvejwaLJIlr5fXrX/O/9NdUo8YR1PezwuaZ1Np55SMJJjBuhY754LwHXnEeKJDRmmxcl73yWs0Wr84w" +
            "Sd+cHpk7zoIjxDz46nP3Rj5F8/6q7LVX9drgTY2nhILiVnHKteQPv/RsOBmk3pjf+v6y8LVXFVu8NwqDMutOKimTOW1XePC930A+ewN7r6qImu1i2fu/Rvh815sfvj5JLO5aNENQao1GT0j0Pg1MgkeaMf40uYHh/UXZqy+rtenlCigETSimN3dOZE/LA2/8btQfTqsXXV0UvfGyWos3NpYrG6OzGBz3LtKHu/j7fhxgftHVRdkbL6u1GZTaG6qNIMlGkC7/efCNr4b9ZGov/5S97bxSm3dN1gsTwgekigFanay6/yW/6V//y7/+173/7y//XXrjNDP9x/TG/1f699//9S9/88SN4WaS9IUhblxnRzhO8ztUL35fXLv89RdICk4cj4bTedXlq2NYe55W/z1B3t1V41dHCW4cO5ia9l/Mn/3rf9ureP2H9O8/J9J/szoINh/WgMoCeAsYojkOz+0Ehr0/5HOCBtgLOOilYXuAWgjZr3/3a8WnYpJ4JBYdx48Rz61N01LwWjHteF388mnJ65elnSvX7Dg2VFIDhAmW44ksxazOHcHmabbw/tB7mlecvkCVbnWHUgupl/0hDH0fUo/KHO6rdxwz6T0LhnqM0aOOLGdnr4fZi9/8R0hay065CK/BArBl7a4PP2eUU3nuTHq5g+hUXbiu+oPP991rUWoE1bxux4FCluwqK6vVYkTLjKkH1LwxG9dlIOWa9bCpc/5G+/nO6qhsPvScmKBp5LQGDneV5Ejd5M+DJHV3CeWz3JJFVb/jXUdpJoknnCSLMZ/6Ek19yJ58xuEMd8qFgC2rd32+44KkoUW1C/kALKyhaj6tVvD/kHSl/nCzUC6Kcu1cteMoGRWNdEYEmZMxOGtjTZSWomi9UCiLctUOCaNkjPgAkeu83YRazPHWx6AYjUMleV6PRp+2SuVdpqqe63a8z4B1QqpIMI0p7hgoqA/Uu/HopgrU2UdqCNmKQcdxE4QFKawCZmnSLMGr" +
            "+rhdfezD8Lf+LqEhZovqXe9pzCkiCI+px0XhA+F1EVuKp41SoXyq6nZIQJGkLBrurOMU0twW0dRE45veOxgng+suT2c49ncH6U1H4JxNxaPzZnCUyALBHEFOJJoag3Blrq50gx1KOXArFhegJQSXIOPakugdqsAFloBWeVS2y4Vj8VI8BsxJFwMJThuVTGCgNTwG44RHHoTvBvA7bBdLcZpX7rzWmbqT44E555kh3BzXIJ7ltavZb2m8vcUvvdeQTJe9tHLrb8Elsag4dH1KdNHQZAIahdIJ5ygvgG5uIG+XG0N2CfYyj0EobVzwXiutJfjaeC20hq1iIVqL2h1SI5gQgjvnAiOBKLA11IjNZYRWiwrLxYSbzi8mcGpIsgmZ10QS56zxZThVqsF48vG7Q+Qm4261ElPxWCR16DCINlLrRaAECZCoo4k1QLzpD0cJrt4Aek8HaWKDvbTijpdZJPBgXr/zcp6n8WmEFtFLI6vDAesCtxymG8WmcHV/1Q8s0Ziw4i4SoJ5qXwjV+kjdT28yVO/xu5CxqplmzIHmOcgOuLR1xuoQBuvLWzuEYsOo4nAhC15CWORUO/QRtQw8ypqIrVSLtUIZUlXVDmkVSJUj3ieVQlLFSbKv60Hxzaqr5HXlyptw+Ea7zlTi0PlqXcpHgdYzHo0XKgjM+TuP4Yjjz99903v1BYbfJax+gGsY+I/9g/RyFBMjGE5xklklJoP+klfX42m8tFq5kBQPNMlsErEWmFVbE2LfD/1HHA330pqDuODQ9XVGtMxpTaNQDDESzYug+xkGmFu+n9gcvCWLrjvMhKCIXlvg2kbF7HE30LMko8Kg8iiuNLhdUgNFZMHk+SWocmnAam6oMMwx6ogJsQS3D4DXs11Cc8yq+l2fMBjVlgsF0XMJQgdfH7KlGrJVLjUVFtW7tFQijVFOB64CS6PPCVcHlPlumBUm68VySMbTTiHCg7CWpkEVidBMshqLj89Gg9Hwbl0ebRMa" +
            "jKyKxUXIIq09VRG0AabBU4tYH7FX46R4BtglNEVsUb/rSoMJThFLDApCiTY61oWsWhNavy4dcFXVrsMjozBWKoJMSS8j1NAKRjc3OM5a0Eow7VAKDcdV/Q5JJ0pssAJRAc+7izyzNZAZTqb96SxvxLrHZpdWis49hw7hk8SP4xgj8YIEx5JKeRyf8WgyWQGzXihEJFftEBQuBJ0UHhSWEA+M8uNrh88x94c/9K5GA0xvulMuF8oVh0X1rq9IK42aMBOYDBoMcFITrxzUsX5ZiFJVs+vx/SghkiiC1BQEdS4cxSarPu9gAL4/WlOE9lPL+1WquWBzESoSdYF7HYPyXKWpjUAsxO/nPixLD9xpg+PiT9eXMEQIgVNpIpNWR66Pe0+fj/yntb62VWwg0hKDi+h0+ZiJKJjQqecJb0z0dbG6uu172Cw0w6mq23GYiHFSSovJBKYmeFsjdrJCZqEkrF+XSv5UtUMKg2YgqUfgyknlHQRXA4jhEPBTlkMvR+PpbIj7SMVezCWPBYOu+zApMyQSm40VQpXhtAS3HAv6MefZ30drjNySQ9f1ighMBOadYaB0sod1fehW42+zXAbZsnanopeROUE4t5Rr5VgNE+YFTO6W7V+/LsMi1+wQDsYnZclwmxRyw2Vw/via8Yub2/4Yl6HGm6VCLKq6FxBx7K22QiLBoBgz1AZTF6Wno9kAP8M47BKaYNX1BRPuISSMtGXaEO4crYnTN4tdtuuxGofvFAvsOas5owsJ5jDKMkK8Aio5M+hDDQG1jFBYCqmtcmGHK8LpcYQVEGKMVjygJ9E5cdwv9xLGn7Ha1oXDaX8y2SWU69wVi2X9zoeNijS7GVDCBEmEQVcbsqU/arvcELDL8E9p7oJNqqbiacy5EAzWxKvKArN2WYhSVbPrvjuIjktgnEYuPXM14svmtgWk3nMfKbuP1qBPzbn8dBnxs8oktTtBJ1Bz45ivsU9+CVN14tpWqbRzzSt3fegJbwJh" +
            "lEmWUELD62KEf9PMBr4Mw1dTh1XkU4zMKc/E8Uw5y+Xdhsu8l7G6ayRF5WgEJ4Q2wSOpi0vORLUIEtlHKpdFCyZlkSdfz5PChPHWCZM0KBqk47oAuB9GkxxvuENoDNq8ftf7GghgBJk3LIlxoqItgOxdldpuu9wYsHfrSe+6uoCgFXgKwDwiZZTXcNbd4/NhDP7TpB9wL60xbisWXfeURyK1D5CEm0EtmK4j13AyzXE92bm0VSq2lefV67upvuLeeS4wgBQiaiuldqY+UEuFYYfQEK7LUCUs1UClpN5wi5SA8PURW3nLdykNMbsQ7zk3wUqfz/YkklEreAFofx72q8lyo9gQrqpy13cgoUhdi0gCxkXidMS6WFVRduvXZSjNa3bdCBSUB05YtDR4Yarz2I6hs9ziUuUhvP0H2EMp709LFlX97ps/NJk9mlilUJpYw/V+D9G8V20WCzvWsnLXRTtBcBmhaGNS7YEej315DdgfTrJ2Nc9GvEso17UWLC4ivbGJEYJErkhgitpIQgFkv+QVnK1iY7hybboPrX+qUZE1rdj1edcqbaK0lntDQlBa1/481TjfKBR+mkXdrhvyirE0xar0/8iUcZbVQGgwgHky7qXGu4dUPKMseVyIGqwNg4icewlUaM10CW4/zOa56veQGuO2YNB1/YUjUSpaCSCkSxbX8SXJnD9yufy4fl2GVP0slI+yDKmMpcL4wDwJMmCdzASLXbbZ+zNPTreHUtx7FiwW9btuGtColSXRJfMz2VKxRpzkEqL5msdmqQysy9jkHCzzHKShWopIGKsRp7Xc+b4cV9vlMph+gME11N5H/zhjDZKwDjyi9UEjDzUy9vwwmnz3zXyzbXbr33w3D0P+7vCNcsVt7rWuWF1ElDKnyJAnbSr1MEMNhVAHxrl8ygfv5K61VW4K2rx6550+QFXg1kWrg5BG2fp43fuq95Aad7UL8V4DF846xpN64Fjk0qq6wFV6+vp1IVQXsZDE" +
            "c+p3S6ygnIt88N7xWXCpXDZTMi9DsyQkSSdNKdGK6yTqKdSFJWfjyZnbd8rF2tSCQUEe+K+oiEMSUIpIFUWykrHGgR338FRxulvFpmBdQOiuQO4986BB0BxWIo8LpJ8g9IfXcyG0fl0okOZVux6xG11UzDueFU+uCDkeH/jTaPyPs/5wI35rH618qltwuZCYLgZWRIZC8jQKqUWva0M371rrhdK+Na/beUcLgLJRO2OiAGbJ8bGXJcrSeFm/LpNQ9eXS4+QTMNZZyon0gQUX0IQaOGQt+R6J9VJhXylRuB8njJujk965KKWmmkom6sBR5azs/X12tG+WyuG4hPSXkqOKUUupWDI/ElrHNcU3/kmyb6s02FUS8vE0jYcD1HLhnPiMpx9n82OpFmy6frBZjCRSpTiP3nKvraiDYdXKjZlsL7E5ghcyv2ESVISbCMmOY8LxGrst1oB60x8McNif3ewnNkdvziMz6Tp+Jp+7YKS0XDJjmZIl+F3BYDF6tyjNkZsz6LqFTAQ6ZBaRuRwBJwvG7Nw1vFUsnR4WtTsOk/MWnXYRovTea1fDYl7GW+WuNBtf56jdPaRiU3DJY8Gg60GDltKQz501TgSw3NgS3OYBXDuExphdQkyXIkACddoaZ6NSlMr6iC2OdNwuFyrzlxEnGI12KKM3jBkVhHSkFk6rbeQbhXKEurSpnCuiqSfGM2BJ+7I1TjlJs3rSUvOmyvQna5c5R/Qv4/DdA3cazIQr3WG5fXOhyF5APAyQpMcqIawDbyPaGmc5zaFbLngtk/Hsp7YB83LWwZB6HSgXQWkhtKaK1AFxrrPO9wjlRKp7aW0ALErQ+vXmTmGSOeAIs8lsB2GiKAJvnuJol9IGuEtIfaQZl5pY7hSgdJbXUdVWIN2ni9hHK9VtL8V0CkjApvHplZFGo6LH48jfTHuriKyl2rFLKow7qmp3/1QxJqlRSemIySjwkUZ1PBDwzf/7Pw/gGtaC/nYp5WotZA6X" +
            "EQToiTJcKiO8NUZ7qBEEeI/Qci12l9IQs8tYpkVtLbUhh05Kp5ERWxuzhWm+USr16eeqXZf1BiWNVrl8qrKNQR43lpIG2s8q6HwdaLNUKN+XlbuuRxjpheKeKyZSN7LO1gGpQuUPvSqR6065XIdYcLiIvLCKeJqTBjLvlOZWmQK8Frkf9lAaY3YZ6SQYFZxowIBOGxqpFjVQW5zbmvvVyH/aJTTBbH6Qa/00lF/Pp8i0E4HmzTBGOylqxFreA7SQXhvFYvF1EWfeYggkZ1VyMhnhRFJ7XJ9/m2DJh189hbvvNhaRDt5o3tESq+po6kvJjMNDtcNPRaGTqh9qJBX60yD0Xg5SUzZWlPZTy3FMfCo2l7POhELnE1QopeiMIzW2ZdxjVY3TrWIhZkvAut7RIBJOvAsmp981HI8HYSx3ZjTboXEZ+zKAoECahD54KYgkNfbXVhlIlp7qjUJhzylIZfI4gSmOMhmNJNRZrq3xx/3W79KbQ28tWfweSikqmcF9yviuSx8OiiEXShkGhNU5v/td0h/T1BTWvM97SOWSe8nkIjzRRBsljPFJ10IdQNQRR/cgrTrbLqk5bhdyOEES4TzpC/mYh6Tf++jqA/e5j1+2SqWDc1G587lxrHAUtUBgAfKxmcdBWqyI3W//36U06FsLHheRESAG56iPNKABbgkHXh+1uUtrq1jauS4jp2wkglkFyvscWseCxtowfbPMIrvMmXDwRvOutmB0AUu6SlBKnPSEEhKop7wOkKMbHCb1YO2qUC1d1uu8mS15DIEFRGKAgTT1wcnLsmtHpx2+UeyuX3EqP5rt6yU6oUi80lGHQAhoV2O/+jpgqzxfe4nNEbyUuJ7IHAjrg+IRjIQYitBbnTK9l9gcvUs5etobidznBV2BMgpWIOK+qVzV363C7A7eaI7iYq3yEuLwvLacI1NEaZ50lGSwH0VyHvCbZR6EPs5+20MonmXnLBb1u+7QxmSYopRKaWZ43qZVH7JV" +
            "7uQdQkPILiOrcqDSScejzeHFUTgg9SFbbErbQ2gI2WXscjOKeMOiT8YDdxF0DRG3QmiRC3ir2BCuS8gMTBQ4oQlGwgQBDzX2m67QucLP/cEA9hAaArao33XBLzzFoILlhtAQLZd1IVsLFNshlEF2EVtHdFJzrSaGe24Bogx1Z8hvlj1pcS7Md4fp7XrahRj4QhGwRBvBDICLqOtMAsMQR+MNB+4eUgP45kwuwqcLaQIwQSgmkXCDSVOrj9v70ZetQukIndftujVlnXXUEWkc+ihIjeWCZcu+WXaj7I+8ncDwoTstO1rFpeveIydDUF6CFCZY5WscqXrlP84GvyeUcka97VKpETWvXj8339cblohMBI/Gc8GZDTVOb1hAs1zW3CwVATWv26FFziClBSaDIgakTvpqDQ0Mc4zK1WiwFaNygFw+9uaz48JxeyGBKzT6ZFhaLbWKImjmRB0cF9rEyjLapTRF7zKMJUqCoTnLk0QRGFgfClBbC+vZR2uK3MVE+khpGE24eRK8sqqOS/weqFXmh11KU+AuIwuEcIxQS1REQlExZ1ht1Ja7RraKhZrZRViZILTxVDuFOirrWTi+SHD1sQ/D3/JBBPPzVfcQyqbKefWLOOlWe2tCZJZTBk4JAbI2XGtG+C6lCWCdX35yQJl2PhtFLg3A2lAl5WKpolbLbd89cKNYe51zmvO5oMU8bwF5si+t5oL6vDB1HM3lAcrPxqN84O1WsRi5qn5Vuev+f4IO0XJlMCojJYj6WC36xx5CM7wuY6zywIi0JFoCWvP8T13ElsbRZqlMnFV1O2UqCS6pMM5yH/OGJVoDjdt/gLWhtlEq7zmp+iUMtCi0czaf30qt5M7VmQ0raFa9Zr1Q2Glqn2H0SMntwPhgvQ7MRuEj1lgNypvY1zMJbJfL9fPM4TKSCgiRVE6K3gorHZMuqpp4LXvLRqFQM6+fPeBR+k7SusFpwpJtJ7VDoDXkzTzr0iIi5263XCxz5gwK" +
            "Usp8vbVqLjU6SyyhPBhikdeF64+TuYt9s1Qmd+Z1uy6ZLedgZSBcQERpvDkumZeZYeae9M1SuSiq6l+COz0SAI9aRSaUjJLVUBZXR0nAYICrRa791IbIVUzCJSx+BWGUcDYISanQ3pAC/EaD0fBuu9gUsap254/r45yCs85EEYJiBGqDtTh+Y6vYEKyLOIwjqBiBCkKTqpDUBGJ8TbAW/rqNQiFQVd3OH2SY7RTnAwgvnKCB1cPnm97a9qHFOe4HbzTsYEtGl3HMOxfUeulR+MARHBzXv+5Pdml8xsulHO2CIjqUTkkvIQSv9PFhuMw6vdpgvIdS3rEqHhey61hGRa3m6EEqpwigrAnaQlxtFAqhqup23fzjmPRSYNYxy0GRGlHNVbO+qfJxbKz/HaI37GCZz8WsDApBXNACqVLCR831cclVxbwvDeeNQpkhVBA7/zhOuwRECJCTsTLjYjDHHTDVXooqyejo5rvqXO3siDxELjapl1s1VrsOShydX3GfLQ+Ce0GUBhqJUKEejqmheQEQJnc75cbI5dpdD2x2kmtGqfNUpOEXHCuBa7Wdah+tMWwXssPKu2R3MyVJ5MnwtkSQUujudgmtQOt6Z3M8dTapI5PRW0EskyWILdOZ7CE1l20XkeyEB2Olt9RkOxKF1AUy7X6Rfg+pDLcL2bvnRaTSUVDGEKMBaP1x+U3vPhakOmHu4I1GEQ8XcO4c5phcBh5BhqT5p952HLzUpZ7BBBZb4WGXUKjKpvq5+iKususRNVEIICIYZ9EjGsfrAYbjz2mKw8lWqaxfrep1PamhQ5vTWAWbDHCwzMdaIC1zw6xfl+amuIjkMFYY4N5YJ4lFg1YeD/XOeSKWls/6dSE+9dNNPIoV5Ihw1BlFtTeGKsCkjv73ien/+te/5Gr/8n8eguOPi+ye2bHchz/mo4uHk9tE673E8fju6P0EwXTc99Ong2Q/TyroNklbxXXLu6Iwu4Sxa95BmcZdFBSi9owx" +
            "k105tSB94vrD62myrz+MvuB40vs2ialh4jjoPRvNxtO7rEDUeaYY2nevnkzuBrObX1c8FkwfRvgEXi+HnhiqiSUoQxqMujlUH+EWB73si36ZBNCgP+0n6V73uRaQVfzODRSn6B2nhnEukhYfs7xqCNTL0R2OD9KbA1HVPzcOxFPDiRQumTTcRW5IYxzeJln0Mfsbpr1f0r0aT5xgXFUs10H6p0NV8i++fXFuPKlWnlIM3gdQjOps6LTC8xc8huf9E83xrMD55dzgBC9poBY41WnkofTNwbkazY50tu0n2oFzdfae4w3TBr3KZz4aFYhqC85DPWf7iZbgnL3ngHXeSyJ40quIk1bxuuCMb0bju94vH2EcNwvt9SX5kNzZeVp1Tbv6z3o/we84bvjTy16rouYhJJMbqXQc0Tf4MKlDpmKCbzS8rsIvcXj0fvvPp8/WaU+CLItces4AkuGZdDke6xoST+FuAMPs7rm9TYMzgfcGhnCNN0kFrdS0J96PZsPppODJBvLh2TgB/us9w7OLCB+TbAiMOk4sjZY1x2s+rz6d9QchC8ejDzRGp+KzZHNugDAGY7m1SdkNPKm8lLcEqJpb/3YGYZwXS+o91RyqF9XfyRkH7csBfJm0G7QajdcctRL56GuvhGyJcTVFH8V486nmGP9yCRhj3hUivfaICpIVV9tk2UXv3ZO8jS3NK4OHbzZGtDL78ezGrMnHrEPSrQ1aG4TTjRGZK4YPiL6tBxojU/F5NNGnnaMhMKN4gif4vNehGUBrVsXhUbnvoeZA1RJ8X0N9PMFYDlFbDI4qpUiIyvKWH+aIuNz3UPMP88u/4g+TtE6uOYckZCNq9EzU/TAIPlma1cbe8cznjb1JalCScH85GI3Gxx9o8EHmPH/9kKTtx4rJuQWKFsBAcGEjSza74Iy0g4ceg4eeAJ4XA/z8aAipHBYtY6DCCNBeOdUOoTRkHwRodb85PvkMnp8SRGd3PnuGknHtg6ZAAAOV" +
            "rbBh2fX+ADb395tjc4Xp3/AoPSfvg7aR5qTFFpJ651grdPj4YXTu77cQPB/748cBx3DFfRSMWsYdIzwfFdcCHHFE7ogTiJ2X2Vf/OEJHGgIaCeWROItG83boyCPoyFOg04+PBE4IBoyJXMpAnSeK8VbgqCPgqBOAc9X/7ZHAsYSFaK2RQmXZrMC2AkcfAUefApxHnM2j8j7kQ+iV4zwI9NgKHnMEHnMKbad//fGR0HEqUh2U0FZH73Naolbo2CPo2BOg87b/WF2H+BjTTK6NFZIlndC1k8nbvtk6D7WA6TEdtMqHEJFqD9RbdEaeAqlqya/GEy0xqpicXUg7YpLuAwYU14pGrlsBdNWf4mrFIy9R1H6uOVjrrDPf8y+cSlTRREu5Myzq2M7UmDtQHupT60+0mNsyl0fpU5yIGDBGz6lPWqOS7Wa26p173w+nOJ5gRaz/YAv7IzNb53V2XZIYzYKVVIBMiqRx7dSlyiN3RKZvPtMcq8zn0fzOhHCXdKeYs18aGVhtJ8hoHFL3+HYThCwwHrpVDMr9hpKOxigs7ToRrFaCSC0cKqHqK1hLsL4f+o85Pc+LyRTWQdyit0ZQn98B4LlM0x/TRFtntY+lUPwA1zDwH/s7WGzfaA2GOTcYzHvOkxrAOKeILIFSCsaHj9h7N4DhNE3uQ5wevtEaDHJ2ryKgDiglJZh0bQTuy8B4nQymnN5zlFdDd0ltARCyo8IFMAYZNLM5W73B6mSceriNET59yWFFVUz+EPZQilG7GlWQPRkMzu8PUgKoBc+kZUBs7XiQZ/3pXe81DAZrV617R1c3H/CkHnLFFHJio2e6dkTHswHCOJ90vOwKO4TWIWykq0MKJQs5OENyQtLYsrFu13r+9kOSvc//1Hv7pw+9D++fvL366cmHFwfJxYOrf3M7wFcJrAzafK1njiR9KJbzcDW25wM09iIZHr0SyUSjhKbZXdTVqXOgQU5jk/cc4PgfYBjGo9Wi95G7rcct" +
            "O7tzzUvI4RvMsJxTz0hSDsurLzBMus1gpdo8dK/1TC/PDol0UvmcKNgbLnyMtBySH0af0iz1ajb8MhqnJh2+0xoOcf4FQxKZ0cJrgoQq7xvA8SPcwHQy631/k7fUTR661RoQfnafhkRDhKUeBfFCYAjlgLxN89Q8e/JeYmu50VlTUxKrSAjekajzbh5ejt0iF3eFVDLT8+Tx29H7rbsV66oywAh4wg21XEhFQ6zrYbvf8JoUzI1Ce82JdxQsEbnHqKPWIlm1lltRCNbP+ciTa9wpt4dMdBQywhWoiA6citLpBFozyCr5NpnAQXprCCnt6g7rNCijZiikAKKConVVz3y2clht0tmOt7yajsa579V7qnEg5h5n09HdWOb8m3+OphtYZQyIqd9yh1YpiEFa0gj8d8+v3u0jte61nHS012oXaPTRa2WpBEdFrA0cYuqAt/3p+mV7Cak6O7wdAeGDNSpq8NoUADWZ3uXtd0lDyZZjTmPyh+cH6W11GN7VOUbF6CVVYJzzLKbJxpYiuFT/9lBao9bVacWboFTkKGMEGYxGUYraMpFe75dsi+Y1rgdutcbxyPh9nGNMHEb0GiQPgUdFy8dqXuDc7GkrSmuEuqo2hxhpkIpDgi546lXdhaDX8BkGd2nOXGZ9+bb3ajQIaU6oDI0jt9viSc/uKpI+yCgiMqO84N7UdhXtafkbvBklST+okhYef6A1OOrsKyBGaQbJMKUxSSePom6k+Q8wvL6B3tU/zmCM1RkdMJ7myKDJQ7daA6K76jMx1BlOpYakkSGRtXNe/dSfTgfYS+1cv2yviJnOWvdEUg4glWGUectdMVB5HQT601FIfexd78kYh3Dkbns4bWdXbjGZTuAJBZb6HuWmCZzZqZmEWZLpa2P1+BPtvQFnjwiI3EQrLAUVCIsy0LqW5Uq3qgT5Zqm1DtHVRcsgrOfaR+KFDGi11U3QSt3lff8zjitX70+jmHrKsfutET170FHAYD1YY0Sg" +
            "kjCmaUNorj7mQwLeYOjDg/daQ9JVkUWEs1bl/AWRiehBYSMk1+TQwRutl2i66vehQJ0lLB+IIqiglPhSDJdO8R1C637XVc0jsuCSaGMiSIkWJK3d75bHeeRouN9hp9xeu+jqupXxDGgyKyOjwQeTdNyakL1FDAOcLIII90UzV9G6NR9rHulcS3k7wXC0XDvwFgQlCjitvcXgLU4/4rhKYZvM6jEMIamtb0bT0Xi1JlDjkfaJwLoq55AIokmUyWBQyCGa0ATYN3d+nNSM3muEz3e974dhltGAQc2n2qu55++Aef1PcA1ROa2C8qQJTtUgHEBII/L1aIqDI3fb42LOn6RCCeVpUIaEIFBJ3RSX9/h5P7E9Cl31aaAm1lJlg/HGKU5NXSVjvqlu6R3bLrZWysy/rjSSJ0lWw5DpfBSjc2gYIRFdo2+V16Znk95zvB1NH7rV2o9HOvsNjy5xrL5X3dVtqY1Gwp2J3mlIY4o0/TavR7e4ipZ6+G7rL0TPHrMo8oGqQLTjlFPpbGwKy1v8klP7Pvs4S7bMsdutgWGddQUqJh2Rgkbi87k50BTPKxhmU3qUkZscu91anHd16ZaiiyF6yAde5UDj2sHoO4DdGzcP3muLZGed1IxGIF4yB5JQ7qSt6zt7N8bhtD+Z3F+017ZESZAULUpw3dmuHBLwyXgSFpiyyZKqHQ29xD3HuUwHMFl3rj10r/1nOvumCqOp14pSJYLRkajavu61dj+F8fAj3ORT4weYDPEHbrVHpKuhVTxEaoCYSBVlXhjqy4F8jtnZs+2+PfpAe1B5B+JdhEaqObVgomSEJ4u1JoBpIg5xlI8AXF60j3QsE3hd9RsRqawzwpHILNqolCuE9D5I96fRdQKh7yeL3S//9sVv+U/Bk+0/Slc9BMpEh5FJ1D5N8YwbfgKYf4ExfhzNJljzqfbwnj3KhgbqlfPa8MARBAZZjtNK636HOSE35tPFH7zbHpezuy1tQsQYoGnuQFGt" +
            "PJfi8iPi7Vapfbu7uoKlMQkzD8qrZC1L43VdlWWekWjdk4ODQe/7ySCHylchDcefaG03n93ZK6PQOQsGV1q6fNIubwrPcxwn1WO5G/bI7dYLpmdXdfOCJ7IYledJ3U0qBmkKzJtRPgl2L7V1/+iq9YpeU06MzqctUMeVsU3Ru5pWsR1D+OPk4ZutfSpdDVImSjHGuCPCKEw2KYnNseynhh8copu3Ww/Rs8epCRdElIp6apEbZb1pBkw+/DW9wCFy6x22trPBHYJRLYRWkE9ItbXXP7L/7T4M4cl4OqmiuXH8wJ3WjrquKhjMWwMMFPoQhA8qkEYoLvyZe4mtRVtXbSFnAlohlZTM+uCja9YDn45HEL7A3SFy677X2dhTk4+SIFJwrjUBFkMj/J7BEAbVTp9D9NYIdnVyVYE7qjUHzRWHWP/k4y2kMP2d5j0szwYz9/DN1vNJVz3mkhsWrEjWFrcMrKq9B20Trhc3t/0xVgcJvoH+8Mjd1j1Td8GbiRgJpmnEKKUp+mgbIZc3G4wh2aDzGMsHb7Y2Pfj5j4KJmA8fJNEITrQOzSaHaoW/2nZ3iN66C53dGNWaxoBKC2aokCGpao2g+NMg9F78lkOXr/GhW60BOXvuJkZYtGiV9J4LqZE2U7qusD8Mo3E8RG4NRFdFtULHAigJgvCoifHQCL8P4/7tAHvvD5Fb49fV9bvgddL4pTVRgxZEmmYC++9H/TBahR89dK+1uO5qigSmGfVcS6tNRKDaqwIkf4HJR5ysX7YP6+4qUJYyDDFvVSfKUWVAFAD19zC+d2jsENqDRjub5AlIUkQdJSggGIqxIWh5HwH83u+9HGM+IObo/fYLKl21mCg3QIgwlDFkBpWsu2LwYTIbwk0/WZWT/nDU+7e99/0bB7PQez8a3Ry52367UFddICLZ8FFq65IFyrw3tm4kSLX3bDjDz7DYWrBDaA9aZ9UXJYOWQULgkkgdXV19uEpxtUin+GY0xLtkAeS0" +
            "pfcr48efaC8tz246CQGcCEAVtEvGU/09aOut/xl8lSdn2fDJkbvtRd7Zw6e908gdJ1FECkJSUld2bYj6q8HsZrKP1L5nsJJIIt7ZLZBcaEaUoB6TqUqhtna8gekHHN8kJXZwgNq+u3VWJQ6Ca064CUxJp7hKKvH/mJD65/yLqeI/JxgPACh7P8yG/dvqDIbBYLv408hD3iE6X1b4fjiZJhMB59gduHeIfm9f/OkWh7+MxoNwdQODAZe/5hqD/gRD12w2FqLkqJwMqWMqlZM91YT1iesPr/N+iOrEpMqn+xFu0xR78MYpoX4yuUviZc74GLonmDsAwLAkHsGp1PdisC1gepFzPKVGPHTr9FAtWZ8fLCMszxuZZY52MF4z0was33Ds09tWhsXR+6eHLbN9hP6VlBItMKQBmKCLLh8R3xiyVzjEMeR93dlM6D0Z3H6Euo+dHsDVz+RfqX7k/HASzTSPwglnLNDIrTwdnE9xCjWfOjOY+TfOj6UUXhnvkpIoQXjOOGuB5ffD2B8krlVKhnej/nBa76HTI7n+I9VvnB9JpYwiVHLgSELgOucPbIzkj/kdcPjAndNjtuB8fqSspkRyYYUhHjSzoc34/anvxjC+e+DO6ZFacH4EpDy3IVm2Bihh0RHeZq69+tK/uclpxN/lQ8qO3T89apntY3QuydB7KRgNFhz1beba7PKcv/w8juH4E2dQghPb88OGlGgnXbQUJHJPRZsx+Uu2XqtTxR++eXqwMvOK9/kRA0BvVQgGlCPMB8XaIvay/xkfvHcevDLr88PFBLHaglQiCXwmnA1t4brCz3tnyLWb5wGs4n1+xNIsidpZJzw6RYlStC1iHz6OER++eR7EKt7nR4wHF9ArarWHGKV1pjViX0YP3ToTWl9Gj2BERRM894zHZENZh0jqY+XTnDebjm5G00pibRbP63F7BmMuOutvoypNoHnxgXERHCU5fqsuqPfnQ7zs4yD0/nQ72U88L8AvhvE4" +
            "wKdY2qdWUZkzZ1gapS9xua2dpJE3ev+ht/BpP3DnLJilvnibfqbD/ZEZnkxSqSVSdIL4WOD/HV7j4I+TamRvFs4+wCnpLKAguaNGAFJNGQuCYG1AV5ke4OZ2NqkieaffHaCeEuL7NaDNZQuqOosyYpKfTkRiqWKAEGIJyqPh3byjrl+fvdOyDsPpUdqcGVNrFiJF5uvDOc+1+sT70Ww4nfT+FGPf4yHyeUH+CcbXSGxnYdaRBaZotghJAKJNfX19kS/zPfrRZxzf9f487E/3E88sGdLsT01nEVYSqOfGgXZBcS1FgfQdjUO1Jnz9sXflP2YP1x7SWTrwnLfo7iqxcGAD9USikCqAofVdZk/HCJ++5H7Ue5XmFEyq117aKYG9GmVU33/45emsPwjJNnsE3z5wYZ1UTliveERshNDiMPtdyunRmTM+PzBeG6GpN8Jo66iwgRcAM9+quNics1U8y0hc/kZ3BZwRUhiXNycj+khzbsaacD6DCdzAP4zGi8m4dzW7vR30EyyH75zHKrq6hS/DDs/TPhJESqgSnAVppKsfa7Q8wGt+ZtV28RzDuP8IjkZnKBrulNOp01FtAysDJG/aqAwXHFbRLXuJj6Eb6s72OeKtzkHkIkDwhDBf0Of607ve67xp7/7qPAM3sc/cRXeHLkEpvDQKpCHUWhT1FxHyMlrOVpRajZuF86jUC+75l7h6hBCjkHdk+SiE1sgoUaIMmVfQ/4f+cOP6jLMD5d0NmRRVeihLLbhgnQu6DMirmavOrBoNd8rn6WgLRLtrXnB0gEZRyqjzEDjWX5V5Nh5NJr1K7j0Dt8wqv596xu7KuuvhVVEHq4gmmLRFdCLUdzosjz98MxtM+7dV7rYdyjm7LGOdRdUQAtpwiyZGH6PBclTvD5XcOYPyPJiOhhETf1/DRXYClZFHpmMaz2loI0fNCwDqw82oSmVR5SFYK5xDfx48QshRYIF47oNjjCft2ar6VtuLZJFd3y3/nEWE" +
            "zXmTR1jTC4QIZhUqSRVKL3h9t/3Lp9//u97z/mDQH+K4t3TsHCKffQVU0M6KpmSk0fRf0FIEHhgpCL9/ORpPZ0OoBlvvBUymeyjnEU6Zf2b/GL1QUc4hiJwcDygTriCieQOOfBT8Hsr5AMrsCX8En11QDpNGFnSy9YXzEQsBwt6T2+nku2qNvRqle6ln1Md4dy3UfHBClOk/BCIzUqv6cZTrm+l7Vzj+3M+Q7KeeUy/j3TXOdFDW0qjQckKCjKr+Sub+IxH3U8+D7ou51tvd4AbmwBJLmLWCOiItoUXohl61Wfo+C/vVx/7tbQ4oX0f7+FOnRH/+G6/Go9kw/ISfH2UzYSBOEwAhrURjaUGg66sx4jAvgAxxWoUt9K5g8HmO3KE75w+363A0jiUYQKpkhnjvSAi+GdTPRvm0xjRQe6//9oE7Z4H61bvXf0sfQS1KBq1g0RMddYiGxYK18w1ErtJkn0frS/DfPXDnrBNUdyMUgmRGUEqjF4x5yQsWirPrHaeT3ocxZCNn4dXaT32EXe2suyBXqUupEySn748i6Pou2vsMiPdXZwEzs8/cSXedXMJKG2WMiNzaBCSrH6z8A+AfJ70/pzb1Xo1GYbJLeIwIxg4rqqAdSCmMcckQ9cIVhNz9AMPrG1isKfdewTjgcHKAep4ZqWJO9SN4EaOWnLFgbdI6fYysfvTID6n56X+V0ogLqbiPdk4rtLtOIg5W8KCilZQbTa0sADbnAa1yMM7ybL5TPufETro75wiChEVJHVMYuOUFDu8fRjmZ1jwzj5tlHPaRTu/8ftYf4s0jxIBxL6TRxKJXWjLlSP155MekON6Mxv171+4u5SwjePkzj7DRJYikEDJiUApO0YT6GuGPb9/O95ytXZ0HjbdvH2E7I5FUa8stpHHEGRRszP5xlt6592Y2yeeVbRTOAsec93FhdAoDNkQaHZWM8Ui99/U12Z/g02gKc1/ApiA5eOO8KtkzGIvuugqITpLbpzmR" +
            "UuII0Vh/VeAnTKbtoD+Ffo7x2yic3wyj3VUykAaSc2pHk0Q+Wqfrr0TlwMAqvR1Ok6DPGluFyUH6eaKBZ5MFf/EIQ90Q461TToAlTkZesOFxHsyddLDh53zQbT6jfn7A0MEbZ1AmVr8x/4nHyK9ArJKceJDGMutY/RH7pprbYTA/kXCzdJaulDnTR4jyo8TnJE2SaAVCcG95ASbT73rvktAejaskL/ODqqbj7x64cxasMvv/v7xva3Ijyc57pn8F/KK1I7yzeb/MG9gEydZ0N9qN5oyoF0ZeSZhooA2gOdMbepj1KkJ2SI4N2w+OsB2+vvhx5NVK1kq7/gvkP3JmFQr3SxZQhcGMgmxUZiIrkefLzJPn5OWcvA8dY4YlUgkeQAOIkoCZYOmr8ZfdXs/1uw93+ZWE6cbmpvQ6d40APIKkCmA0psatxEZ7YUUJfh7kjPyjHoGse5ydcQVdVJsR0Ihw6whKP8AyZzd5IXyEY+/oCCs1QBDGvbGYIBTta7ASs1eQ1wf9n4TJ3Azd140/aDwd9MYbUo+A1glba6WaUyuocoqhaGSzxKrNnCOSd27iQy/KBUH8fzCZZNDpjl1qtkp3YLP4UXdgIfEQBf5FjYI8/JO8BI7vh4MPqvFamXfj3KLXmqR6OH32A7H8YzB7IgxB1FNtHAAYakVKYDQaqUYn+qwffd548XgXRm+YpDam13rsHZ7wVqAC0AlCvSIUWeZZCYS/buSH3DvvA8HZSex1aUfQP8npmjVgwEGhqHRGCuQ4g+nHbq9VT5nuoGGDNq/6UYIbrE2rp+tOfqlzvftoRQXdUFOOBCJaIGUkpwaVQGn4PnoUHX3WaObTg3PD0abkY1halydssgRo7KxXmGppgpSRLjpeD5UbRw21H209DB+647ugHm1KrueMeH407XTHuoaQUmSIlUh4oAw3JeCN6xaBbz4dfBPV22wGX5tY02if/FT+S+B0JyxJhXceQA+MJ4DCEjsVN2FwPk6M" +
            "Oc+Ha+ys8HQPVmAAODIoMFsGqNKwhH3jG9e37ucfBg+j+WD1y3mtvr+KJ4rNUYzLYos50S6uwninHFLpM3VHxTWWYeP8LsqVjdY38bEh9Ri69ulqjxAL5rVQIvQ+ACUxuAzIgTW5Yb5p9FI99OLJ0vWp9e8iwSPcX5OMG2Qo4QhZqqEDpgRYuXDYmFp/mGxSbPyiTjMbp3szlYc5m0gtrYbKBXXT2vIQX8fRHbrfuyAHjR83ptd6Xv+Er6pLzzjQUAipJETc+zIIWz8Y2sYXzt0vxepE84SP7gIMkYLAMGY8kFaU0Nen+AXa3j/cr8TrN9oGjqBJYoSMg9RIBbwEEmpZBqCgygymVzyW4zUDlC/8nm7XMyjCyQ0MvNJT5mD6gmXht3tiNmspWo89u8lvHMEpAdHKEOoR1Y4yTEpYzel0ex/csDhL8OzsfE1Knar06WonCGHNPWEIKekg0yU8PQTShoHe7GjtqBvG7uO6pPq53QlL4YAoi6jyEAS1zwZ2WQLd6+tn2SXszN1oVG0e+nZDau034E/Y5IkOqiQTAnLFjQbAQFcO4tzLVm92mXZ9ap1rF/KEL4VIwDVmzBKhMQYlPEZmMGZHknITg1FGz2zWbvyiVknzhA0QSs8BVhpQarSJd8XLYXylhmYw7ppR41n3QzczLbUpvcZOjE94Z0hJJkD4z50SkimPSgDcCSqmeT+7a7eacgxp9YRZBIfEK6K8FQQGaDUtoQeMG5fOhn70k9FCuJ5TQ1npI3LCt8SEw0oKQJyA0aJ1CRdSxfmNd7mD9qVonYz1hG33maBIGe2NUVZxbK23pfEMPHMuWM+54+wLwk/YazQBHjqGBZIAKlTCnlXEbno+cilWk+WcrPz4A7uv2lbh5JM55YAGjunoL9W4UtDEm/Jj9TaImuOVeD0Hk2c/cMKGR6xWGMl4+lIxGMauLonqZKd80uPmojWKPydsbFijMKdYbr2MWihgtty0cv04VHdduxCup3Pm" +
            "he82XVrF9U2vYBi6AvEw4XJRwlJIhGG6rDa9lbg+tdb1tmMcCzSQIA81hBh5CzhUsBxOoe42OsdbxGkltR6cJj9TP0qeM2KdUkYDLTmmDJdC6dbduWzfaiFyDK0CnO7CmXeBEcgAqOaKBOEDyHKYDrv3Pde4cW/jIanVlFp6XF42YMe4RaykdIw4GiZKZDQtN0N+GYQk1X9wH9RytJ5el/+Ae/igajrvdMCegvJRxKCA2jBNagpLcLju+0G8sZCvEBZ37dan1m6W64SHsgjKAwlzrGRYMgYBSF9DvB0q8z5b6S5MHp73zWebko/BMtHpHtgDXlrCguAsqQKIOVFCqLlpXnXal422caofjUv1R9kRqk3p9Z/6OWF7Uxqi8A97Y7WXwBpVYmoautG9Go1mgRqu5g67d0c8zMcNNNpoKIUXCnHgaRk0vvlm0G9cZEP4+YPrjdamHcV41AnvwWjiMCZBV2GGmQBziXE9eugHnWr6rOnujRp1+wNwlHuHwARFhHHlqfaM4/QzyTMhJyog3jda8VRedEW0+ZtjdLxjqHHOWaY0jeYucFDlkE/nWJlv88khiUWDzpu/OcKZ0NOVdrih3pEgT3KCLbVBeUnH+npi1WcaqEVs/Oo6K/wY66NIYsedsEIDhY0xJfwjvx5El2FPHwJrcdG9y+AuqG/fbEquBajst47A1LwA2igMpNPSOQ3sk4//OQD066yP/lXsv78Nb38bYNnknPvubtD40vWzxZSFyMtXz3KjP2Z8qe4vwwB1wwyUdV+sTXzzx4O+exMLfXMR9dtNMPwiUPbbUK/vPv2bDSra8576epSQs1AbhJPWYRugMZAri0FZWJ65Ufdt9BTxRXcwer8crQCa86jbqezOW3bB5U3n8U4Pei0bTz6twlV0kASsLtTP3TAdK4S09lgExqOhxs7EQ1wlsRoO7qNDyFmgAnzCdDp6FwsM5V12R/EIwtZOtGWsTLtPwjaql9wI6mwYWApzLH1Z" +
            "MFp9d/c4+awAhuueegyPrLzt9O8zaU3dTQtBMcXeIw1IYLiyLNUvVDx8OxkdC5E6hkr+A8ccJAQJhqmMzrG0Q4Sp0v0io2V831OmQGY1pQ6s8l+5jr8yB9ifbGbXc9U6JsJUa4skUg5YxjWX8eBySYQHuhtXaZVVw1wGavyTbNz8021fVYB5XnpWeFZ23aNVAIYFphZ5QgRQjFWB1PNhN9S2twGs2bd14FUXUpIxqQm0gDvKgmwdDdXvhVS2TZsdNFzuUmu+qQyhrOyaOxNg1jjrKALYgyBCUlYBRCt9af2XFQN1kIhZ3HwUQc01QiFKtDXMKV0ajuhcrN9/nAWqILPb774NhL25fHj7Nrqpj6e4Q3r2A8fk0pIoCKmNCyjRq4tTcg98zt51zXvXnw/WiNHkJ3ZOfrve/xIdE2hoBWYSGcGhp97xaMCpJNBBzzWNzvjBdgeFxLGaVIvIEX8m/5VjQmYZi3YMCYuGxRSwWJWFrN13jcu4W9Hq+cVIlf0zlNeKBjBXsSnUlAP4OaHAREvtFiBEhbWelAXh2g1Hg76a9I/FWB29ZfILx+wpDACmmBdeOa+5sQyWBilTy4pHdXpetmC0sWOk0gcg9tp4bxRyzAKCwH70Nb50gfn13HK0MnonBR66OpTcU+YXaVP7TOnFJxXETaeU5Cj0MSo5LM26c9H7D9XdXTSZEMbKB7c2rYJ2yIrNSz3yGp30wsRrK1w4QGBQsEsvXd6ct28DFCZfzLVuNaFKtt15GH7ofgij8+ngTuc/En+jgsEqcu+ZVGgJkMBmLxyeuXhmZCFcG/WbZ66Es1meUOYMCMqYFERJsRe1rQ9hCnnIluAbt07dbUitBYGb7mD8peofZcIqPao0wUIF9s8gkR4J7Urjm+tqcSloPlgBkq2ey9jWm8ly7m6t7RBBCGPABUfcCqUtC/2s9LC6VaP3QUFx5v19ZoFqOV4BJLHIN7Mi91/gnu4fbcs06XTVrJRDSjnyYX7z" +
            "GEHLZXlpO8PzfOzu5kJVYRoL+yGhyYn2YbAiz7nyKgjvcC80b+Mxs/FCuCpE8+J+SJhiZIDVnDjHsBMQRT8d5TCdiKeNG3evusOcEa5Lq2qndFJ2XvRRl3WiwUmmGQs6IwXEM7EvVPmUcanMu+4cWIupFcO1YR6pDy0ODFBIKie1AcDi8hJbgUv0q+N6YU4crkuqlBmmqFonNoA9BkBxAKSQmFCwx/L9l+fX2V/FTDAU+b3jOLX3Y4xlVhGqiQXYk9JMLp7FGg50sQe5FK1jxaf4iWOOWaytBtCxMBdooAR3vjxOj5mQ1vhpI5qgv19NqACrosw3WYmnqWIIZoAg0eYPBg4TzMkBUF44ZeOptZWUKsHMizxNNJXSGGmIMHPEOkgoOgDNyVpqb21alYgWhR7OBuvAPuXydZhOMJYWCmM9liywg/+W4fqnUc/89Bfxtd8E1H+Rncb77uNff/zuydnL5k3z7LZ10zi/et5ejjavn74auWHG7bwyLoP27J2KrC8m+8FSLKIFKjx3GkL/Op6P/PSn8ycKVxY8D1GqtfXIOkItAYBjIiBIgO38qnPdOrudPhOAOu+P7p0ZTxN/iFhx66FmXAQB0TFmuErB6nYwVr0w9fZ6o8YfNJrDoRuNRxtSE3DMXszea/Zt8V5lWKYgmHzAChuJKKQKa8GgZISVQ2shXAqZ4+JxSI+yFjlHPCeYWM4o0jwZo2bukqfg6I3bbmDYW75KRTBu42QvnGSnQlxIh4SLjjoptJKQBMAuzp+3fnp7ftlqdG6bt52VeCo00WRzdZ1r8WB4STaWjJdV3CFunMCaAeijh7udeOU7eaPpMwGfIusKONuoKZYqoLFEA0FB3DMS0uuEOk5WnEeNr0JP/1mjOQ4a8f3Y2c1fpMzm2f2BkLk9nL0XCaq6vetiJ9wpjIUgxFMIhIrGD5NaO2cRs1Bii6/nE5V2YOCDgkekDNI0gAIzndKBn513bm/Oz24bnVanc96+mozz" +
            "DckJxBastOPyfY4NjOAYIzrIaJxqKuLpRyQhUKTUaIlDYjmaAMDkja9+1jzNeSFwECKNQCzoXFQIHN0N70Sl033bV+OHoYsO70JPXo4n4DJ9JX8j5xW1jG0DiCKcmyCwx3OMDKeICme9aBQ/P+pxo/rvP1+TksIXw0v5O/GVOqlEMDqiAtFBhbXGoKg776byonmVfyTSUicFhEMjIJdagaAuMAjC+PwPocK/DC//v6DwZ0Vl8b/59BeffvXkxU371XUnKAHPb85bV886qwlricpvdz+57Y57rrIpau2QTNbm97TVUXJ1hRMCAwtEQc/H3FBK5A58s4W8/HMbknmORJ6+jmMVdCwKN8oQgKV3jutQaY+12V7drHtmH9sqO+nEFdeVSeEp11p4K6nXmO+oa37uezR9bqtxkafySluuKAx/2CnALRVuR6U7Tg3Nu+KxrcqTLJXXWCCMoQfYY+UV8g6I7TXOzr1kH1tr27Wu+roCHscbj5asvAyzq3Tb65otG2YfW7tvwZEnq4xgkwBZLFJxSKBkQfBxxnnBFNpei+L27iywrTaFcJdYmSBbO8g1coJhQgSNzvy2VWYy2Walz4e3VSnPt75CFa6TFZOug8JjoWQYQYorhlJYarGqvxDZyWAn+bagXO86crKUTZVjRhjiNEPEUriDq1y6Ox313+K5E4gi4+7+xqg2IIj6DjBFqDLWp7ROVFEeRouRnZWa5FutU8Ip3P0asGSzOKkxohpToKEGEBKbIFzli/lzwZ04REGxPsmqAiHTh2kjQBFt8UKOrXQ7Ruz1g+51zWRTcyGylQtlGQvBaLlPLE4UWBkukJUoVM3jwK131Oh5t28brwcPw8ZUilhJ2SpPhNwx80yuWG6og3fsk7eerAZBF3eCMCmFYV7SJx//V7ap913A6O+mDRkm4b8LSb8LRfz90n2DtaTGOf9S9dVbl/t8zbNW3yWLdTigsCbASkGDBmaVTiEj1yG3aJJLRMScZ4Pe" +
            "YI34WuKs/5xXQ6cRpibKfwZClFDjdr/X7bvPp8+UWud5N9R7ScYqTQWJ93qoEEgJbzCCgCVQkS1If148UmjIsm4iocol7KkJAsaj0zTrLZcWU8ITyEqU3JZIK2y3JMym3muiBAFIE0Q4QTaly2Qs0NnpM6VORd7dVULeagylkN647NZESpUu1GjcKLrwQiQJsPBCnv9CadfbY8afrtdQG9QCq6VTjmoNSULdn3YHn+cfKXUNGQ+USAp7BIoqArgnMp6qEtanjLPJZHk1GAdoFyJJLDt7IeavhgRgQPQ+SAPbw9GzPfcpJAy7H9TYFTQsxJKIyN+ojgof1F4VVEqlBQSS4XiZbScVcX2vcdm8ar5oXbaublfiSSxwMXqiwp22xHDEKKWQcWnSWNSlG42iiZaBb4zfucYz9fj52rRkmPJ32/72nQsvHsAhsLaYhTkaa4CJYzaly2ar1BmHmIVSa74fvyiW6ywWXmAb2YQPHTQa706YtPxgeJfNQJ8vRlLrPDk9tGelcRS8KcMgaEVAW2NTBLfcONXn02dqVfP8+1eWWOjiwhfmHnBCuBXJwnK2bvL5YiRdcN6wvJO6waR5kO8xj3vVVmpPUnhWzp4ar9uvbhrZ/sRKQkr1syHQedDvNqydJB07PoAfKS+t50iGSccJRqBOGRPXF83XrZvG9U37+flFazmazoXiKsnc6Khik1yHwe0hDXpzNCbvFUqefVqXTydnA28um7fn7auN6antelcDgSwaI3baaOMx01Ebf/Lxv2SK95/Hg6dxF+3j70L4b2NnifT+5tO3T67c19m2YK87Gi9G1pKSGYSIWbQy0ZaeVw+9cfHKYSMNxx1AzC0XKMyCjoOU6j97GOYawDSQUO3McPj0hV0rHIBzoRCBxAUZ3QEftyZ31iu65ByOi0dCnSY561PyFfDCYUigghQhIlwCFRddPVTReevkmUBHkTVhcT8KgQ4Y6Xhc6lRxyt1Zo4RdnMX6TDdzdmpj" +
            "2DNtDGGGBkmAO5/SzEXPH82FEio1y5yguAKMvXMKMs28tc6TJJjG427/7WgWSIJqknd3pahCVnuMiHZWO0FBSm/KbdYUHWQxllC9LJbevRBTnELFGJROYgkcSGzP+GONKRarKYntGwMlEA1qEYJaCKOsl06j6IsoEdGJXPTy1bPVhMTKumHMvLuWkMejvdAIQERA1kdHxom8sPF80LNx52MpmswbixcSeieFAmnoMcRExv0tVmIozzbsZrESQ7rSvbv5dbZCKIumSCA3jDFiIJRxE7kurnmr3iag7bw0EEOqoUYAmyDnP/n4Pz/+PuT6dah7kKw+/WoCwK8zYmNaoGfXlvGc8con8dpj4i6t9Q46KSRBzgLNTXSjm1KbVtxMaG3cfZivTfMhO2cdD0HeuDvV7UcTywkj3EocpuCgQSgjmMqOMKfU7GX37bugCdtZILWG8YWYf3fdBMFOEE2pjpdgGYinVVLq9vThsXE9jBZKZqHU2oU38hcStt4VsZwgyS3ljktLE6vX7D/mfzur1H+c1OooxxynluGQgSZ0B6uVlDRTiZPI6kWP5L1exj7nwwlk5nlr2QnYSKdT3htMTRDzgjopA7NIo/OyefNF6zaokGethfBOOrM93MswMjvG9U92MzeImA5Yb4BGgaMrGY9fpMCSqvPMATKn7MD1ys4alUEJ6akF8YCVEcYyrROb7TFyqdH0ubu5lM62Iy4fs/wb67i5gwFhHSIIOYSxYEaj5JpOhv1oIVyixtN3DtnW3EiYjj4TguiKgnpksKEocTabUVKapC0E7aotCjzMW86hANCSuKucVttOq3lz9rJ47KzpJF+F6yYyutUxAhrjncaWP/n4n/KLuh+/C0XHM8iRiL+fLRI9uWi9aF09Kx5rqzx35/ZJfre2IkZUzbFyJJyE3pigblDDNdO7ib5uX7+6yNe55oI7ib8e3D/0VC4ynfDZGhrGl1RIMqc9cIpBuxuR6c2Sy1an03zR6qxJ" +
            "2YnPNJxvvYxOFSDsoBSYBb1aUSQsI6IEQNkBrMVYMjDVLpNCLDF2REAhoHPUx7WLfx80pr+MlW9ky8F/m18yeDJzOzS9VLk2bf31g+74MaNiYN7vc7auvN19xqnHhgMAMfc6W+LbQNjUuc2MhjVJW8ma5p9mPwKJRmrFQJhavASASCH0RhLP3g0GI5cfLJtWcW3i9tab5Kr5cnEd5k7/2ZpT3qUPKVGojZWUAO7ig8WTlxsQb9oP8eSOnQtsQ3aaq05gD3YAVoC967y8Fi6uqwctmhjPNMYbYeq0z86bF42CF67Ek7pjUOOcGU98Pc6NQFh6BJ5+FzTxLrMTTGKhIReAb8G2edW4bt60Z4EyaBbiCTyp2XcFDxaEVAeFEdGiPHA4mqPYhEfrohWm2xfNy1bciW20/ui6FW+XBSV6y1eleuCD3iTVVWU6q0prMY4F8V477yUCQCuiNvelr5q3rZvnN+2r2/lgGWxmosLmETqxAfRncaV2rQi17ZLsrgtHwHtoGdIQQAS1BmazQHB+1byKfGguVIbUddLA/pTWxrWrGYDCYQwQkjBgykx0F74R18n96cZMjFhN2T5LLtr0GFVuP6eWezf78P1Cy7CWBGShggYioqw0W0Q8NRjNC3cL0a2wLubduthRnuapCQMUFCbolVSOAQUB2kjJs8fomNc0Mm8Sc9XalL6VtsLOdc3kGc6QRUx4J4FXhOPN6sYfXapRTsNoIbyjiYah/nch914EVTPUeWhCF2QOHwQQoHHolhuJfKl6vcHXzvVz6lbiW4mdZS5HbK1jdyrbxnshIKjKQjEu3RZ29zzz133We9DzwR165DRfQi9d6oLAcEk9RZw4bgDbUrPbd66Ru3idD26t2Vy+ownWewvJkFlEZdDWKNDSGEzVViiao8few918cPsslOc5Of3iAMC8ZBoqFiTBoFxQQSHdCNhT9ZgdxXzXvb+Pe73L8a3QLWc+SAI8MQyJCoIlDTM2plxzgpjc" +
            "iOGNexv3nyaPrYjlec4GocetOZ235kyE1N4CaLGB2kIKiNu8RnEdm+B6Z6PFHGUqgAznAPkgahuLAiLZBud3oQJh1gmYfRcr8ZuPf/Ppl/F8Rqaf/Ku4+7HB3deX19nf+muQZjB0eqCGNsuzaqlz8WrW7k1or6lXQDOCIWWCa+wPqXu5S+8zWhaOapd1WHPENbXS4iwIop9EyFMqQjfllNFD4M0Qm3zugjTPtYrm7i5BuAt9OXBGBa3C3JqDunNumnGLOce5Os/MOJatMxRh/tdEc+wpMdJGp7P717kZdLTsLGfx3FHvIt+O4ZhmRndJ2VSSwCDlUAA5CAyXyUMIe+bU+N2oeOwia5KtBqoCOQgaojFHnHGtiD6EqtyY+2j63EVXka8GwoDWyhACINBKYwnRQex0aiB2m6HY+X44Zxi2YsIk5RJDgbBViGrooy+0A+Y4Z1VvVDx2znR5tjqay0lCOKA4qDbahaY7iD2fqdG7/GMXRVmmarwk1WZxUMVjvmEqyExF63hL/SDJYOjuukGHKJ4pCBV5q2z48s5IJSVShIkQMygJ9hgcNIOPVd9G+XMa2DmPFxlXp8Wkdi+OEiGPHRIUEU0d85bIY7ZmQUStLXqQg3FhrYh2VeLtIwyMQYfA83rw0FBD1+gPxg3zEJhyf9x7bAz6DdW4y9d/U7LsnMbixsubq8G43Z+sKh9PeD5oLXj3Pg2FUlKPAA/KOeEqc357wGwzWXPvjuag7vYb98PB2zBhjnZnSGuKSTHn/evivR9LewjsPRPIS0Y9wQBgXUV7tD8E/fCn8ThGtNq8KbkU9vHdr7r9Ui4s9toMOdZ2eKHfeEZdtMpnsbNQIWMrboCLwWi8Mb10E4S33Gm2wR6GR701Tssw/SOhBAOgYuRvuzPz5SvppZEPb/3oOr920b4zRk4orSyDQh0kgmVb1s5O7sn9ZNR45saq2xtt+SZt/arIvWtV7nufA0pwfsOVsZQzhjzH1ttoW75K" +
            "7Ce63cYv0pDfpCFWfwTRBS6gJWRIGGGYYNwctHKxw8brnARd2HmFTzbeggCMKIeNBJprSAU7qGaZX5Fuwtrt1BvAxpohBmj0+ge555JQZMPk9V/DWPjdx983Pv3bOCiyTvft9EbA+dWXravb9s3rudD648Luvjd4jGYVzvtxl3UwfFyXFu8C7XNMqYpT00FmgkTqoFZwTAWVaBftt63L/OMQiuOVyaBsfei6r7cRfxIHywkj0XGXUQQHzctDgHdAdNl+dv78/Cy/f7AQqQiyr5y6H/Sf9y8H9uTRo8gBopDW0boZRV7p7xu9qZnnHwaA0SAREKHfeaMNwE677xvAiYfXHwZ8BFgTPXJGEQ1BCg3ZAd+rTvPpRat4VATZlnOo39sdK82kEYp7SzFxinjKdiAz80MYetVSrJaxeYqoRVd7MAj7kkpqLOJW7UDt+ub8snnzuvFVq3kdr6YtRiudEUBdgKWbfOOQQY+YQsY5I8AuXtVpnbWvns3hsZJQKUDw+wYIEUMoNUo56XmYGeORsK0AvbhpXTWftTqzQKWA4FMcYgQ7i7TkRtmgJWBE5Q6Q8q6S8aG5YPXC1knyIwOD7mIBxfHmoCWK7gCr9c9fnV9ntklnoYqgav3Lh+59/PIkpztBgjqstRAeM4DlTkGg/er2+flt8agIovbD2HdPEh/hqXdKBK5EiJEOKLGLd7++fNq+KB5VCUqZHc9TxEcqa6XhAghisYCc71IDb1+2LluTz4rQydy5nSI4hglIjNGEa4S5pWgXy/6y9fL8LMjXxbNa1eQUIcIy2sPlBlMpNUFop+A4gSaby+bDNWhxJykFCISE1UIrAMJoQ26XLHk97N6p4WMjn7CXo8moTd6bvJbmRrSODYlifqdMEQcN00FoDPKQ2Dmy8nadPpMJL16oyIHo+kt/xElmnNHSWiIwdRbs4qKZB8stni/XkVK4vfz+XCJPPeJAKJGLR9M8Fg7unDReDJUPAkJ3FkgmevrG" +
            "D8oVNKHcGEOdl14SwBBGZVYhOo2fNfKVms7mL5IRnK4+vLp/O1TWjarwqlK3s3biueKaGO0hJ9LAnVPv/JJgZym2H5fcAlclPa/K/iYYYcZ6qJFC1PAQq1NfmmpE3yc0B/UuCLkDXhtqReDdXNrjreisvPmDs3Eys9HtKAKOcmINIRCo+lZ9Jm8c1x/2QT1MGxR6GVIcSkuhUrumyI4zg76dE+1WEtJ7WPHmgrR3jC6hkI/etaCBHikKCKU7BQPXz3jsNFBCMJi8sUTekqiiqHUWQ4y8gwzx6BHlf0ejvaHt/yxynScX7bMvwk9MHuv33cMPqrduDuGlhJPfL0KccwCBoAZRzJ2KNg0XYejctm+aL1rT535A7GmZpIoVw3gn3jsWrSE6TYPevkxh3omcnQXSaJxmr81PgBfWBBkHBFE6jCBA9Urdi5M6s0Bi+xTZa6t70Hg8BcgaHfoX8JmH3sW6B/mz/9ZlXpG6QVFv2Ame8azv+F131Bj1BuPEXGVabK4vVuVEcA39LBCuDWFc+iCtIo8Co//v4d2/CvD+Np71+fRt7O6/+fRt9jsB7Y9//fG7J63XYfrLPtbfiS1k9rOH0Xhw1x1lphw7Zuhcf/Sk9ehG2936VsEykCKYBM1FShkl8ChSJhDWOWvedCafe5DWMWpYP22BoDA7oyC8SI4RdEalNdqj08PB143o2HG4FNuvGWMBb/IC6qbZEa8kZ8J5R2gUSXgSzU/bz17nH3tQ+HRgH2snjFrCEaea+bgGE8QPndZR33f7+cc+3fR9t18fT1XeBnk6NBg23IS5LDoVSqDoebTT/Xyjse7tFGXv1d1UUGjqOVJBOMYAOyBMEmEvm+c3+ccehL1U3foHF7IMK4OQ89Roh7RLG1yXzS9ajVfX0+ce5F2q9+7Vfe0EAiiBjlbJg6gClAfxSn0CgbfN29t2uzN97kHgrRqPB4P65wSogyBDMfDGAiEJFjaJwoncktdyKbYHtbmx1LgO" +
            "1R13P1SlT0x9AgihCLCUQ8Ys8ziNxJyayTy3ENmDwHH2/qYpL/nk+EF9GVPFkRYEBVUh+icWaVwoMJIJ3XPBPTnSkSZ9qZQGQSbVmiBIEMCqTIu375Xpjh+Xo3sP4qKA3c5HsDAwiJ8SSBb9SRnn04SVIG80roMyPp4P7im45C8neD4Kuo82Jno4ZNQJaV3ypNY4a1+0b+aD+8zcKtqAjJ3qOH2KSw5EYB4OQoYtoS5R3vri/Kpx275qzYX2lLxuB333xqj7+icF4ThWEgNFuVJYK++SheZG52XzujUf3LMfBtLuj0SuhZx6pbkXHkjqlEnjjNl60Yu9CGy+PRJpQACBdGhHYDhnnjiWKlOfNy9+lrViJoGuJOw9YmPbZlPBUegPIxUKqgin1hrqpExr2un241xoL7Fm8m39dPIwZSCgNZfAWoq1TdYGJzP6XHBP/jTPh6vQ3BFQWluLhMHScy3TmFD79mXrptG+zvdAF2N7ENYev3PD9n3hp6Yi2ghlzGCs4lGQwHmISFOczofd0aSN5oJ7UBXfrri5fLSMF1in9ogaYbVMU3LPXnVu25fnfzzxdbwQ22fE5Yk/d8tDr4pzccQGPYkgxzCgBgCZJlXGtb1ijM2Cey4SVtxoSiArCEVGxEtdlMbT2QkkXd+0/7B1FtsoHs9orcT3IO56OPgXLjNAfTmwrjoKg9TmrbKQeYc5t06ANApbN532VXP63IciNxwN+qrCxoIWKs0AQIab8CHTFiOi26hQ2cljD0JeuL6tchzpwB4opIH78WjALPOZ+h+jp65Q8V+Ggn8bilx7T/hioDLrRMVzLS2TL/PKT/0cFa8cel2+IAEbr5BQmAQFUxAZtz+SSGjFuoaKzGyHr6aUIKt4JysEHmQMppbL/wVcOloUofHQieI63mQ/CbjCFHh333Njd2JwSRXtgFMmIDCUaRctxSXBdTbo9yMTDfCMB1OEGh03/OCGn3322e4MJcCclTVz0BCLOTEw" +
            "nbEaqzBUIdBCax1tqiWBuYROY0Jv3Enf+M0efTEvY1bEaaGHJGYGascEYkDnlve/95GLTpbRAa0UYYooLiUTSsOSU9sMm5WE/cE6WTbnKQ9ydJBAvROak3iSLq1vfdPNWNjEftpcF9v0xT7ghbJOtp8haGWYGLBkjFikFFTJ/ezt24jQ4GH8WeO659TINb5W3XHk/du+KyVqvQ0lbINuz3so9cEZJBKIEdNWCaOICZLKk4//Lrz6m4//59Ofx1diOb//+JdFKZ9+tYnpubvHRm4ZN7DypejLV8/CSNRq6n0zA3EldTXlTWYB502e+CYvLyv7zUW379CRjLsmHWXblme3HagVq/+ac8Q980pSF+YeF8/D798w0eT3tFkmkYoaJZb2D6NJQBChPAU4SKUAekXiOs/+TdIZPwTBxy7FKmqUSXH/MNqFKk2NQloYqTSz1tP92iX25EZuZH4hXPVAyYv98XMwHGaVIAoyhpAJg0XB/ZolGm67U2PXuHEj8xDGyEpCRQ2UF1eUvql99jw9etS2mK61R99NziCBiKLERpctB7XAhK384zUp1TKuH1EjxKUyDSEmWEuGNYwmwf9HbhcwvtoIKMfsvwgk/N8Naxsvm+1Ovrw8F3z5YF8MBw/3nXHAaYL2QtJS9E3mjS8uMb956ZR1w9tQv+rYT9L9mgRAlx0ieG259RpSawTjCJdG79nrq+bl+VmjFU0cLsVKYzj1G/dDw9Ex6D0L4r3XJp7hoKgsjpfN27OX51cvok40Hy6PoQpUXar3QX96M9OV6gZzf+gyo6wmMFHHmdLaW1gWuqv2beOm1Xz2ei5UGrYsHO3Q3wSgHufg+pOljJ1Bb7AuX619tCp+uoS9otprxcPU5T0VBEfnuuWwjxtz551O3FSdC5ZGf2r8vxZAjzJVlfc8J5wRUhgoOXNBlrDRtF459PO+flCPT+ruP4a+DiCXglkkkYWKYx5PfZRD+6vm+e2EK88F98T9K5WtKB5t" +
            "ktvjlmolvf4f/X+keZKvUIgGAA==";
        using (var stream = new MemoryStream(Convert.FromBase64String(packed)))
        using (var gzip = new GZipStream(stream, CompressionMode.Decompress))
        using (var reader = new StreamReader(gzip, Encoding.UTF8))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.Length == 0) continue;
                string[] p = line.Split('\t');
                if (p.Length != 11) throw new IOException("Каталог локализации повреждён.");
                rows.Add(new VisualStyleItem { Id = p[0], Group = p[1], Title = p[2], Example = p[3], FileName = p[4], Section = p[5], Keys = p[6].Split('|'), Text = p[7] == "1", Color = p[8] == "1", PreviewOnly = p[9] == "1", AuthorHint = p[10] });
            }
        }
        return rows;
    }

    static readonly List<VisualStyleItem> ExtendedVisualRows = LoadExtendedVisualRows();
    static readonly Dictionary<string, string> OriginalAuthorHints = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "menu.ArmasStore", "AltShadow: иконки, цвет, шрифт; Writch: цвет" },
        { "menu.Lobby", "AltShadow: замена или дополнение текста, иконки, шрифт; Writch: замена или дополнение текста, иконки, цвет; Flaws: сокращение текста" },
        { "menu.Options", "AltShadow: иконки, шрифт; Writch: иконки, цвет" },
        { "menu.MusicPlayback", "AltShadow: иконки, шрифт; Writch: иконки, цвет" },
        { "menu.Social", "AltShadow: иконки, шрифт; Writch: иконки, цвет; Flaws: сокращение текста" },
        { "menu.DistrictMap", "AltShadow: замена или дополнение текста, иконки, шрифт; Writch: замена или дополнение текста, иконки, цвет" },
        { "menu.CityMap", "AltShadow: замена или дополнение текста, иконки, шрифт; Writch: замена или дополнение текста, иконки, цвет" },
        { "menu.ProvingGroundsChallengesUI", "AltShadow: иконки, сокращение текста, шрифт; Writch: иконки, сокращение текста, цвет" },
        { "menu.Scoreboard", "AltShadow: иконки, шрифт; Writch: замена или дополнение текста, иконки" },
        { "menu.Leaderboard", "AltShadow: иконки, шрифт; Writch: замена или дополнение текста, иконки, цвет" },
        { "menu.UnPledge", "AltShadow: иконки, цвет, шрифт; Writch: иконки, цвет" },
        { "menu.EnableLFG", "AltShadow: замена или дополнение текста, иконки, шрифт; Writch: иконки, сокращение текста" },
        { "menu.Disable_LFG", "AltShadow: замена или дополнение текста, иконки, цвет, шрифт; Writch: замена или дополнение текста, иконки" },
        { "menu.Deployment", "AltShadow: иконки, сокращение текста, шрифт; Writch: замена или дополнение текста, иконки, цвет" },
        { "menu.Inventory", "AltShadow: замена или дополнение текста, иконки, шрифт; Writch: замена или дополнение текста, иконки, цвет" },
        { "menu.CharacterInfo", "AltShadow: замена или дополнение текста, иконки, шрифт; Writch: замена или дополнение текста, иконки, цвет" },
        { "menu.TeamManagement", "AltShadow: иконки, шрифт; Writch: иконки, цвет" },
        { "menu.FullChat", "AltShadow: иконки, шрифт; Writch: иконки, цвет" },
        { "menu.ChatChannelCommands", "AltShadow: иконки, шрифт; Writch: иконки, цвет" },
        { "menu.ConsoleCommands", "AltShadow: иконки, шрифт; Writch: иконки, цвет" },
        { "menu.EmoteCommands", "AltShadow: иконки, шрифт; Writch: иконки, цвет" },
        { "menu.ReportPlayer", "AltShadow: иконки, цвет, шрифт; Writch: иконки, цвет" },
        { "menu.BugReport", "AltShadow: иконки, шрифт; Writch: иконки, цвет" },
        { "menu.AccountManagement", "AltShadow: замена или дополнение текста, иконки, шрифт; Writch: замена или дополнение текста, иконки, цвет" },
        { "menu.Help", "AltShadow: иконки, шрифт; Writch: иконки, цвет" },
        { "menu.KnowledgeBase", "AltShadow: иконки, шрифт; Writch: иконки, цвет" },
        { "menu.Support", "AltShadow: иконки, шрифт; Writch: иконки, цвет" },
        { "market.time", "AltShadow: замена или дополнение текста, иконки, сокращение текста, цвет, шрифт" },
        { "weapon.AssaultRifle", "AltShadow: иконки, цвет; Writch: иконки, сокращение текста, цвет; Lazer: иконки, сокращение текста, цвет; Flaws: сокращение текста, цвет" },
        { "weapon.SubMachineGun", "AltShadow: замена или дополнение текста, иконки, цвет; Writch: иконки, сокращение текста, цвет; Lazer: иконки, сокращение текста, цвет; Flaws: сокращение текста, цвет" },
        { "weapon.SemiAutoRifle", "AltShadow: замена или дополнение текста, иконки, цвет; Writch: замена или дополнение текста, иконки, цвет; Lazer: замена или дополнение текста, иконки, цвет; Flaws: замена или дополнение текста, цвет" },
        { "weapon.SniperRifle", "AltShadow: замена или дополнение текста, иконки, цвет; Writch: иконки, сокращение текста, цвет; Lazer: иконки, сокращение текста, цвет; Flaws: сокращение текста, цвет" },
        { "weapon.Shotgun", "AltShadow: иконки, цвет; Writch: иконки, сокращение текста, цвет; Lazer: иконки, сокращение текста, цвет; Flaws: цвет" },
        { "weapon.HeavyMachineGun", "AltShadow: иконки, цвет; Writch: иконки, сокращение текста, цвет; Lazer: иконки, сокращение текста, цвет; Flaws: сокращение текста, цвет" },
        { "weapon.Explosives", "AltShadow: замена или дополнение текста, иконки, цвет; Writch: иконки, сокращение текста, цвет; Lazer: иконки, сокращение текста, цвет; Flaws: сокращение текста, цвет" },
        { "weapon.CrowdControl", "AltShadow: замена или дополнение текста, иконки, цвет; Writch: иконки, сокращение текста, цвет; Lazer: иконки, сокращение текста, цвет; Flaws: сокращение текста, цвет" },
        { "weapon.Christmas", "AltShadow: иконки, сокращение текста, цвет; Writch: иконки, сокращение текста, цвет; Lazer: иконки, сокращение текста, цвет; Flaws: цвет" },
        { "inventory.Capacity", "AltShadow: шрифт" },
        { "inventory.Character", "AltShadow: шрифт" },
        { "inventory.Clothing", "AltShadow: шрифт; Writch: цвет" },
        { "inventory.Equipment", "AltShadow: шрифт; Writch: цвет" },
        { "inventory.FnMod", "AltShadow: шрифт; Writch: цвет" },
        { "inventory.Instrument", "AltShadow: шрифт" },
        { "inventory.Outfit", "AltShadow: шрифт" },
        { "inventory.RewardPackage", "AltShadow: шрифт" },
        { "inventory.Song", "AltShadow: замена или дополнение текста, шрифт; Writch: цвет" },
        { "inventory.Symbol", "AltShadow: шрифт; Writch: цвет" },
        { "inventory.Theme", "AltShadow: замена или дополнение текста, шрифт; Writch: цвет" },
        { "inventory.Unlock", "AltShadow: шрифт" },
        { "inventory.UsableToken", "AltShadow: шрифт" },
        { "inventory.Vehicle", "AltShadow: шрифт; Writch: цвет" },
        { "inventory.Weapon", "AltShadow: шрифт; Writch: цвет" },
        { "item.LabelDescription", "AltShadow: замена или дополнение текста, цвет, шрифт; Writch: цвет, шрифт" },
        { "item.LabelFiringType", "AltShadow: иконки, сокращение текста, шрифт; Writch: цвет, шрифт" },
        { "item.LabelHealthDamage", "AltShadow: иконки, сокращение текста, цвет, шрифт; Writch: цвет, шрифт" },
        { "item.LabelStaminaDamage", "AltShadow: иконки, сокращение текста, цвет, шрифт; Writch: цвет, шрифт" },
        { "item.LabelHardDamage", "AltShadow: иконки, сокращение текста, цвет, шрифт; Writch: цвет, шрифт" },
        { "item.LabelFirearmRange", "AltShadow: иконки, сокращение текста, шрифт; Writch: цвет, шрифт" },
        { "item.LabelFirearmRateOfFire", "AltShadow: иконки, сокращение текста, шрифт; Writch: цвет, шрифт" },
        { "item.LabelReloadSpeed", "AltShadow: иконки, сокращение текста, шрифт; Writch: цвет, шрифт" },
        { "item.LabelMobility", "AltShadow: иконки, сокращение текста, шрифт; Writch: цвет, шрифт" },
        { "item.LabelClipsize", "AltShadow: замена или дополнение текста, иконки, шрифт; Writch: цвет, шрифт" },
        { "item.LabelAmmoCapacity", "AltShadow: иконки, сокращение текста, шрифт; Writch: цвет, шрифт" },
        { "item.LabelAmmoType", "AltShadow: иконки, сокращение текста, шрифт; Writch: цвет, шрифт" },
        { "item.LabelCustomisation", "AltShadow: иконки, сокращение текста, шрифт; Writch: цвет, шрифт" },
        { "item.LabelEffect", "AltShadow: замена или дополнение текста, цвет, шрифт; Writch: цвет, шрифт" },
        { "item.LabelDuration", "AltShadow: иконки, сокращение текста, шрифт; Writch: цвет, шрифт" },
        { "item.LabelDriveType", "AltShadow: иконки, сокращение текста, шрифт; Writch: цвет, шрифт" },
        { "item.LabelAcceleration", "AltShadow: иконки, сокращение текста, шрифт; Writch: цвет, шрифт" },
        { "item.LabelTopSpeed", "AltShadow: замена или дополнение текста, иконки, шрифт; Writch: цвет, шрифт" },
        { "chat.Clan", "AltShadow: сокращение текста" },
        { "chat.District", "AltShadow: сокращение текста" },
        { "chat.Group", "AltShadow: сокращение текста" },
        { "chat.Officer", "В проверенных пакетах эта строка не изменена." },
        { "chat.Say", "Flaws: замена или дополнение текста" },
        { "chat.Team", "AltShadow: сокращение текста" },
        { "chat.Vehicle", "AltShadow: замена или дополнение текста" },
        { "chat.Whisper", "AltShadow: сокращение текста; Flaws: замена или дополнение текста" },
        { "chat.Yell", "AltShadow: сокращение текста; Flaws: замена или дополнение текста" },
        { "chat.Trade", "В проверенных пакетах эта строка не изменена." },
        { "screen.login", "Writch: сокращение текста; Lazer: сокращение текста; Flaws: замена или дополнение текста" },
        { "screen.tutorial", "AltShadow: замена или дополнение текста, цвет, шрифт; Writch: замена или дополнение текста, цвет; Lazer: замена или дополнение текста, цвет, шрифт; Flaws: замена или дополнение текста, цвет, шрифт" },
        { "hud.reload", "AltShadow: иконки, пустая подпись; Writch: замена или дополнение текста, цвет, шрифт; Lazer: цвет; Flaws: цвет" },
        { "hud.reload2", "В проверенных пакетах эта строка не изменена." },
    };
    static readonly Dictionary<string, string> VisualGroupAssets = new Dictionary<string, string>
    {
        { "Названия оружия", "itemweapon" },
        { "Названия модификаций", "itemmod" },
        { "Названия транспорта", "itemvehicle" },
        { "Медали", "medals" },
        { "Роли персонажа", "roles" },
        { "Улицы — просмотр", "map" },
        { "Кварталы — просмотр", "map" },
        { "Ориентиры — просмотр", "map" },
        { "Легенда карты — просмотр", "map" },
        { "Профиль персонажа", "profile" },
        { "Группы и друзья", "social" },
        { "Управление кланом", "clan" },
        { "Музыкальный плеер", "music" },
        { "Торговля: заголовки", "market" },
        { "Карта: оформление", "map" },
        { "Выбор района", "district" },
        { "Таблица результатов — просмотр", "scoreboard" },
        { "Окно экипировки", "itemweapon" },
        { "Шкафчик", "locker" },
        { "Редактор персонажа", "profile" },
        { "Загрузка — просмотр", "loading" },
        { "Боевые сообщения — просмотр", "reload" },
        { "Статус миссии — просмотр", "mission" },
    };
    static readonly Dictionary<string, string> VisualGroupHints = new Dictionary<string, string>
    {
        { "Названия оружия", "Можно дать предмету понятное личное имя или цвет. Числовые характеристики и механика оружия не меняются; не выдавайте собственные оценки за проверенные параметры." },
        { "Названия модификаций", "Меняется отображаемое название. Его назначение и параметры не меняются." },
        { "Названия транспорта", "Меняется отображаемое название. Его назначение и параметры не меняются." },
        { "Медали", "Название медали в профиле. Условия получения и прогресс не меняются." },
        { "Роли персонажа", "Видимое название роли. Условия продвижения и ранги не меняются." },
        { "Улицы — просмотр", "Название улицы; пока только пример. Координаты и навигация не изменяются." },
        { "Кварталы — просмотр", "Название квартала; пока только пример, не применение." },
        { "Ориентиры — просмотр", "Название точки на карте; пока только пример, не применение." },
        { "Легенда карты — просмотр", "Активные маркеры и предупреждения защищены, пока доступен только предпросмотр подписи." },
        { "Профиль персонажа", "Меняется видимая подпись, а не работа кнопки или числовое значение." },
        { "Группы и друзья", "Меняется видимая подпись, а не работа кнопки или числовое значение." },
        { "Управление кланом", "Меняется видимая подпись, а не работа кнопки или числовое значение." },
        { "Музыкальный плеер", "Меняется видимая подпись, а не работа кнопки или числовое значение." },
        { "Торговля: заголовки", "Только видимые заголовки и фильтры. Цена, ставка, срок и подтверждение покупки не изменяются." },
        { "Карта: оформление", "Заголовки панелей карты. Маркеры целей и сведения об игроках не изменяются." },
        { "Выбор района", "Меняется видимая подпись, а не работа кнопки или числовое значение." },
        { "Таблица результатов — просмотр", "Таблица Tab; только предпросмотр. Состав команд, очки и исход миссии не изменяются." },
        { "Окно экипировки", "Меняется видимая подпись, а не работа кнопки или числовое значение." },
        { "Шкафчик", "Меняется видимая подпись, а не работа кнопки или числовое значение." },
        { "Редактор персонажа", "Меняется видимая подпись, а не работа кнопки или числовое значение." },
        { "Загрузка — просмотр", "Сообщения загрузки и подключения. Только предпросмотр; предупреждения и фактический статус подключения сохраняются." },
        { "Боевые сообщения — просмотр", "Только моделирование текста и цвета; в игру не записывается." },
        { "Статус миссии — просмотр", "Статус готовности и миссии; только предпросмотр." },
    };
    static string VisualAuthorHint(VisualStyleItem row)
    {
        string hint, advice;
        if (!string.IsNullOrEmpty(row.AuthorHint)) hint = row.AuthorHint;
        else if (!OriginalAuthorHints.TryGetValue(row.Id, out hint)) hint = "Нет подтверждённых изменений в проверенных пакетах.";
        if (!VisualGroupHints.TryGetValue(row.Group, out advice))
        {
            if (row.Id == "market.time") advice = "Можно изменить цвет таймера, но не реальное оставшееся время.";
            else if (row.Id.StartsWith("item.")) advice = "Это название поля, а не его числовое значение. В описаниях предметов встречаются уточнения текста; не добавляйте неподтверждённые характеристики.";
            else if (row.Id.StartsWith("weapon.")) advice = "Можно использовать короткую подпись, понятный перевод или цвет категории. Не меняет параметры игрового оружия.";
            else if (row.Id.StartsWith("chat.")) advice = "Это видимая метка канала. Команды и доставка сообщений не меняются.";
            else if (row.PreviewOnly) advice = "Только предпросмотр: исходное боевое сообщение защищено.";
            else advice = "Можно оформить подпись своим текстом, цветом или доступной иконкой; действие исходного элемента остаётся прежним.";
        }
        return "Что встречается в проверенных пакетах:\r\n" + hint + "\r\n\r\nЧто можно сделать здесь:\r\n" + advice +
            "\r\n\r\nОтличия от оригинала могут быть связаны и с версией клиента. Иконки и шрифты авторов не копируются автоматически.";
    }

    static VisualReference ReferenceForVisualRow(VisualStyleItem row)
    {
        VisualReference found;
        if (row == null) return null;
        if (VisualReferences.TryGetValue(row.Id, out found)) return found;
        string asset;
        if (VisualGroupAssets.TryGetValue(row.Group, out asset))
            return new VisualReference { Asset = asset, Example = row.Example, Caption = "Контекст: " + row.Group + ". Точная строка не выделена.", Mark = Rectangle.Empty };
        return null;
    }

    static int ExtendedVisualSelfTest()
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int checkedRows = 0;
        foreach (var row in ExtendedVisualRows)
        {
            if (!ids.Add(row.Id) || !VisualGroupAssets.ContainsKey(row.Group) || !VisualReferenceImages.ContainsKey(VisualGroupAssets[row.Group]))
                throw new IOException("Проверка каталога локализации не пройдена.");
            foreach (string key in row.Keys)
                if (!keys.Add(row.FileName + "|" + row.Section + "|" + key)) throw new IOException("Повторяющийся ключ каталога.");
            if (row.PreviewOnly && IsVisualLocalizationKey(row.FileName, VisualTargetKey(row.Section, row.Keys[0])))
                throw new IOException("Элемент предпросмотра ошибочно разрешён для установки.");
            checkedRows++;
        }
        if (checkedRows != 1532) throw new IOException("Неполный каталог локализации.");
        return 3;
    }

    static bool VisualTargetFile(string fileName, bool includeReview)
    {
        foreach (var item in VisualStyleItems())
            if ((includeReview || !item.PreviewOnly) && string.Equals(item.FileName, fileName, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    internal static bool VisualReferenceFileAllowed(string name)
    {
        return Path.GetFileName(name) == name && name.EndsWith(".INT", StringComparison.OrdinalIgnoreCase) &&
            (name == "HUDPopUpMenuItems.INT" || name == "MarketplaceTimeLeft.INT" ||
             VisualTargetFile(Path.GetFileNameWithoutExtension(name) + ".GER", true));
    }

    internal static bool ProtectedLocalizationFile(string name)
    {
        foreach (string item in new[] { "APBSupportPages.GER", "COC.GER", "EULA.GER", "Privacy.GER",
            "SecurityViolations.GER", "TOS.GER", "PatchNotes.GER", "WarningPromptGroups.GER" })
            if (String.Equals(name, item, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    internal static bool VisualInstallFileAllowed(string name)
    {
        return !String.IsNullOrEmpty(name) && Path.GetFileName(name) == name &&
            name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && name.IndexOf('/') < 0 && name.IndexOf('\\') < 0 &&
            name.EndsWith(".GER", StringComparison.OrdinalIgnoreCase) && !ProtectedLocalizationFile(name) &&
            (String.Equals(name, "HUDPopUpMenuItems.GER", StringComparison.OrdinalIgnoreCase) ||
             String.Equals(name, "MarketplaceTimeLeft.GER", StringComparison.OrdinalIgnoreCase) || VisualTargetFile(name, false));
    }

    static string VisualTargetKey(string section, string key) { return section + "|" + key; }

    static List<VisualLocItem> AllVisualLocItems()
    {
        var items = VisualLocItems();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items) ids.Add(item.Id);
        foreach (var row in VisualStyleItems())
        {
            if (ids.Contains(row.Id)) continue;
            string hint = row.AuthorHint;
            if (string.IsNullOrEmpty(hint)) OriginalAuthorHints.TryGetValue(row.Id, out hint);
            if (string.IsNullOrEmpty(hint) || hint.IndexOf("иконки", StringComparison.OrdinalIgnoreCase) < 0) continue;
            items.Add(new VisualLocItem { Id = row.Id, Title = row.Title, Glyph = "◇", FileName = row.FileName, Section = row.Section,
                Keys = row.Keys, ExactOnly = true, PreviewOnly = row.PreviewOnly });
            ids.Add(row.Id);
        }
        return items;
    }

    static bool VisualIconMatchesItem(VisualLocItem item, VisualLocIcon icon)
    {
        if (item.ExactOnly) return icon.ItemId == item.Id && icon.Keys != null && icon.Keys.Length > 0;
        return icon.ItemId == null && icon.Market == item.Market;
    }

    static string VisualIconResource(VisualLocIcon icon)
    {
        int start = icon.Tag.IndexOf(':') + 1;
        int end = icon.Tag.IndexOf(';', start);
        if (end < 0) end = icon.Tag.LastIndexOf('>');
        return end > start ? icon.Tag.Substring(start, end - start) : icon.Caption;
    }

    static string VisualIconResourceLabel(VisualLocIcon icon)
    {
        string name = VisualIconResource(icon);
        int dot = name.LastIndexOf('.');
        if (dot >= 0) name = name.Substring(dot + 1);
        return name.Replace('_', ' ');
    }

    static string VisualIconKind(VisualLocIcon icon)
    {
        string n = VisualIconResource(icon).ToLowerInvariant();
        if (n.Contains("killIcon".ToLowerInvariant()) || n.Contains("weapons.") || n.Contains("assaultrifle") || n.Contains("sniperrifle") || n.Contains("shotgun") || n.Contains("pistol") || n.Contains("smg")) return "weapon";
        if (n.Contains("clock") || n.Contains("time")) return "clock";
        if (n.Contains("map") || n.Contains("worldselect") || n.Contains("district_select")) return "map";
        if (n.Contains("chat") || n.Contains("whisper")) return "chat";
        if (n.Contains("music") || n.Contains("audio")) return "music";
        if (n.Contains("social") || n.Contains("group") || n.Contains("clan") || n.Contains("teaminvite")) return "group";
        if (n.Contains("medal") || n.Contains("achievement")) return "medal";
        if (n.Contains("options") || n.Contains("settings") || n.Contains("advanced")) return "gear";
        if (n.Contains("vehicle") || n.Contains("car")) return "vehicle";
        if (n.Contains("inventory") || n.Contains("storage") || n.Contains("locker") || n.Contains("marketplace")) return "box";
        return "unknown";
    }

    static string VisualIconFriendlyName(VisualLocIcon icon)
    {
        string n = VisualIconResource(icon).ToLowerInvariant();
        string kind = VisualIconKind(icon);
        if (kind == "weapon")
        {
            string model = n.Contains("ntec") ? "N-TEC" : n.Contains("joker") ? "Joker" :
                n.Contains("assaultrifle") ? "Винтовка" : n.Contains("sniperrifle") ? "Снайперская" :
                n.Contains("shotgun") ? "Дробовик" : n.Contains("pistol") ? "Пистолет" :
                n.Contains("smg") || n.Contains("submachine") ? "ПП" : "Оружие";
            return model + (n.Contains("killicon") ? " — длинный силуэт" : " — компактный значок");
        }
        if (kind == "clock") return "Часы / таймер";
        if (kind == "map") return "Карта / район";
        if (kind == "chat") return "Чат / сообщение";
        if (kind == "music") return "Музыка";
        if (kind == "group") return "Группа / клан";
        if (kind == "medal") return "Медаль / достижение";
        if (kind == "gear") return "Настройки";
        if (kind == "vehicle") return "Транспорт";
        if (kind == "box") return "Инвентарь / магазин";
        return VisualIconResourceLabel(icon);
    }

    // User-supplied crops are local references only, never game assets or preset contents.
    static string VisualIconPreviewPath(VisualLocIcon icon)
    {
        string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VibeConfig", "IconPreviews");
        using (var sha = SHA256.Create())
        {
            string key = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(VisualIconResource(icon).ToLowerInvariant()))).Replace("-", "");
            return Path.Combine(directory, key + ".png");
        }
    }

    static Bitmap DrawVisualIconCard(VisualLocIcon icon, Color ink, out bool userImage)
    {
        userImage = false;
        var bitmap = new Bitmap(100, 46);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            try
            {
                string path = VisualIconPreviewPath(icon);
                if (File.Exists(path) && new FileInfo(path).Length <= 1024 * 1024)
                    using (var stream = new MemoryStream(File.ReadAllBytes(path)))
                    using (var original = Image.FromStream(stream))
                    {
                        float scale = Math.Min(96f / original.Width, 44f / original.Height);
                        int w = Math.Max(1, (int)Math.Round(original.Width * scale)), h = Math.Max(1, (int)Math.Round(original.Height * scale));
                        g.DrawImage(original, (100 - w) / 2, (46 - h) / 2, w, h);
                        userImage = true;
                        return bitmap;
                    }
            }
            catch { }
            // Deliberately generic pictograms, not replicas of APB textures.
            string kind = VisualIconKind(icon);
            using (var pen = new Pen(ink, 2.5f))
            using (var brush = new SolidBrush(ink))
            {
                if (kind == "weapon")
                {
                    bool longIcon = VisualIconResource(icon).IndexOf("KillIcon", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!longIcon)
                    {
                        g.DrawRectangle(pen, 28, 2, 44, 42);
                        g.TranslateTransform(28, 12);
                        g.ScaleTransform(0.45f, 0.62f);
                    }
                    else g.TranslateTransform(3, 10);
                    // Symbolic game pictogram, distinct from any actual model or texture.
                    g.FillPolygon(brush, new[] { new Point(2, 19), new Point(2, 9), new Point(19, 9), new Point(25, 5), new Point(65, 5),
                        new Point(65, 9), new Point(93, 9), new Point(93, 13), new Point(65, 13), new Point(65, 17), new Point(44, 17),
                        new Point(47, 28), new Point(37, 28), new Point(33, 17), new Point(22, 17), new Point(18, 22) });
                    g.ResetTransform();
                }
                else if (kind == "clock") { g.DrawEllipse(pen, 32, 4, 36, 36); g.DrawLine(pen, 50, 22, 50, 10); g.DrawLine(pen, 50, 22, 60, 27); }
                else if (kind == "map")
                {
                    g.DrawPolygon(pen, new[] { new Point(29, 10), new Point(43, 5), new Point(57, 10), new Point(71, 5), new Point(71, 36), new Point(57, 41), new Point(43, 36), new Point(29, 41) });
                    g.DrawLine(pen, 43, 5, 43, 36); g.DrawLine(pen, 57, 10, 57, 41);
                }
                else if (kind == "chat")
                {
                    g.DrawPolygon(pen, new[] { new Point(28, 6), new Point(72, 6), new Point(72, 32), new Point(51, 32), new Point(40, 42), new Point(40, 32), new Point(28, 32) });
                    for (int i = 0; i < 3; i++) g.FillEllipse(brush, 38 + i * 10, 17, 4, 4);
                }
                else if (kind == "group")
                {
                    g.FillEllipse(brush, 45, 5, 10, 10); g.FillEllipse(brush, 27, 11, 9, 9); g.FillEllipse(brush, 64, 11, 9, 9);
                    g.FillEllipse(brush, 38, 17, 24, 22); g.FillEllipse(brush, 22, 22, 18, 15); g.FillEllipse(brush, 60, 22, 18, 15);
                }
                else if (kind == "medal")
                {
                    g.DrawLine(pen, 40, 3, 50, 18); g.DrawLine(pen, 60, 3, 50, 18); g.FillEllipse(brush, 39, 19, 22, 22);
                }
                else if (kind == "box")
                {
                    g.DrawRectangle(pen, 30, 8, 40, 31); g.DrawLine(pen, 30, 18, 70, 18); g.DrawLine(pen, 45, 18, 55, 18);
                }
                else if (kind == "vehicle")
                {
                    g.DrawPolygon(pen, new[] { new Point(27, 32), new Point(27, 19), new Point(36, 9), new Point(64, 9), new Point(73, 19), new Point(73, 32) });
                    g.FillEllipse(brush, 32, 29, 10, 10); g.FillEllipse(brush, 58, 29, 10, 10);
                }
                else
                {
                    string glyph = kind == "music" ? "♪" : kind == "gear" ? "⚙" : "?";
                    using (var font = new Font("Segoe UI Symbol", 25, FontStyle.Regular))
                    using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString(glyph, font, brush, new RectangleF(0, 0, 100, 46), format);
                }
            }
        }
        return bitmap;
    }

    static bool ImportVisualIconPreview(Form owner, VisualLocIcon icon)
    {
        using (var picker = new OpenFileDialog { Title = "Выбери обрезанный снимок именно этой иконки", Filter = "Изображения (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg", CheckFileExists = true })
        {
            if (picker.ShowDialog(owner) != DialogResult.OK) return false;
            try
            {
                if (new FileInfo(picker.FileName).Length > 8 * 1024 * 1024) throw new IOException("Снимок слишком большой.");
                using (var source = Image.FromFile(picker.FileName))
                {
                    if (source.Width > 2048 || source.Height > 2048) throw new IOException("Обрежь снимок до области иконки.");
                    string path = VisualIconPreviewPath(icon);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    float scale = Math.Min(1f, Math.Min(192f / source.Width, 192f / source.Height));
                    using (var small = new Bitmap(Math.Max(1, (int)(source.Width * scale)), Math.Max(1, (int)(source.Height * scale))))
                    using (var g = Graphics.FromImage(small))
                    using (var output = new MemoryStream())
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(source, 0, 0, small.Width, small.Height);
                        small.Save(output, System.Drawing.Imaging.ImageFormat.Png);
                        File.WriteAllBytes(path, output.ToArray());
                    }
                }
                return true;
            }
            catch (Exception ex) { MessageBox.Show(owner, "Снимок не сохранён.\r\n" + ex.Message, "Снимок иконки", MessageBoxButtons.OK, MessageBoxIcon.Warning); return false; }
        }
    }

    static int ExactVisualIconsSelfTest()
    {
        var rows = AllVisualLocItems();
        VisualLocItem item = null;
        foreach (var row in rows) if (row.Id == "weapon.AssaultRifle") { item = row; break; }
        if (item == null || item.Keys.Length != 3 || !item.ExactOnly) throw new IOException("Каталог иконок оружия неполон.");
        var icon = new VisualLocIcon { Id = "test", ItemId = item.Id, Keys = new[] { item.Keys[0] }, Tag = "<Images:APBMenus_Art_Weapons.Icon_AssaultRifle_NTEC_Stock;XL=16 YL=16 Resize=True>" };
        var icons = new Dictionary<string, VisualLocIcon> { { icon.Id, icon } };
        var chosen = new Dictionary<string, string> { { item.Id, icon.Id } };
        var styles = new Dictionary<string, string> { { item.Id, LocalIconPatch.EncodeStyle("", "#FF8800", "Assault") } };
        var plans = MakeVisualPlan(new List<VisualLocItem> { item }, icons, chosen, styles, true);
        var map = plans[item.FileName];
        if (map.Count != 3) throw new IOException("Проверка покрытия иконки не пройдена.");
        for (int i = 0; i < item.Keys.Length; i++)
        {
            string tag, color, label;
            LocalIconPatch.DecodeStyle(map[VisualTargetKey(item.Section, item.Keys[i])], out tag, out color, out label);
            if ((i == 0 ? tag != icon.Tag : tag.Length != 0) || color != "#FF8800" || label != "Assault") throw new IOException("Иконка была назначена неподтверждённой строке.");
        }
        icon.ItemId = "other";
        bool rejected = false;
        try { MakeVisualPlan(new List<VisualLocItem> { item }, icons, chosen, styles, true); }
        catch (IOException) { rejected = true; }
        if (!rejected) throw new IOException("Чужая иконка не отклонена.");
        return 3;
    }

    static string VisualIconAuthor(string style)
    {
        return style == "altshadow" ? "AltShadow" : style == "writch" ? "Writch" : style.StartsWith("lazer-", StringComparison.Ordinal) ? "Lazer" : "Flaws";
    }


    internal static bool IsVisualLocalizationKey(string fileName, string key)
    {
        if (!VisualInstallFileAllowed(fileName) || String.IsNullOrEmpty(key)) return false;
        string normalized = key.ToLowerInvariant();
        foreach (string protectedKey in new[] { "eula", "codeofconduct", "privacy", "termsofservice", "securityviolation", "anticheat", "agreement" })
            if (normalized.Contains(protectedKey)) return false;
        // The original icon-only transaction tests use unqualified keys.
        foreach (var item in VisualLocItems())
            if (string.Equals(item.FileName, fileName, StringComparison.OrdinalIgnoreCase))
                foreach (string allowed in item.Keys)
                    if (string.Equals(allowed, key, StringComparison.OrdinalIgnoreCase) || string.Equals(VisualTargetKey(Path.GetFileNameWithoutExtension(item.FileName), allowed), key, StringComparison.OrdinalIgnoreCase)) return true;
        foreach (var item in VisualStyleItems())
            if (!item.PreviewOnly && string.Equals(item.FileName, fileName, StringComparison.OrdinalIgnoreCase))
                foreach (string allowed in item.Keys)
                    if (string.Equals(VisualTargetKey(item.Section, allowed), key, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    static Dictionary<string, string> ReadVisualLocTags(string archivePath, string fileName, bool qualified = false)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var duplicate = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var rx = new System.Text.RegularExpressions.Regex(@"<(?:APB_Images|Images|hudicon|hudtexture):[A-Za-z0-9_.]+(?:;[^<>]*)?>",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        using (var zip = ZipFile.OpenRead(archivePath))
        {
            ZipArchiveEntry entry = null;
            foreach (var e in zip.Entries)
                if (string.Equals(Path.GetFileName(e.FullName), fileName, StringComparison.OrdinalIgnoreCase))
                {
                    if (entry != null) throw new IOException("В пакете несколько одноимённых файлов.");
                    entry = e;
                }
            if (entry == null) return result;
            if (entry.Length > 8 * 1024 * 1024) throw new IOException("Файл каталога слишком большой.");
            using (var reader = new StreamReader(entry.Open(), Encoding.UTF8, true))
            {
                string line, section = "";
                while ((line = reader.ReadLine()) != null)
                {
                    string t = line.Trim();
                    if (t.Length == 0 || t.StartsWith(";") || t.StartsWith("#") || t.StartsWith("//")) continue;
                    if (t.StartsWith("[") && t.EndsWith("]")) { section = t.Substring(1, t.Length - 2); continue; }
                    int eq = t.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = t.Substring(0, eq).Trim();
                    if (qualified) key = VisualTargetKey(section, key);
                    if (!duplicate.Add(key)) { result.Remove(key); continue; }
                    var matches = rx.Matches(t.Substring(eq + 1));
                    if (matches.Count == 1 && (!qualified || LocalIconPatch.ValidTag(matches[0].Value))) result[key] = matches[0].Value;
                }
            }
        }
        return result;
    }

    static string VisualIconId(string style, string item, string tag)
    {
        using (var sha = SHA256.Create())
            return style + ":" + item + ":" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(tag))).Replace("-", "");
    }

    static string VisualIconGlyph(string tag, string fallback)
    {
        string t = tag.ToLowerInvariant();
        if (t.Contains("clock")) return "◷";
        if (t.Contains("music") || t.Contains("audio")) return "♪";
        if (t.Contains("warning") || t.Contains("bugtracker")) return "⚠";
        if (t.Contains("options") || t.Contains("advanced")) return "⚙";
        if (t.Contains("map") || t.Contains("worldselect") || t.Contains("district_select")) return "▦";
        if (t.Contains("marketplace") || t.Contains("inventory") || t.Contains("locker")) return "▣";
        if (t.Contains("social") || t.Contains("groupinvite") || t.Contains("backup") || t.Contains("clans")) return "♧";
        if (t.Contains("persona")) return "♙";
        if (t.Contains("whisper")) return "▤";
        if (t.Contains("logout") || t.Contains("trashcan")) return "↩";
        if (t.Contains("leagues") || t.Contains("joker")) return "★";
        if (t.Contains("emote")) return "☺";
        return fallback;
    }

    List<VisualLocIcon> LoadVisualLocIcons(List<VisualLocItem> items, out string error)
    {
        var pool = new List<VisualLocIcon>();
        var byTag = new Dictionary<string, VisualLocIcon>(StringComparer.Ordinal);
        error = "";
        foreach (string style in new[] { "altshadow", "writch" })
        {
            try
            {
                string archive = LocalizationStyleArchive(style);
                var menuTags = ReadVisualLocTags(archive, "HUDPopUpMenuItems.GER");
                var marketTags = ReadVisualLocTags(archive, "MarketplaceTimeLeft.GER");
                foreach (var item in items)
                {
                    if (item.ExactOnly) continue;
                    var tags = item.Market ? marketTags : menuTags;
                    string tag;
                    if (!tags.TryGetValue(item.Keys[0], out tag)) continue;
                    bool same = true;
                    foreach (string key in item.Keys)
                    {
                        string v;
                        if (!tags.TryGetValue(key, out v) || v != tag) { same = false; break; }
                    }
                    if (!same) continue;
                    string identity = style + "|" + (item.Market ? "market|" : "menu|") + tag;
                    VisualLocIcon icon;
                    if (!byTag.TryGetValue(identity, out icon))
                    {
                        icon = new VisualLocIcon { Id = VisualIconId(style, item.Id, tag), Author = style == "altshadow" ? "AltShadow" : "Writch",
                            Caption = item.Title, Glyph = VisualIconGlyph(tag, item.Glyph), Tag = tag, Market = item.Market };
                        byTag.Add(identity, icon);
                        pool.Add(icon);
                    }
                    item.Own.Add(icon);
                }
            }
            catch (Exception ex) { error += (style == "altshadow" ? "AltShadow" : "Writch") + ": не удалось прочитать пакет. " + ex.Message + "\r\n"; }
        }
        // Exact per-element options. Keep distinct author icons and verified key coverage;
        // never silently apply an icon to a different item or unverified shop variant.
        foreach (string style in new[] { "altshadow", "writch", "lazer-green", "original" })
        {
            var files = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            string archive = LocalizationStyleArchive(style);
            foreach (var item in items)
            {
                if (!item.ExactOnly) continue;
                Dictionary<string, string> tags;
                if (!files.TryGetValue(item.FileName, out tags))
                {
                    try { tags = ReadVisualLocTags(archive, item.FileName, true); }
                    catch (Exception ex)
                    {
                        tags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        error += VisualIconAuthor(style) + ": не удалось прочитать " + item.FileName + ". " + ex.Message + "\r\n";
                    }
                    files[item.FileName] = tags;
                }
                var variants = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (string key in item.Keys)
                {
                    string tag;
                    if (!tags.TryGetValue(VisualTargetKey(item.Section, key), out tag)) continue;
                    List<string> keys;
                    if (!variants.TryGetValue(tag, out keys)) { keys = new List<string>(); variants.Add(tag, keys); }
                    keys.Add(key);
                }
                foreach (var variant in variants)
                {
                    var keys = variant.Value.ToArray();
                    // IDs are deterministic, including which exact rows the author actually styled.
                    var icon = new VisualLocIcon { ItemId = item.Id, Keys = keys,
                        Id = VisualIconId(style, item.Id, variant.Key + "|" + string.Join("|", keys)),
                        Author = VisualIconAuthor(style), Tag = variant.Key, Caption = item.Title, Glyph = "◇" };
                    item.Own.Add(icon); pool.Add(icon);
                }
            }
        }
        return pool;
    }

    static Dictionary<string, string> DecodeVisualChoices(string encoded)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(encoded)) return values;
        foreach (string pair in encoded.Split(';'))
        {
            int eq = pair.IndexOf('=');
            if (eq > 0 && eq + 1 < pair.Length) values[pair.Substring(0, eq)] = pair.Substring(eq + 1);
        }
        return values;
    }

    static string EncodeVisualChoices(Dictionary<string, string> values)
    {
        var sorted = new SortedDictionary<string, string>(values, StringComparer.OrdinalIgnoreCase);
        var sb = new StringBuilder();
        foreach (var pair in sorted)
        {
            if (sb.Length > 0) sb.Append(';');
            sb.Append(pair.Key).Append('=').Append(pair.Value);
        }
        return sb.ToString();
    }

    static Dictionary<string, Dictionary<string, string>> MakeVisualPlan(List<VisualLocItem> items,
        Dictionary<string, VisualLocIcon> icons, Dictionary<string, string> choices,
        Dictionary<string, string> styles, bool includeReview)
    {
        var plans = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var styleRows = VisualStyleItems();
        foreach (var item in items)
        {
            string id;
            if (!choices.TryGetValue(item.Id, out id)) continue;
            VisualLocIcon icon;
            if (!icons.TryGetValue(id, out icon) || !VisualIconMatchesItem(item, icon))
                throw new IOException("Один из выбранных вариантов изменился. Откройте редактор и выберите его заново.");
            known.Add(item.Id);
            if (item.PreviewOnly && !includeReview) continue;
            if (!includeReview && !VisualInstallFileAllowed(item.FileName)) continue;
            Dictionary<string, string> keys;
            if (!plans.TryGetValue(item.FileName, out keys))
            {
                keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                plans.Add(item.FileName, keys);
            }
            string section = item.ExactOnly ? item.Section : Path.GetFileNameWithoutExtension(item.FileName);
            foreach (string key in item.ExactOnly ? icon.Keys : item.Keys)
            {
                if (Array.IndexOf(item.Keys, key) < 0) throw new IOException("Иконка не соответствует проверенному элементу.");
                string targetKey = VisualTargetKey(section, key);
                if (!includeReview && !IsVisualLocalizationKey(item.FileName, targetKey)) continue;
                keys.Add(targetKey, icon.Tag);
            }
        }
        foreach (string id in choices.Keys) if (!known.Contains(id)) throw new IOException("Выбран неизвестный элемент локализации.");
        known.Clear();
        foreach (var item in styleRows)
        {
            string encoded;
            if (!styles.TryGetValue(item.Id, out encoded)) continue;
            known.Add(item.Id);
            if (item.PreviewOnly && !includeReview) continue;
            if (!includeReview && !VisualInstallFileAllowed(item.FileName)) continue;
            string unused, color, label;
            LocalIconPatch.DecodeStyle(encoded, out unused, out color, out label);
            if ((!item.Color && color.Length != 0) || (!item.Text && label.Length != 0) ||
                (label.Length != 0 && !SafeStyleText(label))) throw new IOException("Выбран неподдерживаемый вариант оформления.");
            Dictionary<string, string> keys;
            if (!plans.TryGetValue(item.FileName, out keys))
            {
                keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                plans.Add(item.FileName, keys);
            }
            foreach (string key in item.Keys)
            {
                string qualified = VisualTargetKey(item.Section, key);
                if (!includeReview && !IsVisualLocalizationKey(item.FileName, qualified)) continue;
                string icon;
                keys.TryGetValue(qualified, out icon);
                keys[qualified] = LocalIconPatch.EncodeStyle(icon ?? "", color, label);
            }
        }
        foreach (string id in styles.Keys) if (!known.Contains(id)) throw new IOException("Выбран неизвестный элемент оформления.");
        foreach (var plan in new List<string>(plans.Keys))
            if (plans[plan].Count == 0) plans.Remove(plan);
        if (plans.Count == 0) throw new IOException("Выберите хотя бы один доступный для применения элемент.");
        return plans;
    }

    Dictionary<string, Dictionary<string, string>> SavedVisualPlan()
    {
        var items = AllVisualLocItems();
        string error;
        var pool = LoadVisualLocIcons(items, out error);
        var icons = new Dictionary<string, VisualLocIcon>(StringComparer.Ordinal);
        foreach (var icon in pool) icons[icon.Id] = icon;
        return MakeVisualPlan(items, icons, DecodeVisualChoices(locIconChoices), DecodeVisualChoices(locStyleChoices), false);
    }

    void CheckVisualLocalizationPlan(List<VisualLocItem> items, Dictionary<string, VisualLocIcon> icons,
        Dictionary<string, string> choices, Dictionary<string, string> styles, Form dialog)
    {
        try
        {
            if (choices.Count == 0 && styles.Count == 0)
            {
                MessageBox.Show(dialog, "Ничего не выбрано. Назначьте хотя бы одну иконку, цвет или надпись.", "Проверка набора", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            int tests = LocalIconPatch.SelfTest() + LocalIconPatch.StyleSelfTest() + ExtendedVisualSelfTest() + ExactVisualIconsSelfTest() + AuthorComparisonSelfTest();
            var plans = MakeVisualPlan(items, icons, choices, styles, true);
            var selectedItems = new HashSet<string>(choices.Keys, StringComparer.OrdinalIgnoreCase);
            selectedItems.UnionWith(styles.Keys);
            int selected = selectedItems.Count;
            int files = 0, matched = 0, changed = 0;
            foreach (var plan in plans)
            {
                string section = Path.GetFileNameWithoutExtension(plan.Key);
                string sourceName = section + ".INT";
                byte[] original = GameBackup.ReadVisualLocalizationReference(GamePath, sourceName);
                LocalIconPatch.Result result = LocalIconPatch.Build(original, section, plan.Value);
                var repeated = LocalIconPatch.Build(result.Bytes, section, plan.Value);
                if (repeated.Changed != 0 || !LocalIconPatch.SameBytes(result.Bytes, repeated.Bytes) ||
                    !LocalIconPatch.SameBytes(original, GameBackup.ReadVisualLocalizationReference(GamePath, sourceName)))
                    throw new IOException("Проверка повторного применения или сохранности оригинала не пройдена.");
                files++; matched += result.Matched; changed += result.Changed;
            }
            MessageBox.Show(dialog, "Проверка завершена.\r\n\r\nЭлементов: " + selected + "\r\nФайлов в тестовой копии: " + files +
                "\r\nНайдено строк: " + matched + "\r\nИзменилось строк: " + changed + "\r\nВстроенные проверки: " + tests + "/" + tests +
                "\r\n\r\nИсходные файлы APB не изменялись. Результат проверен в памяти. Запись выполняется отдельно, в главном окне.",
                "Проверка набора", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) { MessageBox.Show(dialog, "Проверка остановлена. Файлы игры не изменены.\r\n" + ex.Message,
            "Проверка набора", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    static bool SafeStyleText(string value)
    {
        if (value == null || value.Length == 0 || value.Length > 60 || value.Trim().Length == 0 || value.Trim() != value) return false;
        foreach (char c in value) if (Char.IsControl(c) || c == '<' || c == '>' || c == '=') return false;
        return true;
    }

    sealed class VisualReference
    {
        public string Asset, Example, Caption, SecondaryAsset;
        public Rectangle Mark;
    }

    static readonly Dictionary<string, string> VisualReferenceImages = new Dictionary<string, string>
    {
        { "profile", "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" },
        { "roles", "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" +
          "+g//2Q==" },
        { "medals", "/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAAYEBAUEBAYFBQUGBgYHCQ4JCQgICRINDQoOFRIWFhUSFBQXGiEcFxgfGRQUHScdHyIjJSUlFhwpLCgkKyEkJST/2wBDAQYGBgkICREJCREkGBQYJCQkJCQkJCQkJCQkJCQkJCQkJCQkJCQkJCQkJCQkJCQkJCQkJCQkJCQkJCQkJCQkJCT/wAARCAC0AgMDAREAAhEBAxEB/8QAHAABAAICAwEAAAAAAAAAAAAAAAYHBAUCAwgB/8QASxAAAQMDAwICBgcFBAcIAgMAAQIDBAAFEQYSIRMxB0EUFSJRYZEyUlVxgaTRCEJUkqEWIzOxF2JygpOywSQ0NTZzdKLhQ7NF0/D/xAAaAQEAAwEBAQAAAAAAAAAAAAAAAgMEAQUG/8QANBEBAAICAQMBBAcIAwEAAAAAAAECAxEhBBIxQRMiMlEFFDNhcZHwFTRCUoGhsdEjweHx/9oADAMBAAIRAxEAPwCodIf+XYn+/wD86q8fqvtZ/Xo+4+h/3On9f8y3NZ3olB3xZ8uCsuRZT8dZ4KmnCk/MVKt7V8Srvhx3+OsT+MOMmXImOdWTIefcxje4sqPzNJtM+Zdpipj+CIj8HVUVhRxiXT/uLv4f5itHS/ax+vR5v0x+6X/p/mGgr2HxBQKBQKBQKBQKBQKBQKBQKBQKBQKBQKBQKBQKBQKBQKBQKBQKBQKBQKBQKBQKBQKBQKBQKBQKBQKBQKBQYN7/APDHv93/AJhQTrRbsGXbH7ROb4kOqUgqGErO1OQk/WHB/EUH1fhs4Vq6dwQEZO0Kb5x5Z5oNHpD/AMuxP9//AJ1V4/Vfaz+vR9x9EfudP6/5luazvRKBQKBQKDEun/cXfw/zFaOl+1j9ejzfpj90v/T/ADDQV7D4goFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoMG9/" +
          "+GPf7v8AzCgsrw8i2u+6fmWSUsCUJBkN4OFo9lIC0H3gj9e9BtjZ9bNEttu2p5CPZS4vIUsDzI8iaCqbVMvdqgNQ0WptxLecKLyQTkk+/wCNZsnS0vbumXq9N9L5sGOMVIjUfPf4/NlevL79jtf8dP61D6lT5yv/AG/1H8tfyn/Z68vv2O1/x0/rT6lT5yft/qP5a/lP+z15ffsdr/jp/Wn1Knzk/b/Ufy1/Kf8AZ68vv2O1/wAdP60+pU+cn7f6j+Wv5T/s9eX37Ha/46f1p9Sp85P2/wBR/LX8p/2evL79jtf8dP60+pU+cn7f6j+Wv5T/ALcH7re5DSml2hsJVjOH05/zqePpaUt3RMqOp+l82fHOK8Rqflv/AGw911+yvzCa0vKN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaBuuv2V+YTQN11+yvzCaDomx7rMirY9W7N2Pa66TjBzQZ0SW/AlNyorqmnmlbkLT3BoJ814wyktIDlqaWsABSg8QFHzOMcUFf+uJH1Gvkf1oHriR9Rr5H9aB64kfUa" +
          "+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/WgeuJH1Gvkf1oHriR9Rr5H9aB64kfUa+R/Wg4esVfw8f+T/AO6B6xV/Dx/5P/ugsLwDasJ1HfJOpLZEuNth2Z19xuS0lwIAeZBWkEHCglSsEc0Ei8PtBWzTsrWUbUNvjT30KmWm3ekNJWAtmO6+t5IUOCEoZwoc/wB5QbG5w1WqxaXNqt3hcy29YIch7123ERKddUj2lnqYUrPHPmc0EWk3+PpDw10RMj6Z0xOfuQnqlOXC1tvLd2SClI34CgADjgjjHuoMpGk7HadfS9Qt2tlzT0KxN6jFtlZcb3Osp6UdROcgvOJ759kedB2HSdpi6t1041bo7lrlaWkXu0h1lJDSHektCmxj" +
          "2SjcpAIwRtNBDPCpOn1ahki/KtqVehO+rjc93onpmU7Otj9zG/vxnGaDM8UbdJjxrPMl6ZtVrffDoM+zPNrg3BIKdqkJbJSlSckHB5yDgUEBoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoN9pTVP9mG76j0P0n1ta3bbnqbOjvUhW/sd2Nnbjv3oJTJ8ZpUyfZZT9qQr1Zan7e4EvYMp52OWFSFHb9IpDWRz/AIffngPk3xG0he4NnbvuhZU2XbLaxbRIavSmQ4lpOArYGjjJJPc96DpjeIemHtL2Sx3zRb9z9TGR0HE3ZTCVh10uEKSlvPHA4UO3lmg5yfGq+Kj3dy3JVabpdJTC1zILxbDMVlsobjNoxlKRnOd3OO3nQZ9t8b98dkalsb1+leq5doky1XAtOymHnUOJClbFEFG1QB8wryxyGoj690xa5S02nRAbt0yOuLcYcy5LkekJKkqSpCwhJaUkp4Iz37UGs1TrKLeLRCsNlsqLNZ4jzkoMGQqQ468sJSVrcUB+6lIAAAHPegi9AoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFBsusj+Gj/wAlBybV1nEttw2VrWQlKUt5KiewAoJAvQWp0RVSjp5KmkpKjsCFKAH+qFbv6VXGWspdso71kfw0f+SrETrI/ho/8lA6yP4aP/JQZdrt0y9y0xLba0y5CuzbTWT/APVRtaK8yPlygS7PKVFuFsRFfT3Q41g//ddiYnwbYvWR/DR/5K6HWR/DR/5KAHkk4EaOSf8AUoMp2FLYZDzlsQlsjO4tdh8fdXdSj3Qxesj+Gj/yVxI6yP4aP/JQOsj+Gj/yUGUxClSQC3bmiD2JbwD86hOSseqUUmXyTClQ07n7a2hP1unkfMV2L1n1JpMMbrI/" +
          "ho/8lSROsj+Gj/yUHNkKkL2MwmXFe5LeaDPNiuYRv9UtEf6qQT8gaDXLX01FC4jCVDgpU3gig+dZH8NH/koHWR/DR/5KDZRLFdJzfUYtCFIPYqQE5+ZFQnJWEu2XVNtc63p3SbW2hI7kICgPvINcjLWeNk0mGF1kfw0f+SrETrI/ho/8lA6yP4aP/JQbY6ZvYtQuxsKxBPZ/ocff78fHtUe+vjY1PWR/DR/5KkHWR/DR/wCSubDrI/ho/wDJXRtLHp276ldU1aLKJZT9IoawlP3qOAPnXYrMoWyVjyxLjCl2iSY1wtYivDnY8yUnHv57j401LsXifEsbrI/ho/8AJXEjrI/ho/8AJQZVvgy7tIEeBa0ynfqtMlRHxPuFRtetfilKtJt4hIE+Ger1tFxGmkrSBnCC2pXyCs1T9ax/NZPT3+SNzGH7fIXGmW5Ed9Bwpt1kpUPwNXVtFuaztXas14l09ZH8NH/kqSJ1kfw0f+Sgklo8P9U31pL0DTZcbUMpUtKWwoe8byM0HRf9Gai0ugOXjTyojRO0Oqa3Iz7tySR/Wg0XWR/DR/5KB1kfw0f+Sgz7LZrlqKWIdosxnPnHsMsFWPiT2A+JqF8lafFKVazPhLH/AAT8QYzXVd0khKcZ/wAVkn5Beaonq8ceU4xWnwhk+JKtUlUWfbBFfT9Jp5goUPwNX0yVvG6ztC1ZrxMMfrI/ho/8lTROsj+Gj/yUDrI/ho/8lA6yP4aP/JQOsj+Gj/yUDrI/ho/8lA6yP4aP/JQOsj+Gj/yUDrI/ho/8lA6yP4aP/JQOsj+Gj/yUDrI/ho/8lA6yP4aP/JQOsj+Gj/yUDrI/ho/8lA6yP4aP/JQdVBaui/DlVrbj3q7LKJCh1WGQcBtOPpL+PPby/wAsmXLviFsU9ZTrTWvNLzbii2x75BelKO1LaXQeofck9ifuqn2dtb0si1UB8UvCz1Gp68WhS3IxPUfZV9JrPdQ96f6j7u2nFl3xKvJj14Vd" +
          "WhUsDwu8MG9dKVLmTVMQmnukptof3iyACeTwBhQ55qnLl7OIc36LY8Qtc6M/Z+iQLRarGJE+UgulhpQQst5wFuOEEnJBAHPY9qzVrbL5lZPCPaK1jpjxqZl2+fai3Ijp6imXiFKCDxvQsAHg4B7dx3rtotj9VURpEfFjwi/0exo11izxIt0t/oNocTh1C9pVg44Iwk88dqvxZe7iUvCuG0KcWlCRlSiEgfE1eJxHh2/T9uXNUyFqbSMrxlSieMD3ZJqcxpRFps0SdcOLfHUiIDOewUdwH3+dIt83Zx/Jt7hZIdwiOvsNAPbN6FI43HGRx55rswjS0xOpQuoNCSaZsaH2/T5CQpIOG0nscdzWbNkmPdhfip6y5XzUAt0kx2WgtxIBUVHAGR8KhTF3RuU75IrOobXTeoWr4h6O4yG3kpyUd0qT7/n5fEVG9JrzBW8WR7UlpRb3w8yMNOHG3ySavxZNxqVWSmuYadDanFBKElR9wGauVJixJgWuyCUwglCRz5KUrtg/jQa2Lr6S3Iy9EaLBPKUZ3AfeTj+lBuNZpgy4LMhCepIdAUwUJ9pQ4PPwxQQcpKVFJGCDgg+VBvLLpWTdG2pJdQ0wpR5/ewD5fjmqMmeKz2x5TrSZ5bzVeqp9tkKiW1r/AAkJU66UbgjPYe4ce+o46RMbl21mLaL1MvQet9ybLTjrKih1KCkkdiefPnis+akU9+krsdu73ZaW8acl2ZpDzy23GlrKApBPHGRnP4/KtePLFuIUWpMMK3wnLlcIsFpSUuSXkMpUrsCpQAJ+HNWzOuUHprwu8DtOWkCfdGxdpycKT1kjooPwR5/eaxXzTPh2nLda7tc2Qc226vW9aRhCQ2hxo9uFIUO3HkRVdLI3VYfDqBrK8vWGe0zp/VAbU8w9HQTDuLYPKwP3VDPKe4+PYXxkmsbd3G9Qp+5wHLVcpdveUlTsR9yO4U9tyFFJx+INaazuNixfBfQdv1RIlXC7x/SIsdQaaaJI" +
          "StzGTnHkARx8avx03yy9RkmNVh6BlWliLbkQ7di2tNpwj0VtA2D4ApKf6VOnyU2+cq4v7s6yI26oiQ9QaeJSl2UpgB+Lk43rQBhQHHKAD344GZ2jXMo0mLfDOpVl4taLg6Tu0R+0IItk9nqNEOb0hQ7hJ8xgpIOfOs966a8OSbRqfKL6bsMnU18h2iJ/iyXAjdjhI81H7hk1TkyRSvdLVjpNrah6ZgaWtukbSi3W5hKAge25j23VfWUfM/5V4V8tsk7tL16460jUDFsukxBctV6cgP5yEOModZWPcoEbh/uqH40raPEw7NJnmJaDU8aPrxT2l9UQI9u1TFZ67Mhk7m30Zx1GifaKMjBSe2R3I4vpacfv0n3VFqxk920cvPE2I7BmPxH07XWHFNrHuIOD/lXr1tFo3DzJjU6lYPgzaLU7qJD98iOqK0b7eXGz0XFgndyRgkYOPLIPmBUpcXm5bJc4lUK7Src8k8FpDa0K57KStJ/oQfjXHHKDq2dCuytKa2gQkquCFCBPYA9FnY7tKQokocwQcHIPOO3LZvTzZ4hWyBF1HNescOQzaFObWnFNqS2pePaCCRynIOPu44rrrVaX07L1Xfolmg7A/JUQFL+igAElR+AAJqrNljFSb29EqVm06h6m8E/DOV4dQpxnzm5MucpBWhjPSbCQcYJAJJ3cnA7D3V5GbqIzWiYjhprTshJ9XWi/n/tljv5Zc9pXok5hD0ZecceyEuDz7Lxz2qGe1YiO6FmGJmdQo7UekLl4uXgtB+LaL9aUJjzIMhai0tokqS+yoJJIOTkeXAOOCZdHnrgrOua+n/rvUUnJPylTFxt8i1XCTb5aOnIiuqZdT7lJJBHzFe3W0WjcMExqdMapOFAoFAoFAoFAoFAoFAoFAoN3oeAzc9X2iI+NzTkpAWn3gHOP6VG86jaVY3Olr+IGqodyh3WwPCVZbk7GcbYEtISlwkADa4klOCVJHf8Ae7eVY611MW8rrT6KQtls" +
          "0fLlSm4ki7NOvMA2x16Sy30H08rU8f3UDgg8HCV4ydtat29VWo9Hoh7W1svpTboIk3h0NJakux2j0EkpySVq2pII54zkHtWPWuV3dvh57nxxFnPsJO4NrKQcY7Gt8SzLi8E2r0vTUlywyIjUxuetQbltlTTo6SPZVjkfePl7suaY3yjPlieNl/vEuT6RL0wiDc125dvubbzSJjaY5UtSH4y/ZO5IKySOBvAUcppi1V29tcy1/hpqK6vXREi36XlSJ7EL0FlhLaYbCWQW8OOnn2jycdjsUBziu5qbjyQl3j+i/I8PLGu/yLe5Kcu6T04La0NtD0d32cqUSr354+7iuYIjunScqSsjaHbghKlbFbSUHGfa8q20jlTknVW+nyZ4hPw58RLjTmEtvxzxuyCnck9ucZ8vKpW36o016I6bm+p2RvZS2p9O17a0BsA4yn3H9aismEqtLlxkssoYjoiRUISkLdO9agB5Dj5mu8quIRS6paRc5aWf8MOqA4+Pl8KhK2vjlLYyZ7NmguW8suoDIKmXBjcfPCh5/fWO2ptPc2Rvt4Re8TC8+6sxS0p0BL29OVJI9x+7j8Kux148qrztsrDdJCpBfbgrfm9HottNpCGwgEe0o+/48DjFRvX0meEqW+5331Mv1W4ucpnqFSdqWgcJ5Hme5xUMcx3cJZInt5YmjmutdVpDhbc6CumsAHargZwfgTWtmZ17cuDbDkecw0604QG5DPs4V3BUDnHIHzoNIxdpfWkBSFIElITICGh7KRx7Pu796CVxl3WXHYSzGRb4jbaUIU97bqgAPLj+o86CIXcJF0lbcY3n5+f9aCaw4El+0wnIE5cV1LCOMBTa+M8pPx8xXnTbVp3DRrjhHb9cbi7KcacDKXggNSEMOYEhIwRxnPmrtzg1spWIhTMuNnk3STI9hAdlhvppdfc4abBHGB55/Gqc1a658fctpM+jeX+G+xph9ydMVJfK2yMJCUJO4cAAe7PJrmOYm8aR" +
          "vGo5RvSn/mmzf++Y/wD2JrVfwpnw9qaT/wC7n/ZrzUsbQ6kkMvFwtPNOFtW1xKFAlB44IHY81KKzCF1Waqu7t38WNCWWxLacn22eJE1Scb22lbd6M/8ApJcKh3xtq2kRFZmxSYmVOavJOsdRc/8A8tN//eutdI4hJ6B8IGIjOlLb6GoKS4je4rHJcJO4H7jx9wFejjiPZcPKyTM5Z3+uFiz3EDY2VJC1j2QTycCs9PK26A+Il+g6d0beJk/BbXGcaQg//kWtJSlH4kjy4GT2FW3mIqqw1mbcK7u8Ppfs9ab9dFSbi05iMSnlTZU4UD/Z6QQc/BNZ7fC2x9pwxP2eW2V+ICi7jeiE6pv/AGspH+RVXnddvsen0eu9et67KryIelLhpxxCllCVJUW/pYOefd99S1LsTEq78UL4zdPGjRVptLiXptr9IcmFnksocSkbVHy9lJOP9Ye8Vsx07cNpt66/yyZLby1ivptVXiYEJ1xdA2fZ3o+ZQkn+pNbul+yjbF1H2k6emNDMR2/DXTyWEp2GE2vyPtFOVf1Jq+VLJtzzfXcbC0laMFSQRlIOcZHl2NdmDSA/tEX9DjOmNLWtCJOoZF2ZlsNjJLQQFAKO05AJWO/kFHyyIzG/CFomfDv8fEM/2Le3hO5D7Zb5xhW7HH4E1JOUB/ZyQhWvJKlgEotzik59/UbH+RNeZ9KTPsv19zR08e89UQeQK8zEuu5XF1t9hBaWlaVZwpJyOPjVvVVnUQlgnU7ULHvYvX7R9miWgJUm1299m5up8wpC1JQfLCVdM8eaiPI06bFOPpZ7/M/9SnnvFsvu+itPG9DLfirqBLH0Oq2e2PaLKCr/AORNex0sz7ONsGSOUHrSrKBQKBQKBQKBQKBQKBQKBQZVpuL1nucS4sf4sV5LyfiUnOK5MbjTsTpbmvrhd9eWqAzp6JEdgSEJdXIeUkraXnsM/RUnHJAJ5GKwzE1X93cjjXgve2LOmXERY510CSl1ro9J" +
          "C0nPsjgAnkjPsZHerZzRM8K7UtrhMXdXS9P6LDl7s7NplxQYsWK0nCXXNmUhKe20DBJBIHteaTUOyLzwnuKwoxaipRKlKWT3Urufia2qFleE+v7bpmHLtFyckREylrUiazz0SpCU5x3BG3Oee9Z8uKbcw5pY1m8CdKTnVapul5kaqdlPKkpX1lIaQSrIA2q3KI4B3Hy7DtVE3mvGnez1R+f4Ys6eurt9s2qJVjQ0oLcbfeKmU45ASSQduRyg5znAxU4yb4mNoxO2n8avFO2a2t8Gy2ll52PDkCQZj42FwhspG1GMgELPJx24FTx47RaJT3CqWnVMOodQcKQQofhWmEZjfCSrty9UOhxFyCI4AJZHKk8eaePPPNTt7yqs9scu2ZpGMI6Wo0h9taeylHcD+Hl+GKl27hHvmJdbM6VYYMhmbMQ6/t/uEg7lZ5Gfu7d6jvTuu6eEW+/k+ZPnUF6S2K6Leti7Yh4NSE56KjxkE8jPv7/Os+Smrdy/HbcdrhE0ztkdSbKcfdPfaSM/ee5/pUZy8arCUY/mykaaucB70q1ziU5yptw7cj3HHB/pXPaVtGpg7Jidw1+p7mmS6iK0sLDRy4pPYq9wqzDTXMo5b74hrbXPXbJ7MpIz0zyPePMVeoSG5WxzUMhuQmf/ANiV9BA7j4Y7Zznn7qDI/slCeQqPElvtPtJ3ZKgrGc4yPLse2KDm2ubpu3OetZaX0jIZwoqUtXu55939fdQQpa1OLU4s5WslSj7ye9BvrdqXpW5NseQpCVZQJCV8oB7ceYB8sjis18Pvd0LK340k9r0NaYSuq8hUtY5HW+iP93sePfmozlmYO2Iau86UixlqnxXnY6mQXCMlQ9kZ45yPnVXt9+7MLez+KJaa9akcu8NiJ0lNobIUpSl5LhAwCQAMdya1Y8XbO5U2ttgWmcLZdYc8t9QRn23tmcbtqgcZ8u1W2jcIPTum/G7SrOk7ndVSujIgxlPGI+Qha1AHCEknCio4" +
          "Ax7x2rBOG0TpKk6VTojwpl6psb2rNR3u9wpd3lOSEogSekFIKshSgpJOSorI5xtIPnVs5o/hhC/Ca2ud4d+CCZAhRVSLs4nACV9V8jPZSycNp7e7OOxNciLX9CsRChLxcDdrxPuRaQyZsp2SW0HIQVrKiM4Ge9acdZrXUpTPPCzvA7WsKzuSrPdJjcZlxQejrdVtSFYwpOTwM8H8DWnHk1xLF1GKZmLVbTxCjv8Aiv4qwtNQblIYtNkjl6Y9FdCVBxQB9lXIJ/w0/D2vjUfM6Si3bEzrlsIvgxpmC8bjqK6XO+IjDI9byQploA5z2HHHOTg+Yq6aRHmWeM1p4rH5IP4za3i6ou8WDaZAetsBr2XG/wDDdWruRxyEhKQCOOVVRe254asFZiNyiui9SO6R1NBvLQKxHX/eIH76DwofIms+bH7Sva2YsnZbuejNQaxtaNLv6kjyG34aGS4kg53K4CUH3EqIGPjXh+zmLdsvVm8dvdCq/C3wpnattH9obvqfUFumXRwyCmBIDQcQSSCeDyTkjyAI4rbnz1pbtrWOPuZ8OG143MzCxJGk9GeC1lkXFhtS5z4KVSpDnVlSlEg7QrA7kZOABxk9qp78mee30/su7aYo36vONynPXOfImvnLr7qnVfepROPuGcD4AV7FaxWNQ8mZmeZXh4K+JERWnjpm5vBp6EFuRlrP+I1yopHxTzx5j7qk4i+kNHq8QrxqHXd9vVzs9vLykw3Ij/RWloDB3KIIACQgHHcg+6uTXblq79V2aH8HtJaKf9aRIz0u4BJIn3F4vOoBThRBPspJ5yUgE5I7cV0Uv47a7i6gujFitjyX49tWpUpxIylcggpCAfPYCc481AeVJ8uz5QfQ+qntF6mh3ppovBklLjO7b1EKGCM/jkfECqOowRmpNJTx37LbegI/j5Dl+HF/1GxFEC5W9IZbjOLLqC84CGSCAnckkZIwMbT8DXlx0s48kVtPEtF80TXuiEc8PPACY/o2" +
          "Ddr1q/U0GXc0ekyIsKZsRsUcpzkElRQQTnsTjHFWdZ1EVniIlHFh7+O6Y/BkSNQaU/Z8eTarFpx2RJntB994yMKKQSlOVkKJ5CvZAAHJ86zdP7brN2vPDTn7MMxEKKvV1fvl3m3SUcvzH1vuck4KlE458hnA+Ar3cdOyva8+9u6dsKpolAoFAoFAoFAoFAoFAoFAoJBpXS7F+Yuc+4XI222WxpDkiQlgvLytYQhKUAjJJPvGADQT21eHN70pOVCb1I1GuE12Q3boqY5canhlsL3KUT/dhQUAngnPfHeo2pFvLsTMeHfO1brG16WstyjKs7798fcjx40NPXcb2hspyUuEdRRcxsKcjjPJwKvYVS9pLVan0U/I1LDZ1Dq/0x6TbW5YXGjGQtTi3S36PHbSoBeFIJykpBAJx2zbWsV8OTbaBalsi9N6guFmcksyVwX1sKeZPsrKTjI93xHkeKkim8fwXkzn02+FemXbowuILlGWyUIhpfTuCgvJ3hIxuwBgnjNBtNM2KbpOKdS2jWTrWljHLrkowiVLWHg10jHK+TuVkHd9E578VC2OLeRgau0rqS8OapnX2+RHUaeSlSGm3E5f3rbCVJZBBQgodSeoU+5OSc4VpFfBENNqDw3Njs0yUm7Ik3C2JiruULoFIjB9IKNq8kLwSkK4GCfOp6EKoObTrjCwtpam1jspJwRQ0zpGoblIZS0qQUgd1JGFH8al3Sh7ON7a7581FOI0UH0EpIIJBHmKETpsGL/OYAHUS5jt1E5PzqqcVZWRltD7L1FcpiC2qR02z3Q0NoP49/612uKsE5LS1o4GKshAo4yIk+TBVmO8pGe47g/hQZDV9uDEt6W29teeTtUrbkADGMDt5UGJJlPzHS9JeW84f3lnOPgPdQdVABIOQSD7xQb2HrS8REbOq2+BwOsjP9QQaqnDWUu5jXDU1zuSFNuvIQ2oEKQ0jbkH48n+tRrgrE7SnJMtXV6tINK6XYvzFzn3C4m2" +
          "2y2NIckSEsF5eVrCEJSgEZJJ94wAaCWnwbl26aIci/NR7rJekItTTbKlJmBpsL3FeR0woKATkHJ7471zQkM4aoZsJtL2tWEPwFRE3QvMbPQW5CQUnrclYTkBWACCQASKr9jXeyeUWk+FcVhpd1k6hdbswhInLfdgKEsBbxZRlgrzhShkKKsFPPfirdQIhqzTkrSOop9jmKSt+G5sK0AgLBAKVAHkZBBwffQTNjwXkzn02+FeWHbqwuILjGWyUohpfTuCgvJ37RjdgDBPGaDe6XgXDSUFzUVu1aF6WcjdRyY/bytZcDvRDfR35yFKCs7wNvPwrsWmFd8UWa286N1PqK66nVqDUA6Vjjvvsq25blqS11QlpGQBlvBKu6QpOc7hlNpnzJTFWviEd1V4dvaVsjM6dMkemrLPVYXCcSzlxG/ah/lK1pGN44wTwVYNcWNbpXS7F+Yuc+4XE222WxpDkiQlgvLytYQhKUAjJJPvGADQWDaNBag0lLVbm9TojTJz0hu3QwwXWbglpsLKlEnDYWFAJ4Jz3x3qq+Gt/MLKZbV8Nvcb7rGyWZ1m0zbXIusAQ0TYLNvWFsekJ/uktK6hSsgqSkgJGCQBms/1Gm97ld9cyRxEQ0GrdFXGZcFXDU+sjIjMWtmfLmtMl4MrddLIYaSFAKG5B9obQQCefPRTFWkcQpvltbzKu9U6ff0rqCbZpLrbzkVe0Ot/RcSQFJUM+RSQfxq1Wm0PwbmSJTcO3XxpV4iuRPWDBZUhMFL6dyVhzPt7eN2AMHtmg3kqLdZ+kXXpGsi/o9yOHXLiqARJKkvhvo9MLySVEKJKuUnOfKgybm1q65RrhpmdrcNLtjDgTGiMK6b0dlkLDsh4EFtLiSAM5BJ5AoK9uWkNPQ9Fpv1v1JIfcL6YrcN229ALc2hTgQoOKyEBScnb+8n30GDpbS7F+Yuc+4XI222WxpDkiQlkvLytYQhKUAjJJPvGADQWNp/ROo9ES3rbH1MxHl3N" +
          "19qFAVF68e5pZbC9y93CAoKATkE5J7d6rvii/lKttJjcde64ch+hi96YYnxFxE3Trw1sogpkjKVl1TpQsI3JCvZGDjG6sl+graeZn9f0W1zzXwgs3Qj+urg1ep+s1zba9b1yGpzkNtleUSEslvprcQhAK1kg7wCAfPitOHDXFHbWFd8lrzuys9RWhVhvs61rEkKivKaPpLIac48ygKUB+Cj99XINdQKBQKBQKBQKBQKBQKBQKBQSDSmqGLCxc4FwtxuVrubSG5EdL5ZXlCwtCkrAVggj3HIJHxoJWrxmkz5fpsmxtP3SO9IXanm3lJTDDyA3sKMHqBISCnkc989qOTMR5YzJ1lpLTNmeYsEqIbfNkz25jjSXQA622ghbSknaAG85V9bsMVLtlGMtfG3Gf4pRb4bei86Ygvsw4CIgMPpxHkuJcKw42tDf92OcbMEDkjBUaimi2rtSPau1HPvkhhuO5Mc3lpvJCQAABk8k4AyT3OT50EyY8aJEF9FwhWZlq6vriKuUlbxWialhO0JDeB09wxuwTk9sUG2tl2u12tabLC0HKOlFxi0IK52x1Sy8HuqH1JHO4AfRxt4781TbqMdfVbXBefRp9TyNV2+Xqi63vTTzCL/FEULbVlqKlLrS04IyCAlkJ5I75z71c9LeJJw3j0a3UHiT68s0uKi0ojXC5piouU3rlYkhhOEbW8AIyQlSuTkjjFXKkKoMu22mfeJAjW+G/Kd77WkFRA959woJKfCHXPQ6409IWj/UcbUr+UKz/SgikqJIgvrjymHGHkHC23ElKkn3EHkUHVQKCYWXwh11qCKJdv03LWyeynVIZyPeN5GR8aonqaR4nacY5lh3/wAN9W6XaL12scphoZKnElLqUAeaigkD8ajTq8Vp1v8AwlOG8RvSN1pVFBm2qy3O+yRFtdvlTnyQNjDRWRn347CoXyVp8UuxEz4SmR4La/jRw+5pqUEH3LQVfy7s/wBKpnq8ceU4xWnwh8uH" +
          "JgSFxpcd6O+g4U06goUn7weRV9L1vG6ztC1ZrxLpqThQbSy6YvOo3VNWm3vy1JGVFA9lP3qPAqM3iPIxJ9umWuQY86K9GeHdDqCk/wBa7ExPg2xq6JBpXVDFhYuUC4W43K2XNpDciOl/oryhYWhSV7VYII9xyCaCVq8ZpM+V6bKsbT90jvSF2p1t5SUwg8gN7CjB6gSEgp5HPfPajkzry2d0v+oYtqFznaBUTcPRTdX5KlONzG46dqQWgMs54JJPcAjHapdsoe1r420rPitHjOQGIlnuEO32+I5Fj+jXh1qWne6HFf36UjKfZCdhRgDOOeaisQ/U+oZWqr/NvUwIS/Lc3lCM7UDGEpGecBIA554oJox40SILyLhCszLV1fXEVcpK3ytExLCdoSG8Dp7hjdgnJHGKDMsmq5OooytNWfRMmZpoRi0u3tzD1Er6we6pkFGArcAACnG3jvzXJtEDhM8YdT2y73NN4s0IJkR5LDESRCazFDqdowtbZUtAATlJOFAAHim4Gn1F4ovagsUuCu3FE24oitzpapKlpdEdOEFDWMNk4BUcnPOMZNdGm0rqhixMXKBcLcbla7m0huRHS/0V5QsLQpK9qsEEe45BNBNIPindtSXLrN6Z9PvEZ2Q5a3I7igmCl5sIKVIwd6UhIKSSMHk57UEheV4jsRHLjadG+i3iUmN6fPD7UgSAyjYnawrISTwVfSyRkYoItdfFOQ8EWXUWlmBCRbm7fLhspRDcWtt4uJcSpDY2AHjZgpGV4xuNBCNU6gf1VqCbeZLaGVyl7g039FtIASlI+ASAPwoJmx40SILyLhCszLV1fXEVcpK3ytE1LCdoSG8Dp7hjdgnJHGKDNsmqpOooytN2jRUiVppMYtLgImnqJX1g91DIKMBW4AAbfo8d+ajN4jyOmV4mybTf5V1uekm49+3PiO71FspS2tAbDbreP75KEgbeR8ciuxMT4EIvOojdbPZLW3G9HZtTDjf093WcW6pa" +
          "nOwxkFKcc8IHPu6MjSuqGLCxcoFwtxuVrubSG5EdL/RXlCwtCkr2qwQR7jkE0E1g+KN31JcS+1pg3C7xXZDtsdjuKCYCXkBG1SNp3pSEgpJKcHvntQSFcXVsln0ib4buzVS1RF3conoPrBEZOEJCACW9xCSr6W4jjFBDtTa0tEu+SVXnRc/c410XI8y44cjBKgW0sEMpDKANydu0gg+WM0EP1VqKRqvUEy8yWm2XJKgQ03na2lKQlKRnk4SkDJ91BqqBQKBQKBQKBQKBQKBQKBQKDtiRXZ0tiIwnc8+4lpCfepRwP6mkOTOo3K+JNhRoZdngaMasDuoHV5fRcXUh+S2EncGyVAp79kjt9xzdeuuKsNbWvuZ8Ox/xttlvmpt2qbPcdPywCT1UF1AHYkEAKIznBCSDiuxlivxQrvinzEszUmgdM65sEq7WhiM5MUypyPJhnHUWASEqA4JJGDkZFL1jXCeO96zy85KBSopIwQcEVQ9CFyeC3h1Flw/7U3dptxoKUIrbv0Bt7uHPfnt5cZrzes6id9lW/pcMTHfZ3nXOqYdyuU42eLetPokqbYkWx1JdZSnvlIKir3HtggngEVRfFTtje4n71sZbbn5fcm+g/GXRWuWhbWZno818bBBnICFrPPA5KVduwJPwqGTpsmPn/CdM1L8T/dU/jJoGNpic3c7YgNQpSylbKRw05jPHwOCfhW7pM83923lj6nFFeaq6jxnpboZjtLecPZDaSonz7D7q3Mj0FFmRtL+HcWXouym5SVlIMdfsuuOZ9sr4zuHPHbA44obbrTHjjpN2Yq3Xl2VYbk0Qh+JcGFI6a/8AaGU4PcEkZGPfQcPHRjTF90wxcUttTZ0g7Lc9DIWt1XmAU53IwDn/AKHFB5kdZcYcU06hSHEKKVJUMFJHcEeVBZnh34JXTV0GDfXbgzAtrjilKUCesEIONyeMDJChknjGcHtXn9R19cdppEbmF9MMzEWlbX+k3WECffLrAssT" +
          "VemY8kRWk2eSlT8bbwrclO4k4IJBHGQeE1TGOlaxE7iUptMy18Txj0d4ktSbI1Mm2mdMbciGNMb6TyFKynhXKd3uGc5xx5V52fpcuGYycT+DZiy0tE1nhUGv/CK8+H0Bm4zZMWVEfkKYStjd7PGU7gQMEgK4GcY717nT9XXNOoYMmGaIxprT03VV8iWaAE+kSV7QV/RQAMlR+AAJ/CrsuWuKk3srrWbTqHofwl01M8NZ02whbF1v1yS2+41HWUx4TCCoBxxZTnKio4SE5OB5c15uXJGeItHEQ0Vr2cLkvAzGIHmn+tY+q8LsHMvOuu9G3DxK1Y1AQ/DtN5ixgBHluK6Mtnco9VlaUkkgkhSCARjzHJu+j88Yscz5j+8efLvU45tbXiVKXK3yLTcJNvlt9ORGdUy6j6qknBHzFe3S0WjcPPmNTqVmeBPh7bdX3CVNvUf0iFGUG0NEkBxwjJzjyAxx8apz5JrHDkOv9ojWt+0HrMaZ0vdDabUmIy6mJCShCUEjGCQMg5STjPmD50w1i1d2StHKQ6F1rbPEV42TU9piNTS0h1ttx1DyJKVA4UhQ7K4+j3/qBC1Jp4lXpDPGPQMXQ9/YFtS4m3y2+o2lat2xQOFJyeT5H8atw5O6OU5hBYkV2dLYiMJ3PPuJaQPepRwP6mr9IzOo29TaC0Xp3TMhcSLb2lXBmO2tctxO5a9xWDgnsMp7D3irbV0xReb+W/uGAr7qvpyzZOJQvWfhjZdSWqdKj25tq6JaU4y6x7BcWASEqA4OcYyQTVV6QtxZbR6vNSgUqKSMEHBFZ3pJn4caaRfZgSYLc+VIc9HhsvKKWkrA3LecwQShtOCU/vFQHnVOW+nYja/n/BTTNvsvolwZVeJOwnrzDlCF4IBbZGGmwMnhKR8cnmsvtrTKVoiEVn+GNqmNqYtDbVvebwUskFcRw5zhTR4GefaThXOcnGKlGSYU0tPiVP66sca1zGn4cFy3oc3NPw3HN6o0hGAt" +
          "Gf3knIUlQ4KVitOK0z5WTGmnsFjl6kvEW0wen6RKXsSXDhKfeSRngCrXFqJ8PNTaE0bdnGZEZ65B6PLiehlazlteVAjaCcpJGB3Gc8VyfHDlt64S6R4sPP6IC7Aq1v6ulNANWwTWiUOdlFIK/bwPaCASo5AI7iuutLrLwT1BqFmwzBc4yXItmjQpCZRXvU8jcVrOAeVFfPOcjzoKOnwX7bNfhSUbH2FltafcQcUFneBHh7bdX3CTOvUf0iFGUG0NEkBxwjJzjyAxxnzrPnvNY1BEvQOrZ1l0HYmUtRGosdSkx40SK0B1nTylCQOMnB5P4mstd2nlK8K8dl2hy2sN63VaEyHslcZSgrBPISnJKlFIKQVDGTyAMgVbzHwqaqi8UdJ2zTlziyrGJHqme11GeshaSkgkKSN4CsefPkRWjFk7o5WI5prT8zVN8iWeAEmRKXtSVfRSO5J+AAq0XR4V2WJpRV1hHUNnuMgup6jUORuUzs3BW4HBHf8Aoa5E7ciYnwwfF+4oOv8AwvuEKWh+K5ckqSGl+ysB6OruPeFDy/zrrqU+NXhReNb6oTdYcyCxHRGbaCXlK3bgVE8BJGOR5+VB5wnwX7bNfhSUbH47hbWn3KBwaDooFAoFAoFAoFAoFAoFAoFAoJh4TsxHtZxvSuVIQtbCSBhTgHA+WT94FXYIibxtl6uZjHOkgVMg6l1G694gR7xo29bOna7rF3shvCykjcCQcdt3YpUSSMpNMk87mNGOsVjVZ243S/6w0qy2zrSFA1tpd32mbmhAWAgkAK3YKc+eFcknheBUojfEwqydkxxwt7w0/sxIs/pulG2kQZiuqoIJ4XjBBBJ2kdsV30R1bu1Lzp4gswWNa3lq3kmMmW4E8YCTuOQPgDkD4Vnltx77eVyXa4X6z+DOnf7JWUXd+Qwy08zgqCULT7ZwlQUfaODg8ZJJGK8eta2yz7SdPYmbRijshWVjiMvIRK8Mb6/bLk0N0qwTlkoccGN2" +
          "EryM8EZ57d081ovbXGWN/fCiI/klLdMar01f9QRrP4maMh27UanAlmYiOWkqVn2MnIWkkkYOSM8jGaotMxEzjtMx96db13EXrqUl8a0Np0bM3E7kKa2eZz1Ejv8AcTVfRzPtY/Xot6qP+OUH/ZxZZd8QlKdxuagurb/2spH+SlV7Tynf4g3u2a712qzXCVK0y5YJDiYc5zHQeeG0gqSpIHHsqBJAKTjPtA0NO+66hu2n3W7f4qaXtuo7UcNxbvDb2OqB7kLBACiBnaNhOM5IxXdJRCyvDuwaOgWNy76JuE6VbbhlRQ/JU4ltY8glXKFDODnngZzgVxFQPioG06+uyWgkJC0dhj2i2kq/+RNBeb131DYfB/T7mk7Mu6S3okRpxtDe/YhTftK2ggn2iBkdsknGK+drWls9vaTr/wCN1rTWkahCNN2lmXbW0eFGrJWktVsJKpunp7hSzIdBwvalYIKgRgE7jgJCgkkmvWmeffjcM34OmJrS0XrUTVj8VtFQbXfXcoE8NltL53HAUTggccK3KSTnGAa8zPivNe7BaZiPn/424rV3rJVZ/jqzHT4PXELBCmnI/R8+eskd/wDZKqdDMxeJhHqPEqf/AGdWmnNevqdxvRb3VN5+tvbH+RVWz6UmfZcfrmFHTR7yy/2fNQC+aj8Qnpb/AFbn62AcyMER0hSGR7iE7FD3+/vzDqK9laRHgrO5na47t/gD7qxdX8LR0/xPO/jbexY9VaClwVn1q3ciUtoJ3OMqUhKknHkc4555OPOu/Q1e6l4tHHH/AGs6+dWrr7/+kB8cEMt+KmoEMfQDrZPGPaLKCr/5E17XSz/xxDzcnldnga1DZ0nbjCIIWCtw45LhPtZ+4jH4Cqsu+6dqonl5G19e5Oo9a3u6y1FT0ia6rk52pCiEp+4JAH4VrrERGoT2lPg5LdmSLnp9npemPMGdbFL+kiYzhaQk9xuCecdwnFQyajlFenjfOtF+8KbNegvLspxl+GtK" +
          "eVBxBUUnzA29/ikCqMMTW+kt8Kl8KWYbuso/pawkttuOM57FwD/oNx+8CvSwRE35Zerm0Y50su3eIPU1jGW1KiuNMMOwpVxD6UxumtTS23SSQkLGx0bCe+cZBqV59EMeOdbhM/7b2C7x1S4FxjyIyXFtdUOJSlSkHCtu4jcPinIPkTU63iFGTFb5O+36208bizbV3WGia/gNRy8hSnc5A27SQex+6o2tEu1x2iOYebPEFmDH1reWrccxky3AkYwEnccgfAHIHwrNLdj328p1oLUrWhmxd4sEXJKbTHQGQ90l9R2UtLmPZIPthsckYCay5eeJT3rlm3j9o7Ud/Umfa9KS5dlSFNqVbnF8OJwVBbimDxsUjgJT7wruAjBWPMp2nbQW7xd1OzNSpuyOR5DjhS2xOfcIkbidqE/3WcjKRncPj34RjrKqk7d+u5Ju9mm3O7xWoVxkR7U+WmUq4krbf6qSFAKR7CG8pyrGE8nNdxzzEQnE7cP2fLdAuutpcS4x2ZMdy2vJLLyQpLmVIBBB78E1pGx8SNAy7eRp3TGpVtM3KU0yYsqWvpwkkOKS0cZOFkDbxn2MZOeTiAxPAHV131DPsLd1srsu3sIfd3ynCnC+yR7Gc9u4A5HPIp6OrO0Bb79rq3Wxd311cmkQWVRlQoE0oVMLLqk9fqA5UgpKUkgckZyDUfKPxcwrrxPZZja7urLGemhTY5USc9JG4knknOST51JJfXgkmBC0VCkx1oSylJdfcPGF5O7J+GCPuArDl33TEuR5VJ4oeOs3XWr7fM0I3c2UWhp0NqWwlwrKuFOhvCsDAwCeQPdkipRi7I5RzWmddrdeDljuA1pd7hNQpLYbS5l1ALinVpzgrIKlYBVk7u5AASOK7lniIrLvCaftFMQFaAhvSTtlpmpTHITkqJSdwPuGBn7wKjg33LJ8K8/ZvQ0rxDWpzG5EB1Tf+1uQP8iqtqLH8QP2fLdpeI0/aL5dAVOFKxILawEhtSs5" +
          "9gDlP9cAE9+RGiIiPCpfTW29PWKVJfekLauspTjRcVkNhEUjBBBGfaGQR28q6PTukPH7R2oYcK1PXOW1dJMlTDTUmM5lZW6Q2nIKwOCkcqOPMnvQU74rBtPiBdw0AE72+31umjd/XNBE6BQKBQKBQKBQKBQKBQKBQKDJts961z486Ora9HcS6g/EHPyrsTqdwjasWjUvUUA6T8U9OejviPNbKUuKQF4ejrIPPvBHI9x+Iq68xZhxxbH5VZG0VrzwkvGbK+9qLTDpJdhlWVpSe4COfbwfpJGFY5A4FIi1Z35WTal414lYuptf2fR2n332XGWrk7H60aAU7HlqI9kqRjKQOMkjjB91SvaIhTStpnUvMi1rcWVuOKcUTkrV3UfefjWd6S9vBHXsZ+yDS851LcqMpRiFRx1EKOSkH3g549xryeswTFu+r0elyxMdkuvxB8K4uqJouNqe9WXtIB6yPZQ8oY2leBkEY4UOR7jxVGLPMcW5h3P03fzSdSkPhTO1YiQ7p3XNkffLKN0S5uNpeSsDgoW4nIyRyCrBODnnFdyViI3W39E8fM6vCBeOOsot1mostveDrUZ0rkOJOUlwJ2hHxxkk/HHn219Fhmu7WZuryd0xFUE0Pqh3R2qIN5bClJYXh1Ce621DCh9+CcfHFegxvSGooNi8RbGwpQblwZAK2XEn2mlY+kk+Sh7vwI8qComYeuvBi4PQWmVaw0e9gyYXT6ym2llXKkcls+yvnltXOeeAh3a3fW2gtH6MVqaxxIttgXBO4MR2w2p50ZGzpjgLSQpJHGCDntRx5culweutwkzpBy9IdW6s5zgqUVYz5gZwPgBXIchbnhh46N6ctlr05dLet1htwtKmpf5abJyn2Me1gkjuMADGe1eX1PQza05KtePPqIrKzfFXwFs/iUgXWA+LNf2j1G5rSTtdIxjqJGM9hhQ5HxxiudNnmI1PMI3pG0P0Td9badZlWTxNtT8uNAZcfj3gp9IQtDaS" +
          "SFKAPO0Egqwo9iMmsnW0rbVsFtfdvTX09prxkjaD+J/jO54iWeNao9rdt0ZuR6QsLkby5hJCQQAAPpE4yece6vS6bo5xW7plky5u+NIhorVD2jdSw70y31QwohxrOOogjCk5+48fHFaeowxmpNJVUvNZ2uvw0hwtf32frXSL7mltStqCZ8VeZcKUlX0dyfYODs8tpB557nz8sWx6x35j0+a3i3vV8p7dL9r5qUi2uWO3rW5ILLdyTv8ARgkNbuopsKKwCr2e/c9/Oqc9cfbu0rcM2ieFS6um2vQetIN51Ow/qy+9MSWEqKY8WGAohGxOFnIKTjyyNx9o5rnRRbLjmuLiPylZ1ExS0TfmVR326vXy8TbpIUVPTHlvrOSeVEnH3DOB8AK9qlIrGoYLTtaf7P8AryDYZsizXaWiNHfUHY7jhwkLxgpJ7DPB544NVZ6TPMIxpBf2hfC1/RWpXtQwVpk6fvchb0d9CgQ06olSmjjy7lJ93nkGpYr90al2WV+znYmG9Q3DUtxLTcS2RyhDzpCUIcc4zuOAMICgf9ofjXmv3RqFdb93hm+K2qbbeJUC02GSp+zW1tQaUDlDjq1blqB/eA9kA9vpYPerMVf4pTQq2z3rXPjzo6tr0dxLiD8Qc4Pwq+J1O4RtWLRqV2xPDnTXiTa5cu16lmMTn3FykKbUlaorjnSJ3p4USC1gEFPClAVbbU+Get7UnmGXM8AtI4QXPTuuUjrOtPlHVXgZUceZOT386nXHEwpv1FqozftH6c8OJrt1OoZT0iIhuTa7N1fbTIRwFkjJ2HndwAcqyTUL6jwsrktaNTCpnHFuLK3HFOKPJWruo+8/GqGxNvDLVTum7o3Ljuo9LjZCGHFhCZbC8B1neeEHKUOJJ4ygj941XkrsekY+sdH3G0OSrLIgsJbQt16MlCWnmiPpbm+CDnPlyexNY+2++U769EJ1BqrTFpfbkXH0K4SY6urGjAIcdQvGQoZ/w+2dxwBiu13P" +
          "hTWswpPXF+F6uan0y25S3z6RIcZA6ZeUANiT+8ltCW0BXY4UfM1rx00m1+ldSS9J3yPdYbjqHGspV01BKilQwQCQQDg+YPOOKtE503Ag65sOpW7TY/Q7ooNKL8m6PS1PrUtSySXAnar2TyO+7n4hEYGgPEqbKatbFgc9LirKn31F1HpIUrcUvO7ghaT279hwe9BZ/jTOsOidWW6JbdOLjzYMNpTEyDcFRuincvahLexSCB7ROU87yCD58mPkjNfkpe5T37rPfnSV735DinXFYxlROT+Hu+FdSbuzXy9SdPvaStl2YtrU+U2px157pJCCCFAr8k52E45IB8iQaclP4kL1mfD07ozw5sPh1pOPCs6I0h1xtJk3FCRvmLA+kTz7OSrCckJBx7yct7zaeVk60xBJjW11+VJdaYjtcqWtQSlI+JPArkxM+FURpSXjZruJrC9xWbVLVItkJrahaT/duOKOVKT7wBtGe3Cua04aa5lZtEdF6pk6M1JDvUZO9TCiFt5x1EEYUn5H51oF46P8Q1+J8a6MSbKzCEdCEbTJ64d6gX3yhOMbfj3oIv8As06S0/rDQNwh3uzxpxYuynELfbB25ba4B7/u8/A/Ggy/FuNo7w21xapdu0FbXJTbIltuMyjGQle5QH90lCkHG3IOBg/hQU3dri5drlKuDxPVkuqeV8Co5x9wzgfdQYlAoFAoFAoFAoFAoFAoFAoFBINLaXYv0e5z7hcjbbZbGkOSJCWC8vK1hCEpRkZJJ94wAaCZxfCe6afuSWEal9AvEh6Qi0ojtqxMDLYXuKwR0woKATkHnvjvXduTWJ8pG3I1Pq+1QIELW0RclMiDHuC4cfBYEo+zteCsLUgfSSnaQUnk4OJ+0lTHT1idoq74Rh66LjsXW6zYwhenB1m2ofelDqhshlDT6w6QVZUSsFIzkVXtdFYjxCC6lsqtOaguFnXJalKhPrYLzX0VFJx+HxHkcikup1C8HJr8tuHbb62bxFci" +
          "esGC0ptMIPp3JWHMnftGN2AME8ZrkxE+XYnXhKNOuammXjT8O16lttztl439K4XJkMOICHA2tPTLgK1glJCQolW4dhnGW/R47fcvr1V6sdFx1frWztNydSsWx+7LlM2+BDiqQmb0BlYW5vKmwfoAZOTnPHNdp0lK/eW6m9vKE6i8OVWWzS5Qu6JU+1piquUIMFAjB9OUbV5IXgkBXAwT5960xGmfctTpXS7F9Yuc+4XE222WxpDkiQlgvLytYQhKUAjJJPvGADXRY9h0VqPRU1UBnU7cedNekIt0PoF1mcGWwveVE/3e4KATwTnvjvQbW1xtUs6qdmwtQRFXt9UCHdoqoai1BRICNi0ZXhZRxu7YKj3zQae+aIuOrr+pV51fc5MNm3emNz5EWOlpRL6WtjW2R0hlSsn20kbcEZoKs1FaFWC+TrWsSQqK8po+kshpzjzKApQH4KP30E5ieDUuTKbhW+9tKu8ZyJ6wYLKkJhB9O5Kw5k79vG7AGD2zQWHZNcaustmTef7XwrlpdEYuC4zrWpT4WHQz0ukhxJJ3KCslfbnPlWOejpPidLPa2dOqW9a3+0XZi66gTG6TkqO3As9vbUZzKGkOFYLjyXNqkuDhAUQASRXMfQ46TueVluotMaVjqnw1TpvTEe8C4Spb624q5DKIrYbil5oOBK1h4rB5wCpsAkHBraztNpbS7F+Yuc+4XI222WxpDkiQlgvLytYQhKUAjJJPvGADQWTpfSGqPDy5uRrdqtuDcrg6+3AiJj9Vm4pZbC9yiT/dhQWAk4JyT271Tlwxk8pVtNfCbHVmv7uhm0Q7pYVXiKqKm5JVAWn0VMhG4L39QpXt43AJGD2zWa/QUtMblZXPavhXFz0Hc9cykajXqGbebS7GK0zGrcVSNyXQ10G4yVd9ytwAIG0lR54rThw1xV7awhfJN53KtL1b02m7zICJAkpjvKaDwbU3vwcZ2qAUk+8EZFXIJ5H8F5M59NvhXll26MLi" +
          "C5RlsFCIaX07goLyd4SMBWAME8ZoNpY0v6Ujx57GuGlaWlRnHkLlxNy3VodDamkRlLyVhSkqyFY28ntiq7Y4kctR+HV8ud0XCveqkruMh+S1a4aWSWZJZbC1HuA0Tu2gFJOcg9s1KKVhyI14Q+6aTsEfRw1FC1NKlPrkJjJiv27o9VzaFOBK+qrIQFJycfvJ99SdYGldLsX1i5z7hcvVtstjSHJEhLJeXlawhCUoBGSSfeMAGgmcTwoulguaWE6l9AvEh6Qi0ojtqxMDLYXuKwR0woKATkHJ747025NYnykF9k6rk2gQHtZRIsqCqIm7q9GLJiIkDKVdYE7wnKQraEnJ86n3ypjp673KKp8JzMmN9G8zpkZ63+skNt21a7g4nrdLiNvyck7t27lOT8Kh+K6IiEI1LZVac1BcLOqS1KVCfWwXmvoqKTj8D7x5HIrjqbx/BeROfTb4V5ZdurC4guMZbBQiGl9O4KC8nftGN2AMHtmujLtmjI9ugjUJvUKdpVMVTnpky1B1xK+t0ukGVKyDuUFcLA28/CoWpsaq7+HFxYTqqVJn2xpuwJSoNxumkyd6mglSWUkFCClxKt5T3wnJOSFaRBtr7loSNH0zJvMTUMW4SYIjKnx2kEoaL4JSlDoJDihjCgAMEHk4NTGBpXS7F9Yuc+4XI222WxpDkiQlgvLytYQhKUAjJJPvGADQWDYtAX7RVxcixtSMxLnPdfat8VMcuNXFLKAsKUon+7CgvCcgnJPbvQTaJe9dTFJtNuu1j9btLiJuLaoLg9DS+gqSpK+oQ5tyAQEjnAGaCuNQaZf1VdIV8u+r5M+FdY5VElG3qMqQtt3pFluOFdwTu4VjBJ78UEB1LZF6a1BcLM5JZkrhPrYU6ycpWUnGfh8R5HIoJvH8FpM59NvhXlh26sLiC4xlsFCIaX07goLyd4SMBWAME8ZoN/pmNdtK2w3y360cVpD0cuqfdhFauoHg10wwV8K3EKyFfR5+FV2x" +
          "VsNHqnSWpbi5qqde9QR3kWBKVJaS8kmRvW2EqQyCChBS6Fbyn3J5OSJVpEeBqdQ+G5stnmSxd0yrhbUxV3KH0Sn0cPpBRtcyd+CQFcDBPnUhqdK6XYvrFzn3C4m22y2NIckSEsF5eVrCEJSgEZJJ94wAaCwbFoC/aKuTkaNqVmJc57r7VvjJjlxq4JYQHApSif7sKC8J4JyT270G59c6k0dYpUXTLOnWrnFXEVcLfb7QppTa5KR09hC9rislCT7I5wORQR7WGiLhcrm7dNUaxEthm1x50uWzH63SU48plLTSEqAUkKSfaBSO5xyMhXmq9OStI6inWOYpC34bmwrQCAsEApUAeRkEHB99BqaBQKBQKBQKBQKBQKBQKBQKCQaU1QxYmLlAuNuNytdzaQ3Ijpf6K8oWFoUleFYII9xyCaCawvFO7ainGSjTJnXaK7IdtbsdxQRBS6gI2qRtPUCQkFJJGD3z2qFsla/FOkq0tbxDczYdxl2m1RonhvJEe2dNSYarq25GfUOHHHGUtpUpaxuG7dkZGOBiqo6rH81v1e6NzPENFrgOaTlaUkwbGGS0YSpikSkrLwdK+sUeagBt2YwB581dW0W5iVU1mPMIZq3Uj2rdRTb3IYbYclKB6bZJCQlISkZPJOEjJPc5PnUkUyY8Z5MJ9FwhWVlu6vriG5SVvlaJqWE7QkN4HT3DG7BOSOMUHBOopTd40vNgaeTbbTp98SY0KVcEpW8ou9RZLqwnO4gDITwAO/nVOWsLIxTLstmrLnpuzsLe0+ibItrkpy3XBiWFtwy+nCgsICgvB9pOSnBPmOK7XLWScdoarUHiQb5ZZcRFpTGuFzTFTcpvXKhJDCcI2t4ARkhKlcnJHGO1WK2q0rqhiwsXKBcLcbla7m0huRHS/wBFeULC0KSvarBBHuOQTQS3/TFMuUszX7A3IukV2Q5a3mnlJTBS82EFJRg9QJCQU5Iwe+e1cm0R5diJnw5va8mSWFOK0jHk" +
          "SppietlvP9RE5DCdqUhsAdPOAVEE8gEY7VD2lUvZy1UrXdnWxHssrRw9Sw2VoYiuTFektOLcC1OB7Z3OAnGzG3481OJifCMxMeUZ1TqKRqvUEy8yWm2XJKwQ23na2lKQlKRnk4SkDJ91dcTSP40SYb6J8KystXZ9cQ3GSt8rRNSwnalIbwOnuGN2CcntimxuLZc7rdrYmyQ9CyP7KrjFoQXJ+x1Sy8HuqH1JHO4AfRxt4781RbqcdfVdXBe3o43fUF/sVyf1JdtBhm7ocdXEntOKDcdK0dNKXAAQ5sSBtyU/HNSrmpbxKNsVq+YQ6465hvael2q2afYtb1yEcT3m3ipDvR5Tsbx/d5VhSuVZPbA4q1WwdK6oYsLFygXC2m5Wy5tIbkR0vlleULC0KSvCsEEe45BNBNIfindtQzzJRpkz7tFdkOWt2O4oJgpebCNqkBJ3hISCkkjBznPao2vWvxSlWlreISCNddcRCi62/RiU3N9cRVykGUHBNSwnaEhoct7h9LBOT2xVMdVj+a36vf5ItJ8SFWZlemXNMS4Fg9GVHctqpqkSN5eDpc6xRnO4AY2428fGrq2i3MSqtWazqYQvVmo39W6jnXuQ02y5Lc3dNBJCAAEgZPJOAMk9zzUkUyY8aJMJ9FwhWZlq6vriKuUlb5WialhO0JDeB09wxuwTkjjFBm2LXUWO9F9E0Q+YVviuNW5HrEB2K66ve4+HFtEFfYJO0bQOOeaDoVr16xNoc/sxL60F2S7a5UqeXlxVvoAcLiggB47srGduCec0EIvOofWlnslqbjGOzamHG/p7us4t1S1OdhgkFKcc8IHPuDI0rqhixMXKBcbabla7m0huRHS/0V5QsLQpK9qsEEe45BNBKnfGl+XIM+ZZWXblFdkOWt9D5QiEHmwjaUYPUCQkFOSMHvntQcJPiat2L6Q7paO7Inqii6OSHStu4Ijp2hIbwNmfZKiCeQCMdq53QPjnivDXaBp3+zzqbAIv" +
          "o4ZFwPpQPW6oPXKMbQRjZsxj4810RDVupH9W6im3uQy2w5KUD00EkJCUhKRk8k4SMk9zk+dBMmPGiRBfRcIVmZaur64huUlb5WiYlhO1KQjA6YUMbsE5I4xQfI3iExLgKsEbSritLiMWlwfTiHAvrB7q+kFHByAMbcbeO/NNOTMNNctdS5Vz1RMm25KXb/FEYISspTGQl1pacZB3AJZCfLvnNd0RMS7tT65sl80zDskHT022CGhAaCLkFMFwYC3VtBkFbihkbirIz7hiuOtVpXVDFiYucC4W43K2XNpDciOl/oryhYWhSV4Vggj3HIJFBLf9MUy5SjNfsLci5xXZDlreaeUlMEPNhG0oweoEhIKckYPfPauTaI8uxEz4fZGv5zzaXU6aAuEtyG5cn0zVAzBFACNiUYU0SQlRUlROQCMdqj7SqXZLEu3ig3dZTUa9WKXNgxWemymVcVqnNOFwLLvpJRnccBONuNoA7jNSiYnwjMTHlE9W6je1bqSffH2G47kxzf028kJAAAGTyTgDJPc5PnXXEyY8aJMJ9FwhWZlq6vriKuUlb5WiYlhO0JDeB09wxuwTkjjFB2xtb+l271CxpF06XVGLXoBnEOlwvB7qh8o77gBjbjbx35oNNdtXXN6bqe5zrWB/aCKmKktr/u46UutLTg4O7CWQnGR3znyoGoPEj15ZpcVFpRGuFzTFRcpvXKxJDCcI2t4ARkhKlcnJHGKDVaV1SxYWLlAuFtNytdzaQ3Ijpf6K8oWFoUle1WCCPccgmgl7fi9Pu80y3NPJl3WK7IctbrLykpgpeQEFJRg9QJCQU5Iwe+e1cm0R5d0yJOu9SQmVS7dYW4F7miOJs5bqHxJDDexO1hQwkngq+lkgEYqHtau9ssB7xbkG4W92bZlw3INs9XlVrkerniepvKgppAwg4A6ZCkj2iME5qcWieYlyYmPKF6n1DK1Xf5t6mhCXpbm8oR9FAxhKRnnASAOfdXXGroFAoFAo" +
          "FAoFAoFAoFAoFAoNrpbT8jVN/h2iNw5Jc2lX1U9yfwGaryZIx17pTx0m9u2Frx/EjRGj7XcbZb4spv1Q96PJX0Rlx3cU5J8+UmvNtgy5JibT5b65cdI1ENHaP2g7fA9FkOzpTylqb9JjqhpSlCT9PaoHOR5e+pz0UyjHUxHlMNYas0d4nm2Wr0Kc3NuLCnoUtTGAghKjgqz7kHI+6q8dcmLdt8QlN8eXjXlQ8+E7bpr8N8YdYcU2ofEHFerW0WjcPOtXU6lOvDTRa73NYIUELUnruO4BMdncUpIB/fWpKgD5BKj3waydTm7fDVgw9zK1h4n6W0RcX7LabKi6SWiUSpBdCT1OygVkKKlDAz5Z+ORVWLp73jutOluXNSs9tYSzQOvNF+LMly2vWlVlvQSTHW0QFKGMnatOMnCeUkdgfjVeTFkxe95hPHlpl93Wla690ubHPkoUlLb8dxKHkoACXEqGUPJHkFAKBHkpKvhWzp8vdHLJnx9soxBhuT5bUZr6TisZ9w8zWi1u2NqKxudJuIDFti9JpAASMlXmqsU2m08tcViI4RSBeFpubjjUp0OPFCE7m04Ue2Fe4fdWicfCmL8pVcoiL5ACpMcx5KCU5I7KHuPmKpreazwttWLQgjjamnFNrGFJOD99bImJ8Mkrn8FvDmNIt41TdWEvBSyIjSxkDHBXjz57V5vWdRMT2Vlv6XDEx3WhtvEPXz2kHOjAtblwlqaS6EN/uJKiAcDkjg5x8Kz4cEZObSvy5uziIRnws8Wrfd9fS13eFK9LukUMvqUgBiMlpvcrIJJ2kpOSe3Hxq7L09qU3WVOPN3W96GH4y6Bi6cmIutsb6UWQspcZHZtfJ49wPuq/pOom3u28q+pwxX3qoPpfT0nVN+h2iLw5JXgq8kp7k/gM1qyZIpXulmx0m9u2HpeLp21aPtTcCE20whAyt04BWR3Uo14l73yTueXrVrXHHDotGqWEzXYUGM7cXIzIefLCk4QlRISO" +
          "SMqO04Hw+6uTjnXLvtI8Q12tXtMeIr3qoOR3Ja2EyYsoDCkoUE4A9/Pf4H3ji/Ha+L3vRXeKZJ0853CC7bpz8N8YdYcU2r7wcV69bRaNw8u0anUs2Hp96TB9OW+ywzyQXCRkDuaki2y9TORUCWmEtcFatiXs4JPPYfOgyV62ttwjOwil9hT7Zb6jgG1JIwCcH30EdudjetrLb6nG3W1nAUjPFBgMtF55toEArUEgn4nFBNbHYbVCeAmKS9J9kgL+iMnA4+8edU2tMuw6tYXGLHcRHysSUDqNhA7Z4wfhx/lSkeqMuiHaLfqiOt6GTHeQdp9ngn4im5rPLqLSGjHfdZUQVNrKDj3g4q2J2Nvp23Rn0uy5qQWWyEgKOAT8f6fOrK13yqvafEJbKkQYluU8emIqAUkIHHfGMD4nFdhGYmZR21XSBKX6ufBdQpZDRcRwR5Z/HNImJ4JrMcwwdSWpFtloLKSll1OQM5wR3H+XzqMwspO45a+DEcny24zX0nDj7veartbtjaysbnSZpYhWttMVtTaV8E5I3HPYn76xzM25lr1FeIa663ONDLftqTMa9tG1Ocg8YPwNTpSZRveIZ831fqqCp5j6SDtCynBSrHb7qjE2xyTEXhCXG1NOKbUMKSSk/eK2RO2aY1w3GnWGESQ9NZVs2ktrUPYyO+fka64lbMthLLkjqJU02CpRBzgYz/lQay16ntbbz0Pcsxn1AtBbfAJJyPu7fOgjl5jIamurjsONxirCCQQCfPH45oOiBCcuEtqK1je4cZPYDzNRveKxuXYjc6TvTNra0/1mpExovv7TsBwMZIGM/E1ktfvWxHa+6zu0SEltlTq0TUJLrO1OcHkDPwJFSiky5E6aZ6CjWCkSYL6UONDpuIdBGPMHj7zUcUzi92yV9X5hGH2Vx33GXBhbaihQ+I4rZE7jah110KBQKBQKBQKBQKBQKBQKBQWb+zyWf7fnq43iE70s/Wynt/u7qxddv2bX0fxo" +
          "hqMw4rGr7iw+l6a3fsuRlo9lKUvrKSfeCc/KpUiYmsSqisVi0/gjka6aduL9wv19ZUuU6+UotzA2o2KQQFA/Aj3/APSrLVvERWpFqTM2snmirzKVqzw+s6ykxkw/SE+z7QUpLwPPuIAqjqKe5ayzHM99Yj72v8Si2dc3UNfRC0D8emnP9c1d0m/ZRv8AXKHUfaTpbXg4JAiXJTIj5DcHaF9+n6Mjtjy6nW/HNYer1w29NxvSutXWiwwnLtp1+1x3tRPvPLjy1YAKHCXAsqxwUpVjHmUj31djtbi++Ga9a19z+JLNBWGw6vu9huGjbU3a3LLIS5dXThBKggpLQx9I5Oc9viajltalZrfna7FWLTE09GP42LfFxX1Vx0r9VjIQCc/9qb28nzx1Pma50X6/u51XhXmjdnrobu/TVt+/j/pmtuf4WTF5Sm4/4Ln3GskeWlW9t/8AEYn/AKyP+YVvt4Y6+VqTj7H4V57arm87fWkjZ23D54Gf61uxb7Y2x5Pi4eqtB9H/AEc2DoY2ehN5x9bHtf8AyzXiZ/tJ29bDrsjSi/Ea2XHVfiDejZZzrNys0WOiM0hzZ1s+0sA/733Z71uwXrWkRLHlib5LRX005aLia2u2vbfpW6Xhl6OlpEu4tMMNDY0N2W1KCQeRtScfXx8almyVindEGPHab9srG8b1Np0fNK87t7QR9/UT/wBM1k6P7WP16NPU69nKBfs8hn+356mN4hO9LP1sp7f7u6t3Xb7GTpNd6vfFzxFuOtdSTG1vutwIzzjLMcKwjYlWASPM8Z5qXT4Ip5QzZptPDKd8XE22ZAn6YtSbRJS4HJqUEdOQB3QRjkHnngjPFcr00amLcuzn53VfcDRtrkCDrO2GUhMlht5louqIbZWgKITn6IG8+z2G3GKw3yzHuWbK44+OFK+JGz+21zCFbgFoBP8ArdNO7+ua9HpZn2Ub/XLB1H2ktk9BgS9KRPSV7EIaCgvOMK8/ma0KUcXK6ltR" +
          "blOs+jtr3pG/nPPn+JoO1rSUh9tLiI4UhQyD1O4oO6XAdt9gfQ+VAb0htBVuA5Hb+tBpoH/fo3/qp/zFcnw5Kw0x4y2Qp1xbbj2xobDyog5HHng8/OqNu1a6bAYmSVuzIu6Q1/dqWfouDyI+HNdidRw5aXW2wiy3GA7BHTEp8MONA+ypJ88e8U3uHYRO5f8Aicz/ANw5/wAxq2vgSqxsMyLU20kHaoZV792c/wCdaaxHay2me6WQ9HZfZ6J3yYktw7iOCFpPJ+4lP/8As1XCyZ0xndPQOmoto6C0e0lxJwUkedTmsQhF5YV1mJn6VhyZJ/7QteE4H0iCQT/TNVStiNTqGPozZ66G7v01bfv4/wCmaoz/AAtOLy316jsrUlSlqQtwpbGOdxBykY+8k1npMr7RDHh2qLcX3HZkcl9OEE59n7xXZvMRqHIrEzy+z4TVhuEMwsoakq6bjIPB44UBXdzas7NdsxpF7yUm6SNvbcPngZ/rWjFvtjbPk+JO7W20vT8NIAU2pnBH39/65qxBrkMIHpCW9z7KyI76M+0OMZH3A80Gz/snZ1Ryn0RKcA4UD7Q475oItcJKn9PqQ84XVNSS0hw91gHg/LNB80Xs9cK3Yz0VbfvyP+maz9T8CzH5TOdFjOgOOuKaU4UsAp7qyeB8+az45lO3LokWqPdXy9cIu6SwAzv/AHVj6QKfn/nUsl5rHBWsTLVLiM2C4wX4GW/Sn0xnGc8KSf3sfD/rUMN5yRPcnkrFZ4R/VWz+0M3p9tw+e0Z/rmtuL4YZreWpqxwoFAoFAoFAoFAoFAoFAoFBtdKagkaVv8O8RuVxnNxT9dPYj8Rmq8uOL17ZTx3mlu6Fox/C/R2rbVdLhbbtc1IvL4lSkFxveysKUraBs45We+fKvOv1GSkxuPDdXDjvE6ny4Wz9mTSc76d1vic9sONf/wBdc+v5PlCUdFT5tvqfQ+lPDB+03oXObIuNsiiLDiLWj++xvwVYSD++rJ47" +
          "CuVvkzcTHBalMXPqo24THbhOelvLK3HXFOKJ55UST+GSa9atYiNQ82Z3zKd+GWtFWWaykAKcCegtskAyGclSQCf3kKUogeYUR3xWPqsHdHDT0+Xt8pRqzS+k9e7rwicqPNSjDqkLwvCO6VNq7EcjyPHfisVZyV930ar1pee5K9GWnRfg5bZSIMxUqbKQlteFpcffKCtX0U4AxvVzjsnk8Uy2yZpjcaSpWmKOJUzr/VDl9uMhaylTjrgWsoOUoABSlpJ8wkEknzUo+6t/TYu2GLNk2i8GYuBLakt/SbOce8eYrTavdGlFbanaaquDNxhKeYVkFJynzSfcaxTWazqWuLRMcIJbY73rCKek5gPIJO08e0K12tGvLLWs7WHqG6sW6P7agXSPZbHcn9KyUpNpabXiIV4tanFqWo5UolRPxNb4jTJM7XP4LeI0eNbhpa5uhrasqiOrVhODyUE+XPI++vM6zp5me+rd02aNdtkR1H4qjS2pp8b1I+y/6e64866Padb6nGzP7qkJR8OKnTpu6vlG2bttvS4vCCy25hq7aybBZauuxTfVAHTbSn2j7+V7v5RWPNebRFI9GrFWImb/ADVl4z64jX+Yi2210rix1lS3EnhxeNvHvAyfxPwrb0eCa+9Zk6rL3aiEF0rqGRpW/wAK8RuXIzm4pz9NPYj8RmteXHF69ss2O/ZbuYGutFyHLjIvtgYeuFonOrfSWEb1RSo5LbiRynBJGcYIxzUKZIiNX4lPJTc7rzDG0R4Wal1tdGY0e3SI8QrAflvtlDbSecnn6R4PA88du9dyZ6Uje3KYbWnWnrXWV+tHh7peJBLu9cdhLEaPkb3AlIAz+A5NePjx2yW29S960jTypcZjlwnvy3TucecU4s+8k5P+de5WsVjUPItbunbIbuxMFuC+yl9ltRUkKURjP3d6kik8XTVr3hXoycggjJJFBIZT3oltkPpCctNKUkHtkDgUFd3a/v3VtDa20tpQd2EnuaDX" +
          "MuFl5DoGShQUPwNckSRWo0P+gPtoKXYr29bRPC04OcH3+776q7SGddL4qcgNwGJAecwApbZSGxnuSfxrlY05MMIXOHaZAkOPruM1tO1BURsb9/au6mXUafdU++68rG5xalnHvJz/ANatiNDcabuzUEusyFlDa+Uqx9FVWVtpXem+YbW0XlEO2tRZLTvUaRgKbTvSoeWCPOlZRtG3UovS23Hp8tUOKsnDJASop+Pn+FSQjzw017nszHWmYiSmLGRsbHv95/yquZXUifViQZa4EtqS39Js5+8e6oWr3RqVlbanaT3OYLg3DnxAXUMuFTjaT7SRjnI94rLFe3cS0zbeph9Td1SGjHtyHFSVkDcpGA2PMq/rUYrEfE7Np9HbdEtWlaZk6WZkwJKWkkYCfuHl8TUoib8Q5MxXmUNWtTji3FHKlkqJ+JrXEa4ZpnfKTaXvqG2fV0lYSMktKPbnyrrjvhTvUTkpM1l7pLeU6l1CdySCfP3Gg2bQl3hL770l+328jCE8JWtOOVHPYH50ESvs2O50YMFITFjZwR2Ur3/Hz5+JoMKBNct8xqU1jc2c4PmPMVC9YtGpdidTwlTN4lX1liSzEKnIEpDzjaFfSRhXb48dqo7IpOvms7u5tZ+o0zWQza25CpSztG5ogN88lWe3nUbVj1lKs68I/cpi7LcWHJJM6ShG9BWdqEZyOAPPjzrmGvdXjiHck9s8o2+8uQ+484crcUVqPxJya2RGuFEztwrrhQKBQKBQKBQKBQKBQKBQKCT6Q0/a7jb71eb0ub6vtLTSlNQ1JS86txwISApQIAHJJwe2POgsON4ZxtK3iPa2r7dUXG8PSU2t6OUoaS220laC+nGVFW7aQkjGM89qhbHW0e9CVb2r4llXybdrdablCi6plxrjZvQfWMmQ2j0ciQBko2ILgDalgH6RIyQOAKo+qY131m+tItqGw2VvW67ddb1c7s27CiOxnGnUNrmvPNtK4cdG1tHtFQ3DsAO5" +
          "zV9cda8RCq17W8obrKwt6Y1XdbKy84+3CkrZQ462UKUAeCQf8+x7jg1NBYkHwbtNzuTlliXKezc7WuEbk84EKZUh5G5ZZAAIKMge0Tu78UHY1YbMnTY1mqVdZGn0RSkRZKWHZgdD4a2BakFARhQVnb8PjVVsVZWRlmGfcvD1iNObsUq7zBLvbslNtXEabZZCGm0uIVIQE5UVlQScEbcZ57UrhrBOW0oLctJ2JehXdQ2mXcXnYb8eM+47sLTzjiFKWEoSN7QQRgKWcL8vdVulaE0HNp91hW5pxSD70nFRmsT5Si0x4Zfry4hGwSlD4gDPzxXPZ1d75YbrrjyytxalqPdSjk1KIiPCMzM+XEV1xbsHwbtNzuTlliXKezc7WuEbk84EllaHkbllkAAgoyB7RO7vxTQ7kWS0K0y3rF2Vc5mnWGCpuJMQw/LQ+JAaAStaCgJwoLyE58vjVU4o9OPwWRln15bu/wCmJkiaxp+66lur794dkptQYCG4zaGm0uNl5AHJUVBOAQE4zz2qNenpHolOe0q5umktPDRL18t1wuLj8RcZpUiQ2ERprriSXGmAQFZaxyTnIGcDIzepa7SGnrXcbfebzelzfV9paaUpqGpKXXVuOBCQFKBAA5JOD2x50FhxvDKNpW8R7WzfLo3cbw7KTa3o5SlpLbbaVoL6SCSVFQBCSMYzz2qFsdbeYSrea+JSGBBvNxmO2CFqi4RrjbTC9ZvlprpONvI3LLQCQoKRkAbid3fiqZ6SkrfrN0PVpvSt+EfUl4v9yZtM6G8tpFwmoRJMlt9topKw0vckoVv9lBIwfdmrqY614iFdr2tzKu9XWRWnNS3C1GO5HEZ3ahDjyXjsIBSd6UpCgQQQQBwe1TQaigzY16nxEhLUlYSOwOCB86BMvM+ekpkSnFoP7nZPyFBhUCgUHf6dKLAY9Id6X1d3FRisDo7dqkFAoO6LNkwlFUd5bZPfB4NHJrEuDrrj6yt1anFnkqUcmuzM" +
          "kViPDhXHSg5tPusK3NOKQfek4rk1ifLsWmPDMF9uIThMpSc8EpAB/wAqh7OEvaSw3XnH1lbq1LUe6lHJNTisR4RmZny4V1woO9U2SuP6Op9wtcewTkcUH164S32ktOyHVtoACUFXsgD4UGPQKDujS5ENzqRnltL96DiozWJ8u702C9VXhxvpmaoD3hKQfnioTirLsWmGsdecfWXHXFOLPdSjkmp1rFY1DkzM+XCpOFAoFAoFAoFAoFAoFAoFAoFButNaplaZVLS3Fhzos1oNSYc1ClsvAKCkkhKknIUkEEEfImg3n+l3US/SXJCIEiU66+7HlusnqwS8gIc6JBASCkAAEHGMjB5oMG8+Il2vlmNrfYgt9UMJlS2mil+YGU7Wg6okg7R7gM4BOTQfWvEKeJjr8m3Wqay9CjQXYkllSmloYQlLauFBQV7AJIUO54wcUGm1Bfp2przKvFxWhcqUrcvYkJSAAAEgDsAAAPgKCSjxc1G0iKqMmDGlsuR3HprTJ60zoJ2tB4kkKAHGABnzzQfP9Klz39EWmyi1ejGMbP0F+iFJc6u7bv3bt4Cs7vLHbig5/wCl7US/SXH0QJEp1196PLdZPVgqeQEOdEggJBSAACDjHGDzQYN18RLpdrK/a1xLbH9LDImSY7BS9MDQ/u+ockccH2QnJGTmgi1AoFAoFBNR4uajaRFVGTBjS2XI7j01pk9aZ0E7Wg8SSFADjAAz55oPh8VLnv6ItNlFq9GMY2gML9EKS51d23fu3bwFZ3eWO3FBy/0u6iX6S5IRAkynXX3Y8t1kl2CXkBDnRIICQUgAAg4xkYPNBjal8Q3dUWmNbpWnrHH9EYbjR5EdL6XGW0kHCQXSgZ5ydvOSe/NBrNNaplaZVLS3FhTok1oNSYc1ClsvAKCkkhKknIUkEEEf1NBvP9Luol+lOSEQJEp1191iW4yerBLyAhzokEBIKQAAQcYyMHmg+Dxc1E0iKqMmDGlsuR3HprTJ60zo" +
          "J2tB4kkKAHGABnzzQcV+KNwWtLKrLYja0sFhNqMZXoyQXOoVAb94Vv5zu+Hbigjd9vc3Ud3lXa4uByVKXvWUpCQPIAAdgAAAPcBQYFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFB//2Q==" },
        { "social", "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" },
        { "clan", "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" +
          "VxAydENF3yR+WmDJRMjhTLSfTeRrtX9KRqRqffpQaKOJ+Yt3C9XBF9kJlX1r0bi4lCAZKNNNCNug6dNRpQa7fEDJ2oljhouzoYsDxftqPTR/yyyrcVD6evUa9daC1f8AEjxY/wCsZX/rsf8A4oKdMzO/3DHm8dlXJx20tylTUxihIAeVrqvUDXU7j01060GS55zkl5xu341cLs/JtFtVuiRnAkhk6EdFabiAFEAE9BQYpmYX2fjULGZNwW5Z4Dqno0UoSEtrOupBA1P7x9z96CGoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoFAoJG2X+daWy3FWhIKt+pTqQf4/yqO+dbT3Kzjyr5R61bz+b3qU8t6Q+h51wlS1uJ3KUT9yT715/BVLHkNYjqGO45heLshxE2QHy6kIUtY1UQBoBqfwAK+xjWJ7eLc3S1ZpP1LW5bvPbZPjUqozqtGRrhtwlR56ora1OoYKj6aFkAFQTroCQACf0FAmWjI7jIVJmxp8p9QAU68orWoAADUk69AAP4Cg2bHEyHH7iJ8S2Ol4MvMjek6AONKbJ6EHUBZI/UCgtkniBnkl9cj9kMsydVKaeZaUhUdamfRK0aK6KIK1a9fqWT+NAxNZ1nrUmBM/Zwdmw3WHVSXW1LclFpLiEh3VWigUOFJ6DUAfzD8fzfPHlOtpt62YLzUht2A16gYcU8ta1OFO/XeFLBB16bE/ig2YPEDMLc+qQxjEEOvy0TpSvTdHzLyUrTuIDmidfUUTsCep1oKvfG71ebs1ckY/8kpsIAaZU6tJKTrqS4tSv9dOlBKC/wCTPXK8y7hjUS5M3iX89IhymllpL4KiFo2rCgRvUP3uoOh1oNtObZqoOuyLFEkziuQ5HmuRz6sP1k7VhvRQTpp0AUDt+2lBHzb3mE+3S7c/bVqiSYMWCWtFlLaY4QELSCrQL0RoT/3K6DWg2eZcoIjOqxmAqeyY3qXB" +
          "UdRkSEsKSptKzu0H7iASkBSgnqaDK9l2WMGW5YcdaxyTNeS9Ik2xT6XHSkqVtJW4rROqtSB+B+KDLz3myZUx5qxxmW5sOTCejpZV6ZS+444pYBUSFpU6spIPTXTqCdQo3LV57bJ8aBy1ee2yfGgctXntsnxoHLV57bJ8aBy1ee2yfGgctXntsnxoHLV57bJ8aBy1ee2yfGgctXntsnxoHLV57bJ8aBy1ee2yfGgctXntsnxoHLV57bJ8aBy1ee2yfGgctXntsnxoHLV57bJ8aBy1ee2yfGgctXntsnxoHLV57bJ8aBy1ee2yfGgctXntsnxoHLV57bJ8aBy1ee2yfGgctXntsnxoHLV57bJ8aBy1ee2yfGgctXntsnxoHLV57bJ8aBy1ee2yfGgctXntsnxoHLV57bJ8aBy1ee2yfGgctXntsnxoHLV57bJ8aBy1ee2yfGgctXntsnxoHLV57bJ8aBy1ee2yfGgctXntsnxoHLV57bJ8aBy1ee2yfGgctXntsnxoHLV57bJ8aBy1ee2yfGgctXntsnxoHLV57bJ8aBy1ee2yfGgctXntsnxoHLV57bJ8aBy1ee2yfGgctXntsnxoHLV57bJ8aBy1ee2yfGgctXntsnxoHLd57bJ8aD//2Q==" },
        { "music", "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" },
        { "district", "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" },
        { "loading", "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" },
        { "map", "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" },
        { "mission", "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" },
        { "menu", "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" },
        { "weapons", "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" },
        { "locker", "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" },
        { "market", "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" },
        { "itemweapon", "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" },
        { "itemvehicle", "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" },
        { "itemmod", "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" },
        { "chat1", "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" },
        { "chat2", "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" },
        { "tutorial", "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" },
        { "login", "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" },
        { "reload", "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" },
        { "scoreboard", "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" },
        { "tutorialhud", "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" },
    };

    static readonly Dictionary<string, VisualReference> VisualReferences = new Dictionary<string, VisualReference>(StringComparer.OrdinalIgnoreCase)
    {
        { "menu.ArmasStore", new VisualReference { Asset = "menu", Example = "Armas Marketplace", Caption = "Главное меню APB", Mark = new Rectangle(4, 67, 255, 16) } },
        { "menu.Lobby", new VisualReference { Asset = "menu", Example = "Return to Lobby", Caption = "Главное меню APB", Mark = new Rectangle(4, 103, 255, 16) } },
        { "menu.Options", new VisualReference { Asset = "menu", Example = "Options", Caption = "Главное меню APB", Mark = new Rectangle(4, 121, 255, 16) } },
        { "menu.MusicPlayback", new VisualReference { Asset = "menu", Example = "Music Player", Caption = "Главное меню APB", Mark = new Rectangle(4, 139, 255, 16) } },
        { "menu.Social", new VisualReference { Asset = "menu", Example = "Groups & Friends", Caption = "Главное меню APB", Mark = new Rectangle(4, 157, 255, 16) } },
        { "menu.DistrictMap", new VisualReference { Asset = "menu", Example = "Map", Caption = "Главное меню APB", Mark = new Rectangle(4, 193, 255, 16) } },
        { "menu.CityMap", new VisualReference { Asset = "menu", Example = "District Select", Caption = "Главное меню APB", Mark = new Rectangle(4, 211, 255, 16) } },
        { "menu.ProvingGroundsChallengesUI", new VisualReference { Asset = "menu", Example = "Challenges Scoreboard", Caption = "Главное меню APB", Mark = new Rectangle(4, 229, 255, 16) } },
        { "menu.Scoreboard", new VisualReference { Asset = "menu", Example = "Scoreboard", Caption = "Главное меню APB", Mark = new Rectangle(4, 247, 255, 16), SecondaryAsset = "scoreboard" } },
        { "menu.Leaderboard", new VisualReference { Asset = "menu", Example = "Leaderboards", Caption = "Главное меню APB", Mark = new Rectangle(4, 265, 255, 16) } },
        { "menu.UnPledge", new VisualReference { Asset = "menu", Example = "Un-pledge Contact", Caption = "Главное меню APB", Mark = new Rectangle(4, 283, 255, 16) } },
        { "menu.EnableLFG", new VisualReference { Asset = "menu", Example = "Find me a group", Caption = "Главное меню APB", Mark = new Rectangle(4, 319, 255, 16) } },
        { "menu.Disable_LFG", new VisualReference { Asset = "menu", Example = "Manual grouping", Caption = "Главное меню APB", Mark = new Rectangle(4, 337, 255, 16) } },
        { "menu.Deployment", new VisualReference { Asset = "menu", Example = "Inventory", Caption = "Главное меню APB", Mark = new Rectangle(4, 373, 255, 16) } },
        { "menu.Inventory", new VisualReference { Asset = "menu", Example = "Locker", Caption = "Главное меню APB", Mark = new Rectangle(4, 391, 255, 16) } },
        { "menu.CharacterInfo", new VisualReference { Asset = "menu", Example = "Character Info", Caption = "Главное меню APB", Mark = new Rectangle(4, 427, 255, 16) } },
        { "menu.TeamManagement", new VisualReference { Asset = "menu", Example = "Clan Management", Caption = "Главное меню APB", Mark = new Rectangle(4, 445, 255, 16) } },
        { "menu.FullChat", new VisualReference { Asset = "menu", Example = "Full Chat", Caption = "Главное меню APB", Mark = new Rectangle(4, 481, 255, 16) } },
        { "menu.ChatChannelCommands", new VisualReference { Asset = "menu", Example = "Chat Channels", Caption = "Главное меню APB", Mark = new Rectangle(4, 499, 255, 16) } },
        { "menu.ConsoleCommands", new VisualReference { Asset = "menu", Example = "Console Commands", Caption = "Главное меню APB", Mark = new Rectangle(4, 517, 255, 16) } },
        { "menu.EmoteCommands", new VisualReference { Asset = "menu", Example = "Emote Commands", Caption = "Главное меню APB", Mark = new Rectangle(4, 535, 255, 16) } },
        { "menu.ReportPlayer", new VisualReference { Asset = "menu", Example = "Report Player", Caption = "Главное меню APB", Mark = new Rectangle(4, 553, 255, 16) } },
        { "menu.BugReport", new VisualReference { Asset = "menu", Example = "Bug Reporter", Caption = "Главное меню APB", Mark = new Rectangle(4, 589, 255, 16) } },
        { "menu.AccountManagement", new VisualReference { Asset = "menu", Example = "Account", Caption = "Главное меню APB", Mark = new Rectangle(4, 607, 255, 16) } },
        { "menu.Help", new VisualReference { Asset = "menu", Example = "Help", Caption = "Главное меню APB", Mark = new Rectangle(4, 625, 255, 16) } },
        { "menu.KnowledgeBase", new VisualReference { Asset = "menu", Example = "Knowledge Base", Caption = "Главное меню APB", Mark = new Rectangle(4, 643, 255, 16) } },
        { "menu.Support", new VisualReference { Asset = "menu", Example = "Support", Caption = "Главное меню APB", Mark = new Rectangle(4, 661, 255, 16) } },
        { "weapon.AssaultRifle", new VisualReference { Asset = "weapons", Example = "Assault Rifles", Caption = "Выбор основного оружия", Mark = new Rectangle(2, 52, 263, 19) } },
        { "weapon.Explosives", new VisualReference { Asset = "weapons", Example = "Explosive Weapons", Caption = "Выбор основного оружия", Mark = new Rectangle(2, 76, 263, 19) } },
        { "weapon.SniperRifle", new VisualReference { Asset = "weapons", Example = "High-velocity Rifles", Caption = "Выбор основного оружия", Mark = new Rectangle(2, 100, 263, 19) } },
        { "weapon.CrowdControl", new VisualReference { Asset = "weapons", Example = "Less than Lethal", Caption = "Выбор основного оружия", Mark = new Rectangle(2, 124, 263, 19) } },
        { "weapon.HeavyMachineGun", new VisualReference { Asset = "weapons", Example = "Light Machine Guns", Caption = "Выбор основного оружия", Mark = new Rectangle(2, 148, 263, 19) } },
        { "weapon.SemiAutoRifle", new VisualReference { Asset = "weapons", Example = "Rifles", Caption = "Выбор основного оружия", Mark = new Rectangle(2, 172, 263, 19) } },
        { "weapon.Shotgun", new VisualReference { Asset = "weapons", Example = "Shotguns", Caption = "Выбор основного оружия", Mark = new Rectangle(2, 196, 263, 19) } },
        { "weapon.SubMachineGun", new VisualReference { Asset = "weapons", Example = "Sub-machine Guns", Caption = "Выбор основного оружия", Mark = new Rectangle(2, 220, 263, 19) } },
        { "weapon.Christmas", new VisualReference { Asset = "weapons", Example = "Christmas", Caption = "Выбор оружия; сезонный пункт не показан", Mark = new Rectangle(0, 0, 0, 0) } },
        { "inventory.Clothing", new VisualReference { Asset = "locker", Example = "Clothing", Caption = "Фильтры шкафчика", Mark = new Rectangle(2, 27, 262, 18) } },
        { "inventory.FnMod", new VisualReference { Asset = "locker", Example = "Modifications", Caption = "Фильтры шкафчика", Mark = new Rectangle(2, 99, 262, 18) } },
        { "inventory.Song", new VisualReference { Asset = "locker", Example = "Songs", Caption = "Фильтры шкафчика", Mark = new Rectangle(2, 123, 262, 18) } },
        { "inventory.Symbol", new VisualReference { Asset = "locker", Example = "Symbols", Caption = "Фильтры шкафчика", Mark = new Rectangle(2, 147, 262, 18) } },
        { "inventory.Theme", new VisualReference { Asset = "locker", Example = "Themes", Caption = "Фильтры шкафчика", Mark = new Rectangle(2, 171, 262, 18) } },
        { "inventory.Vehicle", new VisualReference { Asset = "locker", Example = "Vehicles", Caption = "Фильтры шкафчика", Mark = new Rectangle(2, 219, 262, 18) } },
        { "inventory.Weapon", new VisualReference { Asset = "locker", Example = "Weapons", Caption = "Фильтры шкафчика", Mark = new Rectangle(2, 243, 262, 18) } },
        { "inventory.Equipment", new VisualReference { Asset = "locker", Example = "Equipment Upgrades", Caption = "Фильтры шкафчика; здесь подпись Equipment", Mark = new Rectangle(2, 75, 262, 18) } },
        { "inventory.UsableToken", new VisualReference { Asset = "locker", Example = "Consumable Items", Caption = "Фильтры шкафчика; здесь подпись Usables", Mark = new Rectangle(2, 195, 262, 18) } },
        { "inventory.Capacity", new VisualReference { Asset = "locker", Example = "Capacity", Caption = "Контекст инвентаря; точная строка не показана", Mark = new Rectangle(0, 0, 0, 0) } },
        { "inventory.Character", new VisualReference { Asset = "locker", Example = "Character", Caption = "Контекст инвентаря; точная строка не показана", Mark = new Rectangle(0, 0, 0, 0) } },
        { "inventory.Instrument", new VisualReference { Asset = "locker", Example = "Instruments", Caption = "Контекст инвентаря; точная строка не показана", Mark = new Rectangle(0, 0, 0, 0) } },
        { "inventory.Outfit", new VisualReference { Asset = "locker", Example = "Outfits", Caption = "Контекст инвентаря; точная строка не показана", Mark = new Rectangle(0, 0, 0, 0) } },
        { "inventory.RewardPackage", new VisualReference { Asset = "locker", Example = "Package", Caption = "Контекст инвентаря; точная строка не показана", Mark = new Rectangle(0, 0, 0, 0) } },
        { "inventory.Unlock", new VisualReference { Asset = "locker", Example = "Unlocks", Caption = "Контекст инвентаря; точная строка не показана", Mark = new Rectangle(0, 0, 0, 0) } },
        { "market.time", new VisualReference { Asset = "market", Example = ">8h", Caption = "Marketplace: колонка Ends", Mark = new Rectangle(30, 38, 61, 24) } },
        { "item.LabelDescription", new VisualReference { Asset = "itemweapon", Example = "Description:", Caption = "Инвентарь: карточка оружия", Mark = new Rectangle(3, 209, 142, 17) } },
        { "item.LabelHealthDamage", new VisualReference { Asset = "itemweapon", Example = "Health Damage:", Caption = "Инвентарь: карточка оружия", Mark = new Rectangle(3, 272, 142, 17) } },
        { "item.LabelStaminaDamage", new VisualReference { Asset = "itemweapon", Example = "Stamina Damage:", Caption = "Инвентарь: карточка оружия", Mark = new Rectangle(3, 290, 142, 17) } },
        { "item.LabelHardDamage", new VisualReference { Asset = "itemweapon", Example = "Hard Damage:", Caption = "Инвентарь: карточка оружия", Mark = new Rectangle(3, 308, 142, 17) } },
        { "item.LabelFirearmRange", new VisualReference { Asset = "itemweapon", Example = "Effective Range:", Caption = "Инвентарь: карточка оружия", Mark = new Rectangle(3, 326, 142, 17) } },
        { "item.LabelFirearmRateOfFire", new VisualReference { Asset = "itemweapon", Example = "Rate of Fire:", Caption = "Инвентарь: карточка оружия", Mark = new Rectangle(3, 344, 142, 17) } },
        { "item.LabelReloadSpeed", new VisualReference { Asset = "itemweapon", Example = "Reload Speed:", Caption = "Инвентарь: карточка оружия", Mark = new Rectangle(3, 362, 142, 17) } },
        { "item.LabelMobility", new VisualReference { Asset = "itemweapon", Example = "Mobility:", Caption = "Инвентарь: карточка оружия", Mark = new Rectangle(3, 380, 142, 17) } },
        { "item.LabelClipsize", new VisualReference { Asset = "itemweapon", Example = "Clip Size:", Caption = "Инвентарь: карточка оружия", Mark = new Rectangle(3, 398, 142, 17) } },
        { "item.LabelAmmoCapacity", new VisualReference { Asset = "itemweapon", Example = "Ammo Capacity:", Caption = "Инвентарь: карточка оружия", Mark = new Rectangle(3, 416, 142, 17) } },
        { "item.LabelAmmoType", new VisualReference { Asset = "itemweapon", Example = "Ammo Type:", Caption = "Инвентарь: карточка оружия", Mark = new Rectangle(3, 434, 142, 17) } },
        { "item.LabelFiringType", new VisualReference { Asset = "itemweapon", Example = "Firing Type:", Caption = "Карточка предмета; точная строка не показана", Mark = new Rectangle(0, 0, 0, 0) } },
        { "item.LabelCustomisation", new VisualReference { Asset = "itemweapon", Example = "Customization:", Caption = "Карточка предмета; точная строка не показана", Mark = new Rectangle(0, 0, 0, 0) } },
        { "item.LabelDriveType", new VisualReference { Asset = "itemvehicle", Example = "Drive Type:", Caption = "Инвентарь: параметры транспорта", Mark = new Rectangle(3, 1, 142, 17) } },
        { "item.LabelAcceleration", new VisualReference { Asset = "itemvehicle", Example = "Acceleration:", Caption = "Инвентарь: параметры транспорта", Mark = new Rectangle(3, 19, 142, 17) } },
        { "item.LabelTopSpeed", new VisualReference { Asset = "itemvehicle", Example = "Speed:", Caption = "Инвентарь: параметры транспорта", Mark = new Rectangle(3, 37, 142, 17) } },
        { "item.LabelEffect", new VisualReference { Asset = "itemmod", Example = "Effect:", Caption = "Карточка модификации; здесь подпись Effects:", Mark = new Rectangle(3, 82, 141, 18) } },
        { "item.LabelDuration", new VisualReference { Asset = "itemmod", Example = "Duration:", Caption = "Карточка модификации", Mark = new Rectangle(3, 260, 141, 18) } },
        { "chat.Clan", new VisualReference { Asset = "chat1", Example = "Clan", Caption = "Канал в Chat Tab Options; подпись сообщения может отличаться", Mark = new Rectangle(5, 69, 190, 17) } },
        { "chat.District", new VisualReference { Asset = "chat1", Example = "District", Caption = "Канал в Chat Tab Options; подпись сообщения может отличаться", Mark = new Rectangle(5, 105, 190, 17) } },
        { "chat.Group", new VisualReference { Asset = "chat1", Example = "Group", Caption = "Канал в Chat Tab Options; подпись сообщения может отличаться", Mark = new Rectangle(5, 123, 190, 17) } },
        { "chat.Officer", new VisualReference { Asset = "chat1", Example = "Officer", Caption = "Канал в Chat Tab Options; подпись сообщения может отличаться", Mark = new Rectangle(5, 177, 190, 17) } },
        { "chat.Say", new VisualReference { Asset = "chat1", Example = "Say", Caption = "Канал в Chat Tab Options; подпись сообщения может отличаться", Mark = new Rectangle(5, 195, 190, 17) } },
        { "chat.Team", new VisualReference { Asset = "chat1", Example = "Team", Caption = "Канал в Chat Tab Options; подпись сообщения может отличаться", Mark = new Rectangle(5, 231, 190, 17) } },
        { "chat.Vehicle", new VisualReference { Asset = "chat2", Example = "Vehicle", Caption = "Канал в Chat Tab Options; подпись сообщения может отличаться", Mark = new Rectangle(3, 103, 190, 17) } },
        { "chat.Whisper", new VisualReference { Asset = "chat2", Example = "Whisper", Caption = "Канал в Chat Tab Options; подпись сообщения может отличаться", Mark = new Rectangle(3, 121, 190, 17) } },
        { "chat.Yell", new VisualReference { Asset = "chat2", Example = "Yell", Caption = "Канал в Chat Tab Options; подпись сообщения может отличаться", Mark = new Rectangle(3, 139, 190, 17) } },
        { "chat.Trade", new VisualReference { Asset = "chat2", Example = "Trade", Caption = "Канал в Chat Tab Options; подпись сообщения может отличаться", Mark = new Rectangle(3, 229, 190, 17) } },
        { "screen.tutorial", new VisualReference { Asset = "tutorial", Example = "TUTORIAL", Caption = "Окно обучения", Mark = new Rectangle(9, 24, 176, 35), SecondaryAsset = "tutorialhud" } },
        { "screen.login", new VisualReference { Asset = "login", Example = "APB RELOADED", Caption = "Контекст экрана входа; точный заголовок не показан", Mark = new Rectangle(0, 0, 0, 0) } },
        { "hud.reload", new VisualReference { Asset = "reload", Example = "RELOAD", Caption = "Игровой HUD: только предпросмотр", Mark = new Rectangle(220, 170, 59, 25) } },
        { "hud.reload2", new VisualReference { Asset = "reload", Example = "RELOAD!", Caption = "Контекст перезарядки; вариант RELOAD! не показан", Mark = new Rectangle(0, 0, 0, 0) } },
    };

    static Bitmap DrawVisualReference(VisualReference reference, bool compact)
    {
        byte[] bytes = Convert.FromBase64String(VisualReferenceImages[reference.Asset]);
        using (var stream = new MemoryStream(bytes))
        using (var source = Image.FromStream(stream))
        {
            Rectangle bounds = new Rectangle(0, 0, source.Width, source.Height);
            Rectangle view = bounds;
            if (compact && !reference.Mark.IsEmpty)
            {
                Rectangle area = reference.Mark;
                area.Inflate(42, 72);
                view = Rectangle.Intersect(bounds, area);
            }
            var result = new Bitmap(view.Width, view.Height);
            using (Graphics graphics = Graphics.FromImage(result))
            {
                graphics.DrawImage(source, new Rectangle(0, 0, result.Width, result.Height), view, GraphicsUnit.Pixel);
                if (!reference.Mark.IsEmpty)
                {
                    Rectangle mark = reference.Mark;
                    mark.Offset(-view.X, -view.Y);
                    using (var pen = new Pen(Color.FromArgb(255, 175, 40), 2))
                        graphics.DrawRectangle(pen, mark.X, mark.Y, mark.Width - 1, mark.Height - 1);
                }
            }
            return result;
        }
    }

    void ShowVisualReference(Form owner, VisualReference reference, string title)
    {
        using (var bitmap = DrawVisualReference(reference, false))
        using (var form = new Form())
        {
            form.Text = title + " — где в игре";
            form.StartPosition = FormStartPosition.CenterParent;
            form.ShowInTaskbar = false;
            form.BackColor = LookColor("back", look.Back);
            form.ForeColor = LookColor("text", look.Text);
            Rectangle screen = Screen.FromControl(owner).WorkingArea;
            form.ClientSize = new Size(Math.Min(screen.Width - 80, Math.Max(450, bitmap.Width + 30)),
                Math.Min(screen.Height - 90, Math.Max(240, bitmap.Height + 64)));
            var text = new Label { Dock = DockStyle.Top, Height = 42, Text = reference.Caption +
                (reference.Mark.IsEmpty ? " (контекст, точная строка не показана)" : " (выделенная область)"), TextAlign = ContentAlignment.MiddleCenter };
            var picture = new PictureBox { Dock = DockStyle.Fill, Image = bitmap, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Black };
            if (string.IsNullOrEmpty(reference.SecondaryAsset))
            {
                form.Controls.Add(picture); form.Controls.Add(text);
                form.ShowDialog(owner);
                picture.Image = null;
            }
            else
            {
                var other = new VisualReference { Asset = reference.SecondaryAsset, Mark = Rectangle.Empty };
                using (var secondBitmap = DrawVisualReference(other, false))
                {
                    var tabs = new TabControl { Dock = DockStyle.Fill };
                    var first = new TabPage("Место изменения");
                    var second = new TabPage("Дополнительный экран");
                    var secondPicture = new PictureBox { Dock = DockStyle.Fill, BackColor = Color.Black, Image = secondBitmap, SizeMode = PictureBoxSizeMode.Zoom };
                    first.Controls.Add(picture); second.Controls.Add(secondPicture); tabs.TabPages.Add(first); tabs.TabPages.Add(second);
                    form.Controls.Add(tabs); form.Controls.Add(text);
                    form.ClientSize = new Size(Math.Min(screen.Width - 80, Math.Max(form.ClientSize.Width, Math.Min(850, secondBitmap.Width + 30))), form.ClientSize.Height);
                    form.ShowDialog(owner);
                    picture.Image = null; secondPicture.Image = null;
                }
            }
        }
    }

    sealed class AuthorAppearance
    {
        public string Text = "", Rgb = "", ColorNote = "", FontNote = "";
        public readonly List<string> Icons = new List<string>();
        public bool MultipleColors, HasOtherMarkup;
    }

    sealed class AuthorField
    {
        public string Key, Caption, Original, Value;
        public AuthorAppearance Before, After;
        public bool Present, Known, Changed;
    }

    sealed class AuthorRowView
    {
        public readonly List<AuthorField> Fields = new List<AuthorField>();
        public int Changed, Present, Unknown;
    }

    sealed class AuthorDraftOption
    {
        public string Label = "", Color = "", IconId = "";
        public bool HasChange { get { return Label.Length > 0 || Color.Length > 0 || IconId.Length > 0; } }
    }

    static Dictionary<string, string> ReadAuthorValues(StreamReader reader)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var duplicates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string section = "", line;
        while ((line = reader.ReadLine()) != null)
        {
            string trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith(";") || trimmed.StartsWith("#") || trimmed.StartsWith("//")) continue;
            if (trimmed.StartsWith("[") && trimmed.EndsWith("]")) { section = trimmed.Substring(1, trimmed.Length - 2); continue; }
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string q = VisualTargetKey(section, line.Substring(0, eq).Trim());
            if (!duplicates.Add(q)) { result.Remove(q); continue; }
            result.Add(q, line.Substring(eq + 1));
        }
        return result;
    }

    static AuthorAppearance ParseAuthorAppearance(string value)
    {
        var info = new AuthorAppearance();
        if (value == null) return info;
        var regex = new System.Text.RegularExpressions.Regex(@"<(?:APB_Images|Images|hudicon|hudtexture):[A-Za-z0-9_.]+(?:;[^<>]*)?>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        foreach (System.Text.RegularExpressions.Match m in regex.Matches(value)) info.Icons.Add(m.Value);
        var colors = System.Text.RegularExpressions.Regex.Matches(value, @"<Color:R=([0-9.]+)\s+G=([0-9.]+)\s+B=([0-9.]+)(?:\s+[^<>]*)?>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var rgbs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (System.Text.RegularExpressions.Match m in colors)
        {
            double r, g, b;
            if (double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Float, inv, out r) &&
                double.TryParse(m.Groups[2].Value, System.Globalization.NumberStyles.Float, inv, out g) &&
                double.TryParse(m.Groups[3].Value, System.Globalization.NumberStyles.Float, inv, out b) && r >= 0 && r <= 1 && g >= 0 && g <= 1 && b >= 0 && b <= 1)
            {
                string hex = "#" + ((int)Math.Round(r * 255)).ToString("X2") + ((int)Math.Round(g * 255)).ToString("X2") + ((int)Math.Round(b * 255)).ToString("X2");
                if (info.Rgb.Length == 0) info.Rgb = hex;
                rgbs.Add(hex);
            }
        }
        info.MultipleColors = rgbs.Count > 1 || colors.Count > 1;
        var named = System.Text.RegularExpressions.Regex.Match(value, @"<col:([^<>]+)>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        info.ColorNote = info.Rgb.Length > 0 ? info.Rgb + (info.MultipleColors ? " (несколько цветов)" : "") : named.Success ? "Именованный: " + named.Groups[1].Value : "Исходный / не задан";
        var font = System.Text.RegularExpressions.Regex.Match(value, @"<Fonts?:([^<>]+)>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        info.FontNote = font.Success ? font.Groups[1].Value : "Исходный";
        // Presentation only; do not flatten source files or interpret any author data as code.
        info.Text = System.Text.RegularExpressions.Regex.Replace(value, @"</?[A-Za-z][^<>]*>", "").Replace("↵", "\r\n").Trim();
        info.HasOtherMarkup = System.Text.RegularExpressions.Regex.IsMatch(value, @"</?[A-Za-z][^<>]*>") && info.Text != value.Trim();
        return info;
    }

    static string AuthorFieldCaption(string key, int index, int count)
    {
        if (key.IndexOf("_DeployItemCat_", StringComparison.OrdinalIgnoreCase) >= 0) return "Экипировка";
        if (key.IndexOf("_JokerRewardSubCat_", StringComparison.OrdinalIgnoreCase) >= 0) return "Joker-каталог";
        if (key.IndexOf("_ItemSubCat_", StringComparison.OrdinalIgnoreCase) >= 0) return "Магазин";
        if (key.IndexOf("VeryShort", StringComparison.OrdinalIgnoreCase) >= 0) return "Очень короткий срок";
        if (key.IndexOf("VeryLong", StringComparison.OrdinalIgnoreCase) >= 0) return "Очень долгий срок";
        if (key.IndexOf("_Short_", StringComparison.OrdinalIgnoreCase) >= 0) return "Короткий срок";
        if (key.IndexOf("_Long_", StringComparison.OrdinalIgnoreCase) >= 0) return "Долгий срок";
        if (key.IndexOf("_Medium_", StringComparison.OrdinalIgnoreCase) >= 0) return "Средний срок";
        return count == 1 ? "Основная строка" : "Вариант " + (index + 1) + " из " + count;
    }

    Dictionary<string, AuthorRowView> LoadAuthorComparison(string style, List<VisualStyleItem> rows, out string error)
    {
        var result = new Dictionary<string, AuthorRowView>(StringComparer.OrdinalIgnoreCase);
        var stock = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        var author = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        var issues = new HashSet<string>();
        string archive = LocalizationStyleArchive(style);
        try
        {
            using (var zip = ZipFile.OpenRead(archive))
            {
                var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
                var duplicates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in zip.Entries)
                {
                    string name = Path.GetFileName(e.FullName);
                    if (!name.EndsWith(".GER", StringComparison.OrdinalIgnoreCase)) continue;
                    if (entries.ContainsKey(name)) { duplicates.Add(name); continue; }
                    entries.Add(name, e);
                }
                foreach (var row in rows)
                {
                    if (string.IsNullOrEmpty(row.FileName) || row.Keys == null) continue;
                    Dictionary<string, string> files, original;
                    if (!author.TryGetValue(row.FileName, out files))
                    {
                        files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        ZipArchiveEntry entry;
                        if (entries.TryGetValue(row.FileName, out entry) && !duplicates.Contains(row.FileName))
                        {
                            try
                            {
                                if (entry.Length > 8 * 1024 * 1024) throw new IOException("Файл слишком большой.");
                                using (var reader = new StreamReader(entry.Open(), Encoding.UTF8, true)) files = ReadAuthorValues(reader);
                            }
                            catch { issues.Add("Не удалось прочитать часть файлов автора."); }
                        }
                        author.Add(row.FileName, files);
                    }
                    if (!stock.TryGetValue(row.FileName, out original))
                    {
                        original = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        try
                        {
                            byte[] bytes = GameBackup.ReadVisualLocalizationReference(GamePath, Path.GetFileNameWithoutExtension(row.FileName) + ".INT");
                            using (var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, true)) original = ReadAuthorValues(reader);
                        }
                        catch { issues.Add("Часть оригинальных файлов не прочитана; сравнение для них не подтверждено."); }
                        stock.Add(row.FileName, original);
                    }
                    var data = new AuthorRowView();
                    for (int i = 0; i < row.Keys.Length; i++)
                    {
                        string key = row.Keys[i], a, b, q = VisualTargetKey(row.Section, key);
                        bool present = files.TryGetValue(q, out a), known = original.TryGetValue(q, out b);
                        var field = new AuthorField { Key = key, Caption = AuthorFieldCaption(key, i, row.Keys.Length), Original = b, Value = a,
                            Present = present, Known = known, Changed = present && known && !string.Equals(a, b, StringComparison.Ordinal),
                            Before = ParseAuthorAppearance(b), After = ParseAuthorAppearance(a) };
                        if (field.Present) data.Present++;
                        if (field.Changed) data.Changed++;
                        if (present && !known) data.Unknown++;
                        data.Fields.Add(field);
                    }
                    result[row.Id] = data;
                }
            }
        }
        catch (Exception ex) { issues.Add("Пакет автора недоступен: " + ex.Message); }
        error = string.Join(" ", new List<string>(issues).ToArray());
        return result;
    }

    static bool AuthorPlainOriginal(string value)
    {
        return !string.IsNullOrWhiteSpace(value) && !value.TrimStart().StartsWith("\"") && !System.Text.RegularExpressions.Regex.IsMatch(value, @"[<>]|%[A-Za-z0-9]|\{[0-9]+\}");
    }

    static AuthorDraftOption GetAuthorDraftOption(VisualStyleItem row, AuthorRowView data, VisualLocItem item, string style)
    {
        var option = new AuthorDraftOption();
        if (row == null || data == null || row.PreviewOnly || data.Changed == 0) return option;
        bool uniform = data.Present == data.Fields.Count && data.Unknown == 0 && data.Fields.Count > 0;
        string label = null, color = null;
        bool textDiff = false, colorDiff = false, textOK = uniform, colorOK = uniform;
        foreach (var field in data.Fields)
        {
            if (!field.Present || !field.Known || !AuthorPlainOriginal(field.Original)) { textOK = colorOK = false; continue; }
            string t = field.After.Text, c = field.After.Rgb;
            if (!SafeStyleText(t) || !AuthorPlainOriginal(t) || (label != null && label != t)) textOK = false;
            if (c.Length == 0 || field.After.MultipleColors || (color != null && color != c)) colorOK = false;
            if (t != field.Before.Text) textDiff = true;
            if (c != field.Before.Rgb) colorDiff = true;
            if (label == null) label = t;
            if (color == null) color = c;
        }
        if (row.Text && textOK && textDiff) option.Label = label ?? "";
        if (row.Color && colorOK && colorDiff) option.Color = color ?? "";
        if (item != null && !item.PreviewOnly)
        {
            // A single, exact, validated choice with the same author and complete matching coverage.
            // Differing icons in different variants require individual inspection, not guessing.
            VisualLocIcon candidate = null;
            foreach (var icon in item.Own)
            {
                string selectedAuthor = VisualIconAuthor(style);
                if (icon.Author != selectedAuthor || !LocalIconPatch.ValidTag(icon.Tag)) continue;
                bool fits = true;
                int matched = 0, changedIcons = 0;
                foreach (var field in data.Fields)
                {
                    bool covered = !item.ExactOnly || Array.IndexOf(icon.Keys, field.Key) >= 0;
                    bool authored = field.Present && field.After.Icons.Count == 1 && field.After.Icons[0] == icon.Tag;
                    if (covered != authored || (covered && (!field.Known || !AuthorPlainOriginal(field.Original)))) { fits = false; break; }
                    if (covered) { matched++; if (field.Before.Icons.Count != 1 || field.Before.Icons[0] != icon.Tag) changedIcons++; }
                }
                if (!fits || matched == 0 || changedIcons == 0) continue;
                if (candidate != null && candidate.Id != icon.Id) { candidate = null; break; }
                candidate = icon;
            }
            if (candidate != null) option.IconId = candidate.Id;
        }
        return option;
    }

    static int AuthorComparisonSelfTest()
    {
        var parsed = ParseAuthorAppearance("<Images:Menu.Gear;Resize=TRUE XL=16 YL=16><Color:R=1 G=0.5 B=0>Custom<Color:/>");
        if (parsed.Text != "Custom" || parsed.Rgb != "#FF8000" || parsed.Icons.Count != 1) throw new IOException("Проверка просмотра автора не пройдена.");
        using (var reader = new StreamReader(new MemoryStream(Encoding.UTF8.GetBytes("[A]\nKey=One\n[B]\nKey=Two\nDuplicate=1\nDuplicate=2\n"))))
        {
            var values = ReadAuthorValues(reader);
            if (values.Count != 2 || values["A|Key"] != "One" || values["B|Key"] != "Two" || values.ContainsKey("B|Duplicate")) throw new IOException("Проверка разделов набора автора не пройдена.");
        }
        var row = new VisualStyleItem { PreviewOnly = true };
        var data = new AuthorRowView { Changed = 1 };
        if (GetAuthorDraftOption(row, data, null, "altshadow").HasChange) throw new IOException("Просмотровый элемент ошибочно импортирован.");
        return 3;
    }

    void OpenLocalizationEditor()
    {
        var items = AllVisualLocItems();
        var rows = VisualStyleItems();
        var rowById = new Dictionary<string, VisualStyleItem>(StringComparer.OrdinalIgnoreCase);
        var iconById = new Dictionary<string, VisualLocItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows) rowById.Add(row.Id, row);
        foreach (var item in items)
        {
            iconById.Add(item.Id, item);
            if (!rowById.ContainsKey(item.Id))
            {
                var row = new VisualStyleItem { Id = item.Id, Group = item.Market ? "Торговая площадка" : "Меню и кнопки",
                    Title = item.Title, Example = item.Title, FileName = item.FileName, Section = Path.GetFileNameWithoutExtension(item.FileName), Keys = item.Keys, Text = false, Color = false };
                rows.Add(row);
                rowById.Add(row.Id, row);
            }
        }
        var groups = new List<string>();
        foreach (var row in rows) if (!groups.Contains(row.Group)) groups.Add(row.Group);
        string error;
        var pool = LoadVisualLocIcons(items, out error);
        var choices = DecodeVisualChoices(locIconChoices);
        var styles = DecodeVisualChoices(locStyleChoices);
        // Keep existing presets and migrate older drafts.
        if (choices.Count == 0)
            foreach (var item in items)
            {
                if (item.ExactOnly) continue;
                string old = item.Market ? locMarketStyle : locMenuStyle;
                foreach (var icon in item.Own)
                    if ((old == "altshadow" && icon.Author == "AltShadow") || (old == "writch" && icon.Author == "Writch")) choices[item.Id] = icon.Id;
            }
        var icons = new Dictionary<string, VisualLocIcon>(StringComparer.Ordinal);
        foreach (var icon in pool) icons[icon.Id] = icon;
        var stale = new List<string>();
        foreach (var pair in choices)
        {
            VisualLocItem item;
            VisualLocIcon icon;
            if (!iconById.TryGetValue(pair.Key, out item) || !icons.TryGetValue(pair.Value, out icon) || !VisualIconMatchesItem(item, icon))
                stale.Add(pair.Key);
        }
        foreach (string key in stale) choices.Remove(key);
        var invalid = new List<string>();
        foreach (var pair in styles)
        {
            try
            {
                VisualStyleItem row;
                string tag, color, label;
                LocalIconPatch.DecodeStyle(pair.Value, out tag, out color, out label);
                if (!rowById.TryGetValue(pair.Key, out row) || (!row.Text && label.Length > 0) || (!row.Color && color.Length > 0) ||
                    (label.Length > 0 && !SafeStyleText(label))) invalid.Add(pair.Key);
                else if (color.Length > 0) ColorTranslator.FromHtml(color);
            }
            catch (Exception) { invalid.Add(pair.Key); }
        }
        foreach (string key in invalid) styles.Remove(key);

        using (var dialog = new Form())
        {
            dialog.Text = "VibeConfig — визуальный редактор локализации";
            dialog.StartPosition = FormStartPosition.CenterParent;
            dialog.ClientSize = new Size(940, 660);
            dialog.MinimumSize = new Size(956, 700);
            dialog.ShowInTaskbar = false;
            dialog.BackColor = LookColor("back", look.Back);
            dialog.ForeColor = LookColor("text", look.Text);
            dialog.Font = new Font("Segoe UI", 10);
            Color bg = dialog.BackColor, ink = dialog.ForeColor, accent = LookColor("accent", look.Accent);

            var header = new Label { Left = 18, Top = 14, Width = 465, Height = 44,
                Text = "Свой набор или просмотр авторского конфига. Ваши настройки не меняются при переключении." };
            var authorMode = new SkinCombo { Left = 490, Top = 14, Width = 432, DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            string[] authorStyles = { "", "altshadow", "writch", "lazer-green", "lazer-dark", "lazer-grey", "original", "vanilla", "darkblue", "egirl", "enginefont", "greyscale", "turquoise" };
            authorMode.Items.AddRange(new object[] { "Мой набор (редактирование)", "AltShadow", "Writch", "Lazer — Green", "Lazer — Dark", "Lazer — Grey", "Flaws — Original", "Flaws — Vanilla", "Flaws — Dark Blue", "Flaws — E-girl", "Flaws — Engine Font", "Flaws — Greyscale", "Flaws — Turquoise" });
            authorMode.SelectedIndex = 0;
            var changedOnly = new CheckBox { Left = 490, Top = 42, Width = 432, Height = 18, Text = "Только отличия от оригинала", Checked = true, Visible = false, ForeColor = ink, BackColor = bg, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            var category = new SkinCombo { Left = 18, Top = 66, Width = 232, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (string group in groups) category.Items.Add(group);
            category.SelectedIndex = 0;
            var elementSearchLabel = new Label { Left = 18, Top = 107, Width = 55, Height = 23, Text = "Поиск:" };
            var elementSearch = new TextBox { Left = 76, Top = 104, Width = 174, Height = 26, BackColor = Skin.Field, ForeColor = ink };
            var elements = new ListBox { Left = 18, Top = 137, Width = 232, Height = 197, BackColor = bg, ForeColor = ink,
                BorderStyle = BorderStyle.FixedSingle, IntegralHeight = false, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left };
            var referenceTitle = new Label { Left = 18, Top = 342, Width = 232, Height = 23, Text = "Где в игре · увеличить", Anchor = AnchorStyles.Bottom | AnchorStyles.Left, Font = new Font("Segoe UI", 10, FontStyle.Bold) };
            var referencePicture = new PictureBox { Left = 18, Top = 367, Width = 232, Height = 155, BackColor = Skin.Card, SizeMode = PictureBoxSizeMode.Zoom, Cursor = Cursors.Hand, Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            var referenceCaption = new Label { Left = 18, Top = 526, Width = 232, Height = 44, Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            var target = new Label { Left = 270, Top = 65, Width = 490, Height = 29, Font = new Font("Segoe UI", 13, FontStyle.Bold) };
            var resetOne = new SkinButton { Left = 774, Top = 60, Width = 148, Height = 34, Text = "Сбросить элемент", Anchor = AnchorStyles.Top | AnchorStyles.Right };
            var before = new Label { Left = 270, Top = 100, Width = 300, Height = 64, ForeColor = ink, BackColor = Skin.Card,
                TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 12) };
            var after = new Label { Left = 580, Top = 100, Width = 342, Height = 64, ForeColor = ink, BackColor = Skin.Card,
                TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 12, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            var textLabel = new Label { Left = 270, Top = 177, Width = 652, Height = 23, Text = "Своя надпись (пусто — оригинальная)" };
            var input = new TextBox { Left = 270, Top = 201, Width = 652, Height = 29, MaxLength = 60, BackColor = Skin.Field, ForeColor = ink,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            var swatch = new Panel { Left = 270, Top = 240, Width = 42, Height = 33, BackColor = ink };
            var chooseColor = new SkinButton { Left = 322, Top = 239, Width = 210, Height = 35, Text = "Выбрать свой цвет" };
            var clearColor = new SkinButton { Left = 542, Top = 239, Width = 170, Height = 35, Text = "Исходный цвет" };
            var authorHelp = new SkinButton { Left = 722, Top = 239, Width = 200, Height = 35, Text = "Примеры авторов", Anchor = AnchorStyles.Top | AnchorStyles.Right };
            var note = new Label { Left = 270, Top = 280, Width = 652, Height = 39, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            var searchLabel = new Label { Left = 270, Top = 326, Width = 95, Height = 23, Text = "Ресурсы:" };
            var search = new TextBox { Left = 365, Top = 323, Width = 380, Height = 28, BackColor = Skin.Field, ForeColor = ink,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            var importIconImage = new SkinButton { Left = 755, Top = 320, Width = 167, Height = 35, Text = "Свой снимок", Enabled = false, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            var gallery = new FlowLayoutPanel { Left = 270, Top = 362, Width = 652, Height = 206, BackColor = bg,
                AutoScroll = true, WrapContents = true, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
            var statusLabel = new Label { Left = 18, Top = 579, Width = 904, Height = 25,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
            var save = new SkinButton { Left = 18, Top = 610, Width = 190, Height = 35, Anchor = AnchorStyles.Bottom | AnchorStyles.Left, Text = "Выбрать свой набор" };
            var check = new SkinButton { Left = 217, Top = 610, Width = 175, Height = 35, Anchor = AnchorStyles.Bottom | AnchorStyles.Left, Text = "Проверить изменения" };
            var reset = new SkinButton { Left = 399, Top = 610, Width = 140, Height = 35, Anchor = AnchorStyles.Bottom | AnchorStyles.Left, Text = "Сбросить всё" };
            var legacy = new SkinButton { Left = 546, Top = 610, Width = 180, Height = 35, Anchor = AnchorStyles.Bottom | AnchorStyles.Left, Text = "Готовый набор" };
            var cancel = new SkinButton { Left = 790, Top = 610, Width = 132, Height = 35, Anchor = AnchorStyles.Bottom | AnchorStyles.Right, Text = "Закрыть" };
            var authorPanel = new Panel { Left = 270, Top = 62, Width = 652, Height = 506, BackColor = bg, Visible = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
            var authorTitle = new Label { Left = 0, Top = 3, Width = 450, Height = 29, Font = new Font("Segoe UI", 13, FontStyle.Bold) };
            var copyAuthorItem = new SkinButton { Left = 476, Top = 0, Width = 176, Height = 34, Text = "В свой набор", Anchor = AnchorStyles.Top | AnchorStyles.Right };
            var authorVariant = new SkinCombo { Left = 0, Top = 39, Width = 652, DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            var originalLabel = new Label { Left = 0, Top = 75, Width = 300, Height = 24, Text = "ОРИГИНАЛ (INT)" };
            var authoredLabel = new Label { Left = 310, Top = 75, Width = 342, Height = 24, Text = "В НАБОРЕ АВТОРА" };
            var originalText = new TextBox { Left = 0, Top = 101, Width = 300, Height = 103, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Skin.Card, ForeColor = ink };
            var authoredText = new TextBox { Left = 310, Top = 101, Width = 342, Height = 103, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Skin.Card, ForeColor = ink, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            var compareSwatch = new Panel { Left = 0, Top = 214, Width = 42, Height = 34, BackColor = ink };
            var appearanceInfo = new Label { Left = 52, Top = 210, Width = 600, Height = 65, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            var authorIconTitle = new Label { Left = 0, Top = 276, Width = 652, Height = 23, Text = "Иконки, указанные в выбранной строке" };
            var authorIcons = new FlowLayoutPanel { Left = 0, Top = 301, Width = 652, Height = 160, BackColor = bg, AutoScroll = true, WrapContents = true, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
            var authorNote = new Label { Left = 0, Top = 467, Width = 652, Height = 38, Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
            authorPanel.Controls.AddRange(new Control[] { authorTitle, copyAuthorItem, authorVariant, originalLabel, authoredLabel, originalText, authoredText, compareSwatch, appearanceInfo, authorIconTitle, authorIcons, authorNote });
            var iconTips = new ToolTip { AutoPopDelay = 10000, InitialDelay = 350, ReshowDelay = 100 };
            dialog.FormClosed += (s, e) =>
            {
                foreach (FlowLayoutPanel panel in new[] { gallery, authorIcons })
                    foreach (Control control in panel.Controls)
                    {
                        Button b = control as Button;
                        if (b != null && b.Image != null) { Image picture = b.Image; b.Image = null; picture.Dispose(); }
                    }
                iconTips.Dispose();
            };
            var visible = new List<VisualStyleItem>();
            VisualStyleItem current = null;
            bool updating = false;
            string selectedColor = "";
            VisualReference displayedReference = null;
            var comparison = new Dictionary<string, AuthorRowView>(StringComparer.OrdinalIgnoreCase);
            string comparisonError = "";
            bool loadingAuthorRow = false;
            Func<bool> inspecting = () => authorMode.SelectedIndex > 0;
            Func<VisualStyleItem, AuthorRowView> getComparison = row =>
            {
                AuthorRowView view;
                return row != null && comparison.TryGetValue(row.Id, out view) ? view : null;
            };
            Func<VisualStyleItem, AuthorDraftOption> getOption = row =>
            {
                VisualLocItem item = null;
                if (row != null) iconById.TryGetValue(row.Id, out item);
                return GetAuthorDraftOption(row, getComparison(row), item, authorStyles[authorMode.SelectedIndex]);
            };
            Action<VisualStyleItem, AuthorDraftOption> copyOption = (row, opt) =>
            {
                if (!opt.HasChange || row.PreviewOnly) return;
                string old, oldIcon, oldColor = "", oldLabel = "";
                if (styles.TryGetValue(row.Id, out old)) LocalIconPatch.DecodeStyle(old, out oldIcon, out oldColor, out oldLabel);
                string color = opt.Color.Length > 0 ? opt.Color : oldColor;
                string label = opt.Label.Length > 0 ? opt.Label : oldLabel;
                if (color.Length > 0 || label.Length > 0) styles[row.Id] = LocalIconPatch.EncodeStyle("", color, label);
                if (opt.IconId.Length > 0) choices[row.Id] = opt.IconId;
            };
            referencePicture.Click += (s, e) => { if (displayedReference != null && current != null) ShowVisualReference(dialog, displayedReference, current.Title); };
            referenceTitle.Click += (s, e) => { if (displayedReference != null && current != null) ShowVisualReference(dialog, displayedReference, current.Title); };
            Action refreshReference = () =>
            {
                VisualReference found = ReferenceForVisualRow(current);
                if (object.ReferenceEquals(found, displayedReference)) return;
                Image old = referencePicture.Image;
                referencePicture.Image = null;
                if (old != null) old.Dispose();
                displayedReference = found;
                if (found == null) { referenceCaption.Text = "Скриншот пока недоступен."; return; }
                try { referencePicture.Image = DrawVisualReference(found, true); referenceCaption.Text = found.Caption; }
                catch (Exception) { referenceCaption.Text = "Не удалось загрузить пример."; }
            };
            dialog.FormClosed += (s, e) => { Image old = referencePicture.Image; referencePicture.Image = null; if (old != null) old.Dispose(); };

            Func<VisualStyleItem, string> listText = row =>
            {
                if (!inspecting()) return (choices.ContainsKey(row.Id) || styles.ContainsKey(row.Id) ? "✓  " : "    ") + row.Title;
                var view = getComparison(row);
                return (view != null && view.Changed > 0 ? "●  " : view != null && view.Unknown > 0 ? "?  " : "    ") + row.Title;
            };
            Action updateAuthorStatus = () =>
            {
                int changed = 0, unknown = 0;
                foreach (var view in comparison.Values) { if (view.Changed > 0) changed++; if (view.Unknown > 0) unknown++; }
                var mine = new HashSet<string>(choices.Keys, StringComparer.OrdinalIgnoreCase); mine.UnionWith(styles.Keys);
                statusLabel.Text = "Изменено в наборе: " + changed + " из " + rows.Count + "  •  Не подтверждено: " + unknown + "  •  Свой набор: " + mine.Count;
            };
            Action showAuthorField = () =>
            {
                if (!inspecting() || loadingAuthorRow) return;
                while (authorIcons.Controls.Count > 0)
                {
                    Control old = authorIcons.Controls[0]; iconTips.SetToolTip(old, null); authorIcons.Controls.RemoveAt(0);
                    Button b = old as Button;
                    if (b != null && b.Image != null) { Image picture = b.Image; b.Image = null; picture.Dispose(); }
                    old.Dispose();
                }
                var view = getComparison(current);
                if (view == null || authorVariant.SelectedIndex < 0 || authorVariant.SelectedIndex >= view.Fields.Count)
                {
                    originalText.Text = authoredText.Text = "Нет данных"; appearanceInfo.Text = "Выберите элемент."; compareSwatch.BackColor = ink;
                    copyAuthorItem.Enabled = false; authorNote.Text = ""; return;
                }
                var field = view.Fields[authorVariant.SelectedIndex];
                originalText.Text = field.Known ? (field.Before.Text.Length > 0 ? field.Before.Text : "(без текста)") : "Оригинал не прочитан";
                authoredText.Text = field.Present ? (field.After.Text.Length > 0 ? field.After.Text : "(без текста)") : "В этом наборе нет строки";
                authoredText.ForeColor = ink;
                originalText.ForeColor = ink;
                compareSwatch.BackColor = field.After.Rgb.Length > 0 ? ColorTranslator.FromHtml(field.After.Rgb) : ink;
                appearanceInfo.Text = !field.Present ? "В пакете не найдено переопределение строки." :
                    "Цвет: " + field.After.ColorNote + "  •  Иконок: " + field.After.Icons.Count + "\r\nШрифт: " + field.After.FontNote +
                    "\r\n" + (field.Changed ? "Изменено относительно INT" : field.Known ? "Совпадает с INT" : "Сравнение не подтверждено");
                foreach (string tag in field.After.Icons)
                {
                    var icon = new VisualLocIcon { Tag = tag, Caption = current.Title, Author = (string)authorMode.SelectedItem, Glyph = "◇" };
                    bool userImage;
                    var picture = DrawVisualIconCard(icon, ink, out userImage);
                    var card = new Button { Width = 205, Height = 121, Image = picture, TextImageRelation = TextImageRelation.ImageAboveText,
                        Text = VisualIconFriendlyName(icon) + "\r\n" + (userImage ? "Ваш снимок" : "Условный эскиз"), ImageAlign = ContentAlignment.MiddleCenter,
                        FlatStyle = FlatStyle.Flat, BackColor = Skin.Card, ForeColor = ink, Font = dialog.Font };
                    card.FlatAppearance.BorderColor = accent;
                    iconTips.SetToolTip(card, VisualIconResource(icon) + "\r\nРесурс указан в авторском наборе.");
                    card.Click += (s, e) => MessageBox.Show(dialog, VisualIconResource(icon), "Ресурс автора", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    authorIcons.Controls.Add(card);
                }
                if (field.After.Icons.Count == 0) authorIcons.Controls.Add(new Label { Width = 600, Height = 40, ForeColor = ink, Text = field.Present ? "В этой строке иконки не указаны." : "Нет строки в наборе." });
                AuthorDraftOption opt = getOption(current);
                copyAuthorItem.Enabled = opt.HasChange;
                authorNote.Text = current.PreviewOnly ? "Только просмотр: эту настройку нельзя перенести в игру." :
                    opt.HasChange ? "Можно перенести совместимые надпись, цвет или иконку. Сложное оформление останется только для просмотра." :
                    "Совместимых изменений для переноса не найдено. Оформление можно рассмотреть здесь.";
            };
            Action showAuthorRow = () =>
            {
                authorTitle.Text = current == null ? "Нет совпадений" : current.Title;
                loadingAuthorRow = true; authorVariant.Items.Clear();
                var view = getComparison(current);
                if (view != null)
                    foreach (var field in view.Fields) authorVariant.Items.Add((field.Changed ? "● " : "") + field.Caption + (field.Present ? "" : " (нет в пакете)"));
                int index = -1;
                if (view != null && view.Fields.Count > 0)
                {
                    index = view.Fields.FindIndex(f => f.Changed);
                    if (index < 0) index = 0;
                }
                authorVariant.SelectedIndex = index;
                loadingAuthorRow = false; showAuthorField(); updateAuthorStatus();
            };
            Func<bool> valid = () => inspecting() || current == null || !current.Text || input.Text.Length == 0 || SafeStyleText(input.Text);
            Action redraw = () =>
            {
                if (current == null) return;
                VisualLocItem iconItem;
                bool hasIcons = iconById.TryGetValue(current.Id, out iconItem) && (!iconItem.ExactOnly || iconItem.Own.Count > 0);
                VisualReference reference;
                string sample = VisualReferences.TryGetValue(current.Id, out reference) ? reference.Example : current.Example;
                string picked;
                VisualLocIcon icon;
                bool selectedIcon = choices.TryGetValue(current.Id, out picked) && icons.TryGetValue(picked, out icon);
                importIconImage.Enabled = selectedIcon;
                string prefix = selectedIcon ? "[" + VisualIconFriendlyName(icons[picked]) + "]  " : "";
                before.Text = "ДО\r\n" + sample;
                after.Text = "ПОСЛЕ\r\n" + prefix + (current.Text && input.Text.Length > 0 ? input.Text : sample);
                Color color = selectedColor.Length > 0 ? ColorTranslator.FromHtml(selectedColor) : ink;
                after.ForeColor = color; swatch.BackColor = color;
                bool ok = valid();
                note.Text = !ok ? "Исправьте надпись: обычный текст, без разметки и пробелов по краям." :
                    current.PreviewOnly ? "Только предпросмотр: этот элемент в игру не записывается." :
                    hasIcons && !current.Text && !current.Color ? "Для этого элемента доступен только выбор иконки; надпись сохраняется." :
                    !current.Color ? "Доступно изменение надписи; цвет пока не подтверждён." :
                    !current.Text ? "Доступно изменение цвета; исходное значение сохраняется." :
                    hasIcons ? "Выберите иконку, надпись и цвет независимо друг от друга." : "Доступны надпись и цвет. Иконки для этого элемента пока не подтверждены.";
                category.Enabled = elements.Enabled = elementSearch.Enabled = save.Enabled = check.Enabled = legacy.Enabled = authorMode.Enabled = ok;
                var selected = new HashSet<string>(choices.Keys, StringComparer.OrdinalIgnoreCase);
                selected.UnionWith(styles.Keys);
                statusLabel.Text = "Настроено: " + selected.Count + " из " + rows.Count + "  •  Предпросмотр, без записи в игру" +
                    (stale.Count + invalid.Count > 0 ? "  •  Некоторые старые варианты сброшены" : "");
                int index = elements.SelectedIndex;
                if (index >= 0 && index < visible.Count)
                {
                    bool previous = updating; updating = true;
                    if ((string)elements.Items[index] != listText(current)) elements.Items[index] = listText(current);
                    updating = previous;
                }
            };
            Action store = () =>
            {
                if (updating || current == null || inspecting()) return;
                if (valid())
                {
                    string label = current.Text ? input.Text : "";
                    string color = current.Color ? selectedColor : "";
                    if (label.Length == 0 && color.Length == 0) styles.Remove(current.Id);
                    else styles[current.Id] = LocalIconPatch.EncodeStyle("", color, label);
                }
                redraw();
            };
            Action rebuildGallery = null;
            rebuildGallery = () =>
            {
                gallery.SuspendLayout();
                try
                {
                    while (gallery.Controls.Count > 0)
                    {
                        Control old = gallery.Controls[0]; iconTips.SetToolTip(old, null); gallery.Controls.RemoveAt(0);
                        Button b = old as Button;
                        if (b != null && b.Image != null) { Image picture = b.Image; b.Image = null; picture.Dispose(); }
                        old.Dispose();
                    }
                    VisualLocItem item;
                    bool found = current != null && iconById.TryGetValue(current.Id, out item);
                    bool available = found && (!iconById[current.Id].ExactOnly || iconById[current.Id].Own.Count > 0);
                    search.Enabled = available;
                    if (!available)
                    {
                        string explanation = found ? "Иконки встречаются в авторских наборах, но отдельный совместимый ресурс для этой строки не найден: возможна сложная разметка или отсутствует пакет." : "В проверенном каталоге для этой строки нет отдельной иконки.";
                        gallery.Controls.Add(new Label { Width = 610, Height = 56, Text = explanation, ForeColor = ink });
                        return;
                    }
                    // Look up again after the availability check for C# 4 definite assignment.
                    item = iconById[current.Id];
                    string picked;
                    choices.TryGetValue(current.Id, out picked);
                    var none = new Button { Width = 145, Height = 78, Text = "—\r\nБез изменений", FlatStyle = FlatStyle.Flat, BackColor = Skin.Card, ForeColor = ink };
                    none.FlatAppearance.BorderColor = picked == null ? accent : Skin.Line;
                    none.FlatAppearance.BorderSize = picked == null ? 2 : 1;
                    none.Click += (s, e) => { choices.Remove(current.Id); redraw(); rebuildGallery(); };
                    gallery.Controls.Add(none);
                    foreach (var opt in pool)
                    {
                        if (!VisualIconMatchesItem(item, opt)) continue;
                        string q = search.Text.Trim();
                        string resource = VisualIconResourceLabel(opt);
                        if (q.Length != 0 && (opt.Caption + " " + opt.Author + " " + resource).IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        var icon = opt;
                        string coverage = item.ExactOnly ? " • " + icon.Keys.Length + "/" + item.Keys.Length + " строк" : "";
                        bool userImage;
                        Bitmap preview = DrawVisualIconCard(icon, ink, out userImage);
                        var button = new Button { Width = 205, Height = 122, Text = VisualIconFriendlyName(icon) + "\r\n" + icon.Author + coverage + "\r\n" + (userImage ? "Ваш снимок" : "Условный эскиз"),
                            Image = preview, TextImageRelation = TextImageRelation.ImageAboveText, ImageAlign = ContentAlignment.MiddleCenter,
                            FlatStyle = FlatStyle.Flat, BackColor = Skin.Card, ForeColor = ink, Font = dialog.Font, UseVisualStyleBackColor = false };
                        iconTips.SetToolTip(button, "Ресурс APB: " + VisualIconResource(icon) + "\r\n" + icon.Author + coverage + "\r\n" + (userImage ? "Снимок привязан вами." : "Условный эскиз, не оригинальная текстура."));
                        button.FlatAppearance.BorderColor = picked == icon.Id ? accent : Skin.Line;
                        button.FlatAppearance.BorderSize = picked == icon.Id ? 2 : 1;
                        button.Click += (s, e) => { choices[current.Id] = icon.Id; redraw(); rebuildGallery(); };
                        gallery.Controls.Add(button);
                    }
                }
                finally { gallery.ResumeLayout(); }
            };
            Action show = () =>
            {
                if (updating || elements.SelectedIndex < 0 || elements.SelectedIndex >= visible.Count) return;
                current = visible[elements.SelectedIndex];
                if (inspecting()) { refreshReference(); showAuthorRow(); return; }
                updating = true;
                string encoded, tag, label;
                selectedColor = ""; label = "";
                if (styles.TryGetValue(current.Id, out encoded))
                    LocalIconPatch.DecodeStyle(encoded, out tag, out selectedColor, out label);
                target.Text = current.Title;
                input.Enabled = current.Text;
                input.Text = label;
                chooseColor.Enabled = clearColor.Enabled = current.Color;
                authorHelp.Enabled = resetOne.Enabled = true;
                updating = false;
                refreshReference(); redraw(); rebuildGallery();
            };
            Action fill = () =>
            {
                updating = true; elements.Items.Clear(); visible.Clear();
                string query = elementSearch.Text.Trim();
                foreach (var row in rows)
                    if (row.Group == groups[category.SelectedIndex] && (!inspecting() || !changedOnly.Checked || (getComparison(row) != null && getComparison(row).Changed > 0)) &&
                        (query.Length == 0 || (row.Title + " " + row.Example).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        visible.Add(row); elements.Items.Add(listText(row));
                    }
                elements.SelectedIndex = visible.Count > 0 ? 0 : -1;
                updating = false;
                if (visible.Count == 0)
                {
                    current = null;
                    if (inspecting()) { refreshReference(); showAuthorRow(); return; }
                    updating = true; target.Text = "Нет совпадений"; input.Text = ""; input.Enabled = false;
                    chooseColor.Enabled = clearColor.Enabled = authorHelp.Enabled = resetOne.Enabled = importIconImage.Enabled = false;
                    before.Text = after.Text = ""; note.Text = "Введите другое название для поиска.";
                    updating = false; refreshReference(); rebuildGallery();
                }
                else show();
            };
            authorVariant.SelectedIndexChanged += (s, e) => showAuthorField();
            copyAuthorItem.Click += (s, e) =>
            {
                if (!inspecting() || current == null) return;
                var opt = getOption(current);
                if (!opt.HasChange) return;
                copyOption(current, opt); updateAuthorStatus();
                authorNote.Text = "Совместимые параметры перенесены в ваш черновик. Выберите «Мой набор», чтобы отредактировать их.";
            };
            authorMode.SelectedIndexChanged += (s, e) =>
            {
                bool mode = inspecting();
                changedOnly.Visible = mode; authorPanel.Visible = mode;
                if (mode)
                {
                    save.Text = "Взять совместимое"; check.Enabled = reset.Enabled = legacy.Enabled = false;
                    header.Text = "Просмотр автора: исходный текст, его вариант, цвет и ресурсы. Установка отключена.";
                    dialog.UseWaitCursor = true;
                    try { comparison = LoadAuthorComparison(authorStyles[authorMode.SelectedIndex], rows, out comparisonError); }
                    finally { dialog.UseWaitCursor = false; }
                    if (comparisonError.Length > 0) header.Text = comparisonError;
                    authorPanel.BringToFront(); updateAuthorStatus();
                }
                else
                {
                    save.Text = "Выбрать свой набор"; check.Enabled = reset.Enabled = legacy.Enabled = true;
                    header.Text = "Свой набор: изменяйте текст, цвет и доступные иконки. Выбор автора не перезаписывает ваш черновик.";
                    comparison.Clear();
                }
                fill();
            };
            changedOnly.CheckedChanged += (s, e) => { if (inspecting()) fill(); };
            category.SelectedIndexChanged += (s, e) => { if (!inspecting()) search.Text = ""; elementSearch.Text = ""; fill(); };
            elementSearch.TextChanged += (s, e) => fill();
            authorHelp.Click += (s, e) => { if (current != null) MessageBox.Show(dialog, VisualAuthorHint(current), "Примеры авторов: " + current.Title, MessageBoxButtons.OK, MessageBoxIcon.Information); };
            elements.SelectedIndexChanged += (s, e) => show();
            input.TextChanged += (s, e) => store();
            search.TextChanged += (s, e) => rebuildGallery();
            importIconImage.Click += (s, e) =>
            {
                string id; VisualLocIcon icon;
                if (current != null && choices.TryGetValue(current.Id, out id) && icons.TryGetValue(id, out icon) &&
                    ImportVisualIconPreview(dialog, icon)) rebuildGallery();
            };
            chooseColor.Click += (s, e) =>
            {
                using (var picker = new ColorDialog { FullOpen = true, AnyColor = true, Color = swatch.BackColor })
                    if (picker.ShowDialog(dialog) == DialogResult.OK)
                    {
                        selectedColor = "#" + picker.Color.R.ToString("X2") + picker.Color.G.ToString("X2") + picker.Color.B.ToString("X2");
                        store();
                    }
            };
            clearColor.Click += (s, e) => { selectedColor = ""; store(); };
            resetOne.Click += (s, e) => { if (current != null) { choices.Remove(current.Id); styles.Remove(current.Id); show(); } };
            reset.Click += (s, e) => { choices.Clear(); styles.Clear(); fill(); };
            check.Click += (s, e) => { if (valid()) CheckVisualLocalizationPlan(items, icons, choices, styles, dialog); };
            save.Click += (s, e) =>
            {
                if (inspecting())
                {
                    var planned = new List<KeyValuePair<VisualStyleItem, AuthorDraftOption>>();
                    foreach (var row in rows) { var opt = getOption(row); if (opt.HasChange) planned.Add(new KeyValuePair<VisualStyleItem, AuthorDraftOption>(row, opt)); }
                    if (planned.Count == 0) { MessageBox.Show(dialog, "Нет совместимых изменений для переноса."); return; }
                    if (MessageBox.Show(dialog, "Перенести доступное оформление " + planned.Count + " элементов в ваш черновик?\r\n" +
                        "Совпадающие элементы черновика обновятся. Неподдерживаемые форматы и защищённые строки не переносятся. Файлы игры не изменятся.",
                        "Перенести из набора автора", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                    foreach (var entry in planned) copyOption(entry.Key, entry.Value);
                    authorMode.SelectedIndex = 0;
                    MessageBox.Show(dialog, "Перенесено элементов: " + planned.Count + ". Проверьте свой набор перед сохранением.");
                    return;
                }
                if (!valid()) return;
                store();
                locIconChoices = EncodeVisualChoices(choices);
                locStyleChoices = EncodeVisualChoices(styles);
                locMenuStyle = locMarketStyle = "none";
                locDraftMode = true;
                ShowLocDescription("module"); UpdateModuleControls(); MarkCustomIfNeeded();
                dialog.Close();
            };
            legacy.Click += (s, e) => { locDraftMode = false; UpdateModuleControls(); ShowLocDescription("module"); MarkCustomIfNeeded(); dialog.Close(); };
            cancel.Click += (s, e) => dialog.Close();
            dialog.Controls.AddRange(new Control[] { header, authorMode, changedOnly, category, elementSearchLabel, elementSearch, elements, referenceTitle, referencePicture, referenceCaption, target, resetOne, before, after, textLabel, input, swatch,
                chooseColor, clearColor, authorHelp, note, searchLabel, search, importIconImage, gallery, statusLabel, save, check, reset, legacy, cancel, authorPanel });
            fill();
            if (error.Length > 0) header.Text = "Некоторые иконки недоступны: не удалось прочитать один из пакетов. Надписи и цвета можно настроить независимо.";
            dialog.ShowDialog(this);
        }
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
        foreach (string key in keys) data[key] = "0";
        data["ram"] = "16";
        data["gc"] = "60";
        data["fps"] = "144";
        data["gfxpack"] = "hoshinima";
        data["gfxquality"] = "3";
        data["locscheme"] = "hoshinima";
        data["locstages"] = "1";
        data["locequip"] = "text";
        data["locweapon"] = "0";
        data["locfont"] = "0";
        data["locdim"] = "0";
        data["localt"] = "0";
        data["locdraft"] = "0";
        data["locmenustyle"] = "none";
        data["locmarketstyle"] = "none";
        data["lociconchoices"] = "";
        data["locstylechoices"] = "";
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
        data["locdraft"] = locDraftMode ? "1" : "0";
        data["locmenustyle"] = locMenuStyle;
        data["locmarketstyle"] = locMarketStyle;
        data["lociconchoices"] = locIconChoices;
        data["locstylechoices"] = locStyleChoices;
        SanitizePresetForSafety(data);
        return data;
    }

    void WritePresetFile(string path, Dictionary<string, string> data)
    {
        SanitizePresetForSafety(data);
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
        lines.Add("locdraft=" + (data.ContainsKey("locdraft") ? data["locdraft"] : "0"));
        lines.Add("locmenustyle=" + (data.ContainsKey("locmenustyle") ? data["locmenustyle"] : "none"));
        lines.Add("locmarketstyle=" + (data.ContainsKey("locmarketstyle") ? data["locmarketstyle"] : "none"));
        lines.Add("lociconchoices=" + (data.ContainsKey("lociconchoices") ? data["lociconchoices"] : ""));
        lines.Add("locstylechoices=" + (data.ContainsKey("locstylechoices") ? data["locstylechoices"] : ""));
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
        SanitizePresetForSafety(data);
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
        SanitizePresetForSafety(data);
        applyingPreset = true;
        try
        {
            // Apply draft mode before checkbox events update permitted modules.
            locDraftMode = IsOn(data, "locdraft");
            string pack;
            data.TryGetValue("gfxpack", out pack);
            SelectGraphicsPack(pack);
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
        string[] locKeys = { "locscheme", "locstages", "locequip", "locweapon", "locfont", "locdim", "localt", "locdraft", "locmenustyle", "locmarketstyle", "lociconchoices", "locstylechoices" };
        string[] locDefaults = { "hoshinima", "1", "text", "0", "0", "0", "0", "0", "none", "none", "", "" };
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
        status.Text = "Пресет " + name + ". Непроверенные модули отключены.";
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
        for (int i = 0; i < boxes.Length; i++)
            if (boxes[i].Checked && !ModuleInstallAllowed(i, locDraftMode, SelectedGraphicsPack()))
                throw new IOException(PendingReview);
        if (boxes[4].Checked)
            throw new IOException("Свой набор применяется только точечным планом, а не копированием пакета.");
        if (boxes[0].Checked)
        {
            ApplyPerformance(game, ram32.Checked, false, SelectedFps());
            ApplyMemory(game, ram32.Checked);
        }
        if (boxes[1].Checked)
            ApplyGraphicsPack(game, null, SelectedGraphicsPack(), SelectedGraphicsQuality());
    }

    void PreviewSelectedChanges()
    {
        if (fileOperationBusy || updateBusy || !previewChanges.Enabled) return;
        bool visualOnly = boxes[4].Checked && locDraftMode;
        Dictionary<string, Dictionary<string, string>> visual = null;
        try
        {
            if (visualOnly)
            {
                for (int i = 0; i < boxes.Length; i++)
                    if (i != 4 && boxes[i].Checked)
                        throw new IOException("Для проверки собственного набора оставьте выбранной только локализацию.");
                visual = SavedVisualPlan();
            }
            fileOperationBusy = true;
            previewChanges.Enabled = install.Enabled = rollback.Enabled = repair.Enabled = updateButton.Enabled = false;
            status.Text = "Проверка выбранных изменений...";
            status.Refresh();
            Action<string> prepare = visualOnly ? (Action<string>)(stage => { }) : PreparePreset;
            string summary;
            using (var backup = new GameBackup(GamePath))
                summary = backup.Preview(boxes[4].Checked, prepare, visual);
            status.Text = "Проверка завершена. Файлы игры не изменены.";
            ShowPlanReview(summary, false);
        }
        catch (Exception ex) { FileError(ex); }
        finally
        {
            fileOperationBusy = false;
            rollback.Enabled = repair.Enabled = updateButton.Enabled = true;
            UpdateModuleControls();
        }
    }

    bool ConfirmPlan(string summary) { return ShowPlanReview(summary, true); }

    bool ShowPlanReview(string summary, bool allowApply)
    {
        using (var dialog = new Form())
        {
            dialog.Text = allowApply ? "VibeConfig — подтверждение изменений" : "VibeConfig — проверка без записи";
            dialog.StartPosition = FormStartPosition.CenterParent;
            dialog.ClientSize = new Size(760, 520);
            dialog.MinimumSize = new Size(600, 400);
            dialog.MaximizeBox = false;
            dialog.MinimizeBox = false;
            dialog.ShowInTaskbar = false;
            dialog.Font = new Font(Font.FontFamily, 10);
            dialog.BackColor = Skin.Panel;
            dialog.ForeColor = Skin.Text;
            var title = new Label { Text = allowApply ? "Проверьте план перед установкой" : "Предпросмотр изменений — игра не изменена",
                Left = 18, Top = 14, Width = 724, Height = 26, ForeColor = Skin.Text,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            title.Font = new Font(dialog.Font.FontFamily, 13, FontStyle.Bold);
            var text = new TextBox { Name = "planDetails", AccessibleName = "Перечень файлов и изменяемых параметров",
                Left = 18, Top = 48, Width = 724, Height = 400, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                Multiline = true, ReadOnly = true, WordWrap = true, ScrollBars = ScrollBars.Vertical,
                ForeColor = Skin.Text, BackColor = Skin.Field, BorderStyle = BorderStyle.FixedSingle, Text = summary };
            var cancel = new SkinButton { Name = "planCancel", Text = allowApply ? "Отмена" : "Закрыть", Width = 160, Height = 36,
                Left = 582, Top = 465, Anchor = AnchorStyles.Bottom | AnchorStyles.Right, DialogResult = DialogResult.Cancel };
            dialog.Controls.Add(title); dialog.Controls.Add(text); dialog.Controls.Add(cancel);
            dialog.CancelButton = cancel;
            if (allowApply)
            {
                var apply = new SkinButton { Name = "planApply", Text = "Применить", Accent = true, Width = 170, Height = 36,
                    Left = 402, Top = 465, Anchor = AnchorStyles.Bottom | AnchorStyles.Right, DialogResult = DialogResult.OK };
                dialog.Controls.Add(apply);
            }
            dialog.Shown += (sender, args) => { Skin.WindowLook(dialog, Skin.Hud); text.SelectionStart = 0; text.SelectionLength = 0; cancel.Select(); };
            return dialog.ShowDialog(this) == DialogResult.OK;
        }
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
            status.Text = "Официальный лаунчер открыт. Для проверки файлов нажмите Repair.";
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
        if (!restore)
        {
            for (int i = 0; i < boxes.Length; i++)
                if (boxes[i].Checked && !ModuleInstallAllowed(i, locDraftMode, SelectedGraphicsPack()))
                { FileError(new IOException(PendingReview)); return; }
        }
        bool visualOnly = !restore && boxes[4].Checked && locDraftMode;
        Dictionary<string, Dictionary<string, string>> visualPlans = null;
        if (visualOnly)
        {
            for (int i = 0; i < boxes.Length; i++)
                if (i != 4 && boxes[i].Checked)
                {
                    MessageBox.Show(this, "Для экспериментальной установки своего набора оставьте включённой только локализацию. Остальные модули сначала отключите, чтобы проверить изменения отдельно.", "VibeConfig — свой набор", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
            try { visualPlans = SavedVisualPlan(); }
            catch (Exception ex) { FileError(ex); return; }
            if (!ConfirmFiles("Экспериментальный собственный набор ещё не имеет официального согласования Little Orbit.\n\n" +
                "Будут изменены только выбранные косметические элементы в GER. Боевые подсказки из раздела HUD останутся без изменений; предыдущие изменения локализации VibeConfig могут быть возвращены к исходным. Личные файлы и английский оригинал сохраняются. Другие модули, ярлык и системная задача не меняются.\n\n" +
                "Игра не запускается. Выполнить тестовую запись с возможностью отката?")) return;
        }
        fileOperationBusy = true;
        operationDoneTimer.Stop();
        ResetOperationLabels();
        SkinButton operationButton = restore ? rollback : install;
        bool completed = false;
        previewChanges.Enabled = install.Enabled = rollback.Enabled = repair.Enabled = updateButton.Enabled = false;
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
                Action<string> prepare = PreparePreset;
                if (visualOnly) prepare = stage => { };
                string result = backup.Run(restore, boxes[4].Checked, prepare, ConfirmFiles,
                    detail => ReportFileProgress(operationButton, detail), visualPlans, restore ? null : (Func<string, bool>)ConfirmPlan);
                if (result == null)
                {
                    status.Text = "Операция отменена.";
                    return;
                }
                if (restore)
                {
                    completed = true;
                    status.Text = "Откат файлов завершён.";
                    MessageBox.Show(this, result + "\nЯрлыки и системные задачи не менялись.",
                        "VibeConfig", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                if (visualOnly)
                {
                    completed = true;
                    status.Text = "Свой набор применён. Запуск и ярлык не менялись.";
                    MessageBox.Show(this, "Точечная установка завершена. Английские исходники не переписаны; можно откатиться штатной кнопкой VibeConfig. Игра не запускалась. До официального согласования не используйте экспериментальный набор в игре.",
                        "VibeConfig — свой набор", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                try
                {
                    completed = true;
                    File.WriteAllText(Path.Combine(root, "gamepath.txt"), backup.Game, Encoding.UTF8);
                    status.Text = "Готово. Запускайте APB через Steam или официальный лаунчер. Ярлыки и задачи не изменены.";
                }
                catch (Exception ex)
                {
                    FileError(new IOException("Файлы успешно применены. Ошибка сохранения пути:\n" + ex.Message));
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
        const string gcValue = "TimeBetweenPurgingPendingKillObjects=60";
        string fpsValueLine = "MaxClientFrameRate=" + fps;
        Patch(Path.Combine(game, @"Engine\Config\BaseEngine.ini"), line =>
        {
            line = Replace(line, "MaxClientFrameRate=", fpsValueLine);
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

    internal static void ApplyGraphicsPack(string game, string source, string pack, int quality)
    {
        if (!String.Equals(pack, "original", StringComparison.OrdinalIgnoreCase)) throw new IOException(PendingReview);
        if (quality < 1 || quality > 5) throw new IOException("Недопустимый уровень графики APB.");
        string file = Path.Combine(game, @"APBGame\Config\APBMachineOptions.ini");
        if (!File.Exists(file)) throw new IOException("Не найден актуальный APBMachineOptions.ini. Проверьте файлы игры.");
        // A unique existing key is required. Preserve every other byte,
        // including encoding, original line endings, whitespace and comments.
        byte[] original = File.ReadAllBytes(file);
        string text;
        Encoding encoding;
        using (var stream = new MemoryStream(original))
        using (var reader = new StreamReader(stream, Encoding.Default, true))
        {
            text = reader.ReadToEnd();
            encoding = reader.CurrentEncoding;
        }
        byte[] preamble = encoding.GetPreamble();
        bool hadPreamble = preamble.Length > 0 && original.Length >= preamble.Length;
        for (int i = 0; hadPreamble && i < preamble.Length; i++)
            if (original[i] != preamble[i]) hadPreamble = false;
        int offset = hadPreamble ? preamble.Length : 0;
        byte[] originalText = encoding.GetBytes(text);
        if (original.Length != offset + originalText.Length)
            throw new IOException("Не удалось сохранить исходную кодировку графики.");
        for (int i = 0; i < originalText.Length; i++)
            if (original[offset + i] != originalText[i]) throw new IOException("Не удалось сохранить исходную кодировку графики.");
        string[] lines = System.Text.RegularExpressions.Regex.Split(text, "(\\r\\n|\\n|\\r)");
        bool section = false;
        int found = 0, selected = -1;
        var keyPattern = new System.Text.RegularExpressions.Regex(@"^(\s*VideoQuality\s*=\s*)([1-5])(\s*(?:[;#].*)?)$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        for (int i = 0; i < lines.Length; i += 2)
        {
            string trimmed = lines[i].Trim();
            if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                section = String.Equals(trimmed, "[SystemSettings]", StringComparison.OrdinalIgnoreCase);
            int eq = trimmed.IndexOf('=');
            if (section && eq > 0 && String.Equals(trimmed.Substring(0, eq).Trim(), "VideoQuality", StringComparison.OrdinalIgnoreCase))
            {
                found++;
                if (keyPattern.IsMatch(lines[i])) selected = i;
            }
        }
        if (found != 1 || selected < 0) throw new IOException("Не найдена единственная корректная настройка [SystemSettings] VideoQuality. Выполните Repair.");
        var match = keyPattern.Match(lines[selected]);
        lines[selected] = match.Groups[1].Value + quality.ToString() + match.Groups[3].Value;
        byte[] newText = encoding.GetBytes(String.Concat(lines));
        byte[] output = new byte[offset + newText.Length];
        if (offset > 0) Buffer.BlockCopy(original, 0, output, 0, offset);
        Buffer.BlockCopy(newText, 0, output, offset, newText.Length);
        if (!LocalIconPatch.SameBytes(original, output)) File.WriteAllBytes(file, output);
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
        bool on = true; // Preview only while author packs are being reviewed.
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
        for (int i = 0; i < boxes.Length; i++)
        {
            bool allowed = ModuleInstallAllowed(i, locDraftMode, SelectedGraphicsPack());
            boxes[i].Enabled = allowed;
            if (i == 1) boxes[i].Text = titles[i] + (allowed ? "" : " (на проверке)");
            if (!allowed && boxes[i].Checked) boxes[i].Checked = false;
        }
        bool performance = boxes[0].Checked;
        foreach (Control child in new Control[] { ram16, ram32, gc60, fpsUnlock, fpsCustom })
            child.Enabled = performance;
        gc0.Enabled = false;
        if (gc0.Checked) gc60.Checked = true;
        UpdateFpsControls();
        UpdateGraphicsEnabled();
        // Author schemes can be inspected even without an enabled install module.
        foreach (Control child in new Control[] { locScheme, locStages, locEquipText, locEquipIcons,
            locWeaponIcons, locEngineFont, locGroupDim, locAltShadow })
            child.Enabled = !locDraftMode;
        locEditorButton.Text = locDraftMode ? "Свой набор ✓" : "Свой набор";

        int count = 0;
        foreach (var box in boxes) if (box.Checked) count++;
        moduleSummary.Text = "Выбрано модулей: " + count + "/" + boxes.Length;
        clearModules.Text = count == 0 ? "Выбрать доступное" : "Снять все галочки";
        install.Enabled = count > 0 && !fileOperationBusy && !updateBusy;
        previewChanges.Enabled = install.Enabled && !fileOperationBusy && !updateBusy;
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
        // Visual drafts remain isolated from other modules, even when selecting all.
        for (int i = 0; i < boxes.Length; i++)
            boxes[i].Checked = selectAll && (locDraftMode ? i == 4 : ModuleInstallAllowed(i, false, SelectedGraphicsPack()));
        UpdateModuleControls();
    }

    void UpdateGraphicsHint()
    {
        if (openSection == 1) ShowSectionDescription(1);
    }

    // Whole-file localization, login and UI copying were retired. Author packs
    // are read-only references; installed localization uses SavedVisualPlan.
    void ApplyLocalization(string game) { throw new IOException(PendingReview); }

    string SelectedLocScheme()
    {
        int index = locScheme.SelectedIndex;
        if (index < 0 || index >= locSchemeIds.Length) return "hoshinima";
        return locSchemeIds[index];
    }

    void ApplyLocSettings(Dictionary<string, string> data)
    {
        locDraftMode = IsOn(data, "locdraft");
        string menuStyle, marketStyle;
        data.TryGetValue("locmenustyle", out menuStyle);
        data.TryGetValue("locmarketstyle", out marketStyle);
        data.TryGetValue("lociconchoices", out locIconChoices);
        if (locIconChoices == null) locIconChoices = "";
        data.TryGetValue("locstylechoices", out locStyleChoices);
        if (locStyleChoices == null) locStyleChoices = "";
        locMenuStyle = LocalizationStyleId(LocalizationStyleIndex(menuStyle, true), true);
        locMarketStyle = LocalizationStyleId(LocalizationStyleIndex(marketStyle, false), false);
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
        UpdateModuleControls();
        ShowLocDescription("module");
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

// Pure text transformation: only explicitly selected keys in the given section.
// No filesystem access here, so the exact same algorithm can be tested independently.
internal static class LocalIconPatch
{
    internal sealed class Result
    {
        public byte[] Bytes;
        public int Matched, Changed;
    }
    static readonly System.Text.RegularExpressions.Regex Icon = new System.Text.RegularExpressions.Regex(
        @"<(?:APB_Images|Images|hudicon|hudtexture):[A-Za-z0-9_.]+(?:;[^<>]*)?>",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    internal static bool ValidTag(string tag)
    {
        if (string.IsNullOrEmpty(tag) || tag.Length > 240) return false;
        var match = Icon.Match(tag);
        if (!match.Success || match.Index != 0 || match.Length != tag.Length) return false;
        int semicolon = tag.IndexOf(';');
        if (semicolon < 0) return true;
        string properties = tag.Substring(semicolon + 1, tag.Length - semicolon - 2).Trim();
        if (properties.Length == 0) return false;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string token in properties.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = token.Split('=');
            if (parts.Length != 2 || !seen.Add(parts[0])) return false;
            string k = parts[0].ToUpperInvariant(), v = parts[1];
            if (k == "RESIZE" || k == "HUDICON")
            {
                if (!v.Equals("true", StringComparison.OrdinalIgnoreCase) && !v.Equals("false", StringComparison.OrdinalIgnoreCase)) return false;
            }
            else if (k == "XL" || k == "YL")
            {
                int px;
                if (!Int32.TryParse(v, out px) || px < 1 || px > 64) return false;
            }
            else return false;
        }
        return true;
    }

    const string StylePrefix = "VCSTYLE1|";
    static readonly System.Text.RegularExpressions.Regex RgbWrapper = new System.Text.RegularExpressions.Regex(
        @"^<Color:R=[0-9.]+ G=[0-9.]+ B=[0-9.]+>(.*)<Color:/>$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    internal static string EncodeStyle(string tag, string color, string label)
    {
        return StylePrefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(tag ?? "")) + "|" +
            (color ?? "") + "|" + Convert.ToBase64String(Encoding.UTF8.GetBytes(label ?? ""));
    }
    internal static void DecodeStyle(string encoded, out string tag, out string color, out string label)
    {
        if (encoded == null || !encoded.StartsWith(StylePrefix, StringComparison.Ordinal))
            throw new IOException("Недопустимый формат сохранённого оформления.");
        string[] fields = encoded.Split('|');
        if (fields.Length != 4) throw new IOException("Недопустимый формат сохранённого оформления.");
        try
        {
            tag = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(fields[1]));
            color = fields[2];
            label = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(fields[3]));
        }
        catch (Exception) { throw new IOException("Повреждённое сохранённое оформление."); }
        if (tag.Length > 0 && !ValidTag(tag)) throw new IOException("Неизвестный вариант иконки.");
        if (color.Length > 0 && !System.Text.RegularExpressions.Regex.IsMatch(color, @"^#[0-9A-Fa-f]{6}$"))
            throw new IOException("Недопустимый цвет.");
        if (label.Length > 60 || (label.Length > 0 && (label.Trim().Length == 0 || label.Trim() != label))) throw new IOException("Некорректная надпись.");
        foreach (char c in label)
            if (Char.IsControl(c) || c == '<' || c == '>' || c == '=') throw new IOException("Надпись содержит недопустимые символы.");
        if (tag.Length == 0 && color.Length == 0 && label.Length == 0) throw new IOException("Оформление не изменяется.");
    }

    static string RgbMarkup(string hex)
    {
        System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
        int r = int.Parse(hex.Substring(1, 2), System.Globalization.NumberStyles.HexNumber, inv);
        int g = int.Parse(hex.Substring(3, 2), System.Globalization.NumberStyles.HexNumber, inv);
        int b = int.Parse(hex.Substring(5, 2), System.Globalization.NumberStyles.HexNumber, inv);
        return "<Color:R=" + (r / 255.0).ToString("0.######", inv) + " G=" +
            (g / 255.0).ToString("0.######", inv) + " B=" + (b / 255.0).ToString("0.######", inv) + ">";
    }

    // Only simple labels are supported. Refuse unfamiliar markup, placeholders,
    // extra icons or formatted legal/gameplay text instead of flattening them.
    static string EditStyledValue(string value, string encoded)
    {
        string tag, color, label;
        DecodeStyle(encoded, out tag, out color, out label);
        int start = 0, end = value.Length;
        while (start < end && (value[start] == ' ' || value[start] == '\t')) start++;
        while (end > start && (value[end - 1] == ' ' || value[end - 1] == '\t')) end--;
        string leading = value.Substring(0, start), trailing = value.Substring(end);
        string core = value.Substring(start, end - start);
        var oldIcons = Icon.Matches(core);
        string oldIcon = "", spacing = "";
        if (oldIcons.Count > 1 || (oldIcons.Count == 1 && oldIcons[0].Index != 0))
            throw new IOException("Сложное оформление исходной строки требует проверки.");
        if (oldIcons.Count == 1)
        {
            oldIcon = oldIcons[0].Value;
            if (!ValidTag(oldIcon)) throw new IOException("Неизвестный формат исходной иконки.");
            core = core.Substring(oldIcons[0].Length);
            int i = 0; while (i < core.Length && (core[i] == ' ' || core[i] == '\t')) i++;
            spacing = core.Substring(0, i); core = core.Substring(i);
        }
        string oldColorStart = "", oldColorEnd = "";
        var wrap = RgbWrapper.Match(core);
        if (wrap.Success)
        {
            oldColorStart = core.Substring(0, core.IndexOf('>') + 1);
            oldColorEnd = "<Color:/>";
            core = wrap.Groups[1].Value;
        }
        if (core.Length == 0 || core.StartsWith("\"")) throw new IOException("Неизвестное оформление исходной строки.");
        // Marketplace timers contain literal comparison signs, not markup.
        bool timer = System.Text.RegularExpressions.Regex.IsMatch(core, @"^(<<|>)[0-9]+[a-zA-Z]$");
        if (!timer && (core.IndexOf('<') >= 0 || core.IndexOf('>') >= 0))
            throw new IOException("Строка содержит подстановки или особое оформление. Изменение отложено.");
        if (label.Length > 0)
        {
            if (timer || System.Text.RegularExpressions.Regex.IsMatch(core, @"%[A-Za-z0-9]|\{[0-9]+\}"))
                throw new IOException("Числовое значение или подстановка защищены от изменения текста.");
            core = label;
        }
        if (color.Length > 0) core = RgbMarkup(color) + core + "<Color:/>";
        else if (oldColorStart.Length > 0) core = oldColorStart + core + oldColorEnd;
        string icon = tag.Length > 0 ? tag : oldIcon;
        if (icon.Length > 0) core = icon + (spacing.Length > 0 ? spacing : " ") + core;
        return leading + core + trailing;
    }

    internal static int StyleSelfTest()
    {
        string name = "[Menu]\r\nA=Options\r\nB=Original\r\n";
        var changes = new Dictionary<string, string> { { "Menu|A", EncodeStyle("", "#FF8000", "Настройки") } };
        byte[] source = Encoding.UTF8.GetBytes(name);
        Result first = Build(source, "Other", changes);
        string expected = "[Menu]\r\nA=<Color:R=1 G=0.501961 B=0>Настройки<Color:/>\r\nB=Original\r\n";
        if (Encoding.UTF8.GetString(first.Bytes) != expected || first.Changed != 1) throw new IOException("Проверка цвета и надписи не пройдена.");
        if (Build(first.Bytes, "Other", changes).Changed != 0) throw new IOException("Проверка повторного оформления не пройдена.");
        var title = new Dictionary<string, string> { { "Menu|A", EncodeStyle("", "", "New") } };
        if (Encoding.UTF8.GetString(Build(source, "Other", title).Bytes) != name.Replace("=Options", "=New")) throw new IOException("Проверка независимой подписи не пройдена.");
        var tint = new Dictionary<string, string> { { "Menu|A", EncodeStyle("", "#FFFFFF", "") } };
        string t = Encoding.UTF8.GetString(Build(Encoding.UTF8.GetBytes("[Menu]\nA=<<30m\n"), "Menu", tint).Bytes);
        if (!t.Contains("> <<30m") && !t.Contains("><<30m<Color:/>")) throw new IOException("Проверка сохранности времени не пройдена.");
        bool refused = false;
        try { Build(source, "Menu", new Dictionary<string, string> { { "A", EncodeStyle("", "#FFFFF", "New") } }); }
        catch (IOException) { refused = true; }
        if (!refused) throw new IOException("Проверка запрета некорректного цвета не пройдена.");
        return 5;
    }

    static Encoding Detect(byte[] bytes, out int bom)
    {
        bom = 0;
        if (bytes.Length >= 4 && ((bytes[0] == 255 && bytes[1] == 254 && bytes[2] == 0 && bytes[3] == 0) ||
            (bytes[0] == 0 && bytes[1] == 0 && bytes[2] == 254 && bytes[3] == 255)))
            throw new IOException("Неподдерживаемая кодировка UTF-32.");
        if (bytes.Length >= 2 && bytes[0] == 255 && bytes[1] == 254) { bom = 2; return new UnicodeEncoding(false, false, true); }
        if (bytes.Length >= 2 && bytes[0] == 254 && bytes[1] == 255) { bom = 2; return new UnicodeEncoding(true, false, true); }
        if (bytes.Length >= 3 && bytes[0] == 239 && bytes[1] == 187 && bytes[2] == 191) bom = 3;
        return new UTF8Encoding(false, true);
    }

    static byte[] WithPrefix(byte[] source, int bom, Encoding enc, string text)
    {
        byte[] body = enc.GetBytes(text);
        var all = new byte[bom + body.Length];
        Buffer.BlockCopy(source, 0, all, 0, bom);
        Buffer.BlockCopy(body, 0, all, bom, body.Length);
        return all;
    }

    internal static bool SameBytes(byte[] a, byte[] b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    internal static Result Build(byte[] source, string section, IDictionary<string, string> desired)
    {
        if (source == null || source.Length == 0 || source.Length > 4 * 1024 * 1024)
            throw new IOException("Не удалось прочитать исходный файл локализации.");
        if (string.IsNullOrEmpty(section) || desired == null) throw new ArgumentException("Нет плана изменений.");
        var plan = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in desired)
        {
            if (string.IsNullOrWhiteSpace(pair.Key)) throw new IOException("Выбран неподдерживаемый элемент.");
            if (pair.Value != null && pair.Value.StartsWith(StylePrefix, StringComparison.Ordinal))
            {
                string tag, color, label; DecodeStyle(pair.Value, out tag, out color, out label);
            }
            else if (!ValidTag(pair.Value)) throw new IOException("Выбран неподдерживаемый вариант иконки.");
            plan.Add(pair.Key, pair.Value);
        }
        int bom;
        Encoding enc = Detect(source, out bom);
        string text = enc.GetString(source, bom, source.Length - bom);
        if (text.IndexOf('\0') >= 0 || !SameBytes(source, WithPrefix(source, bom, enc, text)))
            throw new IOException("Исходный файл имеет непредвиденную кодировку.");
        string[] lines = System.Text.RegularExpressions.Regex.Split(text, "(\r\n|\n|\r)");
        string current = "";
        var matched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int changed = 0;
        for (int i = 0; i < lines.Length; i += 2)
        {
            string line = lines[i], trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith(";") || trimmed.StartsWith("#") || trimmed.StartsWith("//")) continue;
            if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
            {
                current = trimmed.Substring(1, trimmed.Length - 2).Trim();
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string key = line.Substring(0, eq).Trim(), tag;
            string spec = current + "|" + key;
            if (!plan.TryGetValue(spec, out tag))
            {
                if (!current.Equals(section, StringComparison.OrdinalIgnoreCase) || !plan.TryGetValue(key, out tag)) continue;
                spec = key;
            }
            if (!matched.Add(spec)) throw new IOException("Один из выбранных элементов повторяется. Ничего не применено.");
            string value = line.Substring(eq + 1);
            if (string.IsNullOrWhiteSpace(value)) throw new IOException("Исходный текст выбранного элемента пуст.");
            if (tag.StartsWith(StylePrefix, StringComparison.Ordinal))
            {
                string styled = line.Substring(0, eq + 1) + EditStyledValue(value, tag);
                if (styled != line) { lines[i] = styled; changed++; }
                continue;
            }
            var old = Icon.Matches(value);
            if (old.Count > 1) throw new IOException("У выбранного элемента несколько исходных иконок. Нужна ручная проверка.");
            string next;
            if (old.Count == 1)
            {
                if (!ValidTag(old[0].Value)) throw new IOException("Неизвестный формат исходной иконки.");
                next = value.Substring(0, old[0].Index) + tag + value.Substring(old[0].Index + old[0].Length);
            }
            else
            {
                int prefix = 0;
                while (prefix < value.Length && (value[prefix] == ' ' || value[prefix] == '\t')) prefix++;
                // Quoted values and leading formatting tags need separate verified rules.
                if (prefix == value.Length || value[prefix] == '"' ||
                    (value[prefix] == '<' && !value.Substring(prefix).StartsWith("<<", StringComparison.Ordinal)))
                    throw new IOException("Особое оформление исходной строки требует проверки.");
                next = value.Substring(0, prefix) + tag + " " + value.Substring(prefix);
            }
            string replaced = line.Substring(0, eq + 1) + next;
            if (replaced != line) { lines[i] = replaced; changed++; }
        }
        if (matched.Count != plan.Count) throw new IOException("В текущей версии игры отсутствует часть выбранных элементов. Ничего не применено.");
        return new Result { Bytes = WithPrefix(source, bom, enc, string.Concat(lines)), Matched = matched.Count, Changed = changed };
    }

    internal static int SelfTest()
    {
        const string tag = "<Images:Menu.Gear;Resize=TRUE XL=16 YL=16>";
        const string original = "[Menu]\r\nA=Options <CharacterName>\r\nB= untouched\n[Other]\r\nA=Other\r\n";
        var changes = new Dictionary<string, string> { { "A", tag } };
        int n = 0;
        var utf16 = Encoding.Unicode;
        byte[] body = utf16.GetBytes(original);
        var bytes = new byte[2 + body.Length]; bytes[0] = 255; bytes[1] = 254;
        Buffer.BlockCopy(body, 0, bytes, 2, body.Length);
        Result patched = Build(bytes, "Menu", changes);
        string expected = original.Replace("A=Options", "A=" + tag + " Options");
        if (patched.Changed != 1 || patched.Matched != 1 || patched.Bytes[0] != 255 || patched.Bytes[1] != 254 ||
            utf16.GetString(patched.Bytes, 2, patched.Bytes.Length - 2) != expected) throw new IOException("Проверка точного изменения не пройдена.");
        n++;
        if (Build(patched.Bytes, "Menu", changes).Changed != 0) throw new IOException("Повторное применение не должно изменять результат.");
        n++;
        byte[] time = Encoding.UTF8.GetBytes("[Market]\nA=<<30m\nB=other\n");
        var t = Build(time, "Market", changes);
        if (Encoding.UTF8.GetString(t.Bytes) != "[Market]\nA=" + tag + " <<30m\nB=other\n") throw new IOException("Проверка текста таймера не пройдена.");
        n++;
        foreach (string bad in new[] { "[Menu]\nB=text", "[Menu]\nA=one\nA=two", "[Menu]\nA=\"quoted\"", "[Menu]\nA=<col:Red>formatted" })
        {
            bool refused = false;
            try { Build(Encoding.UTF8.GetBytes(bad), "Menu", changes); } catch (IOException) { refused = true; }
            if (!refused) throw new IOException("Проверка безопасного отказа не пройдена.");
            n++;
        }
        bool invalid = false;
        try { Build(bytes, "Menu", new Dictionary<string, string> { { "A", "<Images:Menu.Gear;Unknown=TRUE>" } }); } catch (IOException) { invalid = true; }
        if (!invalid) throw new IOException("Проверка допустимых свойств не пройдена.");
        return n + 1;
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

    internal static byte[] ReadVisualLocalizationReference(string gamePath, string name)
    {
        if (!MainForm.VisualReferenceFileAllowed(name))
            throw new IOException("Неизвестная категория локализации.");
        if (String.IsNullOrWhiteSpace(gamePath) || !Path.IsPathRooted(gamePath) ||
            gamePath.StartsWith(@"\\") || gamePath.Length < 3 || gamePath[1] != ':' || gamePath[2] != '\\')
            throw new IOException("Выберите папку установленной APB Reloaded в главном окне.");
        string game = Path.GetFullPath(gamePath);
        if (!File.Exists(CheckedPath(game, Exe))) throw new IOException("В выбранной папке не найдена APB Reloaded.");
        string file = CheckedPath(game, Int + "\\" + name);
        var info = new FileInfo(file);
        if (!info.Exists || info.Length < 1 || info.Length > 4 * 1024 * 1024)
            throw new IOException("Не найден актуальный английский файл локализации.");
        return File.ReadAllBytes(file);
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

    // Build the selected cosmetic localization in the transaction's disposable staging tree.
    // The current game is read-only until Commit has verified hashes and published its journal.
    void StageVisualLocalization(string stage, Index before, Index state, Index baseline,
        IDictionary<string, Dictionary<string, string>> plans, Dictionary<string, string> referenceHashes, string baselineRoot)
    {
        if (plans == null || plans.Count == 0) throw new IOException("Не выбрано ни одного элемента локализации.");
        var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var plan in plans)
        {
            if (!MainForm.VisualInstallFileAllowed(plan.Key))
                throw new IOException("Неизвестная категория локализации.");
            if (plan.Value == null || plan.Value.Count == 0)
                throw new IOException("Пустая категория локализации.");
            foreach (string key in plan.Value.Keys)
                if (!MainForm.IsVisualLocalizationKey(plan.Key, key)) throw new IOException("Неизвестный элемент локализации.");
            string section = Path.GetFileNameWithoutExtension(plan.Key);
            string target = Ger + "\\" + plan.Key;
            selected.Add(target);

            string current = before.At(target), originalHash = baseline.At(target);
            if (current == Folder || originalHash == Folder) throw new IOException("Вместо файла локализации обнаружена папка.");
            string managed;
            if (state.TryGetValue(target, out managed))
            {
                if (current != managed) throw new IOException("Файл локализации был изменён вне VibeConfig: " + plan.Key + ". Сначала сохраните его и выполните проверку.");
            }
            else if (current != originalHash)
                throw new IOException("Файл локализации изменился после резервного копирования: " + plan.Key +
                    ". Сначала завершите откат активных изменений и Repair в официальном лаунчере.");

            // Existing localization belongs to the player. Preserve its original text.
            // If the original target does not exist, start from the current official English text.
            byte[] basis;
            if (originalHash != Missing)
            {
                string prior = CheckedPath(baselineRoot, target);
                Require(Value(baselineRoot, target) == originalHash, prior);
                basis = File.ReadAllBytes(prior);
            }
            else
            {
                string sourceName = section + ".INT";
                basis = ReadVisualLocalizationReference(Game, sourceName);
                referenceHashes.Add(sourceName, VisualReferenceHash(basis));
            }
            var result = LocalIconPatch.Build(basis, section, plan.Value);
            var repeated = LocalIconPatch.Build(result.Bytes, section, plan.Value);
            Require(repeated.Changed == 0 && LocalIconPatch.SameBytes(result.Bytes, repeated.Bytes), target);
            string destination = CheckedPath(stage, target);
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            using (var stream = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(result.Bytes, 0, result.Bytes.Length);
                stream.Flush(true);
            }
            Require(LocalIconPatch.SameBytes(File.ReadAllBytes(destination), result.Bytes), target);
        }

        // If a former preset owned another GER file, return it to its original bytes.
        // Generated files absent from the baseline will be removed by InstallPlan.
        // An external change is conservatively rejected rather than overwritten.
        foreach (var item in state)
        {
            if (!item.Key.StartsWith(Ger + "\\", StringComparison.OrdinalIgnoreCase) || selected.Contains(item.Key)) continue;
            if (!MainForm.VisualInstallFileAllowed(item.Key.Substring(Ger.Length + 1))) continue;
            if (item.Value == Folder || item.Value == Missing) continue;
            if (before.At(item.Key) != item.Value)
                throw new IOException("Есть изменения локализации вне VibeConfig. Сначала сохраните их отдельно.");
            string originalHash = baseline.At(item.Key);
            if (originalHash == Missing || originalHash == Folder) continue;
            Copy(CheckedPath(baselineRoot, item.Key), CheckedPath(stage, item.Key), originalHash);
        }
    }

    static string VisualReferenceHash(byte[] bytes)
    {
        using (var sha = SHA256.Create()) return Hex(sha.ComputeHash(bytes));
    }

    void VerifyVisualReferences(Dictionary<string, string> references)
    {
        foreach (var item in references)
            Require(VisualReferenceHash(ReadVisualLocalizationReference(Game, item.Key)) == item.Value,
                "Текущая локализация APB изменилась перед записью.");
    }

    string Stage(string transaction, string snapshot, Index before, Index state, Index baseline, Action<string> apply,
        IDictionary<string, Dictionary<string, string>> visualPlans, Dictionary<string, string> visualReferences, string baselineRoot)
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
        if (visualPlans != null) StageVisualLocalization(stage, before, state, baseline, visualPlans, visualReferences, baselineRoot);
        return stage;
    }

    static Index InstallPlan(Index before, Index staged, Index state, Index baseline, bool localization)
    {
        var plan = new Index();
        foreach (var item in staged)
        {
            if (item.Value == Missing || item.Value == before.At(item.Key)) continue;
            if (item.Key.StartsWith(Ger + "\\", StringComparison.OrdinalIgnoreCase))
                Require(MainForm.VisualInstallFileAllowed(item.Key.Substring(Ger.Length + 1)) && item.Value != Folder,
                    "Недопустимый файл локализации: " + item.Key);
            Require(item.Value != Folder || before.At(item.Key) == Missing, item.Key);
            plan.Add(item.Key, item.Value);
        }
        // Keep unrelated GER entries, including user subdirectories, across presets.
        if (localization)
            foreach (var item in state)
                if (item.Key.StartsWith(Ger + "\\", StringComparison.OrdinalIgnoreCase) &&
                    MainForm.VisualInstallFileAllowed(item.Key.Substring(Ger.Length + 1)) &&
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

    internal string Preview(bool localization, Action<string> prepare,
        IDictionary<string, Dictionary<string, string>> visualPlans = null)
    {
        if (visualPlans != null && !localization) throw new IOException("Некорректный режим локализации.");
        CheckGame(Game);
        CheckParents(store);
        if (!Exists(store) && gate.Length > 0) throw new IOException("Исходная копия отсутствует. Сначала проверьте игру через официальный Repair.");
        var before = Scan(Game);
        before.ExeHash = BuildIdentity(Game);
        Index state = null, baseline = null;
        string baselineRoot = original;
        if (Exists(store))
        {
            state = Read(stateFile, Game, null);
            if (!String.IsNullOrEmpty(state.Pending)) throw new IOException("Есть незавершённая операция. Сначала завершите восстановление.");
            baseline = LoadSnapshot(original, state.OriginalHash);
            if (before.ExeHash != state.ExeHash || before.ExeHash != baseline.ExeHash)
                throw new IOException("Версия APB изменилась. Сначала выполните официальный Repair и подтвердите создание актуальной копии при установке.");
        }
        string temp = Path.Combine(Home, ".preview-" + Guid.NewGuid().ToString("N"));
        Require(!Exists(temp), temp);
        Directory.CreateDirectory(temp);
        string snapshot = Path.Combine(temp, "before");
        try
        {
            Capture(snapshot, before);
            if (state == null)
            {
                state = new Index { ExeHash = before.ExeHash };
                baseline = before;
                baselineRoot = snapshot;
            }
            var refs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string staged = Stage(temp, snapshot, before, state, baseline, prepare, visualPlans, refs, baselineRoot);
            var plan = InstallPlan(before, Scan(staged), state, baseline, localization);
            var conflicts = PlanConflicts(before, baseline, state, plan);
            Verify(staged, plan);
            CheckGame(Game);
            Require(BuildIdentity(Game) == before.ExeHash, "Версия APB изменилась во время проверки.");
            VerifyVisualReferences(refs);
            Index after = Scan(Game);
            Require(after.Count == before.Count, "Набор отслеживаемых файлов изменился во время проверки.");
            foreach (var item in before) Require(after.At(item.Key) == item.Value, item.Key);
            return DescribePlan(before, plan, snapshot, staged, conflicts);
        }
        finally
        {
            // Only our uniquely created, disposable preview directory is removed.
            CheckParents(temp);
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }

    static List<string> PlanConflicts(Index before, Index baseline, Index state, Index plan)
    {
        var conflicts = new List<string>();
        foreach (string key in state.Keys)
            if (before.At(key) != state[key]) conflicts.Add(key);
        foreach (string key in plan.Keys)
        {
            if (before.At(key) == baseline.At(key)) continue;
            if (state.ContainsKey(key) && state[key] != Missing) continue;
            if (baseline.At(key) == Missing && before.At(key) != Folder)
                throw new IOException("После создания копии появился сторонний файл. Сохраните его отдельно: " + key);
            if (!conflicts.Contains(key)) conflicts.Add(key);
        }
        return conflicts;
    }

    static SortedDictionary<string, string> PreviewKeys(string path)
    {
        var result = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path) || new FileInfo(path).Length > 4 * 1024 * 1024) return result;
        string section = "", line;
        using (var reader = new StreamReader(path, Encoding.UTF8, true))
            while ((line = reader.ReadLine()) != null)
            {
                string value = line.Trim();
                if (value.Length == 0 || value[0] == ';' || value[0] == '#') continue;
                if (value[0] == '[' && value.EndsWith("]", StringComparison.Ordinal)) { section = value.Trim('[', ']'); continue; }
                int eq = value.IndexOf('=');
                if (eq <= 0) continue;
                string key = (section.Length == 0 ? "" : section + " / ") + value.Substring(0, eq).Trim();
                string unique = key;
                for (int i = 2; result.ContainsKey(unique); i++) unique = key + " #" + i;
                result.Add(unique, value.Substring(eq + 1).Trim());
            }
        return result;
    }

    static string ShortPreviewValue(string value)
    {
        if (value == null) return "(нет)";
        return value.Length > 80 ? value.Substring(0, 77) + "..." : value;
    }

    static string DescribePlan(Index before, Index plan, string snapshot, string source, List<string> conflicts)
    {
        var text = new StringBuilder();
        int created = 0, changed = 0, removed = 0;
        foreach (var item in plan)
            if (item.Value == Missing) removed++; else if (before.At(item.Key) == Missing) created++; else changed++;
        text.AppendLine("Создать: " + created + "   Изменить: " + changed + "   Удалить созданное VibeConfig: " + removed);
        text.AppendLine("Состав плана зависит от выбранных модулей и текущей версии игры. При установке он рассчитывается заново.");
        if (conflicts.Count > 0)
        {
            text.AppendLine();
            text.AppendLine("ВНИМАНИЕ: обнаружены внешние изменения (" + conflicts.Count + "). Перед записью требуется отдельное решение:");
            foreach (string key in conflicts) text.AppendLine("  " + key);
        }
        text.AppendLine();
        if (plan.Count == 0) text.AppendLine("Нет отличий: запись файлов игры не требуется.");
        foreach (var item in plan)
        {
            text.AppendLine((item.Value == Missing ? "УДАЛИТЬ " : before.At(item.Key) == Missing ? "СОЗДАТЬ " : "ИЗМЕНИТЬ ") + item.Key);
            bool ini = item.Key.EndsWith(".ini", StringComparison.OrdinalIgnoreCase);
            bool loc = item.Key.EndsWith(".GER", StringComparison.OrdinalIgnoreCase) || item.Key.EndsWith(".INT", StringComparison.OrdinalIgnoreCase);
            if (item.Value == Missing || item.Value == Folder || (!ini && !loc)) continue;
            try
            {
                var from = PreviewKeys(CheckedPath(snapshot, item.Key));
                var to = PreviewKeys(CheckedPath(source, item.Key));
                var keys = new SortedSet<string>(from.Keys, StringComparer.OrdinalIgnoreCase);
                keys.UnionWith(to.Keys);
                int count = 0;
                foreach (string key in keys)
                {
                    string oldValue = null, nextValue = null;
                    from.TryGetValue(key, out oldValue); to.TryGetValue(key, out nextValue);
                    if (String.Equals(oldValue, nextValue, StringComparison.Ordinal)) continue;
                    count++;
                    if (count <= 8) text.AppendLine("  " + key + (ini ? ": " + ShortPreviewValue(oldValue) + " → " + ShortPreviewValue(nextValue) : ""));
                }
                if (count == 0) text.AppendLine("  Отличается форматирование или содержимое вне распознанных ключей.");
                if (count > 8) text.AppendLine("  … и ещё " + (count - 8) + " ключей.");
            }
            catch (IOException) { text.AppendLine("  Детали ключей недоступны; изменение файла проверяется по контрольной сумме."); }
            catch (UnauthorizedAccessException) { text.AppendLine("  Детали ключей недоступны; изменение файла проверяется по контрольной сумме."); }
            catch (ArgumentException) { text.AppendLine("  Детали ключей недоступны; изменение файла проверяется по контрольной сумме."); }
        }
        return text.ToString();
    }

    public string Run(bool restore, bool localization, Action<string> prepare, Func<string, bool> confirm, Action<string> report = null,
        IDictionary<string, Dictionary<string, string>> visualPlans = null, Func<string, bool> review = null)
    {
        if (visualPlans != null && (restore || !localization)) throw new IOException("Некорректный режим локализации.");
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
        // Repair can replace or recreate a GER file without changing the build ID.
        // Never silently accept a changed baseline or archive still-applied modifications.
        // When all tracked changes have already been restored, ask before refreshing.
        if (state != null && !restore && visualPlans != null)
        {
            bool clean = true;
            foreach (var managed in state)
                if (before.At(managed.Key) != baseline.At(managed.Key)) { clean = false; break; }
            if (clean)
            {
                var changed = new List<string>();
                foreach (var plan in visualPlans)
                {
                    if (!MainForm.VisualInstallFileAllowed(plan.Key))
                        throw new IOException("Неизвестная категория локализации.");
                    string target = Ger + "\\" + plan.Key;
                    if (before.At(target) != baseline.At(target)) changed.Add(plan.Key);
                }
                if (changed.Count > 0)
                {
                    string names = String.Join("\n", changed.GetRange(0, Math.Min(changed.Count, 8)).ToArray());
                    if (!confirm("Исходная копия локализации устарела, хотя версия игры не изменилась.\n" + names +
                        "\n\nЕсли вы уже завершили Repair и закрыли официальный лаунчер, создать новую исходную копию текущих файлов? " +
                        "Прежняя копия будет архивирована, активных изменений VibeConfig больше нет.")) return null;
                    CheckGame(Game);
                    Index fresh = Scan(Game);
                    fresh.ExeHash = BuildIdentity(Game);
                    Require(fresh.ExeHash == before.ExeHash && fresh.Count == before.Count, "Файлы игры изменились повторно");
                    foreach (var entry in before)
                        Require(fresh.At(entry.Key) == entry.Value, entry.Key);
                    ArchiveStore();
                    state = null; baseline = null; before = fresh;
                }
            }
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
            var visualReferences = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string source = restore ? original : Stage(transaction, snapshot, before, state, baseline, prepare, visualPlans, visualReferences, original);
            return Commit(restore, localization, confirm, state, baseline, before, id, source, snapshotHash, report, visualReferences, review);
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
        Index baseline, Index before, string id, string source, string snapshotHash, Action<string> report,
        Dictionary<string, string> visualReferences, Func<string, bool> review)
    {
        string transaction = Path.Combine(store, id);
        string snapshot = Path.Combine(transaction, "before");
        var skipped = new List<string>();
        Index plan = restore ? RestorePlan(before, baseline, state, skipped)
            : InstallPlan(before, Scan(source), state, baseline, localization);
        var conflicts = PlanConflicts(before, baseline, state, plan);
        if (!restore && review != null && !review(DescribePlan(before, plan, snapshot, source, conflicts))) return null;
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
        VerifyVisualReferences(visualReferences);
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

// Only a public responder URL and its public field identifiers belong here. No keys,
// tokens, spreadsheet links, contact information, diagnostics or automatic submissions.
static class FeedbackLink
{
    internal const string FormUrl = "https://docs.google.com/forms/d/e/1FAIpQLSdoVA3u4P3SWgUfiDi5qTPDn7Rk13tfHEzX3qqzf5DEOeui6Q/viewform";
    internal const string TypeEntry = "entry.122097920";
    internal const string CategoryEntry = "entry.1618347943";
    internal const string DescriptionEntry = "entry.21443583";
    internal const string VersionEntry = "entry.1522273257";
    internal const int MaxDescriptionLength = 1000;
    // Stay comfortably below legacy Windows/browser URL limits. Longer reports
    // use an explicitly disclosed clipboard paste into the original Google form.
    internal const int MaxUrlLength = 1900;
    internal static readonly string[] Types = { "Сообщение об ошибке", "Предложение по улучшению" };
    internal static readonly string[] Categories = {
        "Производительность", "Графика", "Интерфейс", "Локализация и HUD", "Бинды", "Эффекты", "Программа",
        "Установка и откат", "Обновление", "Прочее / общее"
    };

    internal static string CleanVersion(string value)
    {
        Version version;
        if (String.IsNullOrEmpty(value) || value.Length > 30 || !Version.TryParse(value.Trim(), out version)) return "не указана";
        return version.ToString();
    }

    static bool ValidEntry(string value)
    {
        if (String.IsNullOrEmpty(value) || !value.StartsWith("entry.", StringComparison.Ordinal) || value.Length <= 6 || value.Length > 21) return false;
        for (int i = 6; i < value.Length; i++) if (value[i] < '0' || value[i] > '9') return false;
        return true;
    }

    internal static bool ValidForm(string formUrl, string typeEntry, string categoryEntry, string descriptionEntry, string versionEntry)
    {
        Uri uri;
        if (String.IsNullOrEmpty(formUrl) || !Uri.TryCreate(formUrl, UriKind.Absolute, out uri) ||
            uri.Scheme != Uri.UriSchemeHttps || !String.Equals(uri.Host, "docs.google.com", StringComparison.OrdinalIgnoreCase) ||
            !uri.IsDefaultPort || !String.IsNullOrEmpty(uri.UserInfo) || !String.IsNullOrEmpty(uri.Query) || !String.IsNullOrEmpty(uri.Fragment)) return false;
        string[] parts = uri.AbsolutePath.Split('/');
        if (parts.Length != 6 || parts[0] != "" || parts[1] != "forms" || parts[2] != "d" || parts[3] != "e" || parts[4].Length < 10 || parts[5] != "viewform") return false;
        foreach (char c in parts[4])
            if (!(c >= 'A' && c <= 'Z') && !(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') && c != '_' && c != '-') return false;
        if (!ValidEntry(typeEntry) || !ValidEntry(categoryEntry) || !ValidEntry(descriptionEntry) ||
            (versionEntry != "" && !ValidEntry(versionEntry))) return false;
        var names = new HashSet<string>(StringComparer.Ordinal) { typeEntry, categoryEntry, descriptionEntry };
        if (names.Count != 3 || (!String.IsNullOrEmpty(versionEntry) && !names.Add(versionEntry))) return false;
        return true;
    }

    internal static bool Configured
    {
        get { return ValidForm(FormUrl, TypeEntry, CategoryEntry, DescriptionEntry, VersionEntry); }
    }

    internal static bool TryBuild(string formUrl, string typeEntry, string categoryEntry, string descriptionEntry, string versionEntry,
        string type, string category, string description, string version, out string url, out string error, out bool pasteDescription)
    {
        url = null;
        error = null;
        pasteDescription = false;
        if (!ValidForm(formUrl, typeEntry, categoryEntry, descriptionEntry, versionEntry))
            error = "Форма обратной связи пока недоступна. Текст не был отправлен.";
        else if (Array.IndexOf(Types, type) < 0 || Array.IndexOf(Categories, category) < 0)
            error = "Выберите тип обращения и раздел.";
        else if (String.IsNullOrWhiteSpace(description) || description.Trim().Length < 5)
            error = "Напишите описание (не менее 5 символов).";
        else if (description.Length > MaxDescriptionLength)
            error = "Сократите описание до " + MaxDescriptionLength + " символов.";
        if (error != null) return false;
        try
        {
            var builder = new StringBuilder(formUrl);
            builder.Append("?usp=pp_url");
            AppendField(builder, typeEntry, type);
            AppendField(builder, categoryEntry, category);
            if (!String.IsNullOrEmpty(versionEntry)) AppendField(builder, versionEntry, CleanVersion(version));
            int shortLength = builder.Length;
            AppendField(builder, descriptionEntry, description.Trim());
            if (builder.Length > MaxUrlLength)
            {
                pasteDescription = true;
                builder.Length = shortLength;
            }
            if (builder.Length > MaxUrlLength)
            {
                error = "Не удалось подготовить безопасную ссылку. Текст не был отправлен.";
                return false;
            }
            url = builder.ToString();
            return true;
        }
        catch (UriFormatException)
        {
            error = "В тексте есть некорректные символы. Проверьте описание и попробуйте снова.";
            return false;
        }
    }

    static void AppendField(StringBuilder builder, string key, string value)
    {
        builder.Append('&').Append(key).Append('=').Append(Uri.EscapeDataString(value));
    }

    internal static bool TryBuildConfigured(string type, string category, string description, string version, out string url, out string error, out bool pasteDescription)
    {
        return TryBuild(FormUrl, TypeEntry, CategoryEntry, DescriptionEntry, VersionEntry, type, category, description, version, out url, out error, out pasteDescription);
    }

    internal static void OpenInBrowser(string url)
    {
        // Explicit click only. Do not retry, post through unofficial endpoints, or claim success.
        using (var browser = Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true })) { }
    }
}

sealed class FeedbackDialog : Form
{
    readonly SkinCombo type = new SkinCombo();
    readonly SkinCombo category = new SkinCombo();
    readonly TextBox details = new TextBox();
    readonly Label count = new Label();
    readonly Label hint = new Label();
    readonly Label result = new Label();
    readonly SkinButton send = new SkinButton();
    readonly string version;
    readonly Action<string> openBrowser, copyDescription;
    bool opening, opened;

    internal FeedbackDialog(string version, int section, Action<string> openBrowser, Action<string> copyDescription)
    {
        this.version = FeedbackLink.CleanVersion(version);
        this.openBrowser = openBrowser;
        this.copyDescription = copyDescription;
        Text = "Обратная связь VibeConfig";
        Name = "FeedbackDialog";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ShowInTaskbar = false;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(600, 588);
        Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 10);
        BackColor = Skin.Panel;
        ForeColor = Skin.Text;

        var title = MakeLabel("Расскажите, что можно улучшить", 20, 17, 560, 33, Skin.Text);
        title.Font = new Font(Font.FontFamily, 15, FontStyle.Bold);
        Controls.Add(title);
        Controls.Add(MakeLabel("Сообщите о проблеме или предложите новую возможность.", 20, 56, 560, 30, Skin.Mute));
        Controls.Add(MakeLabel("Тип обращения", 20, 93, 560, 24, Skin.Text));
        type.Name = "feedbackType";
        type.AccessibleName = "Тип обращения";
        type.SetBounds(20, 119, 560, 32);
        type.DropDownStyle = ComboBoxStyle.DropDownList;
        type.BackColor = Skin.Field;
        type.ForeColor = Skin.Text;
        type.Items.AddRange(FeedbackLink.Types);
        type.TabIndex = 0;
        Controls.Add(type);
        Controls.Add(MakeLabel("Раздел программы", 20, 160, 560, 24, Skin.Text));
        category.Name = "feedbackCategory";
        category.AccessibleName = "Раздел программы";
        category.SetBounds(20, 186, 560, 32);
        category.DropDownStyle = ComboBoxStyle.DropDownList;
        category.BackColor = Skin.Field;
        category.ForeColor = Skin.Text;
        category.Items.AddRange(FeedbackLink.Categories);
        category.SelectedIndex = section >= 0 && section < 7 ? section : FeedbackLink.Categories.Length - 1;
        category.TabIndex = 1;
        Controls.Add(category);
        Controls.Add(MakeLabel("Описание", 20, 229, 365, 25, Skin.Text));
        count.SetBounds(388, 229, 192, 25);
        count.ForeColor = Skin.Mute;
        count.TextAlign = ContentAlignment.MiddleRight;
        Controls.Add(count);
        hint.SetBounds(20, 255, 560, 23);
        hint.ForeColor = Skin.Mute;
        Controls.Add(hint);
        details.Name = "feedbackDescription";
        details.AccessibleName = "Описание обращения";
        details.Multiline = true;
        details.AcceptsReturn = true;
        details.ScrollBars = ScrollBars.Vertical;
        details.MaxLength = FeedbackLink.MaxDescriptionLength;
        details.SetBounds(20, 281, 560, 119);
        details.BackColor = Skin.Field;
        details.ForeColor = Skin.Text;
        details.BorderStyle = BorderStyle.FixedSingle;
        details.TabIndex = 2;
        Controls.Add(details);
        string privacy = "При открытии формы выбранные поля переходят в Google Forms" +
            (String.IsNullOrEmpty(FeedbackLink.VersionEntry) ? "." : " вместе с версией " + this.version + ".") +
            " Короткий текст может остаться в истории браузера, длинный копируется в буфер обмена. Не указывайте личные данные, пароли и e-mail. Логи и сведения о ПК не собираются.";
        Controls.Add(MakeLabel(privacy, 20, 410, 560, 83, Skin.Mute));
        result.Name = "feedbackResult";
        result.AccessibleName = "Состояние обращения";
        result.SetBounds(20, 496, 560, 40);
        result.ForeColor = Skin.Text;
        Controls.Add(result);
        send.Name = "feedbackSend";
        send.Text = "Открыть форму Google";
        send.AccessibleDescription = "Открывает заполненную форму в браузере для проверки и окончательной отправки";
        send.Accent = true;
        send.SetBounds(20, 544, 350, 34);
        send.TabIndex = 3;
        send.Click += (s, e) => OpenForm();
        Controls.Add(send);
        var close = new SkinButton();
        close.Text = "Закрыть";
        close.SetBounds(382, 544, 198, 34);
        close.TabIndex = 4;
        close.DialogResult = DialogResult.Cancel;
        Controls.Add(close);
        CancelButton = close;
        type.SelectedIndexChanged += (s, e) => Changed();
        category.SelectedIndexChanged += (s, e) => Changed();
        details.TextChanged += (s, e) => Changed();
        Shown += (s, e) => { Skin.WindowLook(this, Skin.Hud); type.Focus(); };
        Changed();
    }

    Label MakeLabel(string text, int x, int y, int width, int height, Color color)
    {
        var label = new Label();
        label.Text = text;
        label.SetBounds(x, y, width, height);
        label.ForeColor = color;
        return label;
    }

    void Changed()
    {
        opened = false;
        count.Text = details.TextLength + " / " + FeedbackLink.MaxDescriptionLength;
        hint.Text = type.SelectedIndex == 1 ? "Что добавить или изменить и почему это будет полезно?" : "Что произошло? Что ожидалось? Как повторить проблему?";
        string url, error;
        bool paste;
        bool valid = FeedbackLink.TryBuildConfigured(type.SelectedItem as string, category.SelectedItem as string, details.Text, version, out url, out error, out paste);
        send.Text = valid && paste ? "Скопировать текст и открыть форму" : "Открыть форму Google";
        send.Enabled = valid && !opening;
        result.Text = !FeedbackLink.Configured ? "Форма обратной связи пока недоступна. Ничего не отправлено." :
            valid && paste ? "Длинное описание будет скопировано. Вставьте его в форме перед отправкой." :
            "Проверьте заполненную форму и нажмите «Отправить» в браузере.";
    }

    void OpenForm()
    {
        if (opening) return;
        string url, error;
        bool paste;
        if (!FeedbackLink.TryBuildConfigured(type.SelectedItem as string, category.SelectedItem as string, details.Text, version, out url, out error, out paste))
        {
            result.Text = error;
            return;
        }
        opening = true;
        send.Enabled = false;
        try
        {
            if (paste) copyDescription(details.Text.Trim());
            openBrowser(url);
            opened = true;
            // Draft remains in the dialog; only Google Forms reports final submission.
            result.Text = paste ? "Текст скопирован. Вставьте его в поле «Описание» и нажмите «Отправить» в браузере." :
                "Ссылка передана браузеру. Проверьте форму и нажмите «Отправить». До этого обращение не отправлено.";
        }
        catch (Exception)
        {
            opened = false;
            result.Text = "Не удалось подготовить или открыть форму. Проверьте браузер и буфер обмена. Введённый текст сохранён здесь.";
        }
        finally
        {
            opening = false;
            send.Text = paste ? "Скопировать текст и открыть форму" : opened ? "Открыть форму снова" : "Открыть форму Google";
            send.Enabled = true;
        }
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
    public bool WarningIcon;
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
            if (WarningIcon) DrawWarningIcon(e.Graphics, ink);
            else TextRenderer.DrawText(e.Graphics, Text, Font, label, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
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
        if (WarningIcon)
        {
            DrawWarningIcon(e.Graphics, text);
            if (Enabled && Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(4, 4, Math.Max(1, Width - 8), Math.Max(1, Height - 8)), text, fill);
        }
        else TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    void DrawWarningIcon(Graphics g, Color color)
    {
        float x = Width / 2f, y = Height / 2f;
        float size = Math.Min(Width, Height) * 0.30f;
        using (var pen = new Pen(color, 1.8f))
        {
            pen.LineJoin = LineJoin.Round;
            pen.StartCap = pen.EndCap = LineCap.Round;
            g.DrawPolygon(pen, new PointF[] { new PointF(x, y - size), new PointF(x + size, y + size * 0.77f), new PointF(x - size, y + size * 0.77f) });
            g.DrawLine(pen, x, y - size * 0.34f, x, y + size * 0.12f);
        }
        using (var brush = new SolidBrush(color)) g.FillEllipse(brush, x - 1.15f, y + size * 0.35f, 2.3f, 2.3f);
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
