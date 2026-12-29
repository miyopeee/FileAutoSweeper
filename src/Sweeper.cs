// 点検の本体。専用スレッドで、設定した間隔ごとに点検してごみ箱へ送る
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace FileAutoSweeper
{
    class PendingItem
    {
        public string Path;
        public long Size;
        public string Reason;
        public string RuleName;
    }

    class Sweeper
    {
        // ダウンロード途中のファイル（concept 3章）
        static readonly HashSet<string> InProgressExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".crdownload", ".part", ".partial", ".download", ".tmp", ".opdownload"
        };

        readonly StateStore state;
        readonly HashSet<string> ownFiles;
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly object pendingGate = new object();
        readonly HashSet<string> pending = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 以下は点検スレッドだけが触る（同じ内容をログに繰り返し書かないための記憶）
        readonly HashSet<string> dryRunLogged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> failLogged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> missingFolderLogged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        volatile AppSettings settings;
        volatile bool paused;
        Thread thread;

        public event Action<PendingItem> PendingAdded;
        public event Action<int> ScanCompleted;   // 引数: 今回ごみ箱へ送った件数

        public Sweeper(AppSettings settings, StateStore state, IEnumerable<string> ownFiles)
        {
            this.settings = settings;
            this.state = state;
            this.ownFiles = new HashSet<string>(ownFiles, StringComparer.OrdinalIgnoreCase);
        }

        public bool Paused
        {
            get { return paused; }
            set { paused = value; }
        }

        public void Start()
        {
            thread = new Thread(Loop);
            thread.IsBackground = true;
            thread.Name = "Sweeper";
            // Windows の確認ダイアログ（安全網）を出す可能性があるため STA にする
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }

        public void Stop()
        {
            stop.Set();
            // Windows の確認ダイアログで待っている場合があるので、長くは待たない
            if (thread != null) thread.Join(3000);
        }

        public void ScanNow() { wake.Set(); }

        public void UpdateSettings(AppSettings s)
        {
            settings = s;
            wake.Set();
        }

        public void RemovePending(string path)
        {
            lock (pendingGate) pending.Remove(path);
        }

        void Loop()
        {
            DateTime nextDue = DateTime.UtcNow;   // 起動直後に1回点検する
            bool forced = false;
            while (true)
            {
                if (forced || DateTime.UtcNow >= nextDue)
                {
                    if (!paused)
                    {
                        try { ScanOnce(); }
                        catch (Exception ex) { Logger.Error("点検中の例外: " + ex); }
                    }
                    nextDue = DateTime.UtcNow + settings.ScanInterval;
                    forced = false;
                }

                TimeSpan wait = nextDue - DateTime.UtcNow;
                if (wait < TimeSpan.Zero) wait = TimeSpan.Zero;
                if (wait > TimeSpan.FromHours(1)) wait = TimeSpan.FromHours(1);   // WaitAny の上限対策
                int idx = WaitHandle.WaitAny(new WaitHandle[] { stop, wake }, wait);
                if (idx == 0) return;
                if (idx == 1) forced = true;
            }
        }

        void ScanOnce()
        {
            AppSettings s = settings;
            DateTime now = DateTime.UtcNow;
            if (!s.DryRun) dryRunLogged.Clear();

            // ファイルごとに、当てはまるルールのうち Age がいちばん短いものを選ぶ
            var candidates = new Dictionary<string, KeyValuePair<Rule, FileInfo>>(StringComparer.OrdinalIgnoreCase);
            foreach (Rule rule in s.Rules)
            {
                if (!rule.Usable) continue;
                if (!Directory.Exists(rule.Folder))
                {
                    if (missingFolderLogged.Add(rule.Section))
                        Logger.Warn(string.Format("[{0}] フォルダが見つからないので飛ばす: {1}", rule.DisplayName, rule.Folder));
                    continue;
                }
                missingFolderLogged.Remove(rule.Section);

                foreach (FileInfo fi in Enumerate(rule.Folder, rule.Subfolders))
                {
                    if (!IsTarget(fi, rule)) continue;
                    KeyValuePair<Rule, FileInfo> prev;
                    if (candidates.TryGetValue(fi.FullName, out prev) && prev.Key.Age <= rule.Age) continue;
                    candidates[fi.FullName] = new KeyValuePair<Rule, FileInfo>(rule, fi);
                }
            }

            int recycled = 0;
            foreach (var kv in candidates)
            {
                string path = kv.Key;
                Rule rule = kv.Value.Key;
                FileInfo fi = kv.Value.Value;

                StateEntry entry = state.GetOrAdd(path, now);
                if (entry.Declined) continue;

                // 起点 = 作成日時と初検出時刻の遅いほう（concept 5章）
                DateTime start = fi.CreationTimeUtc > entry.FirstSeenUtc ? fi.CreationTimeUtc : entry.FirstSeenUtc;
                TimeSpan elapsed = now - start;
                if (elapsed < rule.Age) continue;

                lock (pendingGate) { if (pending.Contains(path)) continue; }

                string desc = string.Format("{0}（ルール: {1}、経過: {2}）", path, rule.DisplayName, Duration.Format(elapsed));

                if (s.DryRun)
                {
                    if (dryRunLogged.Add(path)) Logger.Info("[試運転] ごみ箱へ送る予定: " + desc);
                    continue;
                }

                string reason = RecycleBin.CheckCannotRecycle(path, fi.Length);
                if (reason != null)
                {
                    lock (pendingGate) pending.Add(path);
                    Logger.Warn("ごみ箱へ送れないため完全削除の確認待ち: " + desc + " 理由: " + reason);
                    var item = new PendingItem();
                    item.Path = path;
                    item.Size = fi.Length;
                    item.Reason = reason;
                    item.RuleName = rule.DisplayName;
                    var h = PendingAdded;
                    if (h != null) h(item);
                    continue;
                }

                // 読み取り専用だと Windows の確認が出るので外してから送る
                try
                {
                    if ((fi.Attributes & FileAttributes.ReadOnly) != 0)
                        File.SetAttributes(path, fi.Attributes & ~FileAttributes.ReadOnly);
                }
                catch { }

                bool aborted;
                int code = RecycleBin.Send(path, out aborted);
                if (!File.Exists(path))
                {
                    Logger.Info("ごみ箱へ送った: " + desc);
                    state.Remove(path);
                    failLogged.Remove(path);
                    recycled++;
                }
                else if (aborted)
                {
                    // 事前判定をすり抜けて Windows の確認が出て、ユーザーが取り消した
                    state.MarkDeclined(path);
                    Logger.Warn("Windows の確認で取り消されたので残す（以後は対象外）: " + desc);
                }
                else if (failLogged.Add(path))
                {
                    Logger.Warn(string.Format("ごみ箱へ送れなかった（次の点検で再挑戦）: {0} コード: 0x{1:X}", desc, code));
                }
            }

            state.Prune(new HashSet<string>(candidates.Keys, StringComparer.OrdinalIgnoreCase));
            state.SaveIfDirty();

            var done = ScanCompleted;
            if (done != null) done(recycled);
        }

        bool IsTarget(FileInfo fi, Rule rule)
        {
            if (ownFiles.Contains(fi.FullName)) return false;
            FileAttributes a;
            try { a = fi.Attributes; } catch { return false; }
            if ((a & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0) return false;
            string ext = fi.Extension;
            if (InProgressExtensions.Contains(ext)) return false;
            return rule.Extensions.Contains(ext.ToLowerInvariant());
        }

        /// <summary>ファイルを列挙する。ジャンクション・シンボリックリンクのフォルダはたどらない</summary>
        static IEnumerable<FileInfo> Enumerate(string root, bool recurse)
        {
            var stack = new Stack<string>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var dir = new DirectoryInfo(stack.Pop());
                FileInfo[] files;
                try { files = dir.GetFiles(); }
                catch (Exception) { continue; }
                foreach (FileInfo f in files) yield return f;

                if (!recurse) continue;
                DirectoryInfo[] subs;
                try { subs = dir.GetDirectories(); }
                catch (Exception) { continue; }
                foreach (DirectoryInfo d in subs)
                {
                    if ((d.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    stack.Push(d.FullName);
                }
            }
        }
    }
}
