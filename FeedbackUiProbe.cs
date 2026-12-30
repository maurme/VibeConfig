using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

// Test exact production EXE through real Windows Forms controls under Mono/X11.
static class FeedbackUiProbe
{
    static BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static T Field<T>(object instance, string name) { return (T)instance.GetType().GetField(name, Members).GetValue(instance); }
    static void Check(bool success, string message) { if (!success) throw new Exception("FAIL: " + message); Console.WriteLine("PASS: " + message); }
    static void Paint(Form f)
    {
        f.Refresh(); Application.DoEvents(); Thread.Sleep(150); Application.DoEvents();
    }
    static void Capture(Form f, string name)
    {
        try
        {
            f.BringToFront(); f.Activate(); Paint(f);
            var rect = Rectangle.Intersect(f.Bounds, SystemInformation.VirtualScreen);
            if (rect.Width < 100 || rect.Height < 100) throw new InvalidOperationException("window outside visible desktop");
            if (rect != f.Bounds) Console.WriteLine("SCREENSHOT CROPPED to visible desktop: " + name);
            using (var bitmap = new Bitmap(rect.Width, rect.Height))
            {
                using (var g = Graphics.FromImage(bitmap)) g.CopyFromScreen(rect.Location, Point.Empty, rect.Size, CopyPixelOperation.SourceCopy);
                var colors = new System.Collections.Generic.HashSet<int>();
                for (int y = 0; y < bitmap.Height; y += 5) for (int x = 0; x < bitmap.Width; x += 5) colors.Add(bitmap.GetPixel(x, y).ToArgb());
                if (colors.Count < 8) throw new InvalidOperationException("desktop capture is blank or unavailable");
                bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name), ImageFormat.Png);
            }
            Console.WriteLine("SCREENSHOT: " + name + " " + rect.Width + "x" + rect.Height);
        }
        catch (Exception ex) { Console.WriteLine("SCREENSHOT UNAVAILABLE: " + name + " - " + ex.Message); }
    }
    static Form FindFeedback()
    {
        foreach (Form f in Application.OpenForms) if (f.GetType().Name == "FeedbackDialog") return f;
        return null;
    }
    static void CheckPreview(Form main, Type mainType)
    {
        string fixture = Path.Combine(Path.GetTempPath(), "VibePreviewUi-" + Guid.NewGuid().ToString("N"));
        var gameBox = Field<TextBox>(main, "gameBox");
        string oldGame = gameBox.Text;
        try
        {
            Directory.CreateDirectory(Path.Combine(fixture, "Binaries"));
            Directory.CreateDirectory(Path.Combine(fixture, @"APBGame\Config"));
            File.WriteAllText(Path.Combine(fixture, @"Binaries\APB.exe"), "synthetic fixture only");
            File.WriteAllText(Path.Combine(fixture, "Patches.xml"), "<Patches><Patch Name=\"Client\" Version=\"1.34.0.1\" /></Patches>");
            string ini = Path.Combine(fixture, @"APBGame\Config\APBMachineOptions.ini");
            string original = "[SystemSettings]\r\nVideoQuality=1\r\nOther=preserve\r\n";
            File.WriteAllText(ini, original);
            gameBox.Text = fixture;
            var preview = Field<Button>(main, "previewChanges");
            var boxes = Field<CheckBox[]>(main, "boxes");
            Check(preview.Visible && !preview.Enabled && preview.Right < Field<Button>(main, "feedbackButton").Left, "preview is visible, unclipped and off with no selected modules");
            mainType.GetMethod("OpenSection", Members).Invoke(main, new object[] { 1 });
            var gfx = Field<ComboBox>(main, "gfxPack");
            gfx.SelectedIndex = gfx.Items.Count - 1;
            var quality = Field<Control>(main, "gfxQuality");
            quality.GetType().GetProperty("SelectedIndex", Members).SetValue(quality, 2, null);
            boxes[1].Checked = true;
            Check(preview.Enabled && boxes[1].Enabled, "standard graphics can be selected and enables real preview");
            mainType.GetMethod("StartUpdateWork", Members).Invoke(main, null);
            Check(!preview.Enabled && !Field<Button>(main,"install").Enabled && !Field<Button>(main,"rollback").Enabled, "downloads disable conflicting file operations and preview");
            mainType.GetMethod("EndUpdateWork", Members).Invoke(main, null);
            Check(preview.Enabled && Field<Button>(main,"install").Enabled && Field<Button>(main,"rollback").Enabled, "ending download restores operation controls");
            Exception error = null; bool modal = false; int ticks = 0;
            using (var timer = new System.Windows.Forms.Timer())
            {
                timer.Interval = 200;
                timer.Tick += (s,e) => {
                    Form found = null;
                    foreach (Form f in Application.OpenForms) if (f != main && f.Text.Contains("проверка без записи")) { found = f; break; }
                    if (found == null) { if (++ticks > 25) { timer.Stop(); SendKeys.SendWait("{ESC}"); } return; }
                    timer.Stop(); modal = true;
                    try
                    {
                        var details = found.Controls["planDetails"] as TextBox;
                        Check(details != null && details.ReadOnly && details.Text.Contains("VideoQuality: 1 → 3") && found.Controls["planApply"] == null, "real preview dialog shows exact quality delta and offers no write action");
                        Capture(found, "04-trust-preview.png");
                    }
                    catch (Exception ex) { error = ex; }
                    finally { found.Close(); }
                };
                timer.Start(); preview.PerformClick(); timer.Stop();
            }
            if (error != null) throw error;
            Check(modal && File.ReadAllText(ini) == original, "real preview button leaves mock game's file unchanged");
            boxes[1].Checked = false;
        }
        finally { gameBox.Text = oldGame; if (Directory.Exists(fixture)) Directory.Delete(fixture, true); }
    }

    [STAThread]
    public static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var assembly = Assembly.LoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VibeConfig.exe"));
        var mainType = assembly.GetType("MainForm", true);
        var dialogType = assembly.GetType("FeedbackDialog", true);
        using (var main = (Form)Activator.CreateInstance(mainType, true))
        {
            main.StartPosition = FormStartPosition.Manual;
            main.Size = main.MinimumSize;
            var display = Screen.PrimaryScreen.WorkingArea;
            main.Location = new Point(Math.Min(display.Left, display.Right - main.Width), display.Top);
            main.Show(); Paint(main);
            var button = Field<Button>(main, "feedbackButton");
            var theme = Field<Button>(main, "themeButton");
            Check(button.Visible && button.Enabled && button.Right < theme.Left && button.AccessibleName == "Обратная связь" &&
                Field<ToolTip>(main, "feedbackTip").GetToolTip(button).Contains("сообщить"), "feedback button is present in real main window, reachable and accessible with tooltip");
            mainType.GetMethod("OpenSection", Members).Invoke(main, new object[] { 3 });
            Capture(main, "01-main-window.png");
            Exception timerError = null;
            bool modalSeen = false;
            using (var timer = new System.Windows.Forms.Timer())
            {
                timer.Interval = 200;
                timer.Tick += (s,e) => {
                    var dialog = FindFeedback();
                    if (dialog == null) return;
                    timer.Stop();
                    modalSeen = true;
                    try
                    {
                        var type = Field<ComboBox>(dialog, "type"); var category = Field<ComboBox>(dialog, "category"); var details = Field<TextBox>(dialog, "details"); var send = Field<Button>(dialog, "send");
                        Check(type.Items.Count == 2 && category.Items.Count == 10 && category.SelectedItem.ToString() == "Локализация и HUD" && !send.Enabled, "real dialog has both types and ten categories, inherits active section and requires report content");
                        type.SelectedIndex = 0;
                        details.Text = "Пример: при выборе набора не меняется цвет надписи. Ожидаю увидеть новый цвет после применения.";
                        Check(send.Enabled, "valid report enables the real action button");
                        Capture(dialog, "02-feedback-dialog.png");
                    }
                    catch (Exception ex) { timerError = ex; }
                    finally { dialog.Close(); }
                };
                timer.Start(); button.PerformClick(); timer.Stop();
            }
            if (timerError != null) throw timerError;
            Check(modalSeen && FindFeedback() == null, "actual main-window click opened and closed the feedback modal");
            mainType.GetMethod("ChooseStyle", Members).Invoke(main, new object[] { "hoshinima" });
            Paint(main);
            Capture(main, "03-hoshinima-window.png");
            mainType.GetMethod("ChooseStyle", Members).Invoke(main, new object[] { "normal" });
            string opened = null, copied = null;
            int opens = 0;
            bool fail = true;
            Action<string> open = x => { opens++; if (fail) throw new InvalidOperationException("synthetic browser failure"); opened = x; };
            Action<string> copy = x => { copied = x; };
            using (var dialog = (Form)Activator.CreateInstance(dialogType, Members, null, new object[] { "1.9.1", 3, open, copy }, null))
            {
                dialog.Show(main); Paint(dialog);
                var type = Field<ComboBox>(dialog, "type"); var details = Field<TextBox>(dialog, "details"); var send = Field<Button>(dialog, "send"); var result = Field<Label>(dialog, "result");
                type.SelectedIndex = 1; details.Text = "Короткое тестовое предложение & спецсимволы";
                string draft = details.Text;
                send.PerformClick();
                Check(opens == 1 && details.Text == draft && result.Text.Contains("Не удалось") && copied == null && send.Enabled, "browser-launch failure retains exact draft and allows retry without false success");
                fail = false; send.PerformClick();
                Check(opens == 2 && opened != null && opened.Contains(Uri.EscapeDataString(draft)) && copied == null && details.Text == draft && result.Text.Contains("До этого обращение не отправлено"), "successful prefilled browser launch retains draft and requires final Google submit");
                details.Text = new string('Я', 1000);
                Check(send.Text.Contains("Скопировать"), "long report action explicitly discloses clipboard fallback");
                send.PerformClick();
                Check(opens == 3 && copied == details.Text && opened.Length <= 1900 && !opened.Contains("entry.21443583=") && result.Text.Contains("Вставьте"), "long report copies complete text and opens bounded prefill URL without report text");
                dialog.Close();
            }
            CheckPreview(main, mainType);
            main.Close();
        }
        Console.WriteLine("ALL FEEDBACK UI TESTS PASSED (NO NETWORK SUBMISSION)");
    }
}
