using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using StockPilot.Desktop.Models;
using StockPilot.Desktop.Services;

namespace StockPilot.Desktop.Views;

public partial class DashboardWindow : Window
{
    private static readonly IBrush Green = new SolidColorBrush(Color.Parse("#B6FA64"));
    private static readonly IBrush Red = new SolidColorBrush(Color.Parse("#F08A7E"));

    private readonly User _user = new();
    private readonly SepClient _client = new("https://stockpilott.runasp.net/");
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(10) };

    private List<Coin> _allCoins = new();
    private Wallet? _wallet;
    private Coin? _selectedCoin;
    private string _range = "1h";
    private List<PricePoint> _history = new();
    private double _chartZoom = 1.0;
    private const double MinChartZoom = 1.0;
    private const double MaxChartZoom = 16.0;
    private Window? _chartFullscreenWindow;
    private bool _suppressSelection;
    private bool _ticking;

    // Нужен Avalonia (XAML-компилятор и превью)
    public DashboardWindow()
    {
        InitializeComponent();
    }

    public DashboardWindow(User user) : this()
    {
        _user = user;

        UsernameText.Text = user.Username;
        AvatarLetter.Text = string.IsNullOrEmpty(user.Username)
            ? "?"
            : user.Username[0].ToString().ToUpperInvariant();

        ChartCanvas.SizeChanged += (_, _) => DrawChart();
        ChartCanvas.PointerTouchPadGestureMagnify += ChartCanvas_PointerTouchPadGestureMagnify;

        SearchBox.TextChanged += (_, _) => ApplyFilter();

        _timer.Tick += Timer_Tick;
        Opened += async (_, _) =>
        {
            _timer.Start();
            await LoadPortfolioAsync();
        };
        Closed += (_, _) => _timer.Stop();
    }

    // ------------------------------------------------------------------
    // Navigation
    // ------------------------------------------------------------------

    private void SetActiveNav(Button active)
    {
        foreach (var btn in new[] { BtnPortfolio, BtnMarket, BtnCreateCoin, BtnMyCoins })
            btn.Classes.Remove("active");
        active.Classes.Add("active");
    }

    private void ShowPage(string page)
    {
        PagePortfolio.IsVisible = page == "portfolio";
        PageMarket.IsVisible = page == "market";
        PageCreateCoin.IsVisible = page == "create";
        PageMyCoins.IsVisible = page == "mycoins";
        StatusText.Text = "";

        PageTitle.Text = page switch
        {
            "portfolio" => "Portfolio",
            "market" => "Market",
            "create" => "Create Coin",
            "mycoins" => "My Coins",
            _ => "StockPilot"
        };
    }

    private async void Portfolio_Click(object? sender, RoutedEventArgs e)
    {
        SetActiveNav(BtnPortfolio);
        ShowPage("portfolio");
        await LoadPortfolioAsync();
    }

    private async void Market_Click(object? sender, RoutedEventArgs e)
    {
        SetActiveNav(BtnMarket);
        ShowPage("market");
        if (_wallet == null)
            await LoadPortfolioAsync();
        await LoadMarketAsync();
    }

    private void CreateCoin_Click(object? sender, RoutedEventArgs e)
    {
        SetActiveNav(BtnCreateCoin);
        ShowPage("create");
        CreateStatus.Text = "";
        AvailableText.Text = $"Coin slots left: {_user.AvailableCoins}";
    }

    private async void MyCoins_Click(object? sender, RoutedEventArgs e)
    {
        SetActiveNav(BtnMyCoins);
        ShowPage("mycoins");
        await LoadMyCoinsAsync();
    }

    private void Logout_Click(object? sender, RoutedEventArgs e)
    {
        _timer.Stop();
        var login = new MainWindow();
        login.Show();
        Close();
    }

    private async void Refresh_Click(object? sender, RoutedEventArgs e)
    {
        if (PageMarket.IsVisible)
        {
            await LoadMarketAsync();
            if (_selectedCoin != null)
                await LoadHistoryAsync();
        }
        else if (PageMyCoins.IsVisible)
            await LoadMyCoinsAsync();
        else
            await LoadPortfolioAsync();
    }

    /// <summary>Click on a portfolio card: jump to the market with that coin selected.</summary>
    private async void OpenCoin_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: int coinId })
            return;

        SetActiveNav(BtnMarket);
        ShowPage("market");
        SearchBox.Text = "";
        await LoadMarketAsync();

        var coin = _allCoins.FirstOrDefault(c => c.Id == coinId);
        if (coin != null)
            await SelectCoinAsync(coin);
    }

    // Live updates: prices change on the server every few seconds
    private async void Timer_Tick(object? sender, EventArgs e)
    {
        if (_ticking) return;
        _ticking = true;
        try
        {
            if (PageMarket.IsVisible)
            {
                await LoadMarketAsync();
                if (_selectedCoin != null)
                    await LoadHistoryAsync();
            }
            else if (PagePortfolio.IsVisible)
            {
                await LoadPortfolioAsync();
            }
        }
        finally
        {
            _ticking = false;
        }
    }

    // ------------------------------------------------------------------
    // Coin icons
    // ------------------------------------------------------------------

    /// <summary>Decodes the image of every coin (cached) so the lists can show it.</summary>
    private static async Task PrepareIconsAsync(IEnumerable<Coin?> coins)
    {
        foreach (var coin in coins)
        {
            if (coin == null) continue;
            coin.Icon = await CoinImageLoader.GetAsync(coin.Image, coin.Name);
        }
    }

    // ------------------------------------------------------------------
    // Portfolio
    // ------------------------------------------------------------------

    private async Task LoadPortfolioAsync()
    {
        try
        {
            var (status, wallet, error) = await _client.GetWalletAsync(_user.Id);

            if (status != HttpStatusCode.OK || wallet == null)
            {
                PortfolioEmpty.Text = error ?? "Could not load your portfolio.";
                PortfolioEmptyBox.IsVisible = true;
                PortfolioTotalText.Text = "0,00 €";
                BalanceText.Text = "—";
                CashText.Text = "—";
                CoinCountText.Text = "—";
                AssetsList.ItemsSource = null;
                return;
            }

            await PrepareIconsAsync(wallet.UsersCoins.Select(uc => (Coin?)uc.Coin));

            _wallet = wallet;
            BalanceText.Text = $"{wallet.Balance:N2} €";
            CashText.Text = BalanceText.Text;
            StatusText.Text = "";

            var items = wallet.UsersCoins
                .Where(uc => uc.Coin != null && uc.Quantity > 0)
                .Select(uc => new PortfolioItem
                {
                    CoinId = uc.Coin.Id,
                    Name = uc.Coin.Name,
                    Quantity = uc.Quantity,
                    Price = uc.Coin.Value,
                    Icon = uc.Coin.Icon
                })
                .OrderByDescending(i => i.Total)
                .ToList();

            CoinCountText.Text = items.Count.ToString();

            if (items.Count == 0)
            {
                PortfolioEmpty.Text = "You don't own any coins yet. Open the market to buy your first one.";
                PortfolioEmptyBox.IsVisible = true;
                PortfolioTotalText.Text = "0,00 €";
                AssetsList.ItemsSource = null;
            }
            else
            {
                PortfolioEmptyBox.IsVisible = false;
                PortfolioTotalText.Text = $"{items.Sum(i => i.Total):N2} €";
                AssetsList.ItemsSource = items;
            }

            if (_selectedCoin != null)
                UpdateOwnedText();
        }
        catch (Exception ex)
        {
            StatusText.Text = "Error: " + ex.Message;
        }
    }

    // ------------------------------------------------------------------
    // Market
    // ------------------------------------------------------------------

    private async Task LoadMarketAsync()
    {
        try
        {
            var (status, coins, error) = await _client.GetAllCoinsAsync();

            if (status != HttpStatusCode.OK || coins == null)
            {
                StatusText.Text = error ?? "Could not load market.";
                return;
            }

            await PrepareIconsAsync(coins);

            StatusText.Text = "";
            _allCoins = coins;

            if (_selectedCoin != null)
            {
                _selectedCoin = _allCoins.FirstOrDefault(c => c.Id == _selectedCoin.Id) ?? _selectedCoin;
                UpdateCoinDetail();
            }

            ApplyFilter();
        }
        catch (Exception ex)
        {
            StatusText.Text = "Error: " + ex.Message;
        }
    }

    private void ApplyFilter()
    {
        var search = SearchBox.Text?.Trim() ?? "";

        var list = string.IsNullOrWhiteSpace(search)
            ? _allCoins
            : _allCoins
                .Where(c => c.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
                .ToList();

        // Re-assigning ItemsSource clears the selection, so restore it silently
        _suppressSelection = true;
        try
        {
            MarketGrid.ItemsSource = list;
            if (_selectedCoin != null)
                MarketGrid.SelectedItem = list.FirstOrDefault(c => c.Id == _selectedCoin.Id);
        }
        finally
        {
            _suppressSelection = false;
        }
    }

    private async void MarketGrid_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelection) return;
        if (MarketGrid.SelectedItem is Coin coin)
            await SelectCoinAsync(coin);
    }

    private async Task SelectCoinAsync(Coin coin)
    {
        _selectedCoin = coin;
        _chartZoom = MinChartZoom;
        TradeStatus.Text = "";
        _history = new List<PricePoint>();
        UpdateCoinDetail();
        DrawChart();

        _suppressSelection = true;
        try { MarketGrid.SelectedItem = coin; }
        finally { _suppressSelection = false; }

        await LoadHistoryAsync();
    }

    private void UpdateCoinDetail()
    {
        if (_selectedCoin == null)
        {
            CoinDetail.IsVisible = false;
            SelectCoinHint.IsVisible = true;
            return;
        }

        var coin = _selectedCoin;
        SelectCoinHint.IsVisible = false;
        CoinDetail.IsVisible = true;

        CoinTitle.Text = coin.Name;
        CoinIconImage.Source = coin.Icon;
        CoinIconImage.IsVisible = coin.HasIcon;
        CoinIconLetter.Text = coin.Initial;
        CoinIconLetter.IsVisible = coin.NoIcon;
        CoinPrice.Text = $"{coin.Value:N2} €";

        var isMine = coin.UserId == _user.Id;
        CoinMeta.Text = $"Buyers: {coin.NumberOfBuyers}" + (isMine ? " · Created by you" : "");

        BtnBuy.IsEnabled = !isMine;
        if (isMine)
            TradeStatus.Text = "You can't buy your own coin.";

        UpdateOwnedText();
    }

    private void UpdateOwnedText()
    {
        if (_selectedCoin == null) return;

        var owned = _wallet?.UsersCoins
            .Where(uc => uc.Coin?.Id == _selectedCoin.Id)
            .Sum(uc => uc.Quantity) ?? 0m;

        OwnedText.Text = $"You own: {owned:0.####} {_selectedCoin.Name}";
        BtnSell.IsEnabled = owned > 0;
    }

    // ------------------------------------------------------------------
    // Price chart
    // ------------------------------------------------------------------

    private async void Range_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string range })
            return;

        _range = range;
        _chartZoom = MinChartZoom;
        foreach (var btn in RangeButtons.Children.OfType<Button>())
            btn.Classes.Set("active", (btn.Tag as string) == range);

        await LoadHistoryAsync();
    }

    private async Task LoadHistoryAsync()
    {
        var coin = _selectedCoin;
        if (coin == null) return;

        var range = _range;
        var (status, points, error) = await _client.GetHistoryAsync(coin.Id, range);

        // The user may have switched coin or range while the request was running
        if (coin != _selectedCoin && coin.Id != _selectedCoin?.Id) return;
        if (range != _range) return;

        if (status != HttpStatusCode.OK || points == null)
        {
            _history = new List<PricePoint>();
            ChartEmpty.Text = error ?? "Chart not available.";
            DrawChart();
            return;
        }

        _history = points.OrderBy(p => p.Time).ToList();
        ChartEmpty.Text = "No price data for this range yet.";
        DrawChart();
    }

    private bool _candles = true;

    private readonly record struct Candle(int Index, double Open, double High, double Low, double Close);

    private void ChartType_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string type })
            return;

        _candles = type == "candles";
        foreach (var btn in ChartTypeButtons.Children.OfType<Button>())
            btn.Classes.Set("active", (btn.Tag as string) == type);

        DrawChart();
    }

    /// <summary>Groups the price points into n equal time buckets (open/high/low/close).</summary>
    private List<Candle> BuildCandles(int n, IReadOnlyList<PricePoint> source)
    {
        var t0 = source[0].Time;
        var span = (source[^1].Time - t0).TotalSeconds;
        if (span <= 0) span = 1;

        var buckets = new List<double>?[n];
        foreach (var p in source)
        {
            var idx = (int)Math.Min(n - 1, Math.Floor((p.Time - t0).TotalSeconds / span * n));
            (buckets[idx] ??= new List<double>()).Add((double)p.Price);
        }

        var result = new List<Candle>();
        for (var i = 0; i < n; i++)
        {
            var b = buckets[i];
            if (b == null || b.Count == 0) continue;
            result.Add(new Candle(i, b[0], b.Max(), b.Min(), b[^1]));
        }
        return result;
    }

    private static DateTime ToLocal(DateTime t) =>
        t.Kind == DateTimeKind.Local ? t : DateTime.SpecifyKind(t, DateTimeKind.Utc).ToLocalTime();

    private void ChartCanvas_PointerWheelChanged(object? sender, Avalonia.Input.PointerWheelEventArgs e)
    {
        if (_history.Count < 2 || Math.Abs(e.Delta.Y) < 0.001)
            return;

        // Mouse wheel: up zooms in, down zooms out.
        ApplyChartZoom(e.Delta.Y > 0 ? 1.25 : 1.0 / 1.25);
        e.Handled = true;
    }

    private void ChartCanvas_PointerTouchPadGestureMagnify(object? sender, Avalonia.Input.PointerDeltaEventArgs e)
    {
        var magnificationDelta = e.Delta.Y;
        if (_history.Count < 2 || !double.IsFinite(magnificationDelta) ||
            Math.Abs(magnificationDelta) < 0.0001)
            return;

        // macOS reports trackpad magnification as a small delta.
        // Convert it to a multiplicative factor for smooth zoom in both directions.
        var factor = Math.Exp(magnificationDelta);
        ApplyChartZoom(Math.Clamp(factor, 0.8, 1.25));
        e.Handled = true;
    }

    private void ApplyChartZoom(double factor)
    {
        _chartZoom = Math.Clamp(_chartZoom * factor, MinChartZoom, MaxChartZoom);
        DrawChart();
    }

    private void ChartFullscreen_Click(object? sender, RoutedEventArgs e)
    {
        if (_chartFullscreenWindow is not null)
        {
            _chartFullscreenWindow.Activate();
            return;
        }

        // Move the existing chart controls to a dedicated fullscreen window.
        // This keeps the same live chart instance and data; nothing is duplicated.
        ChartHostGrid.Children.Remove(ChartCanvas);
        ChartHostGrid.Children.Remove(ChartEmpty);

        var fullscreenChart = new Grid { Background = new SolidColorBrush(Color.Parse("#080B10")) };
        fullscreenChart.Children.Add(ChartCanvas);
        fullscreenChart.Children.Add(ChartEmpty);

        var toolbar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Margin = new Thickness(18, 12)
        };
        toolbar.Children.Add(new TextBlock
        {
            Text = "StockPilot  ·  Scroll or pinch to zoom  ·  Esc to exit",
            Foreground = new SolidColorBrush(Color.Parse("#8C98A9")),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            FontSize = 13
        });

        var closeButton = new Button
        {
            Content = "Exit fullscreen  ✕",
            Background = new SolidColorBrush(Color.Parse("#1A222D")),
            Foreground = new SolidColorBrush(Color.Parse("#F1F5F9")),
            Padding = new Thickness(14, 8),
            CornerRadius = new CornerRadius(8)
        };
        closeButton.Click += (_, _) => _chartFullscreenWindow?.Close();
        Grid.SetColumn(closeButton, 1);
        toolbar.Children.Add(closeButton);

        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        root.Children.Add(toolbar);

        var chartBorder = new Border
        {
            Margin = new Thickness(18, 0, 18, 18),
            Background = new SolidColorBrush(Color.Parse("#080B10")),
            BorderBrush = new SolidColorBrush(Color.Parse("#1B2430")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            ClipToBounds = true,
            Child = fullscreenChart
        };
        Grid.SetRow(chartBorder, 1);
        root.Children.Add(chartBorder);

        var fullscreenWindow = new Window
        {
            Title = "StockPilot — Chart",
            Background = new SolidColorBrush(Color.Parse("#080B10")),
            Content = root,
            WindowState = WindowState.FullScreen
        };

        _chartFullscreenWindow = fullscreenWindow;
        fullscreenWindow.KeyDown += (_, args) =>
        {
            if (args.Key == Key.Escape)
                fullscreenWindow.Close();
        };
        fullscreenWindow.Closed += (_, _) =>
        {
            fullscreenChart.Children.Remove(ChartCanvas);
            fullscreenChart.Children.Remove(ChartEmpty);
            ChartHostGrid.Children.Add(ChartCanvas);
            ChartHostGrid.Children.Add(ChartEmpty);
            _chartFullscreenWindow = null;
            DrawChart();
        };

        fullscreenWindow.Show(this);
        DrawChart();
    }

    private void DrawChart()
    {
        ChartGrid.Data = null;
        ChartArea.Data = null;
        ChartLine.Data = null;
        CandleUp.Data = null;
        CandleDown.Data = null;

        var w = ChartCanvas.Bounds.Width;
        var h = ChartCanvas.Bounds.Height;

        if (_history.Count < 2 || w < 10 || h < 10)
        {
            ChartEmpty.IsVisible = true;
            ChartLow.Text = ChartHigh.Text = ChartChange.Text = "";
            ChartTimeStart.Text = ChartTimeMid.Text = ChartTimeEnd.Text = "";
            return;
        }

        ChartEmpty.IsVisible = false;

        var inv = CultureInfo.InvariantCulture;
        string F(double v) => v.ToString("F1", inv);

        var visibleCount = Math.Clamp(
            (int)Math.Ceiling(_history.Count / _chartZoom),
            2,
            _history.Count);
        var visibleHistory = _history.Skip(_history.Count - visibleCount).ToList();

        var prices = visibleHistory.Select(p => (double)p.Price).ToList();
        var first = prices[0];
        var last = prices[^1];
        var up = last >= first;

        // Candles and line use the same zoomed time window.
        var candleCount = (int)Math.Clamp(w / 9, 12, 60);
        var candles = _candles ? BuildCandles(candleCount, visibleHistory) : new List<Candle>();

        var min = _candles && candles.Count > 0 ? candles.Min(x => x.Low) : prices.Min();
        var max = _candles && candles.Count > 0 ? candles.Max(x => x.High) : prices.Max();
        var span = max - min;
        if (span < 1e-9)
        {
            min -= 0.5;
            span = 1;
        }

        const double pad = 12;
        double X(int i) => i * w / (prices.Count - 1);
        double Y(double p) => pad + (h - 2 * pad) * (1 - (p - min) / span);

        // horizontal grid lines
        var grid = new StringBuilder();
        for (var k = 0; k < 4; k++)
        {
            var y = F(pad + (h - 2 * pad) * k / 3.0);
            grid.Append($"M 0,{y} L {F(w)},{y} ");
        }
        ChartGrid.Data = Geometry.Parse(grid.ToString());

        if (_candles && candles.Count > 0)
        {
            var slot = w / candleCount;
            var half = Math.Max(1.5, slot * 0.34);
            var upPath = new StringBuilder();
            var downPath = new StringBuilder();

            foreach (var c in candles)
            {
                var xc = (c.Index + 0.5) * slot;
                var yHigh = Y(c.High);
                var yLow = Y(c.Low);
                var top = Math.Min(Y(c.Open), Y(c.Close));
                var bottom = Math.Max(Y(c.Open), Y(c.Close));
                if (bottom - top < 1.5) bottom = top + 1.5; // doji: keep it visible

                var sb = c.Close >= c.Open ? upPath : downPath;
                sb.Append($"M {F(xc)},{F(yHigh)} L {F(xc)},{F(yLow)} ");
                sb.Append($"M {F(xc - half)},{F(top)} L {F(xc + half)},{F(top)} L {F(xc + half)},{F(bottom)} L {F(xc - half)},{F(bottom)} Z ");
            }

            if (upPath.Length > 0) CandleUp.Data = Geometry.Parse(upPath.ToString());
            if (downPath.Length > 0) CandleDown.Data = Geometry.Parse(downPath.ToString());
        }
        else
        {
            var line = new StringBuilder();
            for (var i = 0; i < prices.Count; i++)
                line.Append(i == 0 ? "M " : " L ").Append(F(X(i))).Append(',').Append(F(Y(prices[i])));

            var color = Color.Parse(up ? "#B6FA64" : "#F08A7E");
            ChartLine.Data = Geometry.Parse(line.ToString());
            ChartLine.Stroke = new SolidColorBrush(color);
            ChartArea.Data = Geometry.Parse($"{line} L {F(w)},{F(h)} L 0,{F(h)} Z");
            ChartArea.Fill = new SolidColorBrush(color, 0.12);
        }

        // time axis
        var t0 = ToLocal(visibleHistory[0].Time);
        var t1 = ToLocal(visibleHistory[^1].Time);
        var fmt = _range is "1h" or "24h" ? "HH:mm" : "dd.MM";
        ChartTimeStart.Text = t0.ToString(fmt, inv);
        ChartTimeMid.Text = (t0 + (t1 - t0) / 2).ToString(fmt, inv);
        ChartTimeEnd.Text = t1.ToString(fmt, inv);

        var pct = first == 0 ? 0 : (last - first) / first * 100;
        ChartLow.Text = $"Low {prices.Min():N2}";
        ChartHigh.Text = $"High {prices.Max():N2}";
        ChartChange.Text = $"{(pct >= 0 ? "▲ +" : "▼ ")}{pct:N2} %";
        ChartChange.Foreground = up ? Green : Red;
    }

    // ------------------------------------------------------------------
    // Trading
    // ------------------------------------------------------------------

    private void Buy_Click(object? sender, RoutedEventArgs e) => _ = TradeAsync(buy: true);

    private void Sell_Click(object? sender, RoutedEventArgs e) => _ = TradeAsync(buy: false);

    private async Task TradeAsync(bool buy)
    {
        var coin = _selectedCoin;
        if (coin == null) return;

        var qtyText = (QtyBox.Text ?? "").Trim().Replace(',', '.');
        if (!decimal.TryParse(qtyText, NumberStyles.Number, CultureInfo.InvariantCulture, out var qty) || qty <= 0)
        {
            ShowTradeStatus("Enter a quantity greater than 0.", error: true);
            return;
        }

        BtnBuy.IsEnabled = false;
        BtnSell.IsEnabled = false;
        try
        {
            if (buy)
            {
                var (status, ok, error) = await _client.BuyAsync(_user.Id, coin.Id, qty);
                if (status == HttpStatusCode.OK && ok)
                    ShowTradeStatus($"Bought {qty:0.####} {coin.Name}.", error: false);
                else
                    ShowTradeStatus(error ?? "Purchase failed.", error: true);
            }
            else
            {
                var (status, revenue, error) = await _client.SellAsync(_user.Id, coin.Id, qty);
                if (status == HttpStatusCode.OK)
                    ShowTradeStatus($"Sold {qty:0.####} {coin.Name} for {revenue:N2} €.", error: false);
                else
                    ShowTradeStatus(error ?? "Sale failed.", error: true);
            }

            await LoadPortfolioAsync();
            await LoadMarketAsync();
        }
        finally
        {
            BtnBuy.IsEnabled = _selectedCoin?.UserId != _user.Id;
            UpdateOwnedText();
        }
    }

    private void ShowTradeStatus(string text, bool error)
    {
        TradeStatus.Text = text;
        TradeStatus.Foreground = error ? Red : Green;
    }

    // ------------------------------------------------------------------
    // My coins / create coin
    // ------------------------------------------------------------------

    private async Task LoadMyCoinsAsync()
    {
        try
        {
            var (status, coins, error) = await _client.GetCreatedCoinsAsync(_user.Id);

            if (status != HttpStatusCode.OK || coins == null)
            {
                StatusText.Text = error ?? "Could not load your coins.";
                MyCoinsGrid.ItemsSource = null;
                return;
            }

            await PrepareIconsAsync(coins);

            StatusText.Text = "";
            MyCoinsGrid.ItemsSource = coins;
            MyCoinsEmpty.IsVisible = coins.Count == 0;
        }
        catch (Exception ex)
        {
            StatusText.Text = "Error: " + ex.Message;
        }
    }

    private async void CreateCoinSubmit_Click(object? sender, RoutedEventArgs e)
    {
        var name = (NewCoinName.Text ?? "").Trim();
        var priceText = (NewCoinPrice.Text ?? "").Trim().Replace(',', '.');
        var image = (NewCoinImage.Text ?? "").Trim();

        if (name.Length == 0)
        {
            ShowCreateStatus("Please enter a name.", error: true);
            return;
        }

        if (!decimal.TryParse(priceText, NumberStyles.Number, CultureInfo.InvariantCulture, out var price) || price <= 0)
        {
            ShowCreateStatus("Start price must be greater than 0.", error: true);
            return;
        }

        BtnCreateSubmit.IsEnabled = false;
        try
        {
            var (status, coin, error) = await _client.CreateCoinAsync(
                _user.Id, name, price, image.Length == 0 ? null : image);

            if (status == HttpStatusCode.OK && coin != null)
            {
                if (_user.AvailableCoins > 0)
                    _user.AvailableCoins--;

                AvailableText.Text = $"Coin slots left: {_user.AvailableCoins}";
                ShowCreateStatus($"Coin \"{coin.Name}\" created.", error: false);
                NewCoinName.Text = NewCoinPrice.Text = NewCoinImage.Text = "";
            }
            else
            {
                ShowCreateStatus(error ?? "Could not create the coin.", error: true);
            }
        }
        finally
        {
            BtnCreateSubmit.IsEnabled = true;
        }
    }

    private void ShowCreateStatus(string text, bool error)
    {
        CreateStatus.Text = text;
        CreateStatus.Foreground = error ? Red : Green;
    }
}
