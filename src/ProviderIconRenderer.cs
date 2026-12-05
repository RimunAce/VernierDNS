using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace VernierDNS
{
    public static class ProviderIconRenderer
    {
        private static readonly object CacheLock = new object();
        private static readonly Dictionary<string, Bitmap> Cache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

        public static string GetBrandKey(DnsProvider provider)
        {
            if (provider == null)
            {
                return "default";
            }
            string id = (provider.Id ?? "").ToLowerInvariant();
            string name = (provider.Name ?? "").ToLowerInvariant();

            if (id.StartsWith("cloudflare") || name.Contains("cloudflare")) return "cloudflare";
            if (id == "google" || name.Contains("google")) return "google";
            if (id.StartsWith("quad9") || name.Contains("quad9")) return "quad9";
            if (id.StartsWith("opendns") || name.Contains("opendns")) return "opendns";
            if (id.StartsWith("adguard") || name.Contains("adguard")) return "adguard";
            if (id.StartsWith("controld") || name.Contains("control d")) return "controld";
            if (id.StartsWith("mullvad") || name.Contains("mullvad")) return "mullvad";
            if (id == "dnssb" || name.Contains("dns.sb")) return "dnssb";
            if (id.StartsWith("nextdns") || name.Contains("nextdns")) return "nextdns";
            if (id.StartsWith("cleanbrowsing") || name.Contains("cleanbrowsing")) return "cleanbrowsing";
            if (id == "gcore" || name.Contains("gcore")) return "gcore";
            if (id == "alidns" || name.Contains("alidns")) return "alidns";
            if (id == "dnspod" || name.Contains("dnspod")) return "dnspod";
            if (id == "quad101" || name.Contains("quad101")) return "quad101";
            if (id == "comodo" || name.Contains("comodo")) return "comodo";
            if (id == "verisign" || name.Contains("verisign")) return "verisign";
            if (id.StartsWith("yandex") || name.Contains("yandex")) return "yandex";
            if (id == "current-active" || name.Contains("current active")) return "current-active";
            if (provider.IsCustom || id.StartsWith("custom-")) return "custom";
            return "default";
        }

        public static Bitmap GetIcon(DnsProvider provider, int size)
        {
            string key = GetBrandKey(provider);
            return GetIconByBrandKey(key, size);
        }

        public static Bitmap GetIconByBrandKey(string brandKey, int size)
        {
            string normKey = string.IsNullOrEmpty(brandKey) ? "default" : brandKey.ToLowerInvariant();
            int clampedSize = size < 16 ? 16 : size;
            string cacheKey = string.Format("{0}:{1}", normKey, clampedSize);

            lock (CacheLock)
            {
                Bitmap existing;
                if (Cache.TryGetValue(cacheKey, out existing))
                {
                    return existing;
                }
                Bitmap created = RenderBrandBitmap(normKey, clampedSize);
                Cache[cacheKey] = created;
                return created;
            }
        }

        public static void DisposeCache()
        {
            lock (CacheLock)
            {
                foreach (KeyValuePair<string, Bitmap> kvp in Cache)
                {
                    if (kvp.Value != null)
                    {
                        kvp.Value.Dispose();
                    }
                }
                Cache.Clear();
            }
        }

        private static Bitmap RenderBrandBitmap(string brandKey, int size)
        {
            Bitmap bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                Color bg = Color.FromArgb(55, 65, 81);
                Color fg = Color.White;
                Color border = Color.Transparent;

                if (brandKey == "cloudflare") { bg = Color.FromArgb(217, 102, 16); fg = Color.White; }
                else if (brandKey == "google") { bg = Color.FromArgb(26, 115, 232); fg = Color.White; }
                else if (brandKey == "quad9") { bg = Color.FromArgb(37, 99, 235); fg = Color.White; }
                else if (brandKey == "opendns") { bg = Color.FromArgb(2, 132, 199); fg = Color.White; }
                else if (brandKey == "adguard") { bg = Color.FromArgb(22, 163, 74); fg = Color.White; }
                else if (brandKey == "controld") { bg = Color.FromArgb(79, 70, 229); fg = Color.White; }
                else if (brandKey == "mullvad") { bg = Color.FromArgb(180, 83, 9); fg = Color.White; }
                else if (brandKey == "dnssb") { bg = Color.FromArgb(13, 148, 136); fg = Color.White; }
                else if (brandKey == "nextdns") { bg = Color.FromArgb(15, 23, 42); fg = Color.White; border = Color.FromArgb(56, 189, 248); }
                else if (brandKey == "cleanbrowsing") { bg = Color.FromArgb(3, 105, 161); fg = Color.White; }
                else if (brandKey == "gcore") { bg = Color.FromArgb(234, 88, 12); fg = Color.White; }
                else if (brandKey == "alidns") { bg = Color.FromArgb(234, 88, 12); fg = Color.White; }
                else if (brandKey == "dnspod") { bg = Color.FromArgb(29, 78, 216); fg = Color.White; }
                else if (brandKey == "quad101") { bg = Color.FromArgb(15, 118, 110); fg = Color.White; }
                else if (brandKey == "comodo") { bg = Color.FromArgb(185, 28, 28); fg = Color.White; }
                else if (brandKey == "verisign") { bg = Color.FromArgb(3, 105, 161); fg = Color.White; }
                else if (brandKey == "yandex") { bg = Color.FromArgb(220, 38, 38); fg = Color.White; }
                else if (brandKey == "current-active") { bg = Color.FromArgb(28, 26, 23); fg = Color.FromArgb(245, 158, 11); border = Color.FromArgb(245, 158, 11); }
                else if (brandKey == "custom") { bg = Color.FromArgb(87, 83, 78); fg = Color.White; }

                RectangleF plate = new RectangleF(1f, 1f, size - 2f, size - 2f);
                float radius = size * 0.24f;
                using (GraphicsPath path = CreateRoundedPath(plate, radius))
                using (SolidBrush bgBrush = new SolidBrush(bg))
                {
                    g.FillPath(bgBrush, path);
                    if (border != Color.Transparent)
                    {
                        using (Pen borderPen = new Pen(border, Math.Max(1f, size * 0.06f)))
                        {
                            g.DrawPath(borderPen, path);
                        }
                    }
                }

                if (brandKey == "cloudflare")
                {
                    DrawCloudGlyph(g, size, fg);
                }
                else if (brandKey == "adguard")
                {
                    DrawShieldCheckGlyph(g, size, fg);
                }
                else if (brandKey == "opendns")
                {
                    DrawUmbrellaGlyph(g, size, fg);
                }
                else if (brandKey == "verisign")
                {
                    DrawCheckCircleGlyph(g, size, fg);
                }
                else if (brandKey == "current-active")
                {
                    DrawVernierGlyph(g, size, fg);
                }
                else
                {
                    string glyph = "D";
                    if (brandKey == "google") glyph = "G";
                    else if (brandKey == "quad9") glyph = "9";
                    else if (brandKey == "controld") glyph = "CD";
                    else if (brandKey == "mullvad") glyph = "M";
                    else if (brandKey == "dnssb") glyph = "SB";
                    else if (brandKey == "nextdns") glyph = "N";
                    else if (brandKey == "cleanbrowsing") glyph = "CB";
                    else if (brandKey == "gcore") glyph = "GC";
                    else if (brandKey == "alidns") glyph = "A";
                    else if (brandKey == "dnspod") glyph = "DP";
                    else if (brandKey == "quad101") glyph = "101";
                    else if (brandKey == "comodo") glyph = "C";
                    else if (brandKey == "yandex") glyph = "Y";
                    else if (brandKey == "custom") glyph = "+";

                    float fontSize = glyph.Length >= 3 ? size * 0.34f : (glyph.Length == 2 ? size * 0.38f : size * 0.50f);
                    using (Font font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (SolidBrush textBrush = new SolidBrush(fg))
                    using (StringFormat sf = new StringFormat())
                    {
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        RectangleF textRect = new RectangleF(0f, 0.5f, size, size);
                        g.DrawString(glyph, font, textBrush, textRect, sf);
                    }
                }
            }
            return bmp;
        }

        private static GraphicsPath CreateRoundedPath(RectangleF bounds, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void DrawCloudGlyph(Graphics g, int size, Color fg)
        {
            using (SolidBrush b = new SolidBrush(fg))
            {
                float s = size;
                g.FillEllipse(b, s * 0.22f, s * 0.44f, s * 0.28f, s * 0.26f);
                g.FillEllipse(b, s * 0.34f, s * 0.30f, s * 0.34f, s * 0.34f);
                g.FillEllipse(b, s * 0.52f, s * 0.42f, s * 0.28f, s * 0.28f);
                g.FillRectangle(b, s * 0.34f, s * 0.52f, s * 0.34f, s * 0.18f);
            }
        }

        private static void DrawShieldCheckGlyph(Graphics g, int size, Color fg)
        {
            float s = size;
            PointF[] shield = new PointF[]
            {
                new PointF(s * 0.50f, s * 0.20f),
                new PointF(s * 0.78f, s * 0.30f),
                new PointF(s * 0.73f, s * 0.62f),
                new PointF(s * 0.50f, s * 0.82f),
                new PointF(s * 0.27f, s * 0.62f),
                new PointF(s * 0.22f, s * 0.30f)
            };
            using (Pen shieldPen = new Pen(fg, Math.Max(1.4f, s * 0.08f)))
            using (Pen checkPen = new Pen(fg, Math.Max(1.4f, s * 0.09f)))
            {
                shieldPen.LineJoin = LineJoin.Round;
                checkPen.StartCap = LineCap.Round;
                checkPen.EndCap = LineCap.Round;
                checkPen.LineJoin = LineJoin.Round;
                g.DrawPolygon(shieldPen, shield);
                g.DrawLines(checkPen, new PointF[]
                {
                    new PointF(s * 0.37f, s * 0.51f),
                    new PointF(s * 0.47f, s * 0.61f),
                    new PointF(s * 0.64f, s * 0.42f)
                });
            }
        }

        private static void DrawUmbrellaGlyph(Graphics g, int size, Color fg)
        {
            float s = size;
            using (Pen p = new Pen(fg, Math.Max(1.5f, s * 0.09f)))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawArc(p, s * 0.22f, s * 0.25f, s * 0.56f, s * 0.46f, 180, 180);
                g.DrawLine(p, s * 0.50f, s * 0.25f, s * 0.50f, s * 0.74f);
                g.DrawArc(p, s * 0.50f, s * 0.68f, s * 0.14f, s * 0.12f, 0, 180);
            }
        }

        private static void DrawCheckCircleGlyph(Graphics g, int size, Color fg)
        {
            float s = size;
            using (Pen p = new Pen(fg, Math.Max(1.5f, s * 0.09f)))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                g.DrawEllipse(p, s * 0.22f, s * 0.22f, s * 0.56f, s * 0.56f);
                g.DrawLines(p, new PointF[]
                {
                    new PointF(s * 0.36f, s * 0.51f),
                    new PointF(s * 0.47f, s * 0.62f),
                    new PointF(s * 0.65f, s * 0.40f)
                });
            }
        }

        private static void DrawVernierGlyph(Graphics g, int size, Color fg)
        {
            float s = size;
            float cx = s * 0.5f;
            float cy = s * 0.60f;
            using (Pen p = new Pen(fg, Math.Max(1.5f, s * 0.09f)))
            using (SolidBrush b = new SolidBrush(fg))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                float r = s * 0.28f;
                g.DrawArc(p, cx - r, cy - r, r * 2f, r * 2f, 215, 110);
                float dotR = s * 0.09f;
                g.FillEllipse(b, cx - dotR, cy - dotR, dotR * 2f, dotR * 2f);
            }
        }
    }
}
