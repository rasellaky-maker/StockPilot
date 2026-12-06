using Avalonia.Media;

namespace StockPilot.Desktop.Models;

/// <summary>One card in the Portfolio page.</summary>
public class PortfolioItem
{
    public int CoinId { get; init; }
    public string Name { get; init; } = "";
    public decimal Quantity { get; init; }
    public decimal Price { get; init; }
    public IImage? Icon { get; init; }

    public decimal Total => Quantity * Price;

    public string QuantityText => $"{Quantity:0.####} × {Price:N2} €";
    public string TotalText => $"{Total:N2} €";

    public bool HasIcon => Icon != null;
    public bool NoIcon => Icon == null;
    public string Initial => string.IsNullOrWhiteSpace(Name) ? "?" : Name.Trim()[0].ToString().ToUpperInvariant();
}
