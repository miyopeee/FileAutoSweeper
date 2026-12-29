// 起動・二重起動の防止
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace FileAutoSweeper
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool created;
            using (var mutex = new Mutex(true, MutexName(), out created))
            {
                if (!created) return;   // 同じ場所の exe が既に動いていれば何もせず終わる

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => Logger.Error("UI スレッドの例外: " + e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Logger.Error("未処理の例外: " + e.ExceptionObject);

                // 設定フォルダがないと設定も記録も残せないので、作れなければ理由を出して終わる
                string settingDir = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), AppInfo.SettingFolderName);
                try { Directory.CreateDirectory(settingDir); }
                catch (Exception ex)
                {
                    MessageBox.Show("設定フォルダを作れないため、起動できません。\r\n書き込みできるフォルダに exe を置いてください。\r\n\r\n"
                        + settingDir + "\r\n" + ex.Message, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                Application.Run(new TrayApp(settingDir));
            }
        }

        /// <summary>
        /// 二重起動の判定は exe の置き場所ごと。設定・記録・ログは exe の隣の設定フォルダにあるので、
        /// 同じフォルダの二重起動だけが衝突する。別のフォルダのコピー（試験用など）は同時に動かせる。
        /// </summary>
        static string MutexName()
        {
            string dir = Path.GetDirectoryName(Application.ExecutablePath).ToLowerInvariant();
            using (var md5 = MD5.Create())
            {
                byte[] h = md5.ComputeHash(Encoding.UTF8.GetBytes(dir));
                return @"Local\" + AppInfo.Id + "." + BitConverter.ToString(h, 0, 8).Replace("-", "");
            }
        }
    }
}
