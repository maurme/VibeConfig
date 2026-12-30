using System;
using System.IO;

static class VersionGuardTests
{
    static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception("FAIL: " + message);
        Console.WriteLine("PASS: " + message);
    }

    static void PatchVersion(string folder, string version)
    {
        File.WriteAllText(Path.Combine(folder, "Patches.xml"),
            "<Patches><Patch Name=\"Client\" Version=\"" + version + "\" /></Patches>");
    }

    static T Field<T>(MainForm form, string name)
    {
        return (T)typeof(MainForm).GetField(name, System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic).GetValue(form);
    }

    static void TestVisualLocalizationTransactions()
    {
        string previous = GameBackup.FixtureGamePath;
        string folder = Path.Combine(Path.GetTempPath(), "VibeConfigVisualFixture-" + Guid.NewGuid().ToString("N"));
        string intDir = Path.Combine(folder, @"APBGame\Localization\INT");
        string gerDir = Path.Combine(folder, @"APBGame\Localization\GER");
        Directory.CreateDirectory(Path.Combine(folder, "Binaries"));
        Directory.CreateDirectory(intDir);
        Directory.CreateDirectory(gerDir);
        File.WriteAllText(Path.Combine(folder, @"Binaries\APB.exe"), "synthetic fixture only");
        PatchVersion(folder, "1.34.0.1");
        GameBackup.FixtureGamePath = Path.GetFullPath(folder).TrimEnd('\\');
        GameBackup.FixtureRunningProcess = null;
        try
        {
            const string menu = "HUDPopUpMenuItems.GER", market = "MarketplaceTimeLeft.GER";
            const string kMenu = "HUDPopUpMenuItems_Options_LocalisationText";
            const string kMarket = "MarketplaceTimeLeft_VeryShort_DisplayString";
            const string gear = "<Images:Menu.Gear;Resize=TRUE XL=16 YL=16>";
            const string clock = "<Images:Menu.Clock;Resize=TRUE XL=16 YL=16>";
            string intMenu = Path.Combine(intDir, "HUDPopUpMenuItems.INT");
            string intMarket = Path.Combine(intDir, "MarketplaceTimeLeft.INT");
            string gerMenu = Path.Combine(gerDir, menu), gerMarket = Path.Combine(gerDir, market);
            string personal = Path.Combine(gerDir, "Personal.GER");
            string eula = Path.Combine(gerDir, "eUlA.gEr"), coc = Path.Combine(gerDir, "COC.GER");
            File.WriteAllText(eula, "legal original EULA");
            File.WriteAllText(coc, "legal original COC");
            string unknown = Path.Combine(gerDir, "UserData.bin");
            File.WriteAllText(unknown, "unrelated binary fixture");
            string m = "[HUDPopUpMenuItems]\r\n" + kMenu + "=Options\r\nOther=Keep me\r\n";
            string t = "[MarketplaceTimeLeft]\r\n" + kMarket + "=<<30m\r\nOther=Keep me\r\n";
            string originalGer = m.Replace("=Options", "=Persoenliche Optionen");
            File.WriteAllText(intMenu, m, System.Text.Encoding.Unicode);
            File.WriteAllText(intMarket, t, System.Text.Encoding.Unicode);
            File.WriteAllText(gerMenu, originalGer, System.Text.Encoding.Unicode);
            File.WriteAllText(personal, "player-owned file");
            byte[] menuOriginal = File.ReadAllBytes(gerMenu);
            byte[] englishMenu = File.ReadAllBytes(intMenu), englishMarket = File.ReadAllBytes(intMarket);
            var both = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>>();
            both[menu] = new System.Collections.Generic.Dictionary<string, string> { { kMenu, gear } };
            both[market] = new System.Collections.Generic.Dictionary<string, string> { { kMarket, clock } };
            var onlyMenu = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>>();
            onlyMenu[menu] = new System.Collections.Generic.Dictionary<string, string> { { kMenu, clock } };
            var onlyMarket = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>>();
            onlyMarket[market] = both[market];
            Action<string> noOtherModules = stage => { };
            Func<string, bool> yes = message => true;
            foreach (string forbidden in new[] { "EULA.GER", "eUlA.gEr", "COC.GER", "Privacy.GER",
                "SecurityViolations.GER", "TOS.GER", "PatchNotes.GER", "..\\HUDPopUpMenuItems.GER", "../HUDPopUpMenuItems.GER",
                "HUDPopUpMenuItems.exe", "Sub\\HUDPopUpMenuItems.GER", "HUDPopUpMenuItems.GER:evil", "UserData.bin" })
            {
                Assert(!MainForm.VisualInstallFileAllowed(forbidden), "unsafe localization path rejected: " + forbidden);
                bool forbiddenRejected = false;
                var invalid = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>>();
                invalid[forbidden] = new System.Collections.Generic.Dictionary<string, string> { { kMenu, gear } };
                try { using (var backup = new GameBackup(folder)) backup.Run(false, true, noOtherModules, yes, null, invalid); }
                catch (IOException) { forbiddenRejected = true; }
                Assert(forbiddenRejected && File.ReadAllText(eula) == "legal original EULA" &&
                    File.ReadAllText(coc) == "legal original COC" && File.ReadAllText(unknown) == "unrelated binary fixture",
                    "transaction rejects unsafe file and preserves legal/player files");
            }
            Assert(!MainForm.IsVisualLocalizationKey(menu, "Legal|EULA") &&
                !MainForm.IsVisualLocalizationKey("APBUserInterface.GER", "WeaponHUD|Reload"),
                "system and gameplay messages not installable");
            var illegalKey = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, string>>();
            illegalKey[menu] = new System.Collections.Generic.Dictionary<string, string> { { "Legal|EULA", gear } };
            bool keyRejected = false;
            try { using (var backup = new GameBackup(folder)) backup.Run(false, true, noOtherModules, yes, null, illegalKey); }
            catch (IOException) { keyRejected = true; }
            Assert(keyRejected && LocalIconPatch.SameBytes(menuOriginal, File.ReadAllBytes(gerMenu)), "protected key transaction rejected without writes");
            Assert(LocalIconPatch.SelfTest() == 8, "eight pure localization text tests");
            Assert(LocalIconPatch.StyleSelfTest() == 5, "five style color and label tests");
            using (var backup = new GameBackup(folder)) backup.Run(false, true, noOtherModules, yes, null, both);
            Assert(File.ReadAllText(gerMenu) == originalGer.Replace("=Persoenliche", "=" + gear + " Persoenliche") &&
                File.ReadAllText(gerMarket) == t.Replace("=<<30m", "=" + clock + " <<30m"),
                "visual preset changes selected keys while preserving original GER text and creates missing file");
            Assert(LocalIconPatch.SameBytes(englishMenu, File.ReadAllBytes(intMenu)) &&
                LocalIconPatch.SameBytes(englishMarket, File.ReadAllBytes(intMarket)) && File.ReadAllText(personal) == "player-owned file",
                "visual preset preserves source INT and unrelated GER");
            using (var backup = new GameBackup(folder)) backup.Run(false, true, noOtherModules, yes, null, onlyMenu);
            Assert(!File.Exists(gerMarket) && File.ReadAllText(gerMenu) == originalGer.Replace("=Persoenliche", "=" + clock + " Persoenliche"),
                "switching visual preset removes previous generated file and never stacks icons");
            using (var backup = new GameBackup(folder)) backup.Run(false, true, noOtherModules, yes, null, onlyMarket);
            Assert(LocalIconPatch.SameBytes(menuOriginal, File.ReadAllBytes(gerMenu)) && File.Exists(gerMarket),
                "deselecting original GER file restores its byte-exact baseline");
            using (var backup = new GameBackup(folder)) backup.Run(true, false, noOtherModules, yes);
            Assert(LocalIconPatch.SameBytes(menuOriginal, File.ReadAllBytes(gerMenu)) && !File.Exists(gerMarket) && File.ReadAllText(personal) == "player-owned file",
                "visual preset rollback preserves all original and unrelated localization files");
            Assert(File.ReadAllText(eula) == "legal original EULA" && File.ReadAllText(coc) == "legal original COC" &&
                File.ReadAllText(unknown) == "unrelated binary fixture", "legal and unrelated extensions survive normal install, switches and rollback");

            // Same client version, but official Repair refreshed a previously restored localization file.
            string repairedGer = m.Replace("=Options", "=Repaired options");
            File.WriteAllText(gerMenu, repairedGer, System.Text.Encoding.Unicode);
            byte[] repairedBytes = File.ReadAllBytes(gerMenu);
            bool prompted = false;
            string declined;
            using (var backup = new GameBackup(folder))
                declined = backup.Run(false, true, noOtherModules, message => { prompted = true; return false; }, null, onlyMenu);
            Assert(prompted && declined == null && LocalIconPatch.SameBytes(repairedBytes, File.ReadAllBytes(gerMenu)),
                "same-build repair requires confirmation and leaves files untouched when declined");
            using (var backup = new GameBackup(folder)) backup.Run(false, true, noOtherModules, yes, null, onlyMenu);
            Assert(File.ReadAllText(gerMenu) == repairedGer.Replace("=Repaired", "=" + clock + " Repaired"),
                "same-build confirmed repair creates a fresh original before applying");
            using (var backup = new GameBackup(folder)) backup.Run(true, false, noOtherModules, yes);
            Assert(LocalIconPatch.SameBytes(repairedBytes, File.ReadAllBytes(gerMenu)) && File.ReadAllText(personal) == "player-owned file",
                "rollback after same-build repair restores the refreshed original byte for byte");

            using (var backup = new GameBackup(folder)) backup.Run(false, true, noOtherModules, yes, null, both);
            File.WriteAllText(gerMenu, "player changed target externally");
            bool conflict = false;
            try { using (var backup = new GameBackup(folder)) backup.Run(false, true, noOtherModules, yes, null, onlyMenu); }
            catch (IOException) { conflict = true; }
            Assert(conflict && File.ReadAllText(gerMenu) == "player changed target externally" && File.Exists(gerMarket),
                "visual preset refuses to overwrite an externally changed file");
        }
        finally
        {
            GameBackup.FixtureGamePath = previous;
            GameBackup.FixtureRunningProcess = null;
        }
    }

    static void TestInterface()
    {
        System.Windows.Forms.Application.EnableVisualStyles();
        System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
        using (var form = new MainForm())
        {
            var feedback = Field<SkinButton>(form, "feedbackButton");
            var theme = Field<SkinButton>(form, "themeButton");
            Assert(feedback.WarningIcon && feedback.AccessibleName == "Обратная связь" && feedback.Right < theme.Left && feedback.Top == theme.Top,
                "main window exposes accessible warning icon without overlapping personalization");
            var boxes = Field<System.Windows.Forms.CheckBox[]>(form, "boxes");
            var ram = Field<SkinRadio>(form, "ram32");
            var gc = Field<SkinRadio>(form, "gc0");
            var fps = Field<SkinRadio>(form, "fpsCustom");
            bool defaultNone = true;
            foreach (var box in boxes) if (box.Checked) defaultNone = false;
            Assert(defaultNone, "new safe preset has no modules selected");
            var old = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var key in new[] { "perf", "gfx", "login", "ui", "loc", "bind", "fx" }) old[key] = "1";
            old["gfxpack"] = "hoshinima"; old["gc"] = "0";
            MainForm.SanitizePresetForSafety(old);
            Assert(old["perf"] == "1" && old["gc"] == "60" && old["gfx"] == "0" && old["login"] == "0" &&
                old["ui"] == "0" && old["loc"] == "0" && old["bind"] == "0" && old["fx"] == "0",
                "old preset normalizes risky module and GC flags to safe off");
            old["locdraft"] = "1"; old["loc"] = "1"; old["gfxpack"] = "original"; old["gfx"] = "1";
            MainForm.SanitizePresetForSafety(old);
            Assert(old["loc"] == "1" && old["gfx"] == "1", "safe draft and standard graphics selections survive preset migration");
            Assert(typeof(MainForm).GetMethod("UpdateShortcut", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic) == null, "automatic scheduled task and shortcut creation entry point removed");
            boxes[0].Checked = true;
            ram.Checked = fps.Checked = true;
            Assert(ram.Checked && !gc.Enabled && fps.Checked, "RAM and FPS remain independent; risky GC0 stays disabled");
            boxes[0].Checked = false;
            Assert(!ram.Enabled && !gc.Enabled && !fps.Enabled && ram.Checked && !gc.Checked && fps.Checked,
                "disabled performance preserves options but prevents interaction");
            boxes[0].Checked = true;
            Assert(ram.Enabled && !gc.Enabled && fps.Enabled && ram.Checked && !gc.Checked && fps.Checked,
                "performance re-enabled with previous choices");
            boxes[1].Checked = false;
            boxes[4].Checked = false;
            Assert(Field<SkinCombo>(form, "gfxPack").Enabled && Field<SkinCombo>(form, "locScheme").Enabled &&
                Field<SkinCheck>(form, "locStages").Enabled, "held author graphics/localization remain inspectable");
            boxes[1].Checked = true;
            var qualitySteps = Field<QualitySteps>(form, "gfxQuality");
            var graphicsPack = Field<SkinCombo>(form, "gfxPack");
            var selectedQuality = typeof(MainForm).GetMethod("SelectedGraphicsQuality", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic);
            graphicsPack.SelectedIndex = 0;
            qualitySteps.SelectedIndex = 4;
            Assert(!qualitySteps.Enabled && (int)selectedQuality.Invoke(form, null) == 3,
                "HOSHINIMA hides quality selection and always uses author's level three");
            graphicsPack.SelectedIndex = 1;
            qualitySteps.SelectedIndex = 0;
            Assert(qualitySteps.Enabled && (int)selectedQuality.Invoke(form, null) == 1,
                "other graphics packs retain five selectable levels");
            qualitySteps.SelectedIndex = 4;
            Assert((int)selectedQuality.Invoke(form, null) == 5, "quality step preview maps to bucket five");
            foreach (int i in new[] { 1, 2, 3, 5, 6 })
            {
                boxes[i].Checked = true;
                Assert(!boxes[i].Checked && !boxes[i].Enabled, "held module cannot be enabled through old UI state");
            }
            graphicsPack.SelectedIndex = graphicsPack.Items.Count - 1;
            Assert(boxes[1].Enabled && qualitySteps.Enabled, "standard graphics option is writable");
            var toggle = typeof(MainForm).GetMethod("ToggleAllModules", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic);
            toggle.Invoke(form, null);
            bool none = true;
            foreach (var box in boxes) if (box.Checked) none = false;
            Assert(none && !Field<SkinButton>(form, "install").Enabled, "clear all disables install with no selected modules");
            toggle.Invoke(form, null);
            Assert(boxes[0].Checked && boxes[1].Checked && !boxes[2].Checked && !boxes[3].Checked &&
                !boxes[4].Checked && !boxes[5].Checked && !boxes[6].Checked && Field<SkinButton>(form, "install").Enabled,
                "select available enables only performance and standard graphics");
            Assert(MainForm.NewerRelease("1.7.0", "v1.8.0") == "1.8.0", "new release is recognized");
            Assert(MainForm.NewerRelease("1.7.0", "v1.7.0") == null &&
                MainForm.NewerRelease("1.7.0", "v1.6.9") == null &&
                MainForm.NewerRelease("1.7.0", "not-a-release") == null,
                "equal, older or invalid releases do not advertise update");
            var show = typeof(MainForm).GetMethod("ShowUpdateAvailable", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic);
            int fullWidth = Field<SkinButton>(form, "install").Width;
            show.Invoke(form, new object[] { "1.8.0" });
            Assert(Field<bool>(form, "updateAvailable") && Field<SkinButton>(form, "updateButton").Accent &&
                Field<SkinButton>(form, "updateButton").Text.Contains("1.8.0"), "available release uses highlighted version button");
            show.Invoke(form, new object[] { null });
            Assert(!Field<bool>(form, "updateAvailable") && Field<SkinButton>(form, "install").Width == fullWidth,
                "hiding updater restores action bar width");
            var install = Field<SkinButton>(form, "install");
            typeof(MainForm).GetMethod("ReportFileProgress", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic).Invoke(form, new object[] { install, "Запись 1/2" });
            Assert(install.Text == "Запись 1/2" && Field<System.Windows.Forms.Label>(form, "status").Text == "Запись 1/2",
                "actual operation progress is exposed in button and status");
            form.ChooseStyle("hoshinima");
            Assert(Skin.Hud && form.CurrentLook.Name == "HOSHINIMA" && Skin.Back.R < 10 && Skin.Accent.R > 220 && form.AuroraOn,
                "HOSHINIMA theme is available and defaults to black, gray, red and digital rain");
            var checkCenter = Skin.IndicatorCenter(boxes[0].Height);
            var checkReticle = Skin.IndicatorReticle(boxes[0].Height);
            var radioCenter = Skin.IndicatorCenter(ram.Height);
            var radioReticle = Skin.IndicatorReticle(ram.Height);
            Assert(checkCenter.X * 2 == checkReticle.Left + checkReticle.Right && checkCenter.Y * 2 == checkReticle.Top + checkReticle.Bottom &&
                radioCenter.X * 2 == radioReticle.Left + radioReticle.Right && radioCenter.Y * 2 == radioReticle.Top + radioReticle.Bottom,
                "HUD indicators and targeting reticles share the exact same center");
            var getStyle = typeof(System.Windows.Forms.Control).GetMethod("GetStyle", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert((bool)getStyle.Invoke(Field<System.Windows.Forms.Panel>(form, "left"), new object[] { System.Windows.Forms.ControlStyles.OptimizedDoubleBuffer }) &&
                (bool)getStyle.Invoke(Field<System.Windows.Forms.Panel>(form, "right"), new object[] { System.Windows.Forms.ControlStyles.OptimizedDoubleBuffer }),
                "both main menu panels are double-buffered to prevent flicker");
            Assert((bool)getStyle.Invoke(Field<System.Windows.Forms.Panel>(form, "fpsTrack"), new object[] { System.Windows.Forms.ControlStyles.OptimizedDoubleBuffer }) &&
                (bool)getStyle.Invoke(Field<System.Windows.Forms.Panel>(form, "fpsTrack"), new object[] { System.Windows.Forms.ControlStyles.AllPaintingInWmPaint }),
                "FPS slider draws the background and track in one buffered pass");
            Assert(install.BackColor.A == 255 && Field<System.Windows.Forms.Label>(form, "title") is HudLabel &&
                ram.BackColor.A == 255 && boxes[0].BackColor.A == 255,
                "HUD controls do not use WinForms simulated transparency");
            var layer = typeof(MainForm).GetMethod("PaintRainLayer", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic);
            var sidebar = Field<System.Windows.Forms.Panel>(form, "left");
            using (var whole = new System.Drawing.Bitmap(form.ClientSize.Width, form.ClientSize.Height))
            using (var part = new System.Drawing.Bitmap(sidebar.Width, sidebar.Height))
            {
                using (var graphics = System.Drawing.Graphics.FromImage(whole)) layer.Invoke(form, new object[] { form, graphics });
                using (var graphics = System.Drawing.Graphics.FromImage(part)) layer.Invoke(form, new object[] { sidebar, graphics });
                bool aligned = true;
                int visibleRain = 0;
                for (int y = 0; y < part.Height; y += 2) for (int x = 0; x < part.Width; x += 2)
                {
                    var pixel = part.GetPixel(x, y);
                    if (pixel.A != 0) visibleRain++;
                    if (pixel.ToArgb() != whole.GetPixel(x + sidebar.Left, y + sidebar.Top).ToArgb()) aligned = false;
                }
                Assert(aligned && visibleRain > 0, "sidebar and main background sample one continuous rain frame");
            }
            string actionText = install.Text;
            install.Text = "";
            using (var rendered = new System.Drawing.Bitmap(install.Width, install.Height))
            using (var expected = new System.Drawing.Bitmap(install.Width, install.Height))
            {
                install.DrawToBitmap(rendered, new System.Drawing.Rectangle(0, 0, rendered.Width, rendered.Height));
                using (var graphics = System.Drawing.Graphics.FromImage(expected))
                    form.PaintHudControlBackground(install, graphics);
                int samples = 0, matching = 0;
                for (int y = 2; y < rendered.Height - 2; y += 2) for (int x = 2; x < rendered.Width - 2; x += 2)
                {
                    samples++;
                    if (rendered.GetPixel(x, y).ToArgb() == expected.GetPixel(x, y).ToArgb()) matching++;
                }
                Assert(matching >= samples * 95 / 100, "empty HUD action paints only its own background, never neighboring labels");
            }
            install.Text = actionText;
            var motion = (HudMotion)typeof(SkinButton).GetField("motion", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic).GetValue(install);
            typeof(SkinButton).GetMethod("OnMouseEnter", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic).Invoke(install, new object[] { EventArgs.Empty });
            motion.Step();
            Assert(motion.Amount > 0 && motion.Amount < 1, "HUD reticle advances gradually instead of snapping");
            for (int i = 0; i < 12; ++i) motion.Step();
            Assert(motion.Amount == 1, "HUD reticle settles at full lock");
            using (var bitmap = new System.Drawing.Bitmap(install.Width, install.Height))
            {
                install.DrawToBitmap(bitmap, new System.Drawing.Rectangle(0, 0, install.Width, install.Height));
                int red = 0, dark = 0;
                for (int y = 0; y < bitmap.Height; y++) for (int x = 0; x < bitmap.Width; x++)
                {
                    var pixel = bitmap.GetPixel(x, y);
                    if (pixel.R > 150 && pixel.R > pixel.G * 2) red++;
                    if (pixel.R < 32 && pixel.G < 32 && pixel.B < 32) dark++;
                }
                Assert(red > 10 && dark > bitmap.Width * bitmap.Height / 2, "HUD button renders red targeting outline over dark hollow interior");
            }
            typeof(SkinButton).GetMethod("OnMouseLeave", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic).Invoke(install, new object[] { EventArgs.Empty });
            for (int i = 0; i < 12; ++i) motion.Step();
            Assert(motion.Amount == 0, "HUD reticle retracts and stops after mouse leaves");
            form.ChooseAurora(false);
            using (var checkImage = new System.Drawing.Bitmap(boxes[0].Width, boxes[0].Height))
            using (var radioImage = new System.Drawing.Bitmap(ram.Width, ram.Height))
            {
                boxes[0].DrawToBitmap(checkImage, new System.Drawing.Rectangle(0, 0, checkImage.Width, checkImage.Height));
                ram.DrawToBitmap(radioImage, new System.Drawing.Rectangle(0, 0, radioImage.Width, radioImage.Height));
                var checkEdge = checkImage.GetPixel(9, (checkImage.Height - 16) / 2);
                var radioEdge = radioImage.GetPixel(8, (radioImage.Height - 14) / 2);
                Assert(checkEdge.R < 50 && radioEdge.R < 50, "HUD checkboxes and radio buttons have no permanent glyph outline");
            }
            using (var bitmap = new System.Drawing.Bitmap(install.Width, install.Height))
            {
                install.DrawToBitmap(bitmap, new System.Drawing.Rectangle(0, 0, install.Width, install.Height));
                var pixel = bitmap.GetPixel(install.Width / 2, 3);
                Assert(pixel.R < 32 && pixel.G < 32 && pixel.B < 32, "resting HUD action has no permanent border");
            }
            form.ChooseAurora(false);
            Assert(!form.AuroraOn && !Field<System.Windows.Forms.Timer>(form, "rainTimer").Enabled,
                "digital rain can be disabled without changing the HUD theme");
            form.ChooseStyle("normal");
            Assert(!Skin.Hud && form.CurrentLook.Id == "normal", "switching themes restores the standard appearance");
            Assert(form.SaveNamedPreset("Fixture User Preset", false, message => true), "save a new user preset");
            var presetBox = Field<SkinCombo>(form, "presetBox");
            string presetDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Presets");
            string savedFile = Path.Combine(presetDir, "Fixture User Preset.ini");
            string beforePreset = File.ReadAllText(savedFile);
            boxes[0].Checked = !boxes[0].Checked;
            Assert((string)presetBox.SelectedItem == "Fixture User Preset" && Field<bool>(form, "presetDirty"),
                "editing retains selected user preset instead of losing its identity");
            Assert(!form.SaveNamedPreset("Fixture User Preset", true, message => false) && File.ReadAllText(savedFile) == beforePreset,
                "declining overwrite preserves existing preset");
            Assert(form.SaveNamedPreset("Fixture User Preset", true, message => true) && File.ReadAllText(savedFile) != beforePreset &&
                !Field<bool>(form, "presetDirty") && Directory.GetFiles(presetDir, "*.ini").Length == 2,
                "confirmed overwrite updates the same preset without creating a duplicate");
            Assert(form.SaveNamedPreset("Fixture User Copy", false, message => true) && Directory.GetFiles(presetDir, "*.ini").Length == 3,
                "save as new creates a distinct preset when requested");
            bool builtinBlocked = false;
            try { form.SaveNamedPreset("HOSHINIMA", true, message => true); }
            catch (IOException) { builtinBlocked = true; }
            Assert(builtinBlocked, "built-in HOSHINIMA cannot be overwritten");
        }
    }

    static void TestFeedback()
    {
        Assert(FeedbackLink.Configured, "feedback uses a valid public Google responder URL and distinct fields");
        string url, error;
        bool paste;
        var text = "Ошибка при запуске & FPS=120? #1\r\nВторая строка";
        Assert(FeedbackLink.TryBuildConfigured(FeedbackLink.Types[0], FeedbackLink.Categories[3], text, "1.9.1", out url, out error, out paste) &&
            !paste && url.StartsWith(FeedbackLink.FormUrl + "?", StringComparison.Ordinal) &&
            url.Contains(FeedbackLink.TypeEntry + "=" + Uri.EscapeDataString(FeedbackLink.Types[0])) &&
            url.Contains(FeedbackLink.CategoryEntry + "=" + Uri.EscapeDataString(FeedbackLink.Categories[3])) &&
            url.Contains(FeedbackLink.DescriptionEntry + "=" + Uri.EscapeDataString(text)) &&
            url.Contains(FeedbackLink.VersionEntry + "=1.9.1"), "feedback prefill encodes all four fields including multiline Cyrillic and special characters");
        Assert(!FeedbackLink.TryBuildConfigured(null, FeedbackLink.Categories[0], "текст ошибки", "1.9.1", out url, out error, out paste) && url == null && !paste,
            "feedback rejects missing type");
        Assert(!FeedbackLink.TryBuildConfigured(FeedbackLink.Types[0], "unknown category", "текст ошибки", "1.9.1", out url, out error, out paste) && url == null,
            "feedback rejects unknown category");
        Assert(!FeedbackLink.TryBuildConfigured(FeedbackLink.Types[0], FeedbackLink.Categories[0], "    ", "1.9.1", out url, out error, out paste) && url == null,
            "feedback rejects empty descriptions");
        Assert(!FeedbackLink.TryBuildConfigured(FeedbackLink.Types[0], FeedbackLink.Categories[0], new string('a', FeedbackLink.MaxDescriptionLength + 1), "1.9.1", out url, out error, out paste),
            "feedback rejects description above its character limit");
        Assert(FeedbackLink.TryBuildConfigured(FeedbackLink.Types[1], FeedbackLink.Categories[9], new string('Я', 1000), "1.9.1", out url, out error, out paste) &&
            paste && url.Length <= FeedbackLink.MaxUrlLength && !url.Contains(FeedbackLink.DescriptionEntry + "=") && url.Contains(FeedbackLink.VersionEntry + "=1.9.1"),
            "long Cyrillic report uses a bounded URL without putting description in browser history");
        Assert(!FeedbackLink.ValidForm("https://evil.example/forms/d/e/123456789012/viewform", FeedbackLink.TypeEntry, FeedbackLink.CategoryEntry, FeedbackLink.DescriptionEntry, FeedbackLink.VersionEntry) &&
            !FeedbackLink.ValidForm(FeedbackLink.FormUrl.Replace("https://", "http://"), FeedbackLink.TypeEntry, FeedbackLink.CategoryEntry, FeedbackLink.DescriptionEntry, FeedbackLink.VersionEntry) &&
            !FeedbackLink.ValidForm(FeedbackLink.FormUrl.Replace("viewform", "edit"), FeedbackLink.TypeEntry, FeedbackLink.CategoryEntry, FeedbackLink.DescriptionEntry, FeedbackLink.VersionEntry) &&
            !FeedbackLink.ValidForm(FeedbackLink.FormUrl, FeedbackLink.TypeEntry, FeedbackLink.TypeEntry, FeedbackLink.DescriptionEntry, FeedbackLink.VersionEntry),
            "only HTTPS Google responder paths and distinct field names are accepted");
        Assert(FeedbackLink.CleanVersion(@"C:\Users\private\version") == "не указана" && FeedbackLink.CleanVersion("1.9.1") == "1.9.1", "version value never leaks a path or arbitrary file contents");
    }

    [STAThread]
    public static void Main()
    {
        var releaseAssembly = System.Reflection.Assembly.LoadFile(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VibeConfig.exe"));
        using (var resource = releaseAssembly.GetManifestResourceStream("VibeConfig.Icon"))
            Assert(resource != null && resource.Length > 1000, "production EXE embeds the uncached icon resource for direct window loading");
        using (var small = AppBrand.LoadIcon(16))
        using (var large = AppBrand.LoadIcon(32))
            Assert(small.Width == 16 && large.Width == 32, "window receives native small and large brand icons");
        string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VibeConfig.ico");
        using (var reader = new BinaryReader(File.OpenRead(icoPath)))
        {
            Assert(reader.ReadUInt16() == 0 && reader.ReadUInt16() == 1 && reader.ReadUInt16() == 9,
                "VibeConfig icon file includes nine native sizes for title bar, taskbar and Explorer");
        }
        using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VibeConfig.exe")))
        using (var picture = icon.ToBitmap())
        {
            int redPixels = 0;
            for (int y = 0; y < picture.Height; y++) for (int x = 0; x < picture.Width; x++)
            {
                var pixel = picture.GetPixel(x, y);
                if (pixel.A > 100 && pixel.R > 160 && pixel.R > pixel.G * 2) redPixels++;
            }
            Assert(redPixels > 8, "production EXE contains the red V monogram as its Windows icon");
        }
        var releaseBackup = releaseAssembly.GetType("GameBackup", true);
        Assert(releaseBackup.GetField("FixtureGamePath", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public) == null,
            "production EXE has no fixture-only process override");
        string folder = Path.Combine(Path.GetTempPath(), "VibeConfigVersionTest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "Binaries"));
        Directory.CreateDirectory(Path.Combine(folder, @"Engine\Config"));
        File.WriteAllText(Path.Combine(folder, @"Binaries\APB.exe"), "fixture, never launched");
        string target = Path.Combine(folder, @"Engine\Config\BaseEngine.ini");
        File.WriteAllText(target, "original-A");
        PatchVersion(folder, "1.34.0.1");
        GameBackup.FixtureGamePath = Path.GetFullPath(folder).TrimEnd('\\');
        GameBackup.FixtureRunningProcess = "APBLauncher";
        bool processBlocked = false;
        try { using (var backup = new GameBackup(folder)) { } }
        catch (IOException ex) { processBlocked = ex.Message.Contains("APBLauncher"); }
        Assert(processBlocked && File.ReadAllText(target) == "original-A", "simulated running launcher blocks config writes");
        GameBackup.FixtureRunningProcess = null;
        string gfxFolder = Path.Combine(folder, "GraphicsFixture");
        Directory.CreateDirectory(Path.Combine(gfxFolder, @"APBGame\Config"));
        string sourceGfx = Path.Combine(gfxFolder, "source.ini");
        File.WriteAllText(sourceGfx, "fixture graphics source");
        string machine = Path.Combine(gfxFolder, @"APBGame\Config\APBMachineOptions.ini");
        string machineOriginal = "[Other]\r\nVideoQuality=5\r\n[SystemSettings]\r\nVideoQuality=5\r\nAllowFog=True\r\nBloom=True\r\n";
        File.WriteAllText(machine, machineOriginal);
        foreach (string author in new[] { "hoshinima", "flaws", "lazer-mix", "lazer-low", "lazer-high", "writch", "../bad" })
        {
            bool refused = false;
            try { MainForm.ApplyGraphicsPack(gfxFolder, sourceGfx, author, 1); }
            catch (IOException) { refused = true; }
            Assert(refused && File.ReadAllText(machine) == machineOriginal &&
                !File.Exists(Path.Combine(gfxFolder, @"APBGame\Config\APBCompat.ini")), "held author pack cannot write game files");
        }
        MainForm.ApplyGraphicsPack(gfxFolder, null, "original", 2);
        Assert(File.ReadAllText(machine).Contains("[Other]\r\nVideoQuality=5") &&
            File.ReadAllText(machine).Contains("[SystemSettings]\r\nVideoQuality=2\r\nAllowFog=True\r\nBloom=True"),
            "ordinary APB quality changes only its existing section key");
        File.WriteAllText(machine, "[SystemSettings]\r\nVideoQuality=1\r\nVideoQuality=2\r\n");
        byte[] duplicate = File.ReadAllBytes(machine);
        bool duplicateRejected = false;
        try { MainForm.ApplyGraphicsPack(gfxFolder, null, "original", 3); }
        catch (IOException) { duplicateRejected = true; }
        Assert(duplicateRejected && LocalIconPatch.SameBytes(duplicate, File.ReadAllBytes(machine)),
            "ambiguous graphics key rejected without writing");
        Func<string, bool> yes = message => true;
        Action<string> customA = stage => File.WriteAllText(Path.Combine(stage, @"Engine\Config\BaseEngine.ini"), "custom-A");
        Action<string> customB = stage => File.WriteAllText(Path.Combine(stage, @"Engine\Config\BaseEngine.ini"), "custom-B");
        var progress = new System.Collections.Generic.List<string>();
        using (var backup = new GameBackup(folder)) backup.Run(false, false, customA, yes, progress.Add);
        Assert(File.ReadAllText(target) == "custom-A", "first apply");
        Assert(progress.Count >= 6 && progress.Contains("Исходная копия...") &&
            progress.Contains("Резервная копия...") && progress.Contains("Запись 0/1") &&
            progress.Contains("Запись 1/1") && progress[progress.Count - 1] == "Проверка результата...",
            "real install stages and actual file count reported in sequence");
        using (var backup = new GameBackup(folder)) backup.Run(true, false, customA, yes);
        Assert(File.ReadAllText(target) == "original-A", "same build restore");
        using (var backup = new GameBackup(folder)) backup.Run(false, false, customA, yes);
        PatchVersion(folder, "1.34.0.2");
        File.WriteAllText(target, "original-B"); // Simulates completed official repair; EXE unchanged.
        bool blocked = false;
        using (var backup = new GameBackup(folder))
        {
            try { backup.Run(true, false, customA, yes); }
            catch (IOException ex) { blocked = ex.Message.Contains("Откат заблокирован"); }
        }
        Assert(blocked && File.ReadAllText(target) == "original-B", "different build blocks restore with unchanged game EXE");
        using (var backup = new GameBackup(folder))
            Assert(backup.Run(false, false, customB, message => false) == null, "declined new baseline leaves files untouched");
        Assert(File.ReadAllText(target) == "original-B", "new originals preserved after decline");
        using (var backup = new GameBackup(folder)) backup.Run(false, false, customB, yes);
        Assert(File.ReadAllText(target) == "custom-B", "apply after confirmed fresh baseline");
        using (var backup = new GameBackup(folder)) backup.Run(true, false, customB, yes);
        Assert(File.ReadAllText(target) == "original-B", "new build restores new original, not the old one");
        using (var backup = new GameBackup(folder))
        {
            const string relative = @"Engine\Config\BaseEngine.ini";
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var temporary = typeof(GameBackup).GetMethod("TemporaryPath", flags);
            var clean = typeof(GameBackup).GetMethod("CleanTemporary", flags);
            string id = Guid.NewGuid().ToString("N");
            string orphan = (string)temporary.Invoke(backup, new object[] { relative, id });
            string unrelated = Path.Combine(Path.GetDirectoryName(target), "unrelated.tmp");
            File.WriteAllText(orphan, "simulated interrupted copy");
            File.WriteAllText(unrelated, "unrelated data");
            clean.Invoke(backup, new object[] { relative, id });
            Assert(!File.Exists(orphan) && File.ReadAllText(unrelated) == "unrelated data", "interrupted temp removed without touching unrelated file");
            clean.Invoke(backup, new object[] { relative, id });
            Assert(!File.Exists(orphan), "temporary cleanup is repeatable");
            string collision = null;
            bool rejected = false;
            try
            {
                backup.Run(false, false, stage => {
                    customB(stage);
                    string transaction = Path.GetFileName(Path.GetDirectoryName(stage));
                    collision = (string)temporary.Invoke(backup, new object[] { relative, transaction });
                    File.WriteAllText(collision, "pre-existing third-party data");
                }, yes);
            }
            catch (IOException) { rejected = true; }
            Assert(rejected && collision != null && File.ReadAllText(collision) == "pre-existing third-party data" &&
                File.ReadAllText(target) == "original-B", "preflight rejects collision without deleting it or changing game file");
            File.Delete(collision);
        }
        TestVisualLocalizationTransactions();
        TestInterface();
        TestFeedback();
        Console.WriteLine("ALL TESTS PASSED");
    }
}
