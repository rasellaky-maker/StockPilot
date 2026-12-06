using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;

namespace StockPilotWinFormsApp.Pages
{
    /// <summary>
    /// Decodes the "image" string of a coin (data: URL, http(s) link or plain base64; raster formats only).
    /// If there is no image (or it is an SVG) the UI shows a round badge with the first letter.
    /// </summary>
    internal static class CoinIcons
    {
        private static readonly Dictionary<string, Image?> Cache = new();
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };

        public static async Task<Image?> LoadAsync(string? image)
        {
            if (string.IsNullOrWhiteSpace(image)) return null;
            if (Cache.TryGetValue(image, out var cached)) return cached;

            Image? result = null;
            try
            {
                byte[]? bytes = null;

                if (image.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    int comma = image.IndexOf(',');
                    if (comma > 0)
                    {
                        string head = image.Substring(0, comma);
                        string data = image.Substring(comma + 1);
                        if (!head.Contains("svg", StringComparison.OrdinalIgnoreCase) &&
                            head.Contains(";base64", StringComparison.OrdinalIgnoreCase))
                            bytes = Convert.FromBase64String(Uri.UnescapeDataString(data));
                    }
                }
                else if (image.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    if (!image.Contains(".svg", StringComparison.OrdinalIgnoreCase))
                        bytes = await Http.GetByteArrayAsync(image);
                }
                else
                {
                    try { bytes = Convert.FromBase64String(image); }
                    catch (FormatException) { bytes = null; }
                }

                if (bytes != null)
                {
                    using var ms = new MemoryStream(bytes);
                    using var img = Image.FromStream(ms);
                    result = new Bitmap(img);
                }
            }
            catch
            {
                result = null;
            }

            Cache[image] = result;
            return result;
        }

        /// <summary>Round badge: the coin image, or a letter on a dark green circle.</summary>
        public static Bitmap Badge(string? name, Image? icon, int size)
        {
            var bmp = new Bitmap(size, size);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.Clear(Color.Transparent);
            var rect = new Rectangle(0, 0, size - 1, size - 1);

            if (icon != null)
            {
                using var path = new GraphicsPath();
                path.AddEllipse(rect);
                g.SetClip(path);
                g.DrawImage(icon, rect);
                g.ResetClip();
            }
            else
            {
                using var fill = new SolidBrush(Theme.AccentDark);
                g.FillEllipse(fill, rect);
                using var pen = new Pen(Color.FromArgb(59, 77, 50));
                g.DrawEllipse(pen, rect);

                string letter = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
                using var font = new Font("Segoe UI", size * 0.42f, FontStyle.Bold, GraphicsUnit.Pixel);
                using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                using var text = new SolidBrush(Theme.Accent);
                g.DrawString(letter, font, text, new RectangleF(0, 0, size, size), sf);
            }

            return bmp;
        }
    }
}
