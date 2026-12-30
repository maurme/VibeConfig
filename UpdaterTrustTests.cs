using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

// Synthetic buffers and isolated temporary folders only. No HTTP, real APB or app writes.
internal static class UpdaterTrustTests
{
    static int checks;
    static void Check(bool success, string label)
    {
        if (!success) throw new Exception("FAIL: " + label);
        checks++; Console.WriteLine("PASS: " + label);
    }
    static bool Rejected(Action action)
    {
        try { action(); return false; }
        catch (InvalidDataException) { return true; }
        catch (IOException) { return true; }
        catch (UnauthorizedAccessException) { return true; }
        catch (DecoderFallbackException) { return true; }
    }
    static string Hash(byte[] bytes)
    {
        using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
    }
    static readonly string Tag = "v1.9.2";
    static readonly string Url = "https://github.com/maurme/VibeConfig/releases/download/v1.9.2/VibeConfig.zip";
    static string AssetJson(string url, string digest, string size, string name = "VibeConfig.zip", string state = "uploaded")
    {
        return "{\"name\":\"" + name + "\",\"state\":\"" + state + "\",\"browser_download_url\":\"" + url + "\",\"digest\":" + digest + ",\"size\":" + size + "}";
    }
    static string ReleaseJson(string tag, string assets, bool draft = false, bool prerelease = false)
    {
        return "{\"tag_name\":\"" + tag + "\",\"draft\":" + (draft ? "true" : "false") + ",\"prerelease\":" + (prerelease ? "true" : "false") +
            ",\"html_url\":\"https://github.com/maurme/VibeConfig/releases/tag/" + tag + "\",\"body\":\"quoted \\\"text\\\"\\nrelease\\u0020notes\",\"assets\":[" + assets + "]}";
    }
    static string DigestField(byte[] bytes) { return "\"sha256:" + Hash(bytes) + "\""; }
    static UpdaterTrust.Asset Asset(byte[] bytes)
    { return UpdaterTrust.ParseLatest(ReleaseJson(Tag, AssetJson(Url, DigestField(bytes), bytes.Length.ToString(System.Globalization.CultureInfo.InvariantCulture))), "1.9.1", UpdaterTrust.Repository); }
    static void Verify(byte[] bytes, UpdaterTrust.Asset asset)
    { using (var file = new MemoryStream(bytes, false)) UpdaterTrust.VerifyArchive(file, asset); }
    static bool RejectZip(byte[] bytes) { return Rejected(() => Verify(bytes, Asset(bytes))); }

    static void Set16(byte[] b, int p, int n) { b[p] = (byte)n; b[p + 1] = (byte)(n >> 8); }
    static void Set32(byte[] b, int p, uint n) { for (int i = 0; i < 4; i++) b[p+i] = (byte)(n >> (8*i)); }
    static int Get16(byte[] b, int p) { return b[p] | b[p+1] << 8; }
    static uint Get32(byte[] b, int p) { return (uint)b[p] | (uint)b[p+1] << 8 | (uint)b[p+2] << 16 | (uint)b[p+3] << 24; }
    static byte[] Exe()
    {
        // Minimal structural header fixture; never executable and never launched.
        var b = new byte[2048]; b[0] = (byte)'M'; b[1] = (byte)'Z'; Set32(b, 0x3c, 0x80); Set32(b, 0x80, 0x4550);
        Set16(b, 0x80 + 20, 224); Set16(b, 0x80 + 22, 2);
        int opt = 0x80 + 24; Set16(b, opt, 0x10b); Set32(b, opt+92, 16); Set32(b, opt+96+14*8, 0x4000); Set32(b, opt+96+14*8+4, 72);
        return b;
    }
    static byte[] Utf(string value) { return Encoding.UTF8.GetBytes(value); }
    static List<KeyValuePair<string, byte[]>> Core(string version = "1.9.2", string repo = UpdaterTrust.Repository)
    {
        return new List<KeyValuePair<string, byte[]>> {
            Pair("VibeConfig.exe", Exe()), Pair("version.txt", Utf(version + "\n")), Pair("github.txt", Utf(repo + "\n")), Pair("README.txt", Utf("release notes"))
        };
    }
    static KeyValuePair<string, byte[]> Pair(string path, byte[] bytes) { return new KeyValuePair<string, byte[]>(path, bytes); }
    static byte[] Zip(IEnumerable<KeyValuePair<string, byte[]>> files)
    {
        using (var memory = new MemoryStream())
        {
            using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, true))
                foreach (var item in files)
                {
                    var entry = archive.CreateEntry(item.Key, CompressionLevel.Optimal);
                    using (var output = entry.Open()) output.Write(item.Value, 0, item.Value.Length);
                }
            return memory.ToArray();
        }
    }
    static byte[] With(string path, byte[] data)
    { var list = Core(); list.Add(Pair(path, data)); return Zip(list); }
    static int Central(byte[] bytes, string name)
    {
        int footer = bytes.Length - 22; if (Get32(bytes, footer) != 0x06054b50u) throw new Exception("fixture EOCD");
        int p = (int)Get32(bytes, footer + 16);
        while (p < footer)
        {
            int n = Get16(bytes, p + 28), e = Get16(bytes, p + 30), c = Get16(bytes, p + 32);
            if (Encoding.ASCII.GetString(bytes, p + 46, n) == name) return p;
            p += 46 + n + e + c;
        }
        throw new Exception("fixture entry not found");
    }
    static byte[] Copy(byte[] value) { return (byte[])value.Clone(); }

    static void Metadata(byte[] valid)
    {
        string digest = DigestField(valid), size = valid.Length.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string asset = AssetJson(Url, digest, size), json = ReleaseJson(Tag, asset);
        var parsed = UpdaterTrust.ParseLatest(json, "1.9.1", UpdaterTrust.Repository);
        Check(parsed.Version == "1.9.2" && parsed.Digest == Hash(valid) && parsed.Size == valid.Length && parsed.Url == Url, "exact official release metadata accepted");
        Check(UpdaterTrust.ParseLatest(json, "1.9.2", UpdaterTrust.Repository) == null && UpdaterTrust.ParseLatest(json, "1.9.3", UpdaterTrust.Repository) == null, "equal and older releases do not advertise downloads");
        Check(Rejected(() => UpdaterTrust.ParseLatest(json, "1.9.1", "attacker/fork")), "editable repository cannot redirect update to another owner");
        Check(Rejected(() => UpdaterTrust.ParseLatest(json, "garbage", UpdaterTrust.Repository)), "unknown local version fails closed rather than inventing old version");
        Check(Rejected(() => UpdaterTrust.ParseLatest(ReleaseJson(Tag, AssetJson(Url.Replace("github.com", "evil.example"), digest, size)), "1.9.1", UpdaterTrust.Repository)), "asset URL must be exact pinned HTTPS GitHub URL");
        Check(Rejected(() => UpdaterTrust.ParseLatest(ReleaseJson(Tag, AssetJson(Url + "?a=1", digest, size)), "1.9.1", UpdaterTrust.Repository)), "asset URL query and alternate path rejected");
        Check(Rejected(() => UpdaterTrust.ParseLatest(ReleaseJson(Tag, AssetJson(Url, "null", size)), "1.9.1", UpdaterTrust.Repository)), "missing GitHub digest rejected");
        Check(Rejected(() => UpdaterTrust.ParseLatest(ReleaseJson(Tag, AssetJson(Url, "\"md5:bad\"", size)), "1.9.1", UpdaterTrust.Repository)), "wrong digest algorithm rejected");
        Check(Rejected(() => UpdaterTrust.ParseLatest(ReleaseJson(Tag, AssetJson(Url, "\"sha256:" + new string('z', 64) + "\"", size)), "1.9.1", UpdaterTrust.Repository)), "nonhex SHA-256 rejected");
        Check(Rejected(() => UpdaterTrust.ParseLatest(ReleaseJson(Tag, AssetJson(Url, digest, "999999999")), "1.9.1", UpdaterTrust.Repository)), "oversized asset metadata rejected");
        Check(Rejected(() => UpdaterTrust.ParseLatest(ReleaseJson(Tag, AssetJson(Url, digest, "1.5")), "1.9.1", UpdaterTrust.Repository)), "nonintegral asset size rejected");
        Check(Rejected(() => UpdaterTrust.ParseLatest(ReleaseJson(Tag, AssetJson(Url, digest, size, state: "new")), "1.9.1", UpdaterTrust.Repository)), "incomplete uploading asset rejected");
        Check(Rejected(() => UpdaterTrust.ParseLatest(ReleaseJson(Tag, asset, draft: true), "1.9.1", UpdaterTrust.Repository)) && Rejected(() => UpdaterTrust.ParseLatest(ReleaseJson(Tag, asset, prerelease: true), "1.9.1", UpdaterTrust.Repository)), "draft and prerelease metadata rejected");
        Check(Rejected(() => UpdaterTrust.ParseLatest(ReleaseJson("v2.0.0", asset), "1.9.1", UpdaterTrust.Repository)), "new major version requires separate manual compatibility procedure");
        Check(Rejected(() => UpdaterTrust.ParseLatest(ReleaseJson("v01.9.2", asset), "1.9.1", UpdaterTrust.Repository)), "noncanonical version tags rejected");
        Check(Rejected(() => UpdaterTrust.ParseLatest(ReleaseJson(Tag, ""), "1.9.1", UpdaterTrust.Repository)), "missing release ZIP rejected");
        Check(Rejected(() => UpdaterTrust.ParseLatest(ReleaseJson(Tag, asset + "," + asset), "1.9.1", UpdaterTrust.Repository)), "duplicate named assets rejected");
        Check(Rejected(() => UpdaterTrust.ParseLatest(ReleaseJson(Tag, AssetJson(Url,digest,size,"VIBECONFIG.ZIP")), "1.9.1", UpdaterTrust.Repository)), "case-ambiguous asset rejected");
        Check(Rejected(() => UpdaterTrust.ParseLatest(json.Replace("\"tag_name\":", "\"tag_name\":\"v9.9.9\",\"tag_name\":"), "1.9.1", UpdaterTrust.Repository)), "duplicate JSON keys rejected instead of selecting attacker-controlled fields");
        Check(UpdaterTrust.AllowedRedirect(new Uri("https://release-assets.githubusercontent.com/obj?token=x")) && UpdaterTrust.AllowedRedirect(new Uri("https://objects.githubusercontent.com/obj")) &&
            !UpdaterTrust.AllowedRedirect(new Uri("https://release-assets.githubusercontent.com.evil.example/a")) && !UpdaterTrust.AllowedRedirect(new Uri("http://release-assets.githubusercontent.com/a")) &&
            !UpdaterTrust.AllowedRedirect(new Uri("https://user@release-assets.githubusercontent.com/a")) && !UpdaterTrust.AllowedRedirect(new Uri("https://release-assets.githubusercontent.com:8443/a")), "only exact HTTPS GitHub CDN redirect hosts and standard port accepted");
    }

    static void Archives(byte[] valid)
    {
        Verify(valid, Asset(valid)); Check(true, "valid optional-layout ZIP with safe nested localization accepted");
        byte[] altered = Copy(valid); altered[20] ^= 1;
        Check(Rejected(() => Verify(altered, Asset(valid))), "modified archive hash rejected even when metadata size matches");
        var missing = Core(); missing.RemoveAt(1);
        Check(RejectZip(Zip(missing)), "required version manifest missing rejected");
        Check(RejectZip(Zip(Core("1.9.1"))), "archive older version than metadata rejected");
        Check(RejectZip(Zip(Core("1.9.2", "attacker/fork"))), "archive changing pinned repository rejected");
        var badExe = Core(); badExe[0] = Pair("VibeConfig.exe", Utf("not exe"));
        Check(RejectZip(Zip(badExe)), "non-PE fake executable rejected");
        foreach (string forbidden in new[] { "../outside.ini", "/absolute.ini", "Presets\\HOSHINIMA.ini", "VibeConfig.EXE", "gamepath.txt", "theme.txt", "Presets/Player.ini", "other.exe", "InstallUpdate.cmd", "APBGame/Localization/GER/EULA.GER", "APBGame/Localization/GER/COC.GER", "APBGame/Localization/GER/TOS.GER" })
            Check(RejectZip(With(forbidden, Utf("bad"))), "forbidden ZIP entry rejected: " + forbidden);
        Check(RejectZip(With("version.txt", Utf("1.9.2"))), "duplicate archive path rejected");
        Check(RejectZip(With("InstallConfig.cmd", Utf("@echo dangerous"))), "modified allowed script path rejected by exact script digest");
        string launcher = "@echo off\r\nsetlocal\r\nif not exist \"%~dp0VibeConfig.exe\" (\r\n  echo VibeConfig.exe not found. Download and extract the release ZIP.\r\n  pause\r\n  exit /b 1\r\n)\r\nstart \"\" \"%~dp0VibeConfig.exe\"\r\n";
        byte[] withLauncher = With("InstallConfig.cmd", Utf(launcher)); Verify(withLauncher, Asset(withLauncher));
        Check(true, "exact original optional launcher script accepted without executing it");
        foreach (string forbidden in new[] { "../AmmoCategories.GER", "sub/AmmoCategories.GER", "EULA.GER", "COC.GER", "TOS.GER", "malicious.dll", "archive.zip" })
            Check(RejectZip(With("LocPacks/schemes/vanilla.zip", Zip(new[] { Pair(forbidden, Utf("bad")) }))), "forbidden nested ZIP entry rejected: " + forbidden);
        byte[] symlink = Copy(valid); int central = Central(symlink, "README.txt"); Set32(symlink, central + 38, 0xa1ff0000u);
        Check(RejectZip(symlink), "Unix symlink metadata rejected on an otherwise allowlisted path");
        byte[] localMismatch = Copy(valid); central = Central(localMismatch, "README.txt"); int local = (int)Get32(localMismatch, central + 42); localMismatch[local + 30] = (byte)'!';
        Check(RejectZip(localMismatch), "central directory cannot conceal a different local filename");
        byte[] sizeBomb = Copy(valid); central = Central(sizeBomb, "README.txt"); local = (int)Get32(sizeBomb, central + 42); Set32(sizeBomb, central + 24, 0x7fffffffu); Set32(sizeBomb, local + 22, 0x7fffffffu);
        Check(RejectZip(sizeBomb), "oversized declared expanded entry rejected before reading contents");
        byte[] badCrc = Copy(valid); central = Central(badCrc, "README.txt"); local = (int)Get32(badCrc, central + 42); uint crc = Get32(badCrc, central + 16) ^ 1; Set32(badCrc, central + 16, crc); Set32(badCrc, local + 14, crc);
        Check(RejectZip(badCrc), "CRC mismatch rejected even with matching external SHA-256 and headers");
        byte[] truncated = new byte[valid.Length - 4]; Array.Copy(valid, truncated, truncated.Length);
        Check(RejectZip(truncated), "truncated ZIP rejected independently of its external digest");
        byte[] extra = new byte[valid.Length + 4]; central = Central(valid, "README.txt"); int pos = central + 46 + Get16(valid, central + 28);
        Array.Copy(valid, 0, extra, 0, pos); Set16(extra, pos, 0x7075); Set16(extra, pos + 2, 0); Array.Copy(valid, pos, extra, pos + 4, valid.Length - pos);
        Set16(extra, central + 30, Get16(valid, central + 30) + 4); int footer = extra.Length - 22; Set32(extra, footer + 12, Get32(valid, valid.Length - 22 + 12) + 4);
        Check(RejectZip(extra), "alternate Unicode path extra field rejected");
        var big = new byte[25 * 1024 * 1024];
        Check(RejectZip(With("LocPacks/altshadow.zip", Zip(new[] { Pair("AmmoCategories.GER", big), Pair("APBGame.GER", big) }))), "nested expanded-size bomb rejected before entry decompression");
    }

    static void Files(byte[] valid)
    {
        var asset = Asset(valid);
        string folder = Path.Combine(Path.GetTempPath(), "VibeUpdaterFixture-" + Guid.NewGuid().ToString("N"));
        string installed = Path.Combine(folder, "old-install"), output = Path.Combine(folder, "downloads"), destination = Path.Combine(output, "VibeConfig-1.9.2.zip");
        Directory.CreateDirectory(installed); Directory.CreateDirectory(output); Directory.CreateDirectory(Path.Combine(installed, "Presets"));
        string oldExe = Path.Combine(installed, "VibeConfig.exe"), oldVersion = Path.Combine(installed, "version.txt"), oldPath = Path.Combine(installed, "gamepath.txt"), oldTheme = Path.Combine(installed, "theme.txt"), preset = Path.Combine(installed, "Presets", "Player.ini");
        File.WriteAllText(oldExe,"old exe"); File.WriteAllText(oldVersion,"1.9.1"); File.WriteAllText(oldPath,"player path"); File.WriteAllText(oldTheme,"player theme"); File.WriteAllText(preset,"player preset");
        try
        {
            Check(Rejected(() => UpdaterTrust.SaveVerified(asset, destination, s => { s.Write(valid,0,20); throw new IOException("simulated network failure"); })) && !File.Exists(destination) && Directory.GetFiles(output).Length == 0, "network throw removes only its private .part and leaves no promoted ZIP");
            Check(Rejected(() => UpdaterTrust.SaveVerified(asset, destination, s => { s.Write(valid,0,valid.Length-1); })) && !File.Exists(destination) && Directory.GetFiles(output).Length == 0, "truncated transfer leaves no verified archive or temp file");
            UpdaterTrust.SaveVerified(asset, destination, s => s.Write(valid,0,valid.Length));
            Check(File.Exists(destination) && Hash(File.ReadAllBytes(destination)) == asset.Digest && Directory.GetFiles(output).Length == 1, "retry succeeds through atomic no-overwrite rename of verified data");
            int called = 0;
            Check(Rejected(() => UpdaterTrust.SaveVerified(asset, destination, s => { called++; })) && called == 0 && Hash(File.ReadAllBytes(destination)) == asset.Digest,
                "existing chosen ZIP is preserved and no download starts");
            string collision = Path.Combine(output, "collision.zip");
            Check(Rejected(() => UpdaterTrust.SaveVerified(asset, collision, s => { s.Write(valid,0,valid.Length); File.WriteAllText(collision, "unrelated concurrent file"); })) && File.ReadAllText(collision) == "unrelated concurrent file" && Directory.GetFiles(output, "*.part").Length == 0, "late destination collision cannot overwrite unrelated data");
            Check(File.ReadAllText(oldExe)=="old exe" && File.ReadAllText(oldVersion)=="1.9.1" && File.ReadAllText(oldPath)=="player path" && File.ReadAllText(oldTheme)=="player theme" && File.ReadAllText(preset)=="player preset", "old application, version, path, theme and user preset remain byte-exact through failed and successful updates");
            using (var input = new MemoryStream(new byte[8])) using (var dest = new MemoryStream())
                Check(Rejected(() => UpdaterTrust.CopyExact(input, dest, 4)) && dest.Length <= 4, "network stream exceeding declared size never writes excess bytes");
            using (var input = new MemoryStream(new byte[4])) using (var dest = new MemoryStream())
                Check(Rejected(() => UpdaterTrust.CopyExact(input, dest, 8)), "short network stream explicitly fails");
        }
        finally { Directory.Delete(folder, true); }
    }

    internal static void Run()
    {
        var validFiles = Core(); validFiles.Add(Pair("Presets/HOSHINIMA.ini", Utf("builtin")));
        validFiles.Add(Pair("LocPacks/schemes/vanilla.zip", Zip(new[] { Pair("AmmoCategories.GER", Utf("safe localization fixture")) })));
        byte[] valid = Zip(validFiles);
        Metadata(valid); Archives(valid); Files(valid);
        Console.WriteLine("ALL UPDATER TRUST TESTS PASSED (" + checks + ")");
    }
    public static void Main(string[] args)
    {
        Run();
        if (args.Length != 0)
        {
            byte[] candidate = File.ReadAllBytes(args[0]);
            Verify(candidate, Asset(candidate)); Check(true, "representative complete sanitized archive accepted");
        }
    }
}
