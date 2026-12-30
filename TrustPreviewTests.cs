using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

// Runs only against synthetic Windows fixture directories. Never starts APB.
static class TrustPreviewTests
{
    static void Check(bool success, string message)
    {
        if (!success) throw new Exception("FAIL: " + message);
        Console.WriteLine("PASS: " + message);
    }
    static string Fixture()
    {
        string path = Path.Combine(Path.GetTempPath(), "VibeTrustPreview-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(path, "Binaries"));
        Directory.CreateDirectory(Path.Combine(path, @"Engine\Config"));
        Directory.CreateDirectory(Path.Combine(path, @"APBGame\Localization\GER"));
        Directory.CreateDirectory(Path.Combine(path, @"APBGame\Localization\INT"));
        File.WriteAllText(Path.Combine(path, @"Binaries\APB.exe"), "synthetic fixture only — not executable");
        Version(path, "1.34.0.1");
        File.WriteAllText(Path.Combine(path, @"Engine\Config\BaseEngine.ini"), "[Fixture]\r\nFlag=old\r\nOther=preserve\r\n");
        File.WriteAllText(Path.Combine(path, @"APBGame\Localization\GER\PlayerOwned.GER"), "my unrelated text");
        GameBackup.FixtureGamePath = Path.GetFullPath(path).TrimEnd('\\');
        GameBackup.FixtureRunningProcess = null;
        return path;
    }
    static void Version(string path, string version)
    {
        File.WriteAllText(Path.Combine(path, "Patches.xml"), "<Patches><Patch Name=\"Client\" Version=\"" + version + "\" /></Patches>");
    }
    static string Store(GameBackup b) { return (string)typeof(GameBackup).GetField("store", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(b); }
    static string FilePath(string path) { return Path.Combine(path, @"Engine\Config\BaseEngine.ini"); }
    static string Current(string path) { return File.ReadAllText(FilePath(path)); }
    static void Set(string stage, string value) { File.WriteAllText(FilePath(stage), "[Fixture]\r\nFlag=" + value + "\r\nOther=preserve\r\n"); }
    static bool Throws(Action x, string fragment)
    {
        try { x(); return false; } catch (IOException e) { return fragment == null || e.Message.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0; }
    }
    static readonly Func<string, bool> Yes = _ => true;
    [STAThread]
    public static void Main()
    {
        var paths = new List<string>();
        try
        {
            string path = Fixture(); paths.Add(path);
            string store;
            using (var b = new GameBackup(path))
            {
                store = Store(b);
                string home = Path.GetDirectoryName(store);
                int tempCount = Directory.GetDirectories(home, ".preview-*").Length;
                string plan = b.Preview(false, stage => Set(stage, "new"));
                Check(plan.Contains("ИЗМЕНИТЬ Engine\\Config\\BaseEngine.ini") && plan.Contains("Fixture / Flag: old → new") && !plan.Contains("Other:"), "preview identifies exact file and changed INI key/value");
                Check(Current(path).Contains("Flag=old") && !Directory.Exists(store) && Directory.GetDirectories(home, ".preview-*").Length == tempCount, "fresh preview leaves game and original backup state untouched, no temporary debris");
                Check(Throws(() => b.Preview(false, stage => { Set(stage, "other"); throw new IOException("synthetic preparation failure"); }), "synthetic preparation failure") && Current(path).Contains("Flag=old") && !Directory.Exists(store), "preview preparation failure leaves live game and backup untouched");
                Check(Directory.GetDirectories(home, ".preview-*").Length == tempCount, "failed preview cleans its staging directory");
                Check(Throws(() => b.Preview(false, stage => { Set(stage, "other"); GameBackup.FixtureRunningProcess = "APB"; }), "APB") && Current(path).Contains("Flag=old"), "game starting during preview causes safe rejection");
                GameBackup.FixtureRunningProcess = null;
                string declined = b.Run(false, false, stage => Set(stage, "new"), Yes, null, null, proposed => false);
                Check(declined == null && Current(path).Contains("Flag=old"), "declining exact installation plan prevents game writes");
                string confirmed = b.Run(false, false, stage => Set(stage, "new"), Yes, null, null, proposed => proposed.Contains("Flag: old → new"));
                Check(confirmed != null && Current(path).Contains("Flag=new"), "explicitly accepted plan installs exact tested value");
                byte[] state = File.ReadAllBytes(Path.Combine(store, "state"));
                string noOp = b.Preview(false, stage => Set(stage, "new"));
                Check(noOp.Contains("Нет отличий") && state.SequenceEqual(File.ReadAllBytes(Path.Combine(store, "state"))), "no-op preview correctly reports zero differences and preserves journal bytes");
                File.WriteAllText(FilePath(path), "[Fixture]\r\nFlag=outside\r\nOther=preserve\r\n");
                string conflict = b.Preview(false, stage => Set(stage, "another"));
                Check(conflict.Contains("ВНИМАНИЕ") && conflict.Contains("внешние изменения") && Current(path).Contains("Flag=outside"), "preview detects externally modified managed config without overwriting it");
                Check(Throws(() => b.Run(false, false, stage => Set(stage, "another"), Yes, null, null, proposed => { File.WriteAllText(FilePath(path), "[Fixture]\r\nFlag=race\r\n"); return true; }), null) && Current(path).Contains("Flag=race"), "file changed during plan confirmation is rejected before recording writes");
                byte[] oldState = File.ReadAllBytes(Path.Combine(store, "state"));
                Version(path, "1.34.0.2");
                Check(Throws(() => b.Preview(false, stage => Set(stage, "blocked")), "Версия APB изменилась") && oldState.SequenceEqual(File.ReadAllBytes(Path.Combine(store, "state"))), "preview blocks changed client version without archiving or changing original backup");
            }
            string fresh = Fixture(); paths.Add(fresh);
            string ger = Path.Combine(fresh, @"APBGame\Localization\GER\HUDPopUpMenuItems.GER");
            string originalGer = "[HUDPopUpMenuItems]\r\nHUDPopUpMenuItems_Options_LocalisationText=Original options\r\nOther=untouched\r\n";
            File.WriteAllText(ger, originalGer, Encoding.Unicode);
            var plans = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase) {
                { "HUDPopUpMenuItems.GER", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "HUDPopUpMenuItems_Options_LocalisationText", LocalIconPatch.EncodeStyle("", "", "Custom options") } } }
            };
            using (var b = new GameBackup(fresh))
            {
                string freshStore = Store(b);
                string plan = b.Preview(true, stage => {}, plans);
                Check(plan.Contains("HUDPopUpMenuItems.GER") && File.ReadAllText(ger, Encoding.Unicode) == originalGer && !Directory.Exists(freshStore), "fresh visual preview uses temporary baseline for existing GER and creates no permanent backup");
                string owned = Path.Combine(fresh, @"APBGame\Localization\GER\PlayerOwned.GER");
                Check(File.ReadAllText(owned)=="my unrelated text", "unrelated player's localization remains byte unchanged");
            }
            Console.WriteLine("ALL TRUST PREVIEW TESTS PASSED");
        }
        finally
        {
            GameBackup.FixtureGamePath = null;
            GameBackup.FixtureRunningProcess = null;
            foreach (string p in paths) if (Path.GetFileName(p).StartsWith("VibeTrustPreview-", StringComparison.Ordinal) && Directory.Exists(p)) Directory.Delete(p, true);
        }
    }
}
