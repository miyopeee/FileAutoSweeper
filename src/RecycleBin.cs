// ごみ箱へ送る処理・事前判定・完全削除
// 根拠: _tests\T1_結果.md（2026-11-24 観測）
//   FOF_NOCONFIRMATION を付けると、ごみ箱に入らないファイルは FOF_WANTNUKEWARNING があっても
//   確認なしで完全削除された。外すと Windows の「ファイルの削除」確認が出た。
//   → 事前判定（CheckCannotRecycle）を主、FOF_NOCONFIRMATION なしの送り方を最後の安全網にする。
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace FileAutoSweeper
{
    static class RecycleBin
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom;
            public string pTo;
            public ushort fFlags;
            [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string lpszProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHFileOperation(ref SHFILEOPSTRUCT op);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool GetVolumePathName(string fileName, StringBuilder volumePath, int bufferLength);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool GetVolumeNameForVolumeMountPoint(string mountPoint, StringBuilder volumeName, int bufferLength);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern uint GetDriveType(string rootPath);

        const uint FO_DELETE = 3;
        const ushort FOF_SILENT = 0x0004;
        const ushort FOF_ALLOWUNDO = 0x0040;
        const ushort FOF_NOERRORUI = 0x0400;
        const ushort FOF_WANTNUKEWARNING = 0x4000;
        const uint DRIVE_FIXED = 3;

        const string BitBucketKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket";
        const string PolicyKey = @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";

        /// <summary>
        /// ごみ箱に入らないと分かる場合はその理由を返す。入る（または判定できない）場合は null。
        /// 判定できない場合も最後の安全網（Windows の確認）があるので、黙って消えることはない。
        /// </summary>
        public static string CheckCannotRecycle(string fullPath, long size)
        {
            try
            {
                if (fullPath.StartsWith(@"\\") && !fullPath.StartsWith(@"\\?\"))
                    return "ネットワーク上のファイル（ごみ箱がない）";

                var vp = new StringBuilder(1024);
                if (!GetVolumePathName(fullPath, vp, vp.Capacity)) return null;
                string volumeRoot = vp.ToString();
                if (!volumeRoot.EndsWith("\\")) volumeRoot += "\\";

                if (GetDriveType(volumeRoot) != DRIVE_FIXED)
                    return "固定ディスクではない（ごみ箱がない）";

                if (ReadDword(Registry.CurrentUser, PolicyKey, "NoRecycleFiles") == 1
                    || ReadDword(Registry.LocalMachine, PolicyKey, "NoRecycleFiles") == 1)
                    return "ごみ箱を使わない設定（ポリシー）";

                var vn = new StringBuilder(64);
                if (!GetVolumeNameForVolumeMountPoint(volumeRoot, vn, vn.Capacity)) return null;
                string guid = ExtractGuid(vn.ToString());
                if (guid == null) return null;

                string volKey = BitBucketKey + @"\Volume\" + guid;
                if (ReadDword(Registry.CurrentUser, volKey, "NukeOnDelete") == 1)
                    return "このドライブのごみ箱が「すぐに削除する」設定";

                long maxMb = ReadDword(Registry.CurrentUser, volKey, "MaxCapacity");
                if (maxMb > 0 && size > maxMb * 1024L * 1024L)
                    return string.Format("ごみ箱の上限（{0:N0}MB）より大きい", maxMb);

                return null;
            }
            catch
            {
                return null;
            }
        }

        static string ExtractGuid(string volumeName)
        {
            // 例: \\?\Volume{38bcddbc-46dd-11f0-bf7f-001bdc0e092e}\
            int a = volumeName.IndexOf('{');
            int b = volumeName.IndexOf('}');
            if (a < 0 || b < a) return null;
            return volumeName.Substring(a, b - a + 1);
        }

        static long ReadDword(RegistryKey hive, string key, string name)
        {
            using (var k = hive.OpenSubKey(key))
            {
                if (k == null) return -1;
                object v = k.GetValue(name);
                if (v is int) return (int)v;
                return -1;
            }
        }

        /// <summary>ごみ箱へ送る。戻り値: 0=成功扱い。aborted=Windows の確認で取り消された</summary>
        public static int Send(string fullPath, out bool aborted)
        {
            // FOF_NOCONFIRMATION は付けない（ファイル冒頭の根拠を参照）
            var op = new SHFILEOPSTRUCT();
            op.wFunc = FO_DELETE;
            op.pFrom = fullPath + "\0";   // 二重の NUL 終端（もう1つはマーシャラが付ける）
            op.fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOERRORUI | FOF_SILENT | FOF_WANTNUKEWARNING);
            int r = SHFileOperation(ref op);
            aborted = op.fAnyOperationsAborted;
            return r;
        }

        /// <summary>完全削除（確認窓で OK されたものだけに使う）</summary>
        public static void DeletePermanently(string fullPath)
        {
            var attr = File.GetAttributes(fullPath);
            if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(fullPath, attr & ~FileAttributes.ReadOnly);
            File.Delete(fullPath);
        }
    }
}
