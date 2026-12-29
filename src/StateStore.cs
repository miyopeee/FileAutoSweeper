// 各ファイルの初検出時刻と「残す」の記録。再起動しても忘れないよう、タブ区切りテキストに保存する
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace FileAutoSweeper
{
    class StateEntry
    {
        public DateTime FirstSeenUtc;
        public bool Declined;   // 完全削除の確認で「残す」を選んだ。以後は聞かない
    }

    class StateStore
    {
        readonly string path;
        readonly object gate = new object();
        readonly Dictionary<string, StateEntry> map = new Dictionary<string, StateEntry>(StringComparer.OrdinalIgnoreCase);
        bool dirty;

        public StateStore(string path)
        {
            this.path = path;
        }

        public void Load()
        {
            lock (gate)
            {
                map.Clear();
                if (!File.Exists(path)) return;
                try
                {
                    foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                    {
                        if (line.Length == 0 || line[0] == '#') continue;
                        string[] f = line.Split('\t');
                        if (f.Length < 3) continue;
                        DateTime t;
                        if (!DateTime.TryParseExact(f[1], "o", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out t)) continue;
                        var e = new StateEntry();
                        e.FirstSeenUtc = t.ToUniversalTime();
                        e.Declined = f[2] == "1";
                        map[f[0]] = e;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error("記録ファイルが読めない（初検出時刻は今から数え直す）: " + ex.Message);
                }
            }
        }

        /// <summary>記録を返す。なければ「今見つけた」として作る</summary>
        public StateEntry GetOrAdd(string file, DateTime nowUtc)
        {
            lock (gate)
            {
                StateEntry e;
                if (!map.TryGetValue(file, out e))
                {
                    e = new StateEntry();
                    e.FirstSeenUtc = nowUtc;
                    map[file] = e;
                    dirty = true;
                }
                return e;
            }
        }

        public void Remove(string file)
        {
            lock (gate)
            {
                if (map.Remove(file)) dirty = true;
            }
        }

        public void MarkDeclined(string file)
        {
            lock (gate)
            {
                StateEntry e;
                if (!map.TryGetValue(file, out e))
                {
                    e = new StateEntry();
                    e.FirstSeenUtc = DateTime.UtcNow;
                    map[file] = e;
                }
                e.Declined = true;
                dirty = true;
            }
        }

        /// <summary>今回の点検で見かけず、実在もしないファイルの記録を消す</summary>
        public void Prune(HashSet<string> seen)
        {
            lock (gate)
            {
                var gone = new List<string>();
                foreach (string k in map.Keys)
                {
                    if (seen.Contains(k)) continue;
                    if (!File.Exists(k)) gone.Add(k);
                }
                foreach (string k in gone) map.Remove(k);
                if (gone.Count > 0) dirty = true;
            }
        }

        public void SaveIfDirty()
        {
            lock (gate)
            {
                if (!dirty) return;
                try
                {
                    var sb = new StringBuilder();
                    sb.Append("# " + AppInfo.Name + " state file. Do not edit. / アプリ専用の記録。手で編集しない\r\n");
                    sb.Append("# path\tfirst-seen(UTC)\tdeclined\r\n");
                    foreach (var kv in map)
                    {
                        sb.Append(kv.Key).Append('\t')
                          .Append(kv.Value.FirstSeenUtc.ToString("o", CultureInfo.InvariantCulture)).Append('\t')
                          .Append(kv.Value.Declined ? "1" : "0").Append("\r\n");
                    }
                    string tmp = path + ".tmp";
                    File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(true));
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(tmp, path);
                    dirty = false;
                }
                catch (Exception ex)
                {
                    Logger.Error("記録ファイルが書けない: " + ex.Message);
                }
            }
        }
    }
}
