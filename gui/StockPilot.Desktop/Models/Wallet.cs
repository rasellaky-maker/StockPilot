using System.Collections.Generic;

namespace StockPilot.Desktop.Models;

public class Wallet
{
    public int Id { get; set; }
    public User User { get; set; } = new();
    public decimal Balance { get; set; }
    public List<UsersCoins> UsersCoins { get; set; } = new();
}
