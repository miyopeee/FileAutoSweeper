// ログ出力。UTF-8（BOM 付き）、1MB を超えたら .log.1 へ回す。絵文字は使わない（規則 5章）
using System;
using System.IO;
using System.Text;

namespace FileAutoSweeper
{
    static class Logger
    {
        const long MaxBytes = 1024L * 1024L;
        static readonly object Gate = new object();
        static string logPath;

        public static string LogPath { get { return logPath; } }

        public static void Init(string path)
        {
            logPath = path;
        }

        public static void Info(string message) { Write("INFO", message); }
        public static void Warn(string message) { Write("WARN", message); }
        public static void Error(string message) { Write("ERROR", message); }

        static void Write(string level, string message)
        {
            if (logPath == null) return;
            lock (Gate)
            {
                try
                {
                    var fi = new FileInfo(logPath);
                    if (fi.Exists && fi.Length > MaxBytes)
                    {
                        string old = logPath + ".1";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(logPath, old);
                    }
                    string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + level + "] " + message + "\r\n";
                    File.AppendAllText(logPath, line, new UTF8Encoding(true));
                }
                catch
                {
                    // ログが書けなくても本体の動作は止めない
                }
            }
        }
    }
}
