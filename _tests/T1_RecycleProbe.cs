// T1: ごみ箱に入らないファイルに対する SHFileOperation の挙動を観測する試験プログラム
// 使い方: T1_RecycleProbe.exe <試験ファイルのパス> <大きさMB> <フラグ組: A|B>
//   A = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_NOERRORUI | FOF_SILENT
//   B = A + FOF_WANTNUKEWARNING
//   C = FOF_ALLOWUNDO | FOF_NOERRORUI | FOF_SILENT | FOF_WANTNUKEWARNING（確認を省く指定なし）
// 結果は _tests\T1_結果.md に記録する。
// 大きなファイルはスパース（実際のディスク消費ほぼ 0）で作る。
using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

static class T1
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

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool DeviceIoControl(SafeFileHandle h, uint code, IntPtr inBuf, uint inSize,
        IntPtr outBuf, uint outSize, out uint returned, IntPtr overlapped);

    const uint FO_DELETE = 3;
    const ushort FOF_SILENT = 0x0004;
    const ushort FOF_NOCONFIRMATION = 0x0010;
    const ushort FOF_ALLOWUNDO = 0x0040;
    const ushort FOF_NOERRORUI = 0x0400;
    const ushort FOF_WANTNUKEWARNING = 0x4000;
    const uint FSCTL_SET_SPARSE = 0x000900C4;

    static int Main(string[] args)
    {
        string path = Path.GetFullPath(args[0]);
        long sizeMb = long.Parse(args[1]);
        string set = args[2];

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using (var fs = new FileStream(path, FileMode.Create, FileAccess.ReadWrite))
        {
            uint ret;
            bool sparse = DeviceIoControl(fs.SafeFileHandle, FSCTL_SET_SPARSE, IntPtr.Zero, 0, IntPtr.Zero, 0, out ret, IntPtr.Zero);
            fs.SetLength(sizeMb * 1024L * 1024L);
            Console.WriteLine("created: {0} size={1}MB sparse={2}", path, sizeMb, sparse);
        }

        ushort flags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_NOERRORUI | FOF_SILENT);
        if (set == "B") flags |= FOF_WANTNUKEWARNING;
        // C = 確認を省く指定を外し、警告だけ求める
        if (set == "C") flags = (ushort)(FOF_ALLOWUNDO | FOF_NOERRORUI | FOF_SILENT | FOF_WANTNUKEWARNING);

        var op = new SHFILEOPSTRUCT();
        op.wFunc = FO_DELETE;
        op.pFrom = path + "\0\0";
        op.fFlags = flags;
        int r = SHFileOperation(ref op);
        Console.WriteLine("flags={0} (0x{1:X4}) result=0x{2:X} aborted={3} existsAfter={4}",
            set, flags, r, op.fAnyOperationsAborted, File.Exists(path));
        return 0;
    }
}
