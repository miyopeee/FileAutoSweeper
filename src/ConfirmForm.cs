// 完全削除の確認窓。確認待ちのファイルを1つの窓に一覧で出す（spec 6章）
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace FileAutoSweeper
{
    class ConfirmForm : Form
    {
        const int WS_EX_TOPMOST = 0x00000008;
        const int ArmDelayMs = 1500;

        readonly ListView list;
        readonly Button keepButton;
        readonly Button deleteButton;
        readonly Timer armTimer;
        readonly HashSet<string> paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool decided;

        /// <summary>引数: 完全削除するもの、残すもの</summary>
        public event Action<List<PendingItem>, List<PendingItem>> Decided;

        public ConfirmForm()
        {
            Text = AppInfo.Name + " - 完全削除の確認";
            StartPosition = FormStartPosition.CenterScreen;
            // TopMost プロパティは使わない。WinForms では TopMost=true だと ShowWithoutActivation が効かず、
            // 窓がフォーカスを奪う（2026-11-24 観測）。他の窓で打ったキーが削除ボタンに入る事故につながるため、
            // CreateParams で WS_EX_TOPMOST を付ける。
            ShowInTaskbar = true;
            MinimizeBox = false;
            MaximizeBox = true;
            Font = SystemFonts.MessageBoxFont;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }   // exe と同じアイコン
            ClientSize = new Size(760, 320);
            MinimumSize = new Size(480, 240);

            var message = new Label();
            message.Dock = DockStyle.Top;
            message.AutoSize = true;
            message.Padding = new Padding(10, 10, 10, 6);
            message.MaximumSize = new Size(2000, 0);
            message.Text = "次のファイルはごみ箱へ送れません。\r\n"
                + "チェックしたものを完全削除します（元に戻せません）。チェックを外したものと「すべて残す」は、以後は確認しません。";

            list = new ListView();
            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.CheckBoxes = true;
            list.FullRowSelect = true;
            list.Columns.Add("ファイル名");
            list.Columns.Add("フォルダ");
            list.Columns.Add("大きさ", -2, HorizontalAlignment.Right);
            list.Columns.Add("理由");

            var buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Bottom;
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.AutoSize = true;
            buttons.Padding = new Padding(6);

            keepButton = new Button();
            keepButton.Text = "すべて残す";
            keepButton.AutoSize = true;
            keepButton.TabIndex = 0;
            keepButton.Click += (s, e) => Finish(false);

            deleteButton = new Button();
            deleteButton.Text = "チェックしたものを完全削除";
            deleteButton.AutoSize = true;
            deleteButton.TabIndex = 1;
            deleteButton.Click += (s, e) => { if (deleteButton.Enabled) Finish(true); };

            buttons.Controls.Add(keepButton);
            buttons.Controls.Add(deleteButton);

            Controls.Add(list);
            Controls.Add(buttons);
            Controls.Add(message);
            CancelButton = keepButton;
            // AcceptButton は置かない（Enter で完全削除にならないように）
            ActiveControl = keepButton;

            // 削除ボタンは、表示直後と項目が増えた直後の一定時間は押せない（うっかり押し対策）
            armTimer = new Timer();
            armTimer.Interval = ArmDelayMs;
            armTimer.Tick += (s, e) => { armTimer.Stop(); deleteButton.Enabled = true; };
        }

        // 作業中の窓からフォーカスを奪わない
        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOPMOST;
                return cp;
            }
        }

        void Disarm()
        {
            deleteButton.Enabled = false;
            armTimer.Stop();
            armTimer.Start();
        }

        public void AddItem(PendingItem item)
        {
            if (!paths.Add(item.Path)) return;
            var row = new ListViewItem(Path.GetFileName(item.Path));
            row.SubItems.Add(Path.GetDirectoryName(item.Path));
            row.SubItems.Add(FormatSize(item.Size));
            row.SubItems.Add(item.Reason);
            row.Checked = true;
            row.Tag = item;
            list.Items.Add(row);
            foreach (ColumnHeader c in list.Columns) c.Width = -2;   // 内容に合わせて幅を広げる
            Disarm();
        }

        static string FormatSize(long bytes)
        {
            if (bytes >= 1024L * 1024L * 1024L) return string.Format("{0:N1} GB", bytes / (1024.0 * 1024 * 1024));
            if (bytes >= 1024L * 1024L) return string.Format("{0:N1} MB", bytes / (1024.0 * 1024));
            return string.Format("{0:N0} KB", (bytes + 1023) / 1024);
        }

        void Finish(bool deleteChecked)
        {
            if (decided) return;
            decided = true;
            var del = new List<PendingItem>();
            var keep = new List<PendingItem>();
            foreach (ListViewItem row in list.Items)
            {
                var item = (PendingItem)row.Tag;
                if (deleteChecked && row.Checked) del.Add(item); else keep.Add(item);
            }
            var h = Decided;
            if (h != null) h(del, keep);
            armTimer.Stop();
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // × で閉じたら「すべて残す」と同じ
            if (!decided) Finish(false);
            base.OnFormClosing(e);
        }
    }
}
