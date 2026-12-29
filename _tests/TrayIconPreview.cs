// トレイアイコンの状態表示（点を重ねる方式）を目で確かめるためのプレビュー生成器
// TrayIconPreview.ps1 から src\IconArt.cs・src\Logger.cs と一緒にビルドされる。
// 使い方: TrayIconPreview.exe <出力 png>
//   通常／試運転／警告／一時停止／一時停止＋警告 の 16px を、8 倍に拡大して横に並べた画像を書き出す
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace FileAutoSweeper
{
    static class TrayIconPreview
    {
        static int Main(string[] args)
        {
            var states = new[]
            {
                new[] { false, false, false },   // 通常
                new[] { false, false, true },    // 試運転
                new[] { false, true, false },    // 警告
                new[] { true, false, false },    // 一時停止
                new[] { true, true, false },     // 一時停止＋警告
            };
            const int scale = 8, gap = 16;
            int w = states.Length * (16 * scale + gap) + gap;
            using (var sheet = new Bitmap(w, 16 * scale + gap * 2))
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(0x20, 0x20, 0x20));   // タスクバーに近い暗い地
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                for (int i = 0; i < states.Length; i++)
                {
                    using (Icon ico = IconArt.TrayIcon(states[i][0], states[i][1], states[i][2]))
                    using (Bitmap bmp = ico.ToBitmap())
                        g.DrawImage(bmp, gap + i * (16 * scale + gap), gap, 16 * scale, 16 * scale);
                }
                sheet.Save(args[0], ImageFormat.Png);
            }
            Console.WriteLine("wrote " + args[0]);
            return 0;
        }
    }
}
