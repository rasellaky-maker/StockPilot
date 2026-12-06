using System.Text.Json.Serialization;

namespace StockPilot.Desktop.Models;

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    [JsonIgnore] public string PassHash { get; set; } = "";
    [JsonIgnore] public string PassSalt { get; set; } = "";
    public string Email { get; set; } = "";
    public byte AvailableCoins { get; set; }
}