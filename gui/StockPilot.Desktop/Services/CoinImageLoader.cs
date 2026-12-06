using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Svg.Skia;

namespace StockPilot.Desktop.Services;

/// <summary>
/// Turns the "image" string of a coin into something Avalonia can draw.
/// Supported: data: URLs (base64 or url-encoded), http(s) links and plain base64;
/// content can be SVG (rendered with Svg.Skia) or any raster format (PNG, JPG, WebP, ...).
/// Returns null when there is no image or it cannot be decoded - the UI then shows the first letter.
/// </summary>
public static class CoinImageLoader
{
    private static readonly Dictionary<string, IImage?> Cache = new();
    private static readonly Dictionary<string, IImage?> LocalCache = new();
    private static readonly string[] LocalExtensions = { "svg", "png", "jpg", "jpeg", "webp" };
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    /// <summary>
    /// Order: 1) local file img/coins/&lt;name&gt;.(svg|png|jpg|webp), 2) the image from the API, 3) null (UI shows a letter).
    /// The file name is the coin name in lower case without spaces/symbols, e.g. "Nexora" -> img/coins/nexora.svg.
    /// </summary>
    public static async Task<IImage?> GetAsync(string? image, string? coinName = null)
    {
        var local = GetLocal(coinName);
        if (local != null)
            return local;

        return await GetFromApiImageAsync(image);
    }

    private static IImage? GetLocal(string? coinName)
    {
        if (string.IsNullOrWhiteSpace(coinName))
            return null;

        var slug = new string(coinName.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        if (slug.Length == 0)
            return null;

        if (LocalCache.TryGetValue(slug, out var cached))
            return cached;

        IImage? result = null;
        foreach (var ext in LocalExtensions)
        {
            var uri = new Uri($"avares://StockPilot.Desktop/img/coins/{slug}.{ext}");
            try
            {
                if (!AssetLoader.Exists(uri))
                    continue;

                using var stream = AssetLoader.Open(uri);
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                result = Decode(ms.ToArray());
                if (result != null)
                    break;
            }
            catch
            {
                // unreadable file: try the next extension / fall back to the API image
            }
        }

        LocalCache[slug] = result;
        return result;
    }

    private static async Task<IImage?> GetFromApiImageAsync(string? image)
    {
        if (string.IsNullOrWhiteSpace(image))
            return null;

        image = image.Trim();
        if (Cache.TryGetValue(image, out var cached))
            return cached;

        IImage? result = null;
        var cacheIt = true;

        try
        {
            byte[]? bytes = null;

            if (image.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                bytes = DecodeDataUrl(image);
            }
            else if (Uri.TryCreate(image, UriKind.Absolute, out var uri) &&
                     (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                try { bytes = await Http.GetByteArrayAsync(uri); }
                catch { cacheIt = false; } // network problem: try again on the next refresh
            }
            else
            {
                bytes = TryBase64(image);
            }

            if (bytes is { Length: > 0 })
                result = Decode(bytes);
        }
        catch
        {
            result = null;
        }

        if (cacheIt)
            Cache[image] = result;

        return result;
    }

    private static IImage? Decode(byte[] bytes)
    {
        var head = Encoding.UTF8.GetString(bytes, 0, Math.Min(bytes.Length, 2048));

        if (head.Contains("<svg", StringComparison.OrdinalIgnoreCase))
        {
            var svg = Encoding.UTF8.GetString(bytes);
            return new SvgImage { Source = SvgSource.LoadFromSvg(svg) };
        }

        return new Bitmap(new MemoryStream(bytes));
    }

    private static byte[]? DecodeDataUrl(string dataUrl)
    {
        var comma = dataUrl.IndexOf(',');
        if (comma < 0) return null;

        var header = dataUrl[..comma];
        var payload = dataUrl[(comma + 1)..];

        if (header.Contains(";base64", StringComparison.OrdinalIgnoreCase))
            return Convert.FromBase64String(StripWhitespace(payload));

        return Encoding.UTF8.GetBytes(Uri.UnescapeDataString(payload));
    }

    private static byte[]? TryBase64(string text)
    {
        try { return Convert.FromBase64String(StripWhitespace(text)); }
        catch { return null; }
    }

    private static string StripWhitespace(string s) =>
        s.Replace("\n", "").Replace("\r", "").Replace(" ", "");
}
