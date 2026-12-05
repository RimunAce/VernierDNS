using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VernierDNS
{
    public static class AppIconGenerator
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        public static Bitmap RenderIconBitmap(int size)
        {
            try
            {
                string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
                if (!string.IsNullOrEmpty(exeDir))
                {
                    string[] candidates = new string[]
                    {
                        Path.Combine(exeDir, "assets\\icon.png"),
                        Path.Combine(exeDir, "..\\assets\\icon.png")
                    };
                    for (int i = 0; i < candidates.Length; i++)
                    {
                        if (File.Exists(candidates[i]))
                        {
                            using (Image src = Image.FromFile(candidates[i]))
                            {
                                Bitmap scaled = new Bitmap(size, size);
                                using (Graphics gs = Graphics.FromImage(scaled))
                                {
                                    gs.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                    gs.SmoothingMode = SmoothingMode.AntiAlias;
                                    gs.DrawImage(src, 0, 0, size, size);
                                }
                                return scaled;
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            Bitmap bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                float pad = size * 0.06f;
                RectangleF rect = new RectangleF(pad, pad, size - pad * 2f, size - pad * 2f);
                float radius = size * 0.22f;

                using (GraphicsPath path = new GraphicsPath())
                {
                    float d = radius * 2f;
                    path.AddArc(rect.X, rect.Y, d, d, 180, 90);
                    path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
                    path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
                    path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
                    path.CloseFigure();

                    using (SolidBrush bg = new SolidBrush(Color.FromArgb(28, 26, 23)))
                    {
                        g.FillPath(bg, path);
                    }

                    using (Pen borderPen = new Pen(Color.FromArgb(245, 158, 11), Math.Max(1.0f, size * 0.05f)))
                    {
                        g.DrawPath(borderPen, path);
                    }
                }

                float cx = size * 0.5f;
                float cy = size * 0.5f;

                using (Pen arcOuter = new Pen(Color.FromArgb(245, 242, 235), Math.Max(1.5f, size * 0.08f)))
                using (Pen arcInner = new Pen(Color.FromArgb(245, 242, 235), Math.Max(1.5f, size * 0.08f)))
                {
                    float r1 = size * 0.30f;
                    g.DrawArc(arcOuter, cx - r1, cy - r1, r1 * 2f, r1 * 2f, 180, 265);
                    float r2 = size * 0.19f;
                    g.DrawArc(arcInner, cx - r2, cy - r2, r2 * 2f, r2 * 2f, 180, 220);
                }

                float dotR = size * 0.08f;
                using (SolidBrush dotBrush = new SolidBrush(Color.FromArgb(245, 158, 11)))
                {
                    g.FillEllipse(dotBrush, cx - dotR, cy - dotR, dotR * 2f, dotR * 2f);
                }
            }
            return bmp;
        }

        public static Icon CreateAppIcon(int size)
        {
            try
            {
                Icon assoc = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (assoc != null)
                {
                    return assoc;
                }
            }
            catch
            {
            }

            using (Bitmap bmp = RenderIconBitmap(size))
            {
                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    Icon raw = Icon.FromHandle(hIcon);
                    return (Icon)raw.Clone();
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }
    }
}
