using System.Text.Json.Serialization;
using Avalonia.Media;

namespace StockPilot.Desktop.Models;

public class Coin
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public decimal Value { get; set; }
    public int NumberOfBuyers { get; set; }
    public string? Image { get; set; }
    public int? UserId { get; set; }

    // ---- UI helpers (not part of the API) ----

    /// <summary>Decoded coin image (set by CoinImageLoader), null when the coin has no usable image.</summary>
    [JsonIgnore] public IImage? Icon { get; set; }
    [JsonIgnore] public bool HasIcon => Icon != null;
    [JsonIgnore] public bool NoIcon => Icon == null;

    /// <summary>First letter of the name, shown when there is no image.</summary>
    [JsonIgnore]
    public string Initial => string.IsNullOrWhiteSpace(Name) ? "?" : Name.Trim()[0].ToString().ToUpperInvariant();
}
