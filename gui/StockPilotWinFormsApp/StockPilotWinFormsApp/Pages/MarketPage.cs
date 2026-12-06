using System.Drawing;
using System.Globalization;
using System.Net;
using BO.Models;
using view;

namespace StockPilotWinFormsApp.Pages
{
    /// <summary>Market: coin list on the left, chart + buy/sell on the right (like Desktop v7).</summary>
    internal sealed class MarketPage : UserControl
    {
        private readonly WinFormView _view;
        private readonly User _user;

        private List<Coin> _allCoins = new();
        private Wallet? _wallet;
        private Coin? _selected;
        private string _range = "1h";
        private bool _suppressSelection;

        private readonly Dictionary<int, (string? Key, Image? Raw, Bitmap Badge)> _icons = new();

        // list side
        private readonly TextBox _search;
        private readonly DataGridView _grid = new();
        private readonly Label _listStatus;

        // detail side
        private readonly Panel _hint;
        private readonly Panel _detail;
        private readonly PictureBox _icon = new();
        private readonly Label _title, _price, _meta, _stats, _owned, _tradeStatus;
        private readonly PriceChartControl _chart = new();
        private readonly List<Button> _rangeButtons = new();
        private readonly ThemedButton _btnCandles, _btnLine;
        private readonly TextBox _qty;
        private readonly ThemedButton _buy, _sell;

        /// <summary>Raised after a successful buy or sell (the portfolio should refresh).</summary>
        public event EventHandler? TradeCompleted;

        public MarketPage(WinFormView view, User user)
        {
            _view = view;
            _user = user;

            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;

            // ---------------- left: search + list ----------------
            var left = new Panel { Dock = DockStyle.Left, Width = 420, BackColor = Theme.Bg, Padding = new Padding(0, 0, 16, 0) };

            Theme.StyleGrid(_grid);
            _grid.Dock = DockStyle.Fill;
            _grid.Columns.Add(new DataGridViewImageColumn
            {
                Name = "Icon",
                HeaderText = "",
                Width = 64,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                ImageLayout = DataGridViewImageCellLayout.Zoom
            });
            _grid.Columns.Add("Name", "COIN");
            _grid.Columns.Add("Price", "PRICE (EUR)");
            _grid.Columns.Add("Buyers", "BUYERS");
            _grid.SelectionChanged += async (s, e) => await OnGridSelectionChanged();

            _listStatus = Theme.MakeLabel("", 9F, FontStyle.Regular, Theme.Negative);
            _listStatus.AutoSize = false;
            _listStatus.Dock = DockStyle.Bottom;
            _listStatus.Height = 24;

            var top = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Theme.Bg };
            var searchInput = Theme.MakeInput(out _search, 290, "Search coin...");
            searchInput.Location = new Point(0, 0);
            _search.TextChanged += (s, e) => ApplyFilter();
            var refresh = Theme.MakeButton("Refresh", false, 110, 42);
            refresh.Location = new Point(300, 0);
            refresh.Click += async (s, e) =>
            {
                try { await RefreshAsync(); } catch (Exception ex) { _listStatus.Text = ex.Message; }
            };
            top.Controls.Add(searchInput);
            top.Controls.Add(refresh);

            left.Controls.Add(_grid);
            left.Controls.Add(_listStatus);
            left.Controls.Add(top);

            // ---------------- right: detail ----------------
            var right = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Card, Padding = new Padding(24) };

            _hint = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Card };
            var hintIcon = new PictureBox
            {
                Size = new Size(72, 72),
                SizeMode = PictureBoxSizeMode.Zoom,
                Image = Theme.DrawIcon(Theme.IconKind.Coins, Color.FromArgb(88, 99, 114), 144),
                BackColor = Theme.Card
            };
            var hintText = Theme.MakeLabel("Select a coin from the list to see its chart and trade.", 11F, FontStyle.Regular, Theme.TextMuted);
            _hint.Controls.Add(hintIcon);
            _hint.Controls.Add(hintText);
            _hint.Resize += (s, e) =>
            {
                hintIcon.Location = new Point((_hint.Width - hintIcon.Width) / 2, _hint.Height / 2 - hintIcon.Height - 6);
                hintText.Location = new Point((_hint.Width - hintText.Width) / 2, _hint.Height / 2 + 12);
            };

            _detail = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Card, Visible = false };

            // header
            var header = new Panel { Dock = DockStyle.Top, Height = 92, BackColor = Theme.Card };
            _icon.Size = new Size(56, 56);
            _icon.Location = new Point(0, 4);
            _icon.SizeMode = PictureBoxSizeMode.Zoom;
            _title = Theme.MakeLabel("", 17F, FontStyle.Bold, Theme.TextMain);
            _title.Location = new Point(70, 2);
            _price = Theme.MakeLabel("", 15F, FontStyle.Bold, Theme.Accent);
            _price.Location = new Point(70, 36);
            _meta = Theme.MakeLabel("", 9F, FontStyle.Regular, Theme.TextMuted);
            _meta.Location = new Point(70, 68);
            header.Controls.AddRange(new Control[] { _icon, _title, _price, _meta });

            // toolbar: ranges + chart type
            var toolbar = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = Theme.Card };
            int x = 0;
            foreach (var (text, tag) in new[] { ("1H", "1h"), ("24H", "24h"), ("7D", "7d"), ("30D", "30d") })
            {
                var b = Theme.MakeButton(text, false, 54, 32);
                b.Tag = tag;
                b.Location = new Point(x, 6);
                b.Click += async (s, e) => await OnRangeClicked(tag);
                Theme.SetToggle(b, tag == _range);
                toolbar.Controls.Add(b);
                _rangeButtons.Add(b);
                x += 60;
            }
            x += 24;
            _btnCandles = Theme.MakeButton("Candles", false, 84, 32);
            _btnCandles.Location = new Point(x, 6);
            _btnLine = Theme.MakeButton("Line", false, 64, 32);
            _btnLine.Location = new Point(x + 90, 6);
            Theme.SetToggle(_btnCandles, true);
            Theme.SetToggle(_btnLine, false);
            _btnCandles.Click += (s, e) => SetChartType(true);
            _btnLine.Click += (s, e) => SetChartType(false);
            toolbar.Controls.Add(_btnCandles);
            toolbar.Controls.Add(_btnLine);

            // low / high / change
            var statsPanel = new Panel { Dock = DockStyle.Top, Height = 28, BackColor = Theme.Card };
            _stats = Theme.MakeLabel("", 9.5F, FontStyle.Bold, Theme.TextMuted);
            _stats.Location = new Point(0, 4);
            statsPanel.Controls.Add(_stats);

            // trade
            var trade = new Panel { Dock = DockStyle.Bottom, Height = 132, BackColor = Theme.Card };
            _owned = Theme.MakeLabel("", 10F, FontStyle.Regular, Theme.TextMuted);
            _owned.Location = new Point(0, 10);
            var qtyLabel = Theme.MakeLabel("QUANTITY", 8.5F, FontStyle.Bold, Theme.TextMuted);
            qtyLabel.Location = new Point(0, 44);
            var qtyInput = Theme.MakeInput(out _qty, 150);
            qtyInput.Location = new Point(0, 66);
            _qty.Text = "1";
            _buy = Theme.MakeButton("Buy", true, 120, 42);
            _buy.Location = new Point(166, 66);
            _sell = Theme.MakeDangerButton("Sell", 120, 42);
            _sell.Location = new Point(296, 66);
            _buy.Click += async (s, e) => await TradeAsync(true);
            _sell.Click += async (s, e) => await TradeAsync(false);
            _tradeStatus = Theme.MakeLabel("", 9.5F, FontStyle.Regular, Theme.TextMuted);
            _tradeStatus.Location = new Point(0, 114);
            trade.Controls.AddRange(new Control[] { _owned, qtyLabel, qtyInput, _buy, _sell, _tradeStatus });

            _chart.Dock = DockStyle.Fill;

            // fill first, then the edge docks (the last one added is docked first = outermost)
            _detail.Controls.Add(_chart);
            _detail.Controls.Add(trade);
            _detail.Controls.Add(statsPanel);
            _detail.Controls.Add(toolbar);
            _detail.Controls.Add(header);

            right.Controls.Add(_detail);
            right.Controls.Add(_hint);

            Controls.Add(right);
            Controls.Add(left);
        }

        // ==============================
        // PUBLIC API
        // ==============================

        public async Task LoadAsync()
        {
            await LoadWalletAsync();
            await LoadMarketAsync(false);
        }

        public async Task RefreshAsync()
        {
            await LoadWalletAsync();
            await LoadMarketAsync(true);
            if (_selected != null)
                await LoadHistoryAsync();
        }

        public async Task SelectCoinByIdAsync(int coinId)
        {
            _search.Text = "";
            await LoadAsync();
            var coin = _allCoins.FirstOrDefault(c => c.Id == coinId);
            if (coin != null)
                await SelectCoinAsync(coin);
        }

        // ==============================
        // DATA
        // ==============================

        private async Task LoadWalletAsync()
        {
            var (status, wallet, _) = await _view.GetWalletAsync(_user.Id);
            if (status == HttpStatusCode.OK && wallet != null)
            {
                _wallet = wallet;
                UpdateOwned();
            }
        }

        private async Task LoadMarketAsync(bool silent)
        {
            var (status, coins, error) = await _view.GetAllCoinsAsync();

            if (status != HttpStatusCode.OK || coins == null)
            {
                if (!silent) _listStatus.Text = error ?? "Could not load the market.";
                return;
            }

            _listStatus.Text = "";
            await PrepareIconsAsync(coins);
            _allCoins = coins;

            if (_selected != null)
            {
                _selected = coins.FirstOrDefault(c => c.Id == _selected.Id) ?? _selected;
                UpdateDetail();
            }

            ApplyFilter();
        }

        private async Task PrepareIconsAsync(IEnumerable<Coin> coins)
        {
            var todo = coins.Where(c => !_icons.TryGetValue(c.Id, out var e) || e.Key != c.Image).ToList();
            if (todo.Count == 0) return;

            var loaded = await Task.WhenAll(todo.Select(async c => (Coin: c, Img: await CoinIcons.LoadAsync(c.Image))));
            foreach (var (coin, img) in loaded)
                _icons[coin.Id] = (coin.Image, img, CoinIcons.Badge(coin.Name, img, 32));
        }

        private Image BadgeFor(Coin c) =>
            _icons.TryGetValue(c.Id, out var e) ? e.Badge : CoinIcons.Badge(c.Name, null, 32);

        // ==============================
        // LIST
        // ==============================

        private void ApplyFilter()
        {
            string search = _search.Text.Trim();
            var list = string.IsNullOrEmpty(search)
                ? _allCoins
                : _allCoins.Where(c => c.Name.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();

            _suppressSelection = true;
            try
            {
                bool same = _grid.Rows.Count == list.Count;
                if (same)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (!(_grid.Rows[i].Tag is int id && id == list[i].Id)) { same = false; break; }
                    }
                }

                if (same)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        var row = _grid.Rows[i];
                        var c = list[i];
                        row.Cells[0].Value = BadgeFor(c);
                        row.Cells[1].Value = c.Name;
                        row.Cells[2].Value = c.Value.ToString("N2");
                        row.Cells[3].Value = c.NumberOfBuyers;
                    }
                }
                else
                {
                    _grid.Rows.Clear();
                    foreach (var c in list)
                    {
                        int idx = _grid.Rows.Add(BadgeFor(c), c.Name, c.Value.ToString("N2"), c.NumberOfBuyers);
                        _grid.Rows[idx].Tag = c.Id;
                    }

                    bool found = false;
                    if (_selected != null)
                    {
                        foreach (DataGridViewRow row in _grid.Rows)
                        {
                            if (row.Tag is int rid && rid == _selected.Id) { row.Selected = true; found = true; break; }
                        }
                    }
                    if (!found) _grid.ClearSelection();
                }
            }
            finally
            {
                _suppressSelection = false;
            }
        }

        private async Task OnGridSelectionChanged()
        {
            if (_suppressSelection) return;
            if (_grid.CurrentRow?.Tag is not int id) return;
            if (_selected?.Id == id) return;

            var coin = _allCoins.FirstOrDefault(c => c.Id == id);
            if (coin != null)
                await SelectCoinAsync(coin);
        }

        // ==============================
        // DETAIL
        // ==============================

        private async Task SelectCoinAsync(Coin coin)
        {
            _selected = coin;
            _chart.ShowMessage("Loading chart...");
            _stats.Text = "";
            _tradeStatus.ForeColor = Theme.TextMuted;
            _tradeStatus.Text = coin.UserId == _user.Id ? "You can't buy your own coin." : "";
            UpdateDetail();

            _suppressSelection = true;
            try
            {
                foreach (DataGridViewRow row in _grid.Rows)
                {
                    if (row.Tag is int rid && rid == coin.Id) { row.Selected = true; break; }
                }
            }
            finally { _suppressSelection = false; }

            await LoadHistoryAsync();
        }

        private void UpdateDetail()
        {
            if (_selected == null)
            {
                _detail.Visible = false;
                _hint.Visible = true;
                return;
            }

            var c = _selected;
            _hint.Visible = false;
            _detail.Visible = true;

            _title.Text = c.Name;
            _price.Text = Theme.Eur(c.Value);

            bool mine = c.UserId == _user.Id;
            _meta.Text = $"Buyers: {c.NumberOfBuyers}" + (mine ? "  ·  Created by you" : "");
            _buy.Enabled = !mine;

            _icons.TryGetValue(c.Id, out var entry);
            var old = _icon.Image;
            _icon.Image = CoinIcons.Badge(c.Name, entry.Raw, 56);
            old?.Dispose();

            UpdateOwned();
        }

        private void UpdateOwned()
        {
            if (_selected == null) return;

            decimal owned = _wallet?.UsersCoins
                .Where(uc => uc.Coin != null && uc.Coin.Id == _selected.Id)
                .Sum(uc => uc.Quantity) ?? 0m;

            _owned.Text = $"You own: {owned:0.####} {_selected.Name}   ({Theme.Eur(owned * _selected.Value)})";
            _sell.Enabled = owned > 0;
        }

        // ==============================
        // CHART
        // ==============================

        private async Task OnRangeClicked(string range)
        {
            _range = range;
            foreach (var b in _rangeButtons)
                Theme.SetToggle(b, (b.Tag as string) == range);
            await LoadHistoryAsync();
        }

        private void SetChartType(bool candles)
        {
            _chart.Candles = candles;
            Theme.SetToggle(_btnCandles, candles);
            Theme.SetToggle(_btnLine, !candles);
        }

        private async Task LoadHistoryAsync()
        {
            var coin = _selected;
            if (coin == null) return;

            string range = _range;
            var (status, points, error) = await _view.GetHistoryAsync(coin.Id, range);

            // the user may have switched coin or range while the request was running
            if (_selected?.Id != coin.Id || range != _range) return;

            if (status != HttpStatusCode.OK || points == null)
            {
                _chart.ShowMessage(string.IsNullOrWhiteSpace(error) ? "Chart not available." : error);
                _stats.Text = "";
                return;
            }

            _chart.SetData(points, range);
            UpdateStats();
        }

        private void UpdateStats()
        {
            if (_chart.Stats is not { } s)
            {
                _stats.Text = "";
                return;
            }

            _stats.Text = $"Low {s.Low:N2}     High {s.High:N2}     {(s.ChangePct >= 0 ? "▲ +" : "▼ ")}{s.ChangePct:N2} %";
            _stats.ForeColor = s.Up ? Theme.Accent : Theme.Negative;
        }

        // ==============================
        // TRADING
        // ==============================

        private async Task TradeAsync(bool buy)
        {
            var coin = _selected;
            if (coin == null) return;

            string text = _qty.Text.Trim().Replace(',', '.');
            if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var qty) || qty <= 0)
            {
                ShowTradeStatus("Enter a quantity greater than 0.", true);
                return;
            }

            _buy.Enabled = false;
            _sell.Enabled = false;
            try
            {
                if (buy)
                {
                    var (status, ok, error) = await _view.BuyAsync(_user.Id, coin.Id, qty);
                    if (status == HttpStatusCode.OK && ok)
                        ShowTradeStatus($"Bought {qty:0.####} {coin.Name}.", false);
                    else
                        ShowTradeStatus(string.IsNullOrWhiteSpace(error) ? "Purchase failed." : error, true);
                }
                else
                {
                    var (status, revenue, error) = await _view.SellAsync(_user.Id, coin.Id, qty);
                    if (status == HttpStatusCode.OK)
                        ShowTradeStatus($"Sold {qty:0.####} {coin.Name} for {Theme.Eur(revenue)}.", false);
                    else
                        ShowTradeStatus(string.IsNullOrWhiteSpace(error) ? "Sale failed." : error, true);
                }

                await LoadWalletAsync();
                await LoadMarketAsync(true);
                TradeCompleted?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                ShowTradeStatus("Error: " + ex.Message, true);
            }
            finally
            {
                _buy.Enabled = _selected?.UserId != _user.Id;
                UpdateOwned();
            }
        }

        private void ShowTradeStatus(string text, bool error)
        {
            _tradeStatus.Text = text;
            _tradeStatus.ForeColor = error ? Theme.Negative : Theme.Accent;
        }
    }
}
