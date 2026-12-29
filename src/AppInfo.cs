// 版数・識別子・名義の定数（汎用ツール開発規則 2章・3章：一か所に置き、ここから参照する）
using System.Reflection;

[assembly: AssemblyTitle(FileAutoSweeper.AppInfo.Name)]
[assembly: AssemblyProduct(FileAutoSweeper.AppInfo.Name)]
[assembly: AssemblyDescription("Sends old files in watched folders to the Recycle Bin")]
[assembly: AssemblyCompany(FileAutoSweeper.AppInfo.Author)]
[assembly: AssemblyCopyright("Copyright (c) 2026 " + FileAutoSweeper.AppInfo.Author)]
[assembly: AssemblyVersion(FileAutoSweeper.AppInfo.Version + ".0")]
[assembly: AssemblyFileVersion(FileAutoSweeper.AppInfo.Version + ".0")]
[assembly: AssemblyInformationalVersion(FileAutoSweeper.AppInfo.Version)]

namespace FileAutoSweeper
{
    static class AppInfo
    {
        public const string Name = "File AutoSweeper";
        public const string Version = "1.0.0";
        public const string Id = "com.miyopeee.fileautosweeper";
        public const string Author = "miyopeee";

        // exe・ini・state・log の基本名。配布後は変えない（規則 10章）
        public const string BaseName = "FileAutoSweeper";

        // ini・state・log を置くフォルダの名前（exe の隣に作る。規則 11章）。配布後は変えない
        public const string SettingFolderName = "setting_FileAutoSweeper";
    }
}
