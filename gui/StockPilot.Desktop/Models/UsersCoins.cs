using System;

namespace StockPilot.Desktop.Models;

public class UsersCoins
{
    public int Id { get; set; }
    public User User { get; set; } = new();
    public Coin Coin { get; set; } = new();
    public decimal Quantity { get; set; }
    public DateTime AcquisitionDate { get; set; }
}