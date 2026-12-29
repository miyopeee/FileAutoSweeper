// 設定モデル・ini の読み書き・値の検査（規則 10章：設定は1か所に集め、不正な値では止まらない）
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace FileAutoSweeper
{
    /// <summary>「1d12h30m10s」形式の時間の読み書き</summary>
    static class Duration
    {
        static readonly Regex Pattern = new Regex(
            @"^\s*(?:(\d+)\s*d)?\s*(?:(\d+)\s*h)?\s*(?:(\d+)\s*m)?\s*(?:(\d+)\s*s)?\s*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static readonly long[] Seconds = { 86400, 3600, 60, 1 };

        public static bool TryParse(string text, out TimeSpan value)
        {
            value = TimeSpan.Zero;
            if (string.IsNullOrWhiteSpace(text)) return false;
            Match m = Pattern.Match(text);
            if (!m.Success) return false;

            bool any = false;
            long total = 0;
            for (int i = 0; i < 4; i++)
            {
                Group g = m.Groups[i + 1];
                if (!g.Success) continue;
                long n;
                // 上限を設けて TimeSpan のあふれを防ぐ（100万日 ≒ 2700年）
                if (!long.TryParse(g.Value, NumberStyles.None, CultureInfo.InvariantCulture, out n) || n > 1000000) return false;
                total += n * Seconds[i];
                any = true;
            }
            if (!any) return false;
            value = TimeSpan.FromSeconds(total);
            return true;
        }

        public static string Format(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            var sb = new StringBuilder();
            if (t.Days > 0) sb.Append(t.Days).Append('d');
            if (t.Hours > 0) sb.Append(t.Hours).Append('h');
            if (t.Minutes > 0) sb.Append(t.Minutes).Append('m');
            if (t.Seconds > 0 || sb.Length == 0) sb.Append(t.Seconds).Append('s');
            return sb.ToString();
        }
    }

    class Rule
    {
        public string Section;
        public int Number;
        public string Name = "";
        public bool Enabled;
        public string FolderRaw = "";
        public string Folder;              // 環境変数を展開した絶対パス
        public string ExtensionsRaw = "";
        public List<string> Extensions = new List<string>();  // 小文字・先頭ドット付き
        public string AgeRaw = "";
        public TimeSpan Age;
        public bool Subfolders;
        public string Problem;             // null なら問題なし

        public bool Usable { get { return Enabled && Problem == null; } }
        public string DisplayName { get { return string.IsNullOrEmpty(Name) ? Section : Name; } }
    }

    class AppSettings
    {
        public const string DefaultScanInterval = "5m";
        public static readonly TimeSpan MinScanInterval = TimeSpan.FromSeconds(1);

        public string ScanIntervalRaw = DefaultScanInterval;
        public TimeSpan ScanInterval = TimeSpan.FromMinutes(5);
        public bool DryRun = true;
        public List<Rule> Rules = new List<Rule>();
        public List<string> Warnings = new List<string>();

        public int UsableRuleCount
        {
            get { int n = 0; foreach (var r in Rules) if (r.Usable) n++; return n; }
        }

        // ---------- 雛形 ----------

        public static AppSettings CreateTemplate()
        {
            var s = new AppSettings();
            s.Rules.Add(TemplateRule());
            s.Validate();
            return s;
        }

        static Rule TemplateRule()
        {
            var r = new Rule();
            r.Section = "Rule1";
            r.Number = 1;
            r.Name = "ダウンロードの zip";
            r.Enabled = false;
            r.FolderRaw = KnownFolders.Downloads();
            r.ExtensionsRaw = ".zip;.7z";
            r.AgeRaw = "1d";
            r.Subfolders = false;
            return r;
        }

        // ---------- 読み込み ----------

        public static AppSettings Parse(string text)
        {
            var ini = IniFile.Parse(text);
            var s = new AppSettings();

            Dictionary<string, string> g;
            if (ini.TryGetValue("General", out g))
            {
                string v;
                if (g.TryGetValue("ScanInterval", out v)) s.ScanIntervalRaw = v;
                if (g.TryGetValue("DryRun", out v)) s.DryRun = ParseBool(v, true, "DryRun", s.Warnings);
            }

            var ruleRe = new Regex(@"^Rule(\d+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            foreach (var kv in ini)
            {
                Match m = ruleRe.Match(kv.Key);
                if (!m.Success) continue;
                int num;
                if (!int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out num)) continue;

                var r = new Rule();
                r.Section = "Rule" + num.ToString(CultureInfo.InvariantCulture);
                r.Number = num;
                string v;
                if (kv.Value.TryGetValue("Name", out v)) r.Name = v;
                if (kv.Value.TryGetValue("Enabled", out v)) r.Enabled = ParseBool(v, false, r.Section + ".Enabled", s.Warnings);
                if (kv.Value.TryGetValue("Folder", out v)) r.FolderRaw = StripQuotes(v);
                if (kv.Value.TryGetValue("Extensions", out v)) r.ExtensionsRaw = v;
                if (kv.Value.TryGetValue("Age", out v)) r.AgeRaw = v;
                if (kv.Value.TryGetValue("Subfolders", out v)) r.Subfolders = ParseBool(v, false, r.Section + ".Subfolders", s.Warnings);
                s.Rules.Add(r);
            }
            s.Rules.Sort((a, b) => a.Number.CompareTo(b.Number));

            s.Validate();
            return s;
        }

        /// <summary>
        /// 前後の " を外す。エクスプローラーの「パスのコピー」は "D:\download" のように引用符付きで写すため、
        /// そのまま貼るとフォルダが見つからずルールが無効になっていた（2026-11-29 試用での実例）。
        /// 外した値で ini を書き直すので、ファイルの記述も直る。
        /// </summary>
        static string StripQuotes(string v)
        {
            return (v ?? "").Trim().Trim('"').Trim();
        }

        static bool ParseBool(string v, bool fallback, string key, List<string> warnings)
        {
            switch ((v ?? "").Trim().ToLowerInvariant())
            {
                case "true": case "1": case "yes": case "on": return true;
                case "false": case "0": case "no": case "off": return false;
            }
            warnings.Add(string.Format("{0} の値 \"{1}\" が読めないため {2} を使う", key, v, fallback ? "true" : "false"));
            return fallback;
        }

        // ---------- 検査 ----------

        void Validate()
        {
            TimeSpan t;
            if (!Duration.TryParse(ScanIntervalRaw, out t))
            {
                Warnings.Add(string.Format("ScanInterval の値 \"{0}\" が読めないため {1} を使う", ScanIntervalRaw, DefaultScanInterval));
                Duration.TryParse(DefaultScanInterval, out t);
            }
            else if (t < MinScanInterval)
            {
                Warnings.Add(string.Format("ScanInterval の値 \"{0}\" は短すぎるため 1s を使う", ScanIntervalRaw));
                t = MinScanInterval;
            }
            ScanInterval = t;

            foreach (var r in Rules)
            {
                r.Problem = CheckRule(r);
                if (r.Enabled && r.Problem != null)
                    Warnings.Add(string.Format("[{0}] {1} を無効にした: {2}", r.Section, r.DisplayName, r.Problem));
            }
        }

        static string CheckRule(Rule r)
        {
            // 経過時間
            TimeSpan age;
            if (!Duration.TryParse(r.AgeRaw, out age)) return string.Format("Age の値 \"{0}\" が読めない", r.AgeRaw);
            if (age <= TimeSpan.Zero) return "Age が 0 になっている";
            r.Age = age;

            // 拡張子（空欄・ワイルドカードは誤爆防止のため不可）
            r.Extensions.Clear();
            foreach (string part in (r.ExtensionsRaw ?? "").Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string e = part.Trim().ToLowerInvariant();
                if (e.Length == 0) continue;
                if (e.IndexOf('*') >= 0 || e.IndexOf('?') >= 0) return "Extensions に * や ? は使えない";
                if (!e.StartsWith(".")) e = "." + e;
                if (e == ".") return "Extensions に空の拡張子がある";
                if (!r.Extensions.Contains(e)) r.Extensions.Add(e);
            }
            if (r.Extensions.Count == 0) return "Extensions が空欄";

            // フォルダ
            if (string.IsNullOrWhiteSpace(r.FolderRaw)) return "Folder が空欄";
            string full;
            try
            {
                string expanded = Environment.ExpandEnvironmentVariables(r.FolderRaw.Trim());
                if (!Path.IsPathRooted(expanded) || expanded.StartsWith("\\") && !expanded.StartsWith(@"\\"))
                    return "Folder はドライブ名から始まる絶対パスで書く";
                full = Path.GetFullPath(expanded).TrimEnd('\\');
            }
            catch (Exception ex)
            {
                return "Folder が読めない（" + ex.Message + "）";
            }
            string forbidden = ForbiddenReason(full);
            if (forbidden != null) return forbidden;
            r.Folder = full;
            return null;
        }

        static string ForbiddenReason(string full)
        {
            string root = (Path.GetPathRoot(full) ?? "").TrimEnd('\\');
            if (string.Equals(root, full, StringComparison.OrdinalIgnoreCase)) return "ドライブの直下は対象にできない";

            var under = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            };
            foreach (string p in under)
            {
                if (string.IsNullOrEmpty(p)) continue;
                if (IsSameOrUnder(full, p.TrimEnd('\\'))) return "システムのフォルダ（" + p + "）は対象にできない";
            }
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd('\\');
            if (string.Equals(full, profile, StringComparison.OrdinalIgnoreCase)) return "ユーザーフォルダの直下そのものは対象にできない";
            return null;
        }

        public static bool IsSameOrUnder(string path, string parent)
        {
            return string.Equals(path, parent, StringComparison.OrdinalIgnoreCase)
                || path.StartsWith(parent + "\\", StringComparison.OrdinalIgnoreCase);
        }

        // ---------- 書き出し（正規の書式に整える。規則 10章） ----------

        public string ToIniText()
        {
            var sb = new StringBuilder();
            Action<string> L = line => sb.Append(line).Append("\r\n");

            L("; " + AppInfo.Name + " 設定ファイル");
            L("; アプリが起動時と再読込時に、この書式へ整え直します。自分で書き足したコメントは消えます。");
            L("; 保存するとすぐ反映されます（再起動は不要）。");
            L(";");
            L("; 時間の書き方: 数値＋単位（d=日 h=時間 m=分 s=秒）。組み合わせ可（例 1d12h / 1h30m / 45s）");
            L("; ルールは [Rule1] [Rule2] … と番号を変えて増やします。番号は飛んでもかまいません。");
            L("");
            L("[General]");
            L("; ---------- 点検 ----------");
            L("; 点検の間隔。1s 以上（既定 " + DefaultScanInterval + "）");
            L("ScanInterval=" + ScanIntervalRaw);
            L("");
            L("; ---------- 安全 ----------");
            L("; 試運転モード。true の間はごみ箱へ送らず、送る予定のファイルをログに書くだけ");
            L("DryRun=" + Bool(DryRun));

            var rules = Rules.Count > 0 ? Rules : new List<Rule> { TemplateRule() };
            foreach (var r in rules)
            {
                L("");
                L("[" + r.Section + "]");
                L("; ---------- ルール ----------");
                L("; ルールの名前（ログに出る）");
                L("Name=" + r.Name);
                L("; false にするとこのルールは使わない");
                L("Enabled=" + Bool(r.Enabled));
                L("; 対象フォルダ。%USERPROFILE% などの環境変数を使える。ドライブ直下・システムフォルダは不可");
                L("Folder=" + r.FolderRaw);
                L("; 対象の拡張子。; で区切って複数書ける。* や空欄は不可");
                L("Extensions=" + r.ExtensionsRaw);
                L("; ごみ箱へ送るまでの時間。起点は「作成日時」と「ツールが最初に見つけた時刻」の遅いほう");
                L("Age=" + r.AgeRaw);
                L("; サブフォルダの中も対象にするか（フォルダ自体は消さない）");
                L("Subfolders=" + Bool(r.Subfolders));
            }
            return sb.ToString();
        }

        static string Bool(bool b) { return b ? "true" : "false"; }
    }

    /// <summary>
    /// Windows に登録されている「ダウンロード」フォルダの実際の場所。
    /// ダウンロードフォルダを別ドライブへ移している PC では %USERPROFILE%\Downloads が存在しないため、
    /// 雛形にはこちらを書く（2026-11-29 試用での実例）。取れなければ %USERPROFILE%\Downloads。
    /// </summary>
    static class KnownFolders
    {
        [System.Runtime.InteropServices.DllImport("shell32.dll")]
        static extern int SHGetKnownFolderPath(
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPStruct)] Guid id,
            uint flags, IntPtr token, out IntPtr path);

        static readonly Guid FOLDERID_Downloads = new Guid("374DE290-123F-4565-9164-39C4925E467B");

        public static string Downloads()
        {
            IntPtr p = IntPtr.Zero;
            try
            {
                if (SHGetKnownFolderPath(FOLDERID_Downloads, 0, IntPtr.Zero, out p) == 0 && p != IntPtr.Zero)
                {
                    string s = System.Runtime.InteropServices.Marshal.PtrToStringUni(p);
                    if (!string.IsNullOrEmpty(s)) return s;
                }
            }
            catch { }
            finally
            {
                if (p != IntPtr.Zero) System.Runtime.InteropServices.Marshal.FreeCoTaskMem(p);
            }
            return @"%USERPROFILE%\Downloads";
        }
    }

    /// <summary>素朴な ini パーサ。行頭が ; か # の行だけをコメントとみなす（値の中の ; は区切りとして使うため）</summary>
    static class IniFile
    {
        public static Dictionary<string, Dictionary<string, string>> Parse(string text)
        {
            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> current = null;
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim().TrimStart('﻿');
                if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;
                if (line[0] == '[' && line[line.Length - 1] == ']')
                {
                    string name = line.Substring(1, line.Length - 2).Trim();
                    if (!result.TryGetValue(name, out current))
                    {
                        current = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        result[name] = current;
                    }
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq <= 0 || current == null) continue;
                current[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            return result;
        }
    }
}
