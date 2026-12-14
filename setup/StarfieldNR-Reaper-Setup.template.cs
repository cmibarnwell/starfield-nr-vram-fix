// =====================================================================
// StarfieldNR-Reaper-Setup.cs  (v1.0.0-rc2)
// One-click GUI installer + rollback for the Starfield DLSS5 NR
// "stale-feature reaper" VRAM-leak fix.
//
// Build (Windows, .NET Framework 4.x csc - C# 5 only, no Roslyn):
//   %WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo ^
//     /target:winexe /out:StarfieldNR-Reaper-Setup.exe ^
//     /r:System.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
//     StarfieldNR-Reaper-Setup.cs
//   (self-test harness: same source, /target:exe)
//
// The pinned reaper add-on (renodx-dlss5.addon64, 3,294,208 bytes,
// sha256 f4a3457dab21befca4cd2a91da9dc2f256dde674ffd7ee6f5aa26b71ed421541,
// built from MIT RenoDX source - see REBUILD.md) is embedded below as
// gzip+base64 and integrity-checked at runtime before it is ever written.
//
// Files touched in the game folder (never anything else):
//   renodx-dlss5.addon64            (+ .bak-reaper-<ts> backup)
//   ReShade.ini                     (+ .bak-reaper-<ts> backup)
//   reaper-rollback.txt             (rollback manifest)
//   reaper-setup.log                (operation log)
// =====================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ReaperSetup
{
    public static class Program
    {
        public const string Version = "1.0.0-rc2";

        [STAThread]
        public static int Main(string[] args)
        {
            // Hidden test hooks (not documented for users - INSTALL.txt stays CLI-free):
            //   --selftest <gameDir> : headless install/restore cycle + byte-identity proof
            //   --dir <path>          : preselect a game folder (E2E GUI testing)
            if (args.Length > 0 && args[0] == "--selftest")
            {
                if (args.Length < 2) { Console.WriteLine("usage: --selftest <gameDir>"); return 1; }
                return SelfTest.Run(args[1]);
            }
            string preDir = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--dir" && Directory.Exists(args[i + 1])) preDir = args[i + 1];
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(preDir));
            return 0;
        }
    }

    // ------------------------------------------------------------------
    // Core logic - GUI-free, exercised by the self-test harness.
    // ------------------------------------------------------------------
    public static class Core
    {
        public const int StarfieldAppId = 1716740;
        public const string AddonName = "renodx-dlss5.addon64";
        public const string IniName = "ReShade.ini";
        public const string ManifestName = "reaper-rollback.txt";
        public const string LogName = "reaper-setup.log";

        // Pinned reaper build (built 2026-12-13, desktopGG, from MIT source).
        public const string ExpectedAddonSha = "f4a3457dab21befca4cd2a91da9dc2f256dde674ffd7ee6f5aa26b71ed421541";
        public const string ReaperAddonVersion = "8.5.0-rc10-unified2l-20261103";
        // Stock community add-on lineage this fix was tested against.
        public const string StockAddonVersion = "0.2026.926.210";
        public const string ReaperIniKey = "ReapStaleFeaturesSeconds";
        public const int ReaperIniValue = 30;

        public class Report
        {
            public bool Ok;
            public List<string> Lines = new List<string>();
        }

        public class GameStatus
        {
            public bool Found;
            public string GameDir = "";
            public bool AddonPresent;
            public string AddonVersion = "";
            public string AddonSha = "";
            public bool IniPresent;
            public bool HasSection;
            public string EnableHooks = "(absent)";
            public string ReapKey = "(absent)";
            public string Error = "";
        }

        // ---------- hashing ----------
        public static string Sha256OfBytes(byte[] data)
        {
            using (SHA256 alg = SHA256.Create())
            {
                StringBuilder sb = new StringBuilder();
                byte[] h = alg.ComputeHash(data);
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        public static string Sha256OfFile(string path)
        {
            using (FileStream fs = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (SHA256 alg = SHA256.Create())
            {
                StringBuilder sb = new StringBuilder();
                byte[] h = alg.ComputeHash(fs);
                for (int i = 0; i < h.Length; i++) sb.Append(h[i].ToString("x2"));
                return sb.ToString();
            }
        }

        // ---------- logging ----------
        public class Logger
        {
            string path;
            public Logger(string path) { this.path = path; }
            public void Line(string msg)
            {
                try
                {
                    using (StreamWriter w = new StreamWriter(path, true, new UTF8Encoding(false)))
                    {
                        w.WriteLine("[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + msg);
                    }
                }
                catch { /* logging must never break an operation */ }
            }
        }

        // ---------- embedded payload ----------
        // Generated by setup/build_payload.py - gzip+base64 of the pinned addon.
        static readonly string[] PayloadB64 = new string[]
        {
@@PAYLOAD@@
        };

        public static byte[] GetReaperAddon()
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < PayloadB64.Length; i++) sb.Append(PayloadB64[i]);
            byte[] gz = Convert.FromBase64String(sb.ToString());
            MemoryStream ms = new MemoryStream();
            using (GZipStream z = new GZipStream(new MemoryStream(gz), CompressionMode.Decompress))
            {
                byte[] buf = new byte[65536];
                int n;
                while ((n = z.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
            }
            byte[] data = ms.ToArray();
            string sha = Sha256OfBytes(data);
            if (!sha.Equals(ExpectedAddonSha, StringComparison.OrdinalIgnoreCase))
            {
                throw new Exception("embedded add-on integrity check FAILED (sha256 " + sha +
                    "). This exe may be corrupted or tampered with - do NOT run it; re-download " +
                    "the release and verify against SHA256SUMS.txt.");
            }
            return data;
        }

        // ---------- Starfield detection (no hardcoded paths) ----------
        // Steam registry -> libraryfolders.vdf -> appmanifest_<appid>.acf,
        // plus the conventional common/ folders of every discovered library.
        static readonly Regex VdfPath = new Regex("\"path\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.Compiled);

        public static List<string> FindStarfieldDirs()
        {
            List<string> found = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> steamPaths = new List<string>();

            // 1) Steam install path from the registry (32-bit view + native + user).
            RegistryKey[] roots = new RegistryKey[]
            {
                RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32),
                RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64),
                RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64)
            };
            string[] regKeys = new string[]
            {
                @"SOFTWARE\WOW6432Node\Valve\Steam",
                @"SOFTWARE\Valve\Steam",
                @"SOFTWARE\Valve\Steam"
            };
            for (int i = 0; i < roots.Length; i++)
            {
                try
                {
                    using (RegistryKey k = roots[i].OpenSubKey(regKeys[i]))
                    {
                        if (k != null)
                        {
                            object v = k.GetValue("InstallPath");
                            string s = v == null ? "" : v.ToString().Trim();
                            if (s.Length > 0) steamPaths.Add(s);
                        }
                    }
                }
                catch { }
            }

            // 2) Every library in libraryfolders.vdf + the base Steam dir.
            List<string> candidates = new List<string>();
            for (int s = 0; s < steamPaths.Count; s++)
            {
                string steam = steamPaths[s];
                candidates.Add(Path.Combine(steam, "steamapps", "common", "Starfield"));
                string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    try
                    {
                        string vdfText = File.ReadAllText(vdf);
                        MatchCollection mc = VdfPath.Matches(vdfText);
                        for (int m = 0; m < mc.Count; m++)
                        {
                            string lib = UnescapeVdf(mc[m].Groups[1].Value);
                            if (lib.Length == 0) continue;
                            candidates.Add(Path.Combine(lib, "steamapps", "common", "Starfield"));
                            string acf = Path.Combine(lib, "steamapps", "appmanifest_" + StarfieldAppId + ".acf");
                            if (File.Exists(acf))
                            {
                                try
                                {
                                    Match am = VdfPath.Matches(File.ReadAllText(acf))[0];
                                    if (am != null)
                                    {
                                        string rel = UnescapeVdf(am.Groups[1].Value);
                                        if (rel.Length > 0)
                                            candidates.Add(Path.Combine(lib, "steamapps", rel));
                                    }
                                }
                                catch { }
                            }
                        }
                    }
                    catch { }
                }
            }

            // 3) Verify: a real Starfield folder has Starfield.exe.
            for (int i = 0; i < candidates.Count; i++)
            {
                string c = candidates[i];
                if (seen.Add(c) && Directory.Exists(c) && File.Exists(Path.Combine(c, "Starfield.exe")))
                {
                    found.Add(c);
                }
            }
            return found;
        }

        static string UnescapeVdf(string s)
        {
            // VDF escapes: \\ -> \, \" -> ", \/ -> /
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char n = s[i + 1];
                    if (n == '\\' || n == '"' || n == '/') { sb.Append(n); i++; continue; }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }        // ---------- INI handling (byte-faithful) ----------
        public class IniDoc
        {
            public List<string> Lines = new List<string>();
            public bool Bom;
            public bool Crlf = true;

            public static IniDoc Read(string path)
            {
                IniDoc d = new IniDoc();
                byte[] raw = File.ReadAllBytes(path);
                d.Bom = raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF;
                string text = d.Bom
                    ? Encoding.UTF8.GetString(raw, 3, raw.Length - 3)
                    : Encoding.UTF8.GetString(raw);
                d.Crlf = text.Contains("\r\n");
                string[] parts = text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
                d.Lines = new List<string>(parts);
                return d;
            }

            // Writes back with the SAME BOM state and newline style as read.
            public void WriteClean(string path)
            {
                string nl = Crlf ? "\r\n" : "\n";
                string joined = string.Join(nl, Lines.ToArray());
                byte[] body = Encoding.UTF8.GetBytes(joined);
                if (Bom)
                {
                    using (FileStream fs = File.Create(path))
                    {
                        fs.Write(new byte[] { 0xEF, 0xBB, 0xBF }, 0, 3);
                        fs.Write(body, 0, body.Length);
                    }
                }
                else File.WriteAllBytes(path, body);
            }
        }

        public static int FindSection(List<string> lines, string name)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                string t = lines[i].Trim();
                if (t.Length >= 2 && t[0] == '[' && t[t.Length - 1] == ']' &&
                    t.Substring(1, t.Length - 2).Equals(name, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        public static int SectionEnd(List<string> lines, int start)
        {
            for (int i = start + 1; i < lines.Count; i++)
            {
                string t = lines[i].Trim();
                if (t.Length >= 2 && t[0] == '[' && t[t.Length - 1] == ']') return i;
            }
            return lines.Count;
        }

        public static int FindKey(List<string> lines, int start, int end, string key)
        {
            for (int i = start; i < end && i < lines.Count; i++)
            {
                string t = lines[i].Trim();
                if (t.Length == 0 || t[0] == ';' || t[0] == '#') continue;
                int eq = t.IndexOf('=');
                if (eq <= 0) continue;
                string k = t.Substring(0, eq).Trim();
                if (k.Equals(key, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        public static string KeyValue(string line)
        {
            int eq = line.IndexOf('=');
            return eq < 0 ? "" : line.Substring(eq + 1).Trim();
        }

        public class IniFixResult
        {
            public bool SectionCreated;
            public string EnableHooksBefore = "(absent)";
            public string ReapBefore = "(absent)";
        }

        // Sets the reaper key (30 seconds) and EnableHooks=2 inside [RenoDX.DLSS5],
        // preserving every other byte of the file (BOM + newline style + untouched lines).
        public static IniFixResult FixIni(string iniPath, Core.Logger log)
        {
            IniFixResult res = new IniFixResult();
            IniDoc doc = IniDoc.Read(iniPath);
            List<string> lines = doc.Lines;

            int sec = FindSection(lines, "RenoDX.DLSS5");
            if (sec < 0)
            {
                lines.Add("");
                lines.Add("[RenoDX.DLSS5]");
                int hdr = lines.Count - 1;
                lines.Insert(hdr + 1, "ReapStaleFeaturesSeconds=30");
                lines.Insert(hdr + 1, "EnableHooks=2");
                res.SectionCreated = true;
                log.Line("[ini] [RenoDX.DLSS5] section was missing - created with EnableHooks=2 + ReapStaleFeaturesSeconds=30");
            }
            else
            {
                int end = SectionEnd(lines, sec);
                int eh = FindKey(lines, sec + 1, end, "EnableHooks");
                if (eh >= 0)
                {
                    string old = KeyValue(lines[eh]);
                    if (!old.Equals("2", StringComparison.OrdinalIgnoreCase))
                    {
                        res.EnableHooksBefore = old;
                        lines[eh] = "EnableHooks=2";
                        log.Line("[ini] EnableHooks " + (old.Length == 0 ? "(empty)" : old) + " -> 2 (NGX-only, crash-safe for Starfield); original recorded for Restore");
                    }
                    else
                    {
                        // Record the verified value so the second manifest save keeps the
                        // true pre-state (rc2: was left "(absent)" -> stale fallback restore).
                        res.EnableHooksBefore = old;
                        log.Line("[ini] EnableHooks=2 verified (NGX-only) - already correct, left as is");
                    }
                }
                else
                {
                    res.EnableHooksBefore = "(absent)";
                    lines.Insert(sec + 1, "EnableHooks=2");
                    log.Line("[ini] EnableHooks was absent - set to 2 (NGX-only); recorded for Restore");
                }
                // recompute section bounds after possible insert
                int end2 = SectionEnd(lines, sec);
                int rp = FindKey(lines, sec + 1, end2, ReaperIniKey);
                if (rp >= 0)
                {
                    string old = KeyValue(lines[rp]);
                    res.ReapBefore = old;
                    int eq = lines[rp].IndexOf('=');
                    lines[rp] = lines[rp].Substring(0, eq + 1) + ReaperIniValue.ToString();
                    log.Line("[ini] " + ReaperIniKey + " " + (old.Length == 0 ? "(empty)" : old) + " -> " + ReaperIniValue);
                }
                else
                {
                    res.ReapBefore = "(absent)";
                    lines.Insert(sec + 1, "ReapStaleFeaturesSeconds=30");
                    log.Line("[ini] " + ReaperIniKey + " was absent - inserted =30 under [RenoDX.DLSS5]");
                }
            }
            doc.WriteClean(iniPath);
            return res;
        }

        // Removes the reaper line and restores EnableHooks to its recorded original
        // (fallback path for Restore when the ini backup is missing).
        public static void UnfixIni(string iniPath, string enableHooksBefore, string reapBefore, Core.Logger log)
        {
            IniDoc doc = IniDoc.Read(iniPath);
            List<string> lines = doc.Lines;
            int sec = FindSection(lines, "RenoDX.DLSS5");
            if (sec < 0) { log.Line("[restore] [RenoDX.DLSS5] section gone - nothing to undo"); return; }
            int end = SectionEnd(lines, sec);
            int rp = FindKey(lines, sec + 1, end, ReaperIniKey);
            if (rp >= 0)
            {
                if (reapBefore == "(absent)" || reapBefore.Length == 0)
                {
                    lines.RemoveAt(rp);
                    log.Line("[restore] " + ReaperIniKey + " line removed (was absent before the fix)");
                }
                else if (reapBefore != "(unknown)")
                {
                    int eq = lines[rp].IndexOf('=');
                    lines[rp] = lines[rp].Substring(0, eq + 1) + reapBefore;
                    log.Line("[restore] " + ReaperIniKey + " returned to '" + reapBefore + "'");
                }
                else
                {
                    lines.RemoveAt(rp); // unknown origin: safest is removal
                    log.Line("[restore] " + ReaperIniKey + " line removed (original value unknown - no manifest)");
                }
                end = SectionEnd(lines, sec);
            }
            int eh = FindKey(lines, sec + 1, end, "EnableHooks");
            if (eh >= 0)
            {
                if (enableHooksBefore == "(absent)")
                {
                    lines.RemoveAt(eh);
                    log.Line("[restore] EnableHooks line removed (was absent before the fix)");
                }
                else if (enableHooksBefore.Length > 0 && enableHooksBefore != "(unknown)" &&
                         !enableHooksBefore.Equals("2", StringComparison.OrdinalIgnoreCase))
                {
                    int eq = lines[eh].IndexOf('=');
                    lines[eh] = lines[eh].Substring(0, eq + 1) + enableHooksBefore;
                    log.Line("[restore] EnableHooks returned to '" + enableHooksBefore + "'");
                }
            }
            doc.WriteClean(iniPath);
        }

        // ---------- status inspection ----------
        public static GameStatus Inspect(string gameDir)
        {
            GameStatus st = new GameStatus();
            st.GameDir = gameDir;
            try
            {
                st.Found = Directory.Exists(gameDir) && File.Exists(Path.Combine(gameDir, "Starfield.exe"));
                if (!st.Found) return st;

                string addon = Path.Combine(gameDir, AddonName);
                string ini = Path.Combine(gameDir, IniName);
                st.AddonPresent = File.Exists(addon);
                if (st.AddonPresent)
                {
                    try
                    {
                        string fv = FileVersionInfo.GetVersionInfo(addon).FileVersion;
                        st.AddonVersion = fv == null ? "" : fv;
                    }
                    catch { st.AddonVersion = ""; }
                    try { st.AddonSha = Sha256OfFile(addon); }
                    catch { st.AddonSha = ""; }
                }
                st.IniPresent = File.Exists(ini);
                if (st.IniPresent)
                {
                    try
                    {
                        IniDoc doc = IniDoc.Read(ini);
                        int sec = FindSection(doc.Lines, "RenoDX.DLSS5");
                        st.HasSection = sec >= 0;
                        if (sec >= 0)
                        {
                            int end = SectionEnd(doc.Lines, sec);
                            int eh = FindKey(doc.Lines, sec + 1, end, "EnableHooks");
                            if (eh >= 0) st.EnableHooks = KeyValue(doc.Lines[eh]);
                            int rp = FindKey(doc.Lines, sec + 1, end, ReaperIniKey);
                            if (rp >= 0) st.ReapKey = KeyValue(doc.Lines[rp]);
                        }
                    }
                    catch { }
                }
            }
            catch (Exception ex) { st.Error = ex.Message; }
            return st;
        }

        // ---------- warn-but-allow checks ----------
        public static List<string> CollectWarnings(string gameDir, GameStatus st)
        {
            List<string> w = new List<string>();
            if (!st.IniPresent)
            {
                w.Add("ReShade.ini was NOT found in the game folder. This fix patches an existing ReShade + DLSS5 NR install, so install CANNOT proceed. Install the NR stack first (see INSTALL.txt), then run this again.");
            }
            if (!st.AddonPresent)
            {
                w.Add("renodx-dlss5.addon64 was NOT found. It will be installed fresh; Restore Original removes it again afterwards.");
            }
            else
            {
                if (st.AddonSha == ExpectedAddonSha)
                {
                    w.Add("The Reaper build already appears to be installed. Continuing re-installs the same pinned file and backs up the current one; Restore Original would then put that backup back.");
                }
                else if (st.AddonVersion.Length > 0 &&
                         !st.AddonVersion.StartsWith("0.2026.926.210", StringComparison.OrdinalIgnoreCase) &&
                         !st.AddonVersion.StartsWith("8.5.0-rc10", StringComparison.OrdinalIgnoreCase))
                {
                    w.Add("Your installed add-on reports version '" + st.AddonVersion + "'. This fix was tested against the v8.5.0-rc10 lineage (stock 0.2026.926.210 / reaper " + ReaperAddonVersion + "). You may continue - your current file is backed up and Restore Original puts it back - but the fix is NOT verified against that version.");
                }
                else if (st.AddonVersion.Length == 0)
                {
                    w.Add("Could not read a version from your installed add-on - continuing anyway (it is backed up either way).");
                }
            }
            if (st.IniPresent && !st.HasSection)
            {
                w.Add("[RenoDX.DLSS5] section not found in ReShade.ini. It will be created with EnableHooks=2 and ReapStaleFeaturesSeconds=30.");
            }
            else if (st.IniPresent && !st.EnableHooks.Equals("2", StringComparison.OrdinalIgnoreCase))
            {
                w.Add("EnableHooks is currently '" + st.EnableHooks + "'. It will be set to 2 (NGX-only - the crash-safe mode for Starfield). The original value is recorded for Restore Original.");
            }
            return w;
        }

        // ---------- rollback manifest ----------
        public class Manifest
        {
            public Dictionary<string, string> Kv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public string Get(string k, string dflt) { string v; return Kv.TryGetValue(k, out v) ? v : dflt; }
            public void Set(string k, string v) { Kv[k] = v; }

            public static string Stamp()
            {
                return DateTime.Now.ToString("yyyyMMdd-HHmmss");
            }

            public static Manifest Load(string path)
            {
                Manifest m = new Manifest();
                foreach (string line in File.ReadAllLines(path))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    // The 'format=' line is the file header; Save re-emits it, so it must
                    // not also live in Kv (rc2: was duplicated after any Load->Save cycle).
                    if (k.Equals("format", StringComparison.OrdinalIgnoreCase)) continue;
                    m.Kv[k] = line.Substring(eq + 1);
                }
                return m;
            }

            public void Save(string path)
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("format=starfield-nr-reaper-rollback v1\r\n");
                foreach (KeyValuePair<string, string> kv in Kv)
                {
                    string v = kv.Value.Replace("\r", " ").Replace("\n", " ");
                    sb.Append(kv.Key + "=" + v + "\r\n");
                }
                using (StreamWriter w = new StreamWriter(path, false, new UTF8Encoding(false)))
                {
                    w.Write(sb.ToString());
                }
            }
        }        // ---------- INSTALL ----------
        // Unique backup path: two installs in the same second must not collide.
        static string UniqueBackupPath(string basePath, string ts)
        {
            string candidate = basePath + ".bak-reaper-" + ts;
            int n = 2;
            while (File.Exists(candidate))
            {
                candidate = basePath + ".bak-reaper-" + ts + "-" + n;
                n++;
            }
            return candidate;
        }

        public static Report Install(string gameDir)
        {
            Report r = new Report();
            Logger log = new Logger(Path.Combine(gameDir, LogName));
            try
            {
                if (!File.Exists(Path.Combine(gameDir, "Starfield.exe")))
                {
                    r.Ok = false;
                    r.Lines.Add("Starfield.exe not found in the selected folder - nothing was changed.");
                    log.Line("[install] ABORT: Starfield.exe not found in " + gameDir);
                    return r;
                }
                Process[] procs = Process.GetProcessesByName("Starfield");
                if (procs.Length > 0)
                {
                    r.Ok = false;
                    r.Lines.Add("Starfield is RUNNING - close the game first, then run the installer again.");
                    log.Line("[install] ABORT: Starfield.exe is running");
                    return r;
                }

                string addon = Path.Combine(gameDir, AddonName);
                string ini = Path.Combine(gameDir, IniName);
                if (!File.Exists(ini))
                {
                    r.Ok = false;
                    r.Lines.Add("ReShade.ini not found - nothing was changed. Install the NR stack first (see INSTALL.txt).");
                    log.Line("[install] ABORT: ReShade.ini not found");
                    return r;
                }

                string ts = Manifest.Stamp();
                string manifestPath = Path.Combine(gameDir, ManifestName);
                string iniBackup = UniqueBackupPath(ini, ts);

                // (1) back up the add-on + write the rollback manifest BEFORE touching anything
                bool addonExisted = File.Exists(addon);
                string addonBackup = "";
                string shaBefore = "";
                string verBefore = "";
                if (addonExisted)
                {
                    addonBackup = UniqueBackupPath(addon, ts);
                    shaBefore = Sha256OfFile(addon);
                    try
                    {
                        string fv = FileVersionInfo.GetVersionInfo(addon).FileVersion;
                        verBefore = fv == null ? "" : fv;
                    }
                    catch { verBefore = ""; }
                    File.Copy(addon, addonBackup, false);
                    log.Line("[install] backed up add-on -> " + Path.GetFileName(addonBackup) +
                             " (sha256 " + shaBefore + ", version '" + verBefore + "')");
                }
                else
                {
                    log.Line("[install] no existing add-on - it will be installed fresh (Restore Original removes it)");
                }

                // pre-state of the ini (for the manifest + fallback restore)
                GameStatus st = Inspect(gameDir);

                Manifest m = new Manifest();
                m.Set("created", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                m.Set("gameDir", gameDir);
                m.Set("addonPath", addon);
                m.Set("addonBackup", addonBackup);
                m.Set("addonExistedBefore", addonExisted ? "true" : "false");
                m.Set("addonShaBefore", shaBefore);
                m.Set("addonVersionBefore", verBefore);
                m.Set("iniPath", ini);
                m.Set("iniBackup", iniBackup);
                m.Set("enableHooksBefore", st.EnableHooks);
                m.Set("reapBefore", st.ReapKey);
                m.Set("state", "installed");
                m.Set("setupVersion", Program.Version);
                m.Save(manifestPath);
                log.Line("[install] rollback manifest -> " + ManifestName);

                // (2) install the pinned reaper build (embedded, sha-verified)
                byte[] payload = GetReaperAddon();
                File.WriteAllBytes(addon, payload);
                string shaAfter = Sha256OfFile(addon);
                if (!shaAfter.Equals(ExpectedAddonSha, StringComparison.OrdinalIgnoreCase))
                {
                    throw new Exception("post-write sha256 mismatch (" + shaAfter + ") - run Restore Original, then re-check this exe against SHA256SUMS.txt");
                }
                log.Line("[install] reaper add-on installed -> " + AddonName + " (sha256 " + shaAfter + " verified at readback; version '" + ReaperAddonVersion + "')");

                // (3) ReShade.ini: back up, set the reaper key, verify EnableHooks=2
                File.Copy(ini, iniBackup, false);
                log.Line("[install] backed up ReShade.ini -> " + Path.GetFileName(iniBackup));
                IniFixResult fix = FixIni(ini, log);
                m.Set("enableHooksBefore", fix.EnableHooksBefore);
                m.Set("reapBefore", fix.ReapBefore);
                m.Save(manifestPath);

                // verify by read-back
                GameStatus st2 = Inspect(gameDir);
                if (st2.ReapKey != ReaperIniValue.ToString())
                {
                    throw new Exception("read-back verification failed: " + ReaperIniKey + " reads '" + st2.ReapKey + "' (expected " + ReaperIniValue + ")");
                }
                if (!st2.EnableHooks.Equals("2", StringComparison.OrdinalIgnoreCase))
                {
                    throw new Exception("read-back verification failed: EnableHooks reads '" + st2.EnableHooks + "' (expected 2)");
                }
                log.Line("[install] verified by read-back: " + ReaperIniKey + "=30 + EnableHooks=2 under [RenoDX.DLSS5]");

                r.Ok = true;
                r.Lines.Add("Reaper add-on installed (sha256 verified).");
                r.Lines.Add(ReaperIniKey + "=30 set + EnableHooks=2 verified in ReShade.ini.");
                r.Lines.Add("Backups: " + (addonExisted ? Path.GetFileName(addonBackup) + " + " : "") + Path.GetFileName(iniBackup) + " (Restore Original uses these).");
                log.Line("[install] DONE");
            }
            catch (Exception ex)
            {
                r.Ok = false;
                r.Lines.Add("ERROR: " + ex.Message);
                log.Line("[install] FAILED: " + ex.Message);
                try
                {
                    string mp = Path.Combine(gameDir, ManifestName);
                    if (File.Exists(mp))
                    {
                        Manifest mf = Manifest.Load(mp);
                        mf.Set("state", "failed");
                        mf.Set("failure", ex.Message);
                        mf.Save(mp);
                    }
                }
                catch { }
            }
            return r;
        }

        // ---------- RESTORE ORIGINAL ----------
        public static Report Restore(string gameDir)
        {
            Report r = new Report();
            Logger log = new Logger(Path.Combine(gameDir, LogName));
            try
            {
                Process[] procs = Process.GetProcessesByName("Starfield");
                if (procs.Length > 0)
                {
                    r.Ok = false;
                    r.Lines.Add("Starfield is RUNNING - close the game first, then use Restore Original again.");
                    log.Line("[restore] ABORT: Starfield.exe is running");
                    return r;
                }

                string manifestPath = Path.Combine(gameDir, ManifestName);
                if (!File.Exists(manifestPath))
                {
                    // No manifest: fall back to the newest .bak-reaper-* add-on backup.
                    DirectoryInfo d = new DirectoryInfo(gameDir);
                    FileInfo newest = null;
                    foreach (FileInfo f in d.GetFiles(AddonName + ".bak-reaper-*"))
                    {
                        if (newest == null || f.LastWriteTime > newest.LastWriteTime) newest = f;
                    }
                    if (newest == null)
                    {
                        r.Ok = false;
                        r.Lines.Add("Nothing to restore: no reaper backup found in the game folder.");
                        log.Line("[restore] nothing to do - no manifest, no backups");
                        return r;
                    }
                    log.Line("[restore] WARNING: rollback manifest missing - restoring add-on from newest backup " + newest.Name);
                    File.Copy(newest.FullName, Path.Combine(gameDir, AddonName), true);
                    string ini = Path.Combine(gameDir, IniName);
                    if (File.Exists(ini))
                    {
                        UnfixIni(ini, "(unknown)", "(unknown)", log);
                    }
                    r.Ok = true;
                    r.Lines.Add("Add-on restored from " + newest.Name + ".");
                    r.Lines.Add("(The rollback manifest was missing - the ini was reverted by line edit only. Check ReShade.ini if you changed it manually.)");
                    log.Line("[restore] DONE (no-manifest path)");
                    return r;
                }

                Manifest m = Manifest.Load(manifestPath);
                string state = m.Get("state", "");
                if (state == "restored")
                {
                    r.Ok = true;
                    r.Lines.Add("Already restored - nothing to do. (Backup files are kept beside the game files.)");
                    log.Line("[restore] already restored - no-op");
                    return r;
                }

                string addonPath = m.Get("addonPath", Path.Combine(gameDir, AddonName));
                string addonBackup = m.Get("addonBackup", "");
                bool addonExisted = m.Get("addonExistedBefore", "false") == "true";
                string iniPath = m.Get("iniPath", Path.Combine(gameDir, IniName));
                string iniBackup = m.Get("iniBackup", "");
                List<string> changed = new List<string>();

                // ini first (byte-identical from backup when possible)
                if (iniBackup.Length > 0 && File.Exists(iniBackup) && File.Exists(iniPath))
                {
                    File.Copy(iniBackup, iniPath, true);
                    string shaB = Sha256OfFile(iniBackup);
                    string shaR = Sha256OfFile(iniPath);
                    bool identical = shaB.Equals(shaR, StringComparison.OrdinalIgnoreCase);
                    changed.Add("ReShade.ini: restored from " + Path.GetFileName(iniBackup) + (identical ? " (byte-identical, sha256 verified)" : " (WARNING: sha256 mismatch - inspect!)"));
                    log.Line("[restore] ReShade.ini restored from " + Path.GetFileName(iniBackup) + (identical ? " - byte-identical" : " - SHA MISMATCH"));
                }
                else
                {
                    UnfixIni(iniPath, m.Get("enableHooksBefore", "(unknown)"), m.Get("reapBefore", "(unknown)"), log);
                    changed.Add("ReShade.ini: backup file missing - reaper line removed and EnableHooks returned to '" + m.Get("enableHooksBefore", "(unknown)") + "' by line edit.");
                    log.Line("[restore] ini backup missing - line-edit fallback used");
                }

                // add-on
                if (addonExisted)
                {
                    if (addonBackup.Length > 0 && File.Exists(addonBackup))
                    {
                        File.Copy(addonBackup, addonPath, true);
                        string want = m.Get("addonShaBefore", "");
                        string got = Sha256OfFile(addonPath);
                        string note = (want.Length > 0 && want.Equals(got, StringComparison.OrdinalIgnoreCase))
                            ? " (sha256 verified against pre-install hash)"
                            : " (sha256 " + got + ")";
                        changed.Add("renodx-dlss5.addon64: restored from " + Path.GetFileName(addonBackup) + note);
                        log.Line("[restore] add-on restored from " + Path.GetFileName(addonBackup) + note);
                    }
                    else
                    {
                        r.Ok = false;
                        r.Lines.Add("ERROR: the add-on backup listed in the manifest was not found: " + addonBackup);
                        log.Line("[restore] FAILED: add-on backup missing: " + addonBackup);
                        return r;
                    }
                }
                else
                {
                    if (File.Exists(addonPath))
                    {
                        File.Delete(addonPath);
                        changed.Add("renodx-dlss5.addon64: removed (none was present before the fix).");
                        log.Line("[restore] add-on removed (was not present before install)");
                    }
                    else
                    {
                        changed.Add("renodx-dlss5.addon64: already absent.");
                    }
                }

                m.Set("state", "restored");
                m.Set("restoredAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                m.Save(manifestPath);

                r.Ok = true;
                r.Lines.AddRange(changed);
                r.Lines.Add("Backup files were kept beside the game files (you can delete them yourself at any time).");
                log.Line("[restore] DONE - " + changed.Count + " changes");
            }
            catch (Exception ex)
            {
                r.Ok = false;
                r.Lines.Add("ERROR: " + ex.Message);
                log.Line("[restore] FAILED: " + ex.Message);
            }
            return r;
        }
    }    // ------------------------------------------------------------------
    // Headless self-test: install/restore cycles + byte-identity proof.
    // Compiled as a console exe from the SAME source (--selftest).
    // ------------------------------------------------------------------
    public static class SelfTest
    {
        static int failures = 0;

        static void Check(bool ok, string name)
        {
            Console.WriteLine((ok ? "[PASS] " : "[FAIL] ") + name);
            if (!ok) failures++;
        }

        static Dictionary<string, string> Snapshot(string dir)
        {
            Dictionary<string, string> snap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string f in Directory.GetFiles(dir))
            {
                string name = Path.GetFileName(f);
                // Tool outputs are expected to appear; they are not part of byte-identity.
                if (name == Core.LogName || name == Core.ManifestName) continue;
                if (name.Contains(".bak-reaper-")) continue;
                snap[name] = Core.Sha256OfFile(f);
            }
            return snap;
        }

        static string IniSectionText(string iniPath, string section)
        {
            Core.IniDoc doc = Core.IniDoc.Read(iniPath);
            int sec = Core.FindSection(doc.Lines, section);
            if (sec < 0) return "";
            int end = Core.SectionEnd(doc.Lines, sec);
            StringBuilder sb = new StringBuilder();
            for (int i = sec + 1; i < end; i++) sb.Append(doc.Lines[i]).Append("\n");
            return sb.ToString();
        }

        public static int Run(string dir)
        {
            Console.WriteLine("SELFTEST StarfieldNR-Reaper-Setup core v" + Program.Version);
            Console.WriteLine("tree: " + dir);
            if (!Directory.Exists(dir))
            {
                Console.WriteLine("[FAIL] tree does not exist");
                return 1;
            }

            // ---- Scenario A: full cycle with pre-existing add-on + ini ----
            Console.WriteLine();
            Console.WriteLine("== Scenario A: pre-existing files -> install -> restore ==");
            Dictionary<string, string> before = Snapshot(dir);
            Core.GameStatus st = Core.Inspect(dir);
            Console.WriteLine("[pre] found=" + st.Found + " addon=" + st.AddonPresent + " version='" + st.AddonVersion +
                              "' ini=" + st.IniPresent + " section=" + st.HasSection +
                              " EnableHooks='" + st.EnableHooks + "' reap='" + st.ReapKey + "'");
            List<string> warns = Core.CollectWarnings(dir, st);
            for (int i = 0; i < warns.Count; i++) Console.WriteLine("[pre] warning: " + warns[i]);

            Core.Report ri = Core.Install(dir);
            Console.WriteLine("[install] ok=" + ri.Ok);
            for (int i = 0; i < ri.Lines.Count; i++) Console.WriteLine("  | " + ri.Lines[i]);
            Check(ri.Ok, "A: install succeeded");

            string addon = Path.Combine(dir, Core.AddonName);
            string ini = Path.Combine(dir, Core.IniName);
            Check(Core.Sha256OfFile(addon).Equals(Core.ExpectedAddonSha, StringComparison.OrdinalIgnoreCase),
                  "A: installed add-on sha256 == pinned");
            string sec = IniSectionText(ini, "RenoDX.DLSS5");
            Check(sec.Contains("ReapStaleFeaturesSeconds=30"), "A: ini has ReapStaleFeaturesSeconds=30 under [RenoDX.DLSS5]");
            Check(Core.FindKey(Core.IniDoc.Read(ini).Lines, 0, Core.IniDoc.Read(ini).Lines.Count, "EnableHooks") >= 0 &&
                  sec.Contains("EnableHooks=2"), "A: ini has EnableHooks=2");
            Check(File.Exists(Path.Combine(dir, Core.ManifestName)), "A: rollback manifest written");
            bool bakAddon = false, bakIni = false, logFile = false;
            foreach (string f in Directory.GetFiles(dir))
            {
                string n = Path.GetFileName(f);
                if (n.StartsWith(Core.AddonName + ".bak-reaper-")) bakAddon = true;
                if (n.StartsWith(Core.IniName + ".bak-reaper-")) bakIni = true;
                if (n == Core.LogName) logFile = true;
            }
            Check(bakAddon && bakIni && logFile, "A: backups + log created");

            Core.Report rr = Core.Restore(dir);
            Console.WriteLine("[restore] ok=" + rr.Ok);
            for (int i = 0; i < rr.Lines.Count; i++) Console.WriteLine("  | " + rr.Lines[i]);
            Check(rr.Ok, "A: restore succeeded");

            Dictionary<string, string> after = Snapshot(dir);
            bool identical = after.Count == before.Count;
            foreach (KeyValuePair<string, string> kv in before)
            {
                string got;
                if (!after.TryGetValue(kv.Key, out got) || !got.Equals(kv.Value, StringComparison.OrdinalIgnoreCase))
                {
                    identical = false;
                    Console.WriteLine("  MISMATCH: " + kv.Key);
                }
            }
            Check(identical, "A: byte-identity after restore (" + before.Count + " pre-existing files)");

            // ---- Scenario B: already-installed warning path + clean restore ----
            Console.WriteLine();
            Console.WriteLine("== Scenario B: reaper live -> already-installed warning -> restore ==");
            Core.Report ri2 = Core.Install(dir);
            Check(ri2.Ok, "B: second install succeeded");
            List<string> warns2 = Core.CollectWarnings(dir, Core.Inspect(dir));
            bool alreadyWarn = false;
            for (int i = 0; i < warns2.Count; i++) if (warns2[i].Contains("already appears to be installed")) alreadyWarn = true;
            Check(alreadyWarn, "B: already-installed warning fired (the pre-install GUI check)");
            Core.Report rr2 = Core.Restore(dir);
            Check(rr2.Ok, "B: restore succeeded");
            Dictionary<string, string> after2 = Snapshot(dir);
            bool identical2 = after2.Count == before.Count;
            foreach (KeyValuePair<string, string> kv in before)
            {
                string got;
                if (!after2.TryGetValue(kv.Key, out got) || !got.Equals(kv.Value, StringComparison.OrdinalIgnoreCase)) identical2 = false;
            }
            Check(identical2, "B: byte-identity after second restore");

            // ---- Scenario C: fresh install (no pre-existing add-on) ----
            Console.WriteLine();
            Console.WriteLine("== Scenario C: no pre-existing add-on -> install -> restore removes it ==");
            // Park OUTSIDE the tree so the snapshot stays pure.
            string parentDir = Directory.GetParent(dir.TrimEnd('\\', '/')).FullName;
            string addonPark = Path.Combine(parentDir, "_parked_addon_test");
            if (File.Exists(addon)) File.Move(addon, addonPark);
            try
            {
                Core.Report ri3 = Core.Install(dir);
                Check(ri3.Ok, "C: fresh install succeeded");
                Check(Core.Sha256OfFile(addon).Equals(Core.ExpectedAddonSha, StringComparison.OrdinalIgnoreCase), "C: fresh add-on sha == pinned");
                Core.Report rr3 = Core.Restore(dir);
                Check(rr3.Ok, "C: restore succeeded");
                Check(!File.Exists(addon), "C: add-on removed after restore (none was present before)");
                Dictionary<string, string> after3 = Snapshot(dir);
                bool identical3 = after3.Count == before.Count - 1; // addon was parked away
                foreach (KeyValuePair<string, string> kv in before)
                {
                    if (kv.Key.Equals(Core.AddonName, StringComparison.OrdinalIgnoreCase)) continue;
                    string got;
                    if (!after3.TryGetValue(kv.Key, out got) || !got.Equals(kv.Value, StringComparison.OrdinalIgnoreCase)) identical3 = false;
                }
                Check(identical3, "C: byte-identity after fresh cycle");
            }
            finally
            {
                if (File.Exists(addonPark)) File.Move(addonPark, addon);
            }

            Console.WriteLine();
            Console.WriteLine(failures == 0 ? "RESULT: PASS (all checks)" : "RESULT: FAIL (" + failures + " checks failed)");
            return failures == 0 ? 0 : 1;
        }
    }

    // ------------------------------------------------------------------
    // WinForms UI
    // ------------------------------------------------------------------
    public class MainForm : Form
    {
        Label titleLabel = new Label();
        Label dirLabel = new Label();
        Label statusLabel = new Label();
        Button browseBtn = new Button();
        Button redetectBtn = new Button();
        Button installBtn = new Button();
        Button restoreBtn = new Button();
        TextBox logBox = new TextBox();
        Label footerLabel = new Label();
        string currentDir = null;

        public MainForm(string preDir)
        {
            Text = "Starfield NR Reaper Setup - one-click fix (v" + Program.Version + ")";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            ClientSize = new System.Drawing.Size(700, 580);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new System.Drawing.Font("Segoe UI", 9F);

            titleLabel.Left = 12; titleLabel.Top = 10; titleLabel.AutoSize = true;
            titleLabel.Font = new System.Drawing.Font("Segoe UI", 12F, System.Drawing.FontStyle.Bold);
            titleLabel.Text = "Starfield DLSS5 NR - VRAM leak fix (stale-feature reaper)";
            Controls.Add(titleLabel);

            dirLabel.Left = 12; dirLabel.Top = 42; dirLabel.Size = new System.Drawing.Size(676, 34);
            dirLabel.Text = "Looking for Starfield...";
            Controls.Add(dirLabel);

            statusLabel.Left = 12; statusLabel.Top = 80; statusLabel.Size = new System.Drawing.Size(676, 66);
            statusLabel.Text = "";
            Controls.Add(statusLabel);

            browseBtn.Left = 12; browseBtn.Top = 152; browseBtn.Size = new System.Drawing.Size(110, 28);
            browseBtn.Text = "Browse...";
            browseBtn.Click += new EventHandler(OnBrowse);
            Controls.Add(browseBtn);

            redetectBtn.Left = 130; redetectBtn.Top = 152; redetectBtn.Size = new System.Drawing.Size(110, 28);
            redetectBtn.Text = "Re-detect";
            redetectBtn.Click += new EventHandler(OnRedetect);
            Controls.Add(redetectBtn);

            installBtn.Left = 12; installBtn.Top = 192; installBtn.Size = new System.Drawing.Size(676, 54);
            installBtn.Text = "INSTALL THE FIX";
            installBtn.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
            installBtn.BackColor = System.Drawing.Color.FromArgb(220, 235, 220);
            installBtn.Click += new EventHandler(OnInstall);
            Controls.Add(installBtn);

            restoreBtn.Left = 12; restoreBtn.Top = 254; restoreBtn.Size = new System.Drawing.Size(676, 34);
            restoreBtn.Text = "RESTORE ORIGINAL (undo everything this tool changed)";
            restoreBtn.Click += new EventHandler(OnRestore);
            Controls.Add(restoreBtn);

            logBox.Left = 12; logBox.Top = 298; logBox.Size = new System.Drawing.Size(676, 236);
            logBox.Multiline = true; logBox.ReadOnly = true;
            logBox.ScrollBars = ScrollBars.Vertical;
            logBox.BackColor = System.Drawing.Color.White;
            logBox.Font = new System.Drawing.Font("Consolas", 8.5F);
            Controls.Add(logBox);

            footerLabel.Left = 12; footerLabel.Top = 540; footerLabel.Size = new System.Drawing.Size(676, 34);
            footerLabel.ForeColor = System.Drawing.Color.Gray;
            footerLabel.Text = "Pinned add-on: v8.5.0-rc10-unified2l reaper build, sha256 " +
                Core.ExpectedAddonSha.Substring(0, 16) + "...  |  Only renodx-dlss5.addon64, ReShade.ini and two tool files are touched. No admin needed unless your game folder requires it.";
            Controls.Add(footerLabel);

            if (preDir != null)
            {
                currentDir = preDir;
            }
            else
            {
                List<string> found = Core.FindStarfieldDirs();
                if (found.Count > 0) currentDir = found[0];
            }
            RefreshStatus();
        }

        void RefreshStatus()
        {
            if (currentDir == null)
            {
                dirLabel.Text = "Starfield was NOT found automatically.";
                statusLabel.Text = "Use Browse... to point at your Starfield folder (the one containing Starfield.exe).";
                installBtn.Enabled = false;
                restoreBtn.Enabled = false;
                return;
            }
            Core.GameStatus st = Core.Inspect(currentDir);
            installBtn.Enabled = st.Found;
            restoreBtn.Enabled = st.Found;
            if (!st.Found)
            {
                dirLabel.Text = "Selected folder has no Starfield.exe: " + currentDir;
                statusLabel.Text = "Pick the folder that contains Starfield.exe.";
                return;
            }
            dirLabel.Text = "Starfield found: " + currentDir;
            StringBuilder sb = new StringBuilder();
            sb.Append("DLSS5 add-on: ");
            if (!st.AddonPresent) sb.Append("NOT installed (this tool will install the reaper build)");
            else if (st.AddonSha == Core.ExpectedAddonSha) sb.Append("reaper build already installed");
            else sb.Append("present" + (st.AddonVersion.Length > 0 ? " (version " + st.AddonVersion + ")" : ""));
            sb.Append("  |  ReShade.ini: ");
            if (!st.IniPresent) sb.Append("NOT found");
            else
            {
                sb.Append("found");
                if (st.HasSection) sb.Append(" - EnableHooks=" + st.EnableHooks + ", " + Core.ReaperIniKey + "=" + st.ReapKey);
                else sb.Append(" - no [RenoDX.DLSS5] section yet");
            }
            statusLabel.Text = sb.ToString();
        }

        void ShowLogTail()
        {
            if (currentDir == null) return;
            string logPath = Path.Combine(currentDir, Core.LogName);
            try
            {
                if (!File.Exists(logPath)) { logBox.Text = "(no log yet)"; return; }
                string[] all = File.ReadAllLines(logPath);
                int from = all.Length > 40 ? all.Length - 40 : 0;
                StringBuilder sb = new StringBuilder();
                for (int i = from; i < all.Length; i++) sb.Append(all[i]).Append("\r\n");
                logBox.Text = sb.ToString();
                logBox.SelectionStart = logBox.TextLength;
                logBox.ScrollToCaret();
            }
            catch { }
        }

        void OnBrowse(object sender, EventArgs e)
        {
            FolderBrowserDialog dlg = new FolderBrowserDialog();
            dlg.Description = "Select your Starfield folder (the one containing Starfield.exe)";
            if (dlg.ShowDialog(this) == DialogResult.OK && Directory.Exists(dlg.SelectedPath))
            {
                currentDir = dlg.SelectedPath;
                RefreshStatus();
                ShowLogTail();
            }
        }

        void OnRedetect(object sender, EventArgs e)
        {
            List<string> found = Core.FindStarfieldDirs();
            if (found.Count > 0) currentDir = found[0];
            RefreshStatus();
            ShowLogTail();
        }

        void SetBusy(bool busy)
        {
            browseBtn.Enabled = !busy;
            redetectBtn.Enabled = !busy;
            installBtn.Enabled = !busy;
            restoreBtn.Enabled = !busy;
            if (busy)
            {
                Cursor = Cursors.WaitCursor;
                Application.DoEvents();
            }
            else Cursor = Cursors.Default;
        }

        void OnInstall(object sender, EventArgs e)
        {
            if (currentDir == null)
            {
                MessageBox.Show(this, "No Starfield folder selected. Use Browse... first.", "Nothing to install",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Core.GameStatus st = Core.Inspect(currentDir);
            if (!st.IniPresent)
            {
                MessageBox.Show(this,
                    "ReShade.ini was not found in the game folder.\r\n\r\nThis fix patches an existing ReShade + DLSS5 NR install. Install the NR stack first (see INSTALL.txt in the release), then run this again.",
                    "Cannot install yet", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            List<string> warns = Core.CollectWarnings(currentDir, st);
            if (warns.Count > 0)
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("Before installing, please read:\r\n\r\n");
                for (int i = 0; i < warns.Count; i++) sb.Append("- " + warns[i] + "\r\n\r\n");
                sb.Append("Install anyway?");
                DialogResult dr = MessageBox.Show(this, sb.ToString(), "Heads up", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (dr != DialogResult.Yes)
                {
                    new Core.Logger(Path.Combine(currentDir, Core.LogName)).Line("[ui] install cancelled by user at the warning dialog");
                    return;
                }
            }

            SetBusy(true);
            try
            {
                Core.Report r = Core.Install(currentDir);
                ShowLogTail();
                RefreshStatus();
                if (r.Ok)
                {
                    MessageBox.Show(this,
                        "Done - launch Starfield, press Home, NR should be engaged.\r\n\r\n" +
                        "Your original files are backed up beside the game files, and Restore Original puts them back. Everything is logged to reaper-setup.log in the game folder.",
                        "Install complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(this,
                        "Install did not complete:\r\n\r\n" + string.Join("\r\n", r.Lines.ToArray()) +
                        "\r\n\r\nIf anything looks half-changed, use Restore Original - the rollback manifest tells it exactly what to put back.",
                        "Install problem", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            catch (UnauthorizedAccessException)
            {
                MessageBox.Show(this,
                    "Windows refused to write to the game folder (permissions).\r\n\r\nClose the game, then right-click StarfieldNR-Reaper-Setup.exe and choose 'Run as administrator'.",
                    "Permission problem", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Unexpected error: " + ex.Message, "Install problem", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { SetBusy(false); }
        }

        void OnRestore(object sender, EventArgs e)
        {
            if (currentDir == null) return;
            DialogResult dr = MessageBox.Show(this,
                "Restore the original files? This puts back the add-on and ReShade.ini backups this tool made, and undoes the ini changes.",
                "Restore Original", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (dr != DialogResult.Yes) return;

            SetBusy(true);
            try
            {
                Core.Report r = Core.Restore(currentDir);
                ShowLogTail();
                RefreshStatus();
                if (r.Ok)
                {
                    MessageBox.Show(this,
                        "Restored. What changed:\r\n\r\n- " + string.Join("\r\n- ", r.Lines.ToArray()),
                        "Restore complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(this, "Restore did not complete:\r\n\r\n" + string.Join("\r\n", r.Lines.ToArray()),
                        "Restore problem", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Unexpected error: " + ex.Message, "Restore problem", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { SetBusy(false); }
        }
    }
}