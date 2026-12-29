// トレイのアイコン。元の絵に、状態を示す点を重ねる（spec 7章）
//   元の絵: exe に埋め込んだ ico（miyopeee 作。build.ps1 で /resource として同梱）の 16px。
//           ico がないビルドでは、v0.1.0 のコード描画の絵（緑の丸に白いほうき）を使う。
//   状態:   動作中＝そのまま／試運転中＝右下に青い点／設定に警告あり＝右下に橙の点（試運転より優先）／
//           一時停止中＝絵を灰色にする（警告があれば橙の点も付ける）
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;

namespace FileAutoSweeper
{
    static class IconArt
    {
        public const string IconResourceName = "FileAutoSweeper.ico";

        public static readonly Color Blue = Color.FromArgb(0x15, 0x65, 0xC0);     // 試運転中
        public static readonly Color Orange = Color.FromArgb(0xE6, 0x7E, 0x00);   // 設定に警告あり
        static readonly Color FallbackGreen = Color.FromArgb(0x2E, 0x7D, 0x32);

        static Bitmap baseImage;
        static readonly Dictionary<string, Icon> cache = new Dictionary<string, Icon>();

        /// <summary>状態に合ったトレイアイコン。組み合わせごとに一度だけ作って使い回す（アイコンのハンドルを増やさないため）</summary>
        public static Icon TrayIcon(bool paused, bool warning, bool dryRun)
        {
            Color? dot = warning ? Orange : dryRun ? (Color?)Blue : null;
            string key = (paused ? "P" : "-") + (dot.HasValue ? dot.Value.ToArgb().ToString() : "-");
            Icon icon;
            if (cache.TryGetValue(key, out icon)) return icon;

            if (baseImage == null) baseImage = LoadBase();
            using (var bmp = new Bitmap(16, 16, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    var rect = new Rectangle(0, 0, 16, 16);
                    if (paused)
                    {
                        using (var ia = new ImageAttributes())
                        {
                            ia.SetColorMatrix(GrayMatrix());
                            g.DrawImage(baseImage, rect, 0, 0, baseImage.Width, baseImage.Height, GraphicsUnit.Pixel, ia);
                        }
                    }
                    else
                    {
                        g.DrawImage(baseImage, rect);
                    }

                    if (dot.HasValue)
                    {
                        // 右下の点。白い縁取りで、どんな絵の上でも見分けられるようにする
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        using (var w = new SolidBrush(Color.White)) g.FillEllipse(w, 9f, 9f, 7f, 7f);
                        using (var b = new SolidBrush(dot.Value)) g.FillEllipse(b, 10f, 10f, 5f, 5f);
                    }
                }
                icon = Icon.FromHandle(bmp.GetHicon());
            }
            cache[key] = icon;
            return icon;
        }

        static ColorMatrix GrayMatrix()
        {
            // 輝度に変換し、少し明るく薄くする（一時停止中と分かるように）
            float r = 0.299f, gr = 0.587f, b = 0.114f;
            return new ColorMatrix(new[]
            {
                new[] { r, r, r, 0f, 0f },
                new[] { gr, gr, gr, 0f, 0f },
                new[] { b, b, b, 0f, 0f },
                new[] { 0f, 0f, 0f, 0.8f, 0f },
                new[] { 0.15f, 0.15f, 0.15f, 0f, 1f },
            });
        }

        /// <summary>元の絵（16px）。埋め込みの ico があればその 16px、なければコード描画の絵</summary>
        static Bitmap LoadBase()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(IconResourceName))
                {
                    if (s != null)
                    {
                        using (var ico = new Icon(s, 16, 16))
                        {
                            var bmp = new Bitmap(16, 16, PixelFormat.Format32bppArgb);
                            using (var g = Graphics.FromImage(bmp))
                            {
                                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                g.DrawIcon(ico, new Rectangle(0, 0, 16, 16));
                            }
                            return bmp;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("埋め込みアイコンが読めないので、代わりの絵を使う: " + ex.Message);
            }
            return RenderFallback();
        }

        /// <summary>v0.1.0 のトレイアイコンと同じ絵（ico がないビルド用）</summary>
        static Bitmap RenderFallback()
        {
            var bmp = new Bitmap(16, 16, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (var b = new SolidBrush(FallbackGreen)) g.FillEllipse(b, 0, 0, 15, 15);
                using (var p = new Pen(Color.White, 1.6f)) g.DrawLine(p, 11, 3, 6, 9);
                using (var b = new SolidBrush(Color.White))
                    g.FillPolygon(b, new[] { new PointF(5, 8), new PointF(8, 10.5f), new PointF(5.5f, 13), new PointF(2.5f, 11) });
            }
            return bmp;
        }
    }
}
