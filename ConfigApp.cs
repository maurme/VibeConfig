using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Windows.Forms;

static class Program
{
    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}

sealed class MainForm : Form
{
    readonly string root = AppDomain.CurrentDomain.BaseDirectory;
    readonly TextBox gameBox = new TextBox();
    readonly Button browse = new Button();
    readonly Label pathLabel = new Label();
    string GamePath { get { return gameBox.Text.Trim().TrimEnd('\\'); } }
    readonly CheckBox[] boxes;
    readonly PictureBox before = new PictureBox();
    readonly PictureBox after = new PictureBox();
    readonly Label status = new Label();
    readonly Label title = new Label();
    readonly Label subtitle = new Label();
    readonly Label beforeLabel = new Label();
    readonly Label afterLabel = new Label();
    readonly Label note = new Label();
    readonly Button install = new Button();
    readonly Button updateButton = new Button();
    readonly Button themeButton = new Button();
    readonly Panel left = new Panel();
    readonly Panel right = new Panel();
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
        "FPS без лимита и стриминг выключен. Память и GC выбираются ниже",
        "Набор графики и уровень качества внутри него",
        "Чёрный вход, нового персонажа создать нельзя",
        "Прозрачные панели и экран экипировки",
        "Цвета HUD, стадии, таймеры, статы, без улиц",
        "Автобег, удержание приседа, выглядывания и прицела",
        "Вспышка, частицы, гильзы и рэгдоллы выключены"
    };
    readonly RadioButton ram16 = new RadioButton();
    readonly RadioButton ram32 = new RadioButton();
    readonly RadioButton gc60 = new RadioButton();
    readonly RadioButton gc0 = new RadioButton();
    readonly ComboBox gfxPack = new ComboBox();
    readonly ComboBox gfxQuality = new ComboBox();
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
    readonly Label presetLabel = new Label();
    readonly ComboBox presetBox = new ComboBox();
    readonly Button savePreset = new Button();
    readonly Button deletePreset = new Button();
    const string BuiltinPreset = "HOSHINIMA";
    const string CustomPreset = "Свой набор";
    bool applyingPreset;
    bool dark = true;

    public MainForm()
    {
        Text = "VibeConfig";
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
        subtitle.Text = "Выберите пресет или отметьте модули вручную";
        subtitle.Left = 30;
        subtitle.Top = 64;
        subtitle.AutoSize = true;

        pathLabel.Text = "Папка игры";
        pathLabel.Left = 30;
        pathLabel.Top = 98;
        pathLabel.AutoSize = true;
        gameBox.Left = 24;
        gameBox.Top = 122;
        gameBox.Width = 760;
        gameBox.Height = 28;
        gameBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        gameBox.Text = LoadGamePath();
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
        presetBox.Height = 28;
        presetBox.DropDownStyle = ComboBoxStyle.DropDownList;
        presetBox.FlatStyle = FlatStyle.Flat;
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

        themeButton.Text = "Светлая тема";
        themeButton.Width = 140;
        themeButton.Height = 36;
        themeButton.FlatStyle = FlatStyle.Flat;
        themeButton.FlatAppearance.BorderSize = 0;
        themeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        themeButton.Click += (s, e) => { dark = !dark; ApplyTheme(); };

        left.Left = 24;
        left.Top = 222;
        left.Width = 430;
        left.Height = 470;
        left.AutoScroll = true;
        left.AutoScrollMinSize = new Size(0, 548);
        left.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;

        boxes = new CheckBox[titles.Length];
        int cardTop = 0;
        for (int i = 0; i < titles.Length; i++)
        {
            int cardHeight = i == 0 ? 120 : (i == 1 ? 92 : 56);
            var card = new Panel();
            card.Left = 0;
            card.Top = cardTop;
            card.Width = 392;
            card.Height = cardHeight;
            card.Tag = i;
            cardTop += cardHeight + 8;

            boxes[i] = new CheckBox();
            boxes[i].Text = titles[i];
            boxes[i].Checked = true;
            boxes[i].Left = 14;
            boxes[i].Top = 6;
            boxes[i].Width = 360;
            boxes[i].Tag = i;
            boxes[i].CheckedChanged += (s, e) =>
            {
                ShowPreview((int)((CheckBox)s).Tag);
                MarkCustomIfNeeded();
            };
            boxes[i].MouseEnter += (s, e) => ShowPreview((int)((CheckBox)s).Tag);

            var hint = new Label();
            hint.Text = hints[i];
            hint.Left = 34;
            hint.Top = 30;
            hint.Width = 350;
            hint.Height = 20;
            hint.Tag = "hint";
            hint.MouseEnter += (s, e) => ShowPreview((int)card.Tag);

            card.Controls.Add(boxes[i]);
            card.Controls.Add(hint);
            if (i == 0)
            {
                var ramPanel = new Panel();
                ramPanel.Left = 34;
                ramPanel.Top = 52;
                ramPanel.Width = 220;
                ramPanel.Height = 26;
                ramPanel.Tag = "group";
                ram16.Text = "16 ГБ";
                ram16.Checked = true;
                ram16.Left = 0;
                ram16.Top = 2;
                ram16.Width = 90;
                ram16.AutoSize = false;
                ram16.CheckedChanged += (s, e) => MarkCustomIfNeeded();
                ram32.Text = "32 ГБ";
                ram32.Left = 106;
                ram32.Top = 2;
                ram32.Width = 90;
                ram32.AutoSize = false;
                ram32.CheckedChanged += (s, e) => MarkCustomIfNeeded();
                ramPanel.Controls.Add(ram16);
                ramPanel.Controls.Add(ram32);

                var gcPanel = new Panel();
                gcPanel.Left = 34;
                gcPanel.Top = 82;
                gcPanel.Width = 220;
                gcPanel.Height = 26;
                gcPanel.Tag = "group";
                gc60.Text = "GC 60";
                gc60.Checked = true;
                gc60.Left = 0;
                gc60.Top = 2;
                gc60.Width = 90;
                gc60.AutoSize = false;
                gc60.CheckedChanged += (s, e) => MarkCustomIfNeeded();
                gc0.Text = "GC 0";
                gc0.Left = 106;
                gc0.Top = 2;
                gc0.Width = 90;
                gc0.AutoSize = false;
                gc0.CheckedChanged += (s, e) => MarkCustomIfNeeded();
                gcPanel.Controls.Add(gc60);
                gcPanel.Controls.Add(gc0);
                card.Controls.Add(ramPanel);
                card.Controls.Add(gcPanel);
            }
            if (i == 1)
            {
                gfxPack.Left = 34;
                gfxPack.Top = 54;
                gfxPack.Width = 200;
                gfxPack.Height = 28;
                gfxPack.DropDownStyle = ComboBoxStyle.DropDownList;
                gfxPack.FlatStyle = FlatStyle.Flat;
                foreach (string name in gfxPackNames) gfxPack.Items.Add(name);
                gfxPack.SelectedIndex = 0;
                gfxPack.SelectedIndexChanged += (s, e) =>
                {
                    UpdateGraphicsHint();
                    MarkCustomIfNeeded();
                };
                gfxQuality.Left = 242;
                gfxQuality.Top = 54;
                gfxQuality.Width = 140;
                gfxQuality.Height = 28;
                gfxQuality.DropDownStyle = ComboBoxStyle.DropDownList;
                gfxQuality.FlatStyle = FlatStyle.Flat;
                foreach (string name in gfxQualityNames) gfxQuality.Items.Add(name);
                gfxQuality.SelectedIndex = 2;
                gfxQuality.SelectedIndexChanged += (s, e) => MarkCustomIfNeeded();
                boxes[i].CheckedChanged += (s, e) => UpdateGraphicsEnabled();
                card.Controls.Add(gfxPack);
                card.Controls.Add(gfxQuality);
            }
            card.MouseEnter += (s, e) => ShowPreview((int)((Panel)s).Tag);
            left.Controls.Add(card);
        }

        right.Left = 474;
        right.Top = 222;
        right.Width = 560;
        right.Height = 470;
        right.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

        beforeLabel.Text = "До";
        beforeLabel.Left = 16;
        beforeLabel.Top = 12;
        beforeLabel.AutoSize = true;
        afterLabel.Text = "После";
        afterLabel.Left = 292;
        afterLabel.Top = 12;
        afterLabel.AutoSize = true;

        before.Left = 16;
        before.Top = 40;
        before.Width = 256;
        before.Height = 200;
        before.SizeMode = PictureBoxSizeMode.Zoom;
        after.Left = 292;
        after.Top = 40;
        after.Width = 256;
        after.Height = 200;
        after.SizeMode = PictureBoxSizeMode.Zoom;

        note.Left = 16;
        note.Top = 256;
        note.Width = 520;
        note.Height = 48;
        note.Text = "Открытые скриншоты APB Reloaded. Это не кадры из вашей игры.";

        install.Text = "Установить выбранное";
        install.Left = 24;
        install.Top = 596;
        install.Width = 240;
        install.Height = 42;
        install.FlatStyle = FlatStyle.Flat;
        install.FlatAppearance.BorderSize = 0;
        install.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        install.Click += (s, e) => Install();

        updateButton.Text = "Проверить обновление";
        updateButton.Left = 280;
        updateButton.Top = 596;
        updateButton.Width = 220;
        updateButton.Height = 42;
        updateButton.FlatStyle = FlatStyle.Flat;
        updateButton.FlatAppearance.BorderSize = 0;
        updateButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        updateButton.Click += (s, e) => CheckUpdate();

        status.Left = 520;
        status.Top = 606;
        status.Width = 740;
        status.Height = 28;
        status.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

        Controls.Add(title);
        Controls.Add(subtitle);
        Controls.Add(pathLabel);
        Controls.Add(gameBox);
        Controls.Add(browse);
        Controls.Add(presetLabel);
        Controls.Add(presetBox);
        Controls.Add(savePreset);
        Controls.Add(deletePreset);
        Controls.Add(themeButton);
        Controls.Add(left);
        Controls.Add(right);
        right.Controls.Add(beforeLabel);
        right.Controls.Add(afterLabel);
        right.Controls.Add(before);
        right.Controls.Add(after);
        right.Controls.Add(note);
        Controls.Add(install);
        Controls.Add(updateButton);
        Controls.Add(status);

        Resize += (s, e) => LayoutChrome();
        LayoutChrome();
        ApplyTheme();
        EnsureBuiltinPreset();
        RefreshPresetList(LoadLastPreset());
        UpdateGraphicsHint();
        UpdateGraphicsEnabled();
        ShowPreview(0);
    }

    void LayoutChrome()
    {
        themeButton.Left = ClientSize.Width - themeButton.Width - 24;
        themeButton.Top = 28;
        browse.Left = ClientSize.Width - browse.Width - 24;
        gameBox.Width = browse.Left - gameBox.Left - 12;
        left.Height = ClientSize.Height - 308;
        int cardWidth = Math.Max(340, left.Width - SystemInformation.VerticalScrollBarWidth - 10);
        foreach (Control cardPanel in left.Controls)
        {
            cardPanel.Width = cardWidth;
            foreach (Control child in cardPanel.Controls)
            {
                if (child is CheckBox) child.Width = cardWidth - 28;
                if (child is Label) child.Width = cardWidth - 48;
                if (child == gfxPack) child.Width = Math.Max(160, cardWidth - 190);
                if (child == gfxQuality)
                {
                    child.Left = gfxPack.Left + gfxPack.Width + 8;
                    child.Width = Math.Max(110, cardWidth - gfxQuality.Left - 12);
                }
            }
        }
        right.Left = 474;
        right.Width = ClientSize.Width - 498;
        right.Height = left.Height;
        after.Left = right.Width - after.Width - 16;
        before.Width = Math.Max(180, (right.Width - 48) / 2);
        after.Width = before.Width;
        after.Left = before.Left + before.Width + 16;
        afterLabel.Left = after.Left;
        note.Width = right.Width - 32;
        install.Top = ClientSize.Height - 62;
        updateButton.Top = install.Top;
        status.Top = ClientSize.Height - 54;
        status.Width = ClientSize.Width - 550;
    }

    void ApplyTheme()
    {
        Color back = dark ? Color.FromArgb(16, 18, 22) : Color.FromArgb(244, 246, 248);
        Color panel = dark ? Color.FromArgb(28, 31, 38) : Color.White;
        Color text = dark ? Color.FromArgb(236, 238, 242) : Color.FromArgb(24, 28, 34);
        Color mute = dark ? Color.FromArgb(156, 164, 176) : Color.FromArgb(96, 104, 116);
        Color accent = Color.FromArgb(255, 122, 48);
        Color card = dark ? Color.FromArgb(36, 40, 48) : Color.FromArgb(236, 239, 243);
        Color field = dark ? Color.FromArgb(22, 24, 30) : Color.White;

        BackColor = back;
        ForeColor = text;
        title.ForeColor = text;
        subtitle.ForeColor = mute;
        status.ForeColor = mute;
        left.BackColor = back;
        right.BackColor = panel;
        beforeLabel.ForeColor = mute;
        afterLabel.ForeColor = mute;
        note.ForeColor = mute;
        before.BackColor = dark ? Color.FromArgb(12, 13, 16) : Color.FromArgb(230, 233, 237);
        after.BackColor = before.BackColor;

        themeButton.Text = dark ? "Светлая тема" : "Тёмная тема";
        themeButton.BackColor = card;
        themeButton.ForeColor = text;
        browse.BackColor = card;
        browse.ForeColor = text;
        updateButton.BackColor = card;
        updateButton.ForeColor = text;
        savePreset.BackColor = card;
        savePreset.ForeColor = text;
        deletePreset.BackColor = card;
        deletePreset.ForeColor = text;
        pathLabel.ForeColor = mute;
        presetLabel.ForeColor = mute;
        gameBox.BackColor = field;
        gameBox.ForeColor = text;
        gameBox.BorderStyle = BorderStyle.FixedSingle;
        presetBox.BackColor = field;
        presetBox.ForeColor = text;
        gfxPack.BackColor = field;
        gfxPack.ForeColor = text;
        gfxQuality.BackColor = field;
        gfxQuality.ForeColor = text;
        install.BackColor = accent;
        install.ForeColor = Color.White;

        foreach (Control cardPanel in left.Controls)
        {
            cardPanel.BackColor = card;
            ThemeChildren(cardPanel, card, field, text, mute);
        }
    }

    void ThemeChildren(Control parent, Color card, Color field, Color text, Color mute)
    {
        foreach (Control child in parent.Controls)
        {
            child.BackColor = child is ComboBox ? field : card;
            child.ForeColor = child is Label ? mute : text;
            if (child is RadioButton) child.ForeColor = text;
            if (child.HasChildren) ThemeChildren(child, card, field, text, mute);
        }
    }

    void ShowPreview(int index)
    {
        LoadPic(before, keys[index] + "-before.png");
        LoadPic(after, keys[index] + "-after.png");
    }

    void LoadPic(PictureBox box, string name)
    {
        string path = Path.Combine(root, "Images", name);
        if (box.Image != null) box.Image.Dispose();
        box.Image = File.Exists(path) ? Image.FromFile(path) : null;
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
        data["gfxpack"] = "hoshinima";
        data["gfxquality"] = "3";
        return data;
    }

    Dictionary<string, string> CurrentSettings()
    {
        var data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < keys.Length; i++)
            data[keys[i]] = boxes[i].Checked ? "1" : "0";
        data["ram"] = ram32.Checked ? "32" : "16";
        data["gc"] = gc0.Checked ? "0" : "60";
        data["gfxpack"] = SelectedGraphicsPack();
        data["gfxquality"] = SelectedGraphicsQuality().ToString();
        return data;
    }

    void WritePresetFile(string path, Dictionary<string, string> data)
    {
        var lines = new List<string>();
        foreach (string key in keys)
            lines.Add(key + "=" + (data.ContainsKey(key) ? data[key] : "0"));
        lines.Add("ram=" + (data.ContainsKey("ram") ? data["ram"] : "16"));
        lines.Add("gc=" + (data.ContainsKey("gc") ? data["gc"] : "60"));
        lines.Add("gfxpack=" + (data.ContainsKey("gfxpack") ? data["gfxpack"] : "hoshinima"));
        lines.Add("gfxquality=" + (data.ContainsKey("gfxquality") ? data["gfxquality"] : "3"));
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
            string pack;
            data.TryGetValue("gfxpack", out pack);
            SelectGraphicsPack(pack);
            string quality;
            int level = 3;
            if (data.TryGetValue("gfxquality", out quality)) int.TryParse(quality, out level);
            if (level < 1 || level > 5) level = 3;
            gfxQuality.SelectedIndex = level - 1;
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
        string leftPack, rightPack, leftQuality, rightQuality;
        current.TryGetValue("gfxpack", out leftPack);
        data.TryGetValue("gfxpack", out rightPack);
        current.TryGetValue("gfxquality", out leftQuality);
        data.TryGetValue("gfxquality", out rightQuality);
        if (!string.Equals(leftPack ?? "hoshinima", string.IsNullOrEmpty(rightPack) ? "hoshinima" : rightPack.Trim(), StringComparison.OrdinalIgnoreCase)) return false;
        return (leftQuality ?? "3") == (string.IsNullOrEmpty(rightQuality) ? "3" : rightQuality.Trim());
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
            UpdateDeleteEnabled();
    }

    void OnPresetSelected()
    {
        if (applyingPreset) return;
        string name = presetBox.SelectedItem as string;
        if (string.IsNullOrEmpty(name) || name == CustomPreset)
        {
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
        UpdateDeleteEnabled();
        status.Text = "Загружен пресет " + name + ".";
    }

    void MarkCustomIfNeeded()
    {
        if (applyingPreset) return;
        string name = presetBox.SelectedItem as string;
        if (string.IsNullOrEmpty(name) || name == CustomPreset) return;
        if (MatchesSettings(ReadPresetFile(PresetPath(name)))) return;
        applyingPreset = true;
        try { presetBox.SelectedItem = CustomPreset; }
        finally { applyingPreset = false; }
        UpdateDeleteEnabled();
        status.Text = "Настройки изменены. Можно сохранить их как новый пресет.";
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
        using (var dialog = new NamePrompt(dark))
        {
            string selected = presetBox.SelectedItem as string;
            if (!string.IsNullOrEmpty(selected) && selected != CustomPreset && !selected.Equals(BuiltinPreset, StringComparison.OrdinalIgnoreCase))
                dialog.PresetName = selected;
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            string name = CleanPresetName(dialog.PresetName);
            if (string.IsNullOrEmpty(name))
            {
                status.Text = "Укажите название пресета.";
                return;
            }
            if (name.Equals(BuiltinPreset, StringComparison.OrdinalIgnoreCase) || name.Equals(CustomPreset, StringComparison.OrdinalIgnoreCase))
            {
                status.Text = "Это имя занято. Выберите другое название.";
                return;
            }
            Directory.CreateDirectory(PresetDir);
            string path = PresetPath(name);
            if (File.Exists(path) && MessageBox.Show(this, "Пресет " + name + " уже есть. Перезаписать?", "Пресет", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            WritePresetFile(path, CurrentSettings());
            RefreshPresetList(name);
            status.Text = "Пресет " + name + " сохранён.";
        }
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
        try
        {
            string game = GamePath;
            if (!IsGameFolder(game))
                throw new Exception("Выберите папку APB Reloaded, в которой есть Binaries\\APB.exe.");
            File.WriteAllText(Path.Combine(root, "gamepath.txt"), game, Encoding.UTF8);
            if (Process.GetProcessesByName("APB").Length > 0)
                throw new Exception("Сначала закройте APB Reloaded.");

            if (boxes[0].Checked) ApplyPerformance(game, ram32.Checked, gc0.Checked);
            if (boxes[1].Checked) ApplyGraphics(game);
            if (boxes[0].Checked) ApplyMemory(game, ram32.Checked);
            if (boxes[2].Checked) ApplyLogin(game, true);
            if (boxes[3].Checked) ApplyUi(game);
            if (boxes[4].Checked) ApplyLocalization(game);
            if (boxes[5].Checked) ApplyBinds(game);
            if (boxes[6].Checked) ApplyFx(game);
            UpdateShortcut(game, boxes[4].Checked);
            status.Text = "Готово. Запускайте игру ярлыком APB Reloaded на рабочем столе.";
        }
        catch (Exception ex)
        {
            status.Text = ex.Message;
        }
    }

    void ApplyPerformance(string game, bool ram32, bool gcOff)
    {
        string gcValue = gcOff ? "TimeBetweenPurgingPendingKillObjects=0" : "TimeBetweenPurgingPendingKillObjects=60";
        Patch(Path.Combine(game, @"Engine\Config\BaseEngine.ini"), line =>
        {
            line = Replace(line, "MaxClientFrameRate=", "MaxClientFrameRate=0");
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
        SetKey(Path.Combine(game, @"APBGame\Config\APBEngine.ini"), "TimeBetweenPurgingPendingKillObjects=", gcValue);
        SetKey(Path.Combine(game, @"APBGame\Config\APBEngine.ini"), "m_bUseDiskCache=", "m_bUseDiskCache=True");
        SetKey(Path.Combine(game, @"APBGame\Config\DefaultEngine.ini"), "m_bUseDiskCache=", "m_bUseDiskCache=True");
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
        int index = gfxQuality.SelectedIndex;
        if (index < 0 || index > 4) return 3;
        return index + 1;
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
        gfxPack.Enabled = on;
        gfxQuality.Enabled = on;
    }

    void UpdateGraphicsHint()
    {
        string pack = SelectedGraphicsPack();
        string text = "Набор графики и уровень качества внутри него";
        if (pack == "hoshinima") text = "Текущий low poly: простой мир, читаемые символы";
        else if (pack == "flaws") text = "Flaws: стандарт, low poly или максимум через качество";
        else if (pack == "lazer-mix") text = "Lazer Mix: баланс мира, персонажей и машин";
        else if (pack == "lazer-low") text = "Lazer Low: clay-машины и самый простой вид";
        else if (pack == "lazer-high") text = "Lazer High: более детальный мир";
        else if (pack == "writch") text = "Writch: clay, low poly, свой medium и максимум";
        foreach (Control cardPanel in left.Controls)
        {
            if (!(cardPanel is Panel) || (int)cardPanel.Tag != 1) continue;
            foreach (Control child in cardPanel.Controls)
                if (child is Label) child.Text = text;
        }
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
        if (Directory.Exists(ger)) Directory.Delete(ger, true);
        Directory.CreateDirectory(ger);
        foreach (string file in Directory.GetFiles(Path.Combine(root, @"APBGame\Localization\GER")))
            File.Copy(file, Path.Combine(ger, Path.GetFileName(file)), true);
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

    void CheckUpdate()
    {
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
            string latest = tag.Trim().TrimStart('v', 'V');
            if (CompareVersion(latest, current) <= 0)
            {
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
            status.Text = UpdateError(ex);
        }
        finally
        {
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

sealed class NamePrompt : Form
{
    readonly TextBox box = new TextBox();
    public string PresetName
    {
        get { return box.Text; }
        set { box.Text = value ?? ""; }
    }

    public NamePrompt(bool dark)
    {
        Text = "Сохранить пресет";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(380, 148);
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        Font = new Font("Segoe UI", 10);

        var label = new Label();
        label.Text = "Название пресета";
        label.Left = 18;
        label.Top = 16;
        label.AutoSize = true;

        box.Left = 18;
        box.Top = 44;
        box.Width = 344;
        box.Height = 28;

        var ok = new Button();
        ok.Text = "Сохранить";
        ok.Left = 146;
        ok.Top = 96;
        ok.Width = 110;
        ok.Height = 32;
        ok.DialogResult = DialogResult.OK;
        ok.FlatStyle = FlatStyle.Flat;
        ok.FlatAppearance.BorderSize = 0;

        var cancel = new Button();
        cancel.Text = "Отмена";
        cancel.Left = 264;
        cancel.Top = 96;
        cancel.Width = 98;
        cancel.Height = 32;
        cancel.DialogResult = DialogResult.Cancel;
        cancel.FlatStyle = FlatStyle.Flat;
        cancel.FlatAppearance.BorderSize = 0;

        Color back = dark ? Color.FromArgb(16, 18, 22) : Color.FromArgb(244, 246, 248);
        Color text = dark ? Color.FromArgb(236, 238, 242) : Color.FromArgb(24, 28, 34);
        Color mute = dark ? Color.FromArgb(156, 164, 176) : Color.FromArgb(96, 104, 116);
        Color card = dark ? Color.FromArgb(36, 40, 48) : Color.FromArgb(236, 239, 243);
        Color field = dark ? Color.FromArgb(22, 24, 30) : Color.White;
        Color accent = Color.FromArgb(255, 122, 48);

        BackColor = back;
        ForeColor = text;
        label.ForeColor = mute;
        box.BackColor = field;
        box.ForeColor = text;
        box.BorderStyle = BorderStyle.FixedSingle;
        ok.BackColor = accent;
        ok.ForeColor = Color.White;
        cancel.BackColor = card;
        cancel.ForeColor = text;

        AcceptButton = ok;
        CancelButton = cancel;
        Controls.Add(label);
        Controls.Add(box);
        Controls.Add(ok);
        Controls.Add(cancel);
    }
}
