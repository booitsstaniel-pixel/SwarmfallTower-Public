using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

namespace Swarmfall
{
    // Windows side of Platform: images through GDI+ and text through Windows' own font engine.
    // Only the desktop build compiles this file.
    static class DesktopPlatform
    {
        public static void Install()
        {
            Platform.DecodeImage = Decode;
            Platform.CreateFont = (family, px, bold, size) => new GdiFont(family, px, bold, size);
        }

        static Pixels Decode(Stream data)
        {
            using (var image = new Bitmap(data))
            {
                var p = new Pixels { Width = image.Width, Height = image.Height, Argb = new uint[image.Width * image.Height] };
                var bits = image.LockBits(new Rectangle(0, 0, image.Width, image.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    var row = new int[image.Width];
                    for (int y = 0; y < image.Height; y++)
                    {
                        Marshal.Copy(new IntPtr(bits.Scan0.ToInt64() + (long)y * bits.Stride), row, 0, image.Width);
                        for (int x = 0; x < image.Width; x++) p.Argb[y * image.Width + x] = (uint)row[x];
                    }
                }
                finally
                {
                    image.UnlockBits(bits);
                }
                return p;
            }
        }

        sealed class GdiFont : IFontRaster
        {
            readonly int size;
            readonly Bitmap bmp;
            readonly Graphics g;
            readonly Font font;
            readonly StringFormat format;

            public GdiFont(string family, float px, bool bold, int sheet)
            {
                size = sheet;
                bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                g = Graphics.FromImage(bmp);
                font = new Font(family, px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
                format = (StringFormat)StringFormat.GenericTypographic.Clone();
                format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);
            }

            public float LineHeight { get { return font.GetHeight(g); } }
            public float Measure(string text) { return g.MeasureString(text, font, PointF.Empty, format).Width; }
            public void Draw(string text, float x, float y) { g.DrawString(text, font, Brushes.White, x, y, format); }

            public byte[] Alpha()
            {
                g.Flush();
                var data = bmp.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                var raw = new byte[size * size * 4];
                Marshal.Copy(data.Scan0, raw, 0, raw.Length);
                bmp.UnlockBits(data);
                var alpha = new byte[size * size];
                for (int i = 0; i < alpha.Length; i++) alpha[i] = raw[i * 4 + 3];
                return alpha;
            }

            public void Dispose()
            {
                format.Dispose();
                font.Dispose();
                g.Dispose();
                bmp.Dispose();
            }
        }
    }
}
