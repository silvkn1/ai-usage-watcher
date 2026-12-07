// Claude Usage Widget - utilitas bersama (C# 5 / .NET Framework 4.8)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Web.Script.Serialization;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]
[assembly: System.Reflection.AssemblyTitle("AI Usage Watcher")]
[assembly: System.Reflection.AssemblyProduct("AI Usage Watcher")]
[assembly: System.Reflection.AssemblyVersion("1.2.6.0")]

namespace ClaudeUsageWidget
{
    internal static class Paths
    {
        /// <summary>Folder exe. Bila ada berkas 'portable.flag' di sini, mode portabel: data disimpan di '.\data'.</summary>
        public static readonly string ExeDir = DetectExeDir();
        public static readonly bool Portable = File.Exists(Path.Combine(ExeDir, "portable.flag"));
        /// <summary>Lokasi data standar (dipakai juga oleh pembungkus statusline, bahkan saat mode portabel).</summary>
        public static readonly string StandardDir = DetectStandardDir();
        public static readonly string AppDir = Portable ? Path.Combine(ExeDir, "data") : StandardDir;

        private static string DetectStandardDir()
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string newDir = Path.Combine(localApp, "AIUsageWatcher");
            string oldDir = Path.Combine(localApp, "ClaudeUsageWidget");
            if (!Directory.Exists(newDir) && Directory.Exists(oldDir)) return oldDir;
            return newDir;
        }

        private static string DetectExeDir()
        {
            try { return Path.GetDirectoryName(typeof(Paths).Assembly.Location) ?? AppDomain.CurrentDomain.BaseDirectory; }
            catch { return AppDomain.CurrentDomain.BaseDirectory; }
        }

        /// <summary>Berkas snapshot limit yang dibaca: di mode portabel, yang terbaru antara folder data portabel dan folder standar
        /// (pembungkus statusline selalu menulis ke folder standar).</summary>
        public static string RateLimitsReadFile
        {
            get
            {
                if (!Portable)
                {
                    if (File.Exists(RateLimitsFile)) return RateLimitsFile;
                    string legacy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudeUsageWidget", "ratelimits.json");
                    if (File.Exists(legacy)) return legacy;
                    return RateLimitsFile;
                }
                string a = RateLimitsFile, b = Path.Combine(StandardDir, "ratelimits.json");
                bool ea = File.Exists(a), eb = File.Exists(b);
                if (ea && eb) return File.GetLastWriteTimeUtc(a) >= File.GetLastWriteTimeUtc(b) ? a : b;
                return eb ? b : a;
            }
        }

        public static string LangDirAppData { get { return Path.Combine(AppDir, "lang"); } }
        public static string LangDirExe { get { return Path.Combine(ExeDir, "lang"); } }
        public static string HooksDir { get { return Path.Combine(AppDir, "hooks"); } }
        public static string NotifyFile { get { return Path.Combine(AppDir, "notify.json"); } }

        public static string ClaudeDir
        {
            get
            {
                string env = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");
                if (!string.IsNullOrEmpty(env)) return env;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");
            }
        }

        public static string ProjectsDir { get { return Path.Combine(ClaudeDir, "projects"); } }

        public static string AntigravityDir
        {
            get
            {
                string env = Environment.GetEnvironmentVariable("ANTIGRAVITY_DATA_DIR");
                if (!string.IsNullOrEmpty(env)) return env;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gemini", "antigravity");
            }
        }
        public static string AntigravityBrainDir { get { return Path.Combine(AntigravityDir, "brain"); } }
        public static string AntigravityDaemonDir { get { return Path.Combine(AntigravityDir, "daemon"); } }
        public static string CodexDir
        {
            get
            {
                string env = Environment.GetEnvironmentVariable("CODEX_HOME");
                if (!string.IsNullOrEmpty(env)) return env;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
            }
        }
        public static string CodexSessionsDir { get { return Path.Combine(CodexDir, "sessions"); } }
        public static string RateLimitsFile { get { return Path.Combine(AppDir, "ratelimits.json"); } }
        public static string AntigravityRateLimitsFile { get { return Path.Combine(AppDir, "antigravity_ratelimits.json"); } }
        public static string AntigravityRateLimitsReadFile
        {
            get
            {
                if (File.Exists(AntigravityRateLimitsFile)) return AntigravityRateLimitsFile;
                string p1 = Path.Combine(AntigravityDir, "antigravity_ratelimits.json");
                if (File.Exists(p1)) return p1;
                string p2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gemini", "antigravity_ratelimits.json");
                if (File.Exists(p2)) return p2;
                return AntigravityRateLimitsFile;
            }
        }
        public static string ConfigFile { get { return Path.Combine(AppDir, "config.json"); } }
        public static string PricingFile { get { return Path.Combine(AppDir, "pricing.json"); } }
        public static string CustomPricingFile { get { return Path.Combine(AppDir, "custom_pricing.json"); } }
        public static string ScanCacheFile { get { return Path.Combine(AppDir, "scan_cache.json"); } }
        public static string CommandFile { get { return Path.Combine(AppDir, "command.json"); } }
        public static string GeminiCliTmpDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".gemini", "tmp"); } }
        public static string OpenCodeDataDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share", "opencode"); } }
        public static string ProfilesDir { get { return Path.Combine(AppDir, "profiles"); } }

        public static List<string> ClineTaskRoots()
        {
            List<string> r = new List<string>();
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string[] candidates = new[]
            {
                Path.Combine(appData, @"Code\User\globalStorage\saoudrizwan.claude-dev\tasks"),
                Path.Combine(appData, @"Code\User\globalStorage\rooveterinaryinc.roo-cline\tasks"),
                Path.Combine(appData, @"Cursor\User\globalStorage\saoudrizwan.claude-dev\tasks"),
                Path.Combine(appData, @"Cursor\User\globalStorage\rooveterinaryinc.roo-cline\tasks")
            };
            for (int i = 0; i < candidates.Length; i++)
                if (Directory.Exists(candidates[i])) r.Add(candidates[i]);
            return r;
        }

        public static List<string> CopilotDataDirs()
        {
            List<string> r = new List<string>();
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string copilotCli = Path.Combine(home, ".copilot");
            if (Directory.Exists(copilotCli)) r.Add(copilotCli);
            string vsWs = Path.Combine(appData, @"Code\User\workspaceStorage");
            if (Directory.Exists(vsWs)) r.Add(vsWs);
            return r;
        }
        public static string LogFile { get { return Path.Combine(AppDir, "widget.log"); } }
        public static string StatusExportJson { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ai-usage-status.json"); } }
        public static string AppStatusJson { get { return Path.Combine(AppDir, "status.json"); } }

        public static void Ensure() { Directory.CreateDirectory(AppDir); }

        public static string ReadAllTextShared(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (StreamReader sr = new StreamReader(fs, Encoding.UTF8, true))
                return sr.ReadToEnd();
        }

        public static string[] ReadAllLinesShared(string path)
        {
            List<string> lines = new List<string>();
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (StreamReader sr = new StreamReader(fs, Encoding.UTF8, true))
            {
                string line;
                while ((line = sr.ReadLine()) != null) lines.Add(line);
            }
            return lines.ToArray();
        }
    }

    /// <summary>Log lokal minimal: hanya jenis kejadian/eksepsi, tanpa isi prompt atau path proyek.</summary>
    internal static class Log
    {
        private static readonly object Gate = new object();

        public static void Write(string context, Exception ex)
        {
            Write(context + ": " + (ex == null ? "" : ex.GetType().Name));
        }

        public static void Write(string message)
        {
            try
            {
                lock (Gate)
                {
                    string dir = Path.GetDirectoryName(Paths.LogFile);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    FileInfo fi = new FileInfo(Paths.LogFile);
                    if (fi.Exists && fi.Length > 256 * 1024) fi.Delete();
                    File.AppendAllText(Paths.LogFile,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " " + message + Environment.NewLine,
                        Encoding.UTF8);
                }
            }
            catch { }
        }
    }

    /// <summary>Akses aman ke hasil JavaScriptSerializer (Dictionary/ArrayList) - toleran terhadap field hilang/berubah.</summary>
    internal static class J
    {
        // JavaScriptSerializer is not thread-safe across concurrent threads; keep one instance per thread.
        [ThreadStatic]
        private static JavaScriptSerializer _ser;
        public static JavaScriptSerializer Ser
        {
            get
            {
                if (_ser == null) { _ser = new JavaScriptSerializer(); _ser.MaxJsonLength = int.MaxValue; _ser.RecursionLimit = 256; }
                return _ser;
            }
        }

        public static Dictionary<string, object> Parse(string json)
        {
            return Ser.DeserializeObject(json) as Dictionary<string, object>;
        }

        public static Dictionary<string, object> Obj(Dictionary<string, object> d, string key)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v)) return v as Dictionary<string, object>;
            return null;
        }

        public static IList Arr(Dictionary<string, object> d, string key)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v)) return v as IList;
            return null;
        }

        public static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v) && v != null) return Convert.ToString(v, CultureInfo.InvariantCulture);
            return null;
        }

        public static bool Has(Dictionary<string, object> d, string key)
        {
            object v;
            return d != null && d.TryGetValue(key, out v) && v != null;
        }

        public static long Long(Dictionary<string, object> d, string key)
        {
            double x = Num(d, key);
            return double.IsNaN(x) ? 0 : (long)x;
        }

        /// <summary>Angka atau string angka; NaN bila tidak ada.</summary>
        public static double Num(Dictionary<string, object> d, string key)
        {
            object v;
            if (d == null || !d.TryGetValue(key, out v) || v == null) return double.NaN;
            return ToNum(v);
        }

        public static double ToNum(object v)
        {
            if (v == null) return double.NaN;
            double r;
            if (v is int) return (int)v;
            if (v is long) return (long)v;
            if (v is decimal) return (double)(decimal)v;
            if (v is double) { r = (double)v; return (double.IsNaN(r) || double.IsInfinity(r)) ? double.NaN : r; }
            if (double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out r))
                return (double.IsNaN(r) || double.IsInfinity(r)) ? double.NaN : r;
            return double.NaN;
        }
    }

    internal static class Fmt
    {
        public static string Tokens(long n)
        {
            CultureInfo c = L.Culture;
            if (n >= 1000000000) return (n / 1e9).ToString("0.00", c) + " " + L.T("unit.b");
            if (n >= 1000000) return (n / 1e6).ToString("0.0", c) + " " + L.T("unit.m");
            if (n >= 1000) return (n / 1e3).ToString("0.0", c) + " " + L.T("unit.k");
            return n.ToString(c);
        }

        public static string Usd(double v)
        {
            string usd = "$" + v.ToString(v >= 100 ? "N0" : "N2", CultureInfo.InvariantCulture);
            if (!Opts.CurrencyCustomEnabled || Opts.CurrencyRate <= 0) return usd;
            double local = v * Opts.CurrencyRate;
            string sym = string.IsNullOrEmpty(Opts.CurrencySymbol) ? "Rp" : Opts.CurrencySymbol;
            string localStr = sym + " " + local.ToString(local >= 1000 ? "N0" : "N2", L.Culture);
            return Opts.CurrencyShowBoth ? usd + " (" + localStr + ")" : localStr;
        }

        public static string UsdShort(double v)
        {
            string usd = "$" + v.ToString(v >= 100 ? "N0" : "N2", CultureInfo.InvariantCulture);
            if (!Opts.CurrencyCustomEnabled || Opts.CurrencyRate <= 0) return usd;
            double local = v * Opts.CurrencyRate;
            string sym = string.IsNullOrEmpty(Opts.CurrencySymbol) ? "Rp" : Opts.CurrencySymbol;
            return sym + " " + local.ToString(local >= 1000 ? "N0" : "N2", L.Culture);
        }

        public static string Until(DateTime target)
        {
            TimeSpan t = target - DateTime.Now;
            if (t.TotalSeconds <= 0) return L.T("time.now");
            if (t.TotalDays >= 1) return L.T("time.dh", (int)t.TotalDays, t.Hours);
            if (t.TotalHours >= 1) return L.T("time.hm", (int)t.TotalHours, t.Minutes);
            return L.T("time.m", Math.Max(1, (int)Math.Ceiling(t.TotalMinutes)));
        }

        public static string Runway(double minutes)
        {
            if (double.IsNaN(minutes) || double.IsInfinity(minutes) || minutes <= 0) return L.T("time.now");
            if (minutes < 60) return string.Format("{0:0}m", minutes);
            int h = (int)(minutes / 60);
            int m = (int)(minutes % 60);
            return string.Format("{0}h {1:00}m", h, m);
        }

        /// <summary>Durasi pendek: 45s, 2m 10s, 1h 5m.</summary>
        public static string Duration(long seconds)
        {
            if (seconds < 60) return L.T("dur.s", seconds);
            if (seconds < 3600) return L.T("dur.ms", seconds / 60, seconds % 60);
            return L.T("dur.hm", seconds / 3600, (seconds % 3600) / 60);
        }

        public static string Clock(DateTime dt)
        {
            if (dt == DateTime.MinValue) return "-";
            if (dt.Date == DateTime.Today) return dt.ToString("HH:mm", L.Culture);
            return dt.ToString("dd MMM HH:mm", L.Culture);
        }

        public static DateTime FromUnix(double secs)
        {
            if (double.IsNaN(secs) || double.IsInfinity(secs) || secs < -62135596800d || secs > 253402300799d)
                return DateTime.MinValue;
            return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(secs).ToLocalTime();
        }
    }

    internal static class HttpHelper
    {
        /// <summary>Creates an HttpClient that never sends Windows Negotiate/NTLM/Kerberos default credentials.</summary>
        public static HttpClient CreateClient(TimeSpan timeout, bool allowAutoRedirect, bool useProxy)
        {
            try
            {
                if ((int)ServicePointManager.SecurityProtocol != 0)
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }
            HttpClientHandler handler = new HttpClientHandler
            {
                AllowAutoRedirect = allowAutoRedirect,
                UseDefaultCredentials = false,
                PreAuthenticate = false,
                Credentials = null,
                UseProxy = useProxy
            };
            HttpClient client = new HttpClient(handler);
            client.Timeout = timeout;
            return client;
        }
    }

    internal static class ProcessHelper
    {
        public static string ExplorerExe
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"); }
        }

        public static string SystemExe(string name)
        {
            return Path.Combine(Environment.SystemDirectory, name);
        }

        public static bool IsSafeSearchDir(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return false;
            string t = dir.Trim().Trim('"');
            if (t.StartsWith("\\\\", StringComparison.Ordinal) || t.StartsWith("//", StringComparison.Ordinal) || t.StartsWith(".", StringComparison.Ordinal))
                return false;
            return t.Length >= 3 &&
                   ((t[0] >= 'A' && t[0] <= 'Z') || (t[0] >= 'a' && t[0] <= 'z')) &&
                   t[1] == ':' &&
                   (t[2] == '\\' || t[2] == '/');
        }

        public static bool HasCmdMeta(string s)
        {
            return string.IsNullOrEmpty(s) || s.IndexOfAny(new[] { '"', '\r', '\n', '%' }) >= 0;
        }

        public static void KillTree(System.Diagnostics.Process p)
        {
            if (p == null) return;
            try { if (!p.HasExited) p.Kill(); } catch { }
        }

        private static string NormalizeLaunchDir(string dir, bool allowPercent)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;
            string full;
            try { full = Path.GetFullPath(dir); }
            catch { return null; }
            if (full.IndexOfAny(allowPercent ? new[] { '"', '\r', '\n' } : new[] { '"', '\r', '\n', '%' }) >= 0)
                return null;
            string trimmed = full.TrimEnd('\\', '/');
            if (trimmed.Length == 2 && trimmed[1] == ':') trimmed += "\\.";
            return trimmed;
        }

        public static string FindExecutableOnPath(params string[] names)
        {
            string localApps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps");
            string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string localProg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
            string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";

            foreach (string name in names)
            {
                string[] extraDirs = new[]
                {
                    Environment.SystemDirectory,
                    localApps,
                    Path.Combine(progFiles, @"Microsoft VS Code\bin"),
                    Path.Combine(localProg, @"Microsoft VS Code\bin"),
                    Path.Combine(localProg, @"cursor\resources\app\bin"),
                    Path.Combine(localProg, "antigravity"),
                    Path.Combine(progFiles, "Antigravity")
                };
                foreach (string d in extraDirs)
                {
                    try { string p = Path.Combine(d, name); if (File.Exists(p)) return p; } catch { }
                }
                foreach (string dir in pathEnv.Split(';'))
                {
                    try
                    {
                        string t = dir.Trim().Trim('"');
                        if (!IsSafeSearchDir(t)) continue;
                        string p = Path.Combine(t, name);
                        if (File.Exists(p)) return p;
                    }
                    catch { }
                }
            }
            return null;
        }

        public static void OpenFolder(string dir)
        {
            string safe = NormalizeLaunchDir(dir, true);
            if (safe == null) return;
            using (System.Diagnostics.Process.Start(ExplorerExe, "\"" + safe + "\"")) { }
        }

        public static void OpenTerminal(string dir)
        {
            string safe = NormalizeLaunchDir(dir, false);
            if (safe == null) return;
            string wt = FindExecutableOnPath("wt.exe");
            System.Diagnostics.ProcessStartInfo psi;
            if (!string.IsNullOrEmpty(wt) && wt.IndexOfAny(new[] { '"', '\r', '\n' }) < 0)
                psi = new System.Diagnostics.ProcessStartInfo(wt, "-d \"" + safe + "\"");
            else
                psi = new System.Diagnostics.ProcessStartInfo(SystemExe("cmd.exe"), "/K pushd \"" + safe + "\"");
            psi.WorkingDirectory = safe.StartsWith(@"\\", StringComparison.Ordinal) ? Paths.AppDir : safe;
            psi.UseShellExecute = true;
            using (System.Diagnostics.Process.Start(psi)) { }
        }

        private static DateTime _hasVsCodeAt = DateTime.MinValue;
        private static bool _hasVsCodeCached;

        public static bool HasVSCode()
        {
            DateTime now = DateTime.UtcNow;
            if ((now - _hasVsCodeAt).TotalSeconds < 60.0) return _hasVsCodeCached;
            bool found = FindExecutableOnPath("code.cmd", "code.exe", "cursor.cmd") != null;
            _hasVsCodeCached = found;
            _hasVsCodeAt = now;
            return found;
        }

        public static bool OpenVSCode(string dir)
        {
            string exe = FindExecutableOnPath("code.cmd", "code.exe", "cursor.cmd");
            if (string.IsNullOrEmpty(exe)) return false;
            bool isCmd = exe.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase);
            if (isCmd && HasCmdMeta(exe)) return false;
            string safe = NormalizeLaunchDir(dir, !isCmd);
            if (safe == null) return false;
            System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(exe, "\"" + safe + "\"");
            psi.WorkingDirectory = safe.StartsWith(@"\\", StringComparison.Ordinal) ? Paths.AppDir : safe;
            psi.UseShellExecute = !isCmd;
            psi.CreateNoWindow = isCmd;
            using (System.Diagnostics.Process.Start(psi)) { }
            return true;
        }

        public static bool OpenAntigravity()
        {
            string exe = FindExecutableOnPath("Antigravity.exe");
            if (string.IsNullOrEmpty(exe)) return false;
            try
            {
                System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(exe);
                psi.UseShellExecute = false;
                using (System.Diagnostics.Process.Start(psi)) { }
                return true;
            }
            catch (Exception ex) { Log.Write("open.antigravity", ex); return false; }
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr hWnd);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr hWnd);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        public static string MatchWindowTitleScore(string title, string hint)
        {
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(hint)) return null;
            if (title.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0) return title;
            return null;
        }

        private static bool IsNonTargetProcess(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName)) return false;
            string p = processName.Trim();
            return string.Equals(p, "ms-teams", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p, "teams", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p, "outlook", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p, "olk", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p, "slack", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p, "discord", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p, "chrome", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p, "msedge", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p, "firefox", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p, "brave", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p, "opera", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p, "vivaldi", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p, "explorer", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p, "whatsapp", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(p, "telegram", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsNonTargetWindowClass(string className)
        {
            if (string.IsNullOrWhiteSpace(className)) return false;
            string c = className.Trim();
            return string.Equals(c, "CabinetWClass", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c, "ExploreWClass", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c, "Progman", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c, "WorkerW", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c, "Shell_TrayWnd", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c, "Shell_SecondaryTrayWnd", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c, "NotifyIconOverflowWindow", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c, "MozillaWindowClass", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c, "Windows.UI.Core.CoreWindow", StringComparison.OrdinalIgnoreCase);
        }

        private static bool HasNonTargetAppTitle(string title)
        {
            return title.IndexOf("Microsoft Teams", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("Google Chrome", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("Microsoft Edge", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("Mozilla Firefox", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("Outlook", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("File Explorer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("Windows Explorer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf(" - Brave", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf(" - Opera", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf(" - Vivaldi", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf(" - Discord", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf(" - Slack", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("WhatsApp", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("Telegram", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal static int ScoreWindowMatch(string title, string hint, string cwd, string provider)
        {
            return ScoreWindowMatch(title, hint, cwd, provider, null, null);
        }

        internal static int ScoreWindowMatch(string title, string hint, string cwd, string provider, string processName)
        {
            return ScoreWindowMatch(title, hint, cwd, provider, processName, null);
        }

        internal static int ScoreWindowMatch(string title, string hint, string cwd, string provider, string processName, string className)
        {
            if (string.IsNullOrWhiteSpace(title)) return 0;
            if (IsNonTargetProcess(processName)) return 0;
            if (IsNonTargetWindowClass(className)) return 0;
            if (HasNonTargetAppTitle(title)) return 0;

            bool isAgProvider = !string.IsNullOrEmpty(provider) &&
                provider.IndexOf("Antigravity", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isAgProc = !string.IsNullOrEmpty(processName) &&
                processName.IndexOf("antigravity", StringComparison.OrdinalIgnoreCase) >= 0;

            if (isAgProvider)
            {
                if (isAgProc)
                {
                    return (title.IndexOf("Antigravity", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        (!string.IsNullOrWhiteSpace(hint) && title.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0))
                        ? 5 : 4;
                }
                if (!string.IsNullOrEmpty(processName)) return 0;
                if (title.IndexOf("Visual Studio Code", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf(" - Cursor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    title.IndexOf(" - Windsurf", StringComparison.OrdinalIgnoreCase) >= 0)
                    return 0;
                bool hasClass = !string.IsNullOrEmpty(className);
                bool isElectron = hasClass && string.Equals(className.Trim(), "Chrome_WidgetWin_1", StringComparison.OrdinalIgnoreCase);
                if (title.IndexOf("Antigravity", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (hasClass && !isElectron) return 0;
                    return isElectron ? 5 : 4;
                }
                if (isElectron)
                {
                    string trimmed = title.Trim();
                    if (string.Equals(trimmed, "Manager", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(trimmed, "Agent Manager", StringComparison.OrdinalIgnoreCase))
                        return 4;
                }
                return 0;
            }

            bool matched = !string.IsNullOrWhiteSpace(hint) && title.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0;
            if (!matched && !string.IsNullOrWhiteSpace(cwd))
            {
                string trimmedCwd = cwd.TrimEnd('\\', '/');
                string leaf = Path.GetFileName(trimmedCwd);
                if (!string.IsNullOrWhiteSpace(leaf) && title.IndexOf(leaf, StringComparison.OrdinalIgnoreCase) >= 0)
                    matched = true;
                else
                {
                    // Also check worktree grandparent name strictly for .worktrees / worktrees (e.g. proj/.worktrees/branch -> proj)
                    string parent = Path.GetDirectoryName(trimmedCwd);
                    string parentName = !string.IsNullOrEmpty(parent) ? Path.GetFileName(parent) : null;
                    if (string.Equals(parentName, ".worktrees", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(parentName, "worktrees", StringComparison.OrdinalIgnoreCase))
                    {
                        string gparent = Path.GetDirectoryName(parent);
                        string gname = !string.IsNullOrEmpty(gparent) ? Path.GetFileName(gparent) : null;
                        if (!string.IsNullOrWhiteSpace(gname) && title.IndexOf(gname, StringComparison.OrdinalIgnoreCase) >= 0)
                            matched = true;
                    }
                }
            }
            if (!matched) return 0;

            int score = 1;
            bool isIdeProc = !string.IsNullOrEmpty(processName) && (
                string.Equals(processName, "Code", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(processName, "Code - Insiders", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(processName, "Cursor", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(processName, "Windsurf", StringComparison.OrdinalIgnoreCase) ||
                isAgProc);
            bool isTermProc = !string.IsNullOrEmpty(processName) && (
                string.Equals(processName, "WindowsTerminal", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(processName, "pwsh", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(processName, "powershell", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(processName, "cmd", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(processName, "conhost", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(processName, "wezterm-gui", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(processName, "alacritty", StringComparison.OrdinalIgnoreCase));
            bool isIdeWin = isIdeProc ||
                title.IndexOf("Visual Studio Code", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("Cursor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("Antigravity", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("Windsurf", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isTermClass = !string.IsNullOrEmpty(className) && (
                string.Equals(className.Trim(), "CASCADIA_HOSTING_WINDOW_CLASS", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(className.Trim(), "ConsoleWindowClass", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(className.Trim(), "mintty", StringComparison.OrdinalIgnoreCase));
            bool isTermWin = isTermProc || isTermClass ||
                title.IndexOf("Terminal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("PowerShell", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("pwsh", StringComparison.OrdinalIgnoreCase) >= 0 ||
                title.IndexOf("cmd.exe", StringComparison.OrdinalIgnoreCase) >= 0;

            if (isIdeWin || isTermWin) score = 2;
            if (!string.IsNullOrEmpty(provider))
            {
                if ((provider.IndexOf("Cline", StringComparison.OrdinalIgnoreCase) >= 0 || provider.IndexOf("Copilot", StringComparison.OrdinalIgnoreCase) >= 0) &&
                    isIdeWin)
                    score = 4;
                else if (isTermWin)
                    score = 3;
            }
            return score;
        }

        public static bool FocusWindow(string hint)
        {
            return FocusWindow(hint, null, null);
        }

        private static bool IsOwnWindowHandle(IntPtr hWnd)
        {
            try
            {
                foreach (System.Windows.Forms.Form f in System.Windows.Forms.Application.OpenForms)
                {
                    if (f != null && !f.IsDisposed && f.IsHandleCreated && f.Handle == hWnd)
                        return true;
                }
            }
            catch { }
            return false;
        }

        public static bool FocusWindow(string hint, string cwd, string provider)
        {
            if (string.IsNullOrWhiteSpace(hint) && string.IsNullOrWhiteSpace(cwd)) return false;
            try
            {
                IntPtr best = IntPtr.Zero;
                int bestScore = 0;
                EnumWindows(delegate(IntPtr hWnd, IntPtr lp)
                {
                    if (!IsWindowVisible(hWnd)) return true;
                    if (IsOwnWindowHandle(hWnd)) return true;
                    int len = GetWindowTextLength(hWnd);
                    if (len <= 0 || len > 512) return true;
                    StringBuilder sb = new StringBuilder(len + 1);
                    if (GetWindowText(hWnd, sb, sb.Capacity) <= 0) return true;
                    StringBuilder clsSb = new StringBuilder(128);
                    int clsLen = GetClassName(hWnd, clsSb, clsSb.Capacity);
                    string cls = clsLen > 0 ? clsSb.ToString() : null;
                    int sc = ScoreWindowMatch(sb.ToString(), hint, cwd, provider, null, cls);
                    if (sc > bestScore) { bestScore = sc; best = hWnd; }
                    return sc < 5;
                }, IntPtr.Zero);
                if (best != IntPtr.Zero)
                {
                    if (IsIconic(best)) ShowWindow(best, 9); // SW_RESTORE
                    BringWindowToTop(best);
                    return SetForegroundWindow(best);
                }
            }
            catch (Exception ex) { Log.Write("focus.window", ex); }
            return false;
        }
    }
}
