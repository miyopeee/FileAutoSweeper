// トレイ常駐・メニュー・設定の再読込・確認窓の受け持ち
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace FileAutoSweeper
{
    class TrayApp : ApplicationContext
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        readonly string iniPath;
        readonly string statePath;
        readonly string logPath;

        readonly Control invoker;        // 点検スレッドから UI スレッドへ戻すため
        readonly NotifyIcon tray;
        readonly ToolStripMenuItem pauseItem;
        readonly ToolStripMenuItem autoStartItem;
        readonly ToolStripMenuItem dryRunItem;
        readonly FileSystemWatcher watcher;
        readonly Timer reloadTimer;
        readonly StateStore state;
        readonly Sweeper sweeper;

        AppSettings settings;
        ConfirmForm confirm;
        DateTime lastScan = DateTime.MinValue;
        DateTime countDate = DateTime.Today;
        int countToday;

        /// <summary>settingDir: ini・state・log を置くフォルダ（作成済みのもの）</summary>
        public TrayApp(string settingDir)
        {
            iniPath = Path.Combine(settingDir, AppInfo.BaseName + ".ini");
            statePath = Path.Combine(settingDir, AppInfo.BaseName + ".state");
            logPath = Path.Combine(settingDir, AppInfo.BaseName + ".log");

            Logger.Init(logPath);
            Logger.Info(string.Format("起動 {0} {1}", AppInfo.Name, AppInfo.Version));

            invoker = new Control();
            invoker.CreateControl();

            settings = LoadSettings();

            state = new StateStore(statePath);
            state.Load();

            var own = new List<string> { Application.ExecutablePath, iniPath, statePath, statePath + ".tmp", logPath, logPath + ".1" };
            sweeper = new Sweeper(settings, state, own);
            sweeper.PendingAdded += item => invoker.BeginInvoke(new Action(() => ShowPending(item)));
            sweeper.ScanCompleted += n => invoker.BeginInvoke(new Action(() => OnScanCompleted(n)));

            // ---------- メニュー ----------
            var menu = new ContextMenuStrip();
            var versionItem = new ToolStripMenuItem(AppInfo.Name + " " + AppInfo.Version);
            versionItem.Enabled = false;
            menu.Items.Add(versionItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("今すぐ点検", null, (s, e) => sweeper.ScanNow());
            pauseItem = new ToolStripMenuItem("一時停止", null, (s, e) => TogglePause());
            menu.Items.Add(pauseItem);
            dryRunItem = new ToolStripMenuItem("試運転（ごみ箱へ送らない）", null, (s, e) => ToggleDryRun());
            menu.Items.Add(dryRunItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("設定ファイルを開く", null, (s, e) => OpenInNotepad(iniPath));
            menu.Items.Add("ログを開く", null, (s, e) => OpenInNotepad(logPath));
            menu.Items.Add(new ToolStripSeparator());
            autoStartItem = new ToolStripMenuItem("Windows 起動時に起動", null, (s, e) => ToggleAutoStart());
            menu.Items.Add(autoStartItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("終了", null, (s, e) => Quit());
            menu.Opening += (s, e) =>
            {
                autoStartItem.Checked = IsAutoStartRegistered();
                dryRunItem.Checked = settings.DryRun;
            };

            tray = new NotifyIcon();
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            UpdateTray();

            // ---------- ini の書き換えを検知して読み直す ----------
            reloadTimer = new Timer();
            reloadTimer.Interval = 1000;   // 保存の途中で読まないよう 1 秒待つ
            reloadTimer.Tick += (s, e) => { reloadTimer.Stop(); ReloadSettings(); };

            watcher = new FileSystemWatcher(settingDir, AppInfo.BaseName + ".ini");
            watcher.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size;
            FileSystemEventHandler h = (s, e) => invoker.BeginInvoke(new Action(RestartReloadTimer));
            watcher.Changed += h;
            watcher.Created += h;
            watcher.Renamed += (s, e) => invoker.BeginInvoke(new Action(RestartReloadTimer));
            watcher.EnableRaisingEvents = true;

            sweeper.Start();
        }

        // ---------- 設定 ----------

        AppSettings LoadSettings()
        {
            AppSettings s;
            string text = null;
            try
            {
                if (File.Exists(iniPath)) text = File.ReadAllText(iniPath, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Logger.Error("設定ファイルが読めない: " + ex.Message);
                return settings ?? AppSettings.CreateTemplate();
            }

            if (text == null)
            {
                s = AppSettings.CreateTemplate();
                Logger.Info("設定ファイルがないので雛形を作った: " + iniPath);
            }
            else
            {
                s = AppSettings.Parse(text);
            }

            // 正規の書式に整える。内容が同じなら書かない（再読込が繰り返されないように）
            string normalized = s.ToIniText();
            if (text == null || text.TrimStart('﻿') != normalized)
            {
                try { File.WriteAllText(iniPath, normalized, new UTF8Encoding(true)); }
                catch (Exception ex) { Logger.Error("設定ファイルが書けない: " + ex.Message); }
            }

            foreach (string w in s.Warnings) Logger.Warn("設定: " + w);
            Logger.Info(string.Format("設定を読み込んだ: 点検間隔 {0}、試運転 {1}、有効なルール {2}件",
                Duration.Format(s.ScanInterval), s.DryRun ? "true" : "false", s.UsableRuleCount));
            return s;
        }

        void RestartReloadTimer()
        {
            reloadTimer.Stop();
            reloadTimer.Start();
        }

        void ReloadSettings()
        {
            settings = LoadSettings();
            sweeper.UpdateSettings(settings);
            UpdateTray();
        }

        // ---------- 点検結果・確認窓 ----------

        void OnScanCompleted(int recycled)
        {
            lastScan = DateTime.Now;
            if (countDate != DateTime.Today) { countDate = DateTime.Today; countToday = 0; }
            countToday += recycled;
            UpdateTray();
        }

        void ShowPending(PendingItem item)
        {
            if (confirm == null || confirm.IsDisposed)
            {
                confirm = new ConfirmForm();
                confirm.Decided += OnDecided;
                confirm.AddItem(item);
                confirm.Show();
            }
            else
            {
                confirm.AddItem(item);
            }
        }

        void OnDecided(List<PendingItem> delete, List<PendingItem> keep)
        {
            foreach (var item in delete)
            {
                try
                {
                    if (File.Exists(item.Path))
                    {
                        RecycleBin.DeletePermanently(item.Path);
                        Logger.Info("完全削除した（確認窓で OK）: " + item.Path);
                    }
                    state.Remove(item.Path);
                }
                catch (Exception ex)
                {
                    Logger.Error("完全削除できなかった（次の点検でまた確認する）: " + item.Path + " " + ex.Message);
                }
                sweeper.RemovePending(item.Path);
            }
            foreach (var item in keep)
            {
                state.MarkDeclined(item.Path);
                sweeper.RemovePending(item.Path);
                Logger.Info("完全削除せずに残した（以後は確認しない）: " + item.Path);
            }
            state.SaveIfDirty();
            confirm = null;
        }

        // ---------- トレイ ----------

        void UpdateTray()
        {
            if (tray == null) return;
            bool warn = settings.Warnings.Count > 0;
            bool paused = sweeper != null && sweeper.Paused;
            tray.Icon = IconArt.TrayIcon(paused, warn, settings.DryRun);

            var sb = new StringBuilder();
            sb.Append(AppInfo.Name).Append(' ').Append(AppInfo.Version);
            if (sweeper != null && sweeper.Paused) sb.Append(" 一時停止中");
            else if (settings.DryRun) sb.Append(" 試運転");
            sb.Append('\n');
            sb.Append(lastScan == DateTime.MinValue ? "点検前" : "最終点検 " + lastScan.ToString("HH:mm:ss"));
            sb.Append(" / 今日 ").Append(countToday).Append("件");
            if (warn) sb.Append("\n設定に警告あり（ログ参照）");
            string text = sb.ToString();
            tray.Text = text.Length > 63 ? text.Substring(0, 63) : text;   // NotifyIcon.Text は 63 文字まで
        }


        /// <summary>試運転の ON/OFF。ini の DryRun を書き換えて読み直す（ini が正。メニューは書き換えの近道）</summary>
        void ToggleDryRun()
        {
            try
            {
                settings.DryRun = !settings.DryRun;
                File.WriteAllText(iniPath, settings.ToIniText(), new UTF8Encoding(true));
                Logger.Info(settings.DryRun ? "試運転を ON にした（メニュー）" : "試運転を OFF にした（メニュー）");
            }
            catch (Exception ex)
            {
                Logger.Error("試運転の切り替えで設定ファイルが書けない: " + ex.Message);
            }
            ReloadSettings();
        }

        void TogglePause()
        {
            sweeper.Paused = !sweeper.Paused;
            pauseItem.Checked = sweeper.Paused;
            Logger.Info(sweeper.Paused ? "一時停止した" : "一時停止を解除した");
            UpdateTray();
        }

        static void OpenInNotepad(string path)
        {
            try
            {
                if (!File.Exists(path)) File.WriteAllText(path, "", new UTF8Encoding(true));
                Process.Start("notepad.exe", "\"" + path + "\"");
            }
            catch (Exception ex)
            {
                Logger.Error("開けない: " + path + " " + ex.Message);
            }
        }

        bool IsAutoStartRegistered()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                if (k == null) return false;
                string v = k.GetValue(AppInfo.BaseName) as string;
                return v != null && string.Equals(v.Trim('"'), Application.ExecutablePath, StringComparison.OrdinalIgnoreCase);
            }
        }

        void ToggleAutoStart()
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (IsAutoStartRegistered())
                    {
                        k.DeleteValue(AppInfo.BaseName, false);
                        Logger.Info("Windows 起動時の起動を解除した");
                    }
                    else
                    {
                        k.SetValue(AppInfo.BaseName, "\"" + Application.ExecutablePath + "\"");
                        Logger.Info("Windows 起動時の起動を登録した: " + Application.ExecutablePath);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error("自動起動の設定に失敗: " + ex.Message);
            }
        }

        void Quit()
        {
            watcher.EnableRaisingEvents = false;
            sweeper.Stop();
            state.SaveIfDirty();
            tray.Visible = false;
            Logger.Info("終了");
            ExitThread();
        }
    }
}
