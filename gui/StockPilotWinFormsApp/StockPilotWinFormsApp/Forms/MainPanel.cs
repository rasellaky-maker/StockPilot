using BO.Models;
using StockPilotWinFormsApp.Pages;
using view;
using view.Mapps;

namespace StockPilotWinFormsApp.Forms
{
    public partial class MainPanel : Form
    {
        private bool isClosing = false;
        private bool isLogOut = false;

        private readonly User _user;
        private readonly WinFormView _view;
        private readonly MarketPage _market;
        private readonly CreateCoinPage _create;
        private readonly MyCoinsPage _myCoins;

        private readonly TabPage _tabCreate = new();
        private readonly TabPage _tabMyCoins = new();

        private readonly List<(Button Button, PictureBox Icon)> _nav = new();
        private readonly string[] _titles = { "Portfolio", "Market", "Create Coin", "My Coins" };

        private Label _tilePortfolio = null!;
        private Label _tileCash = null!;
        private Label _tileCoins = null!;

        private readonly System.Windows.Forms.Timer _refreshTimer =
            new() { Interval = 5000 };

        private bool _refreshing;

        public MainPanel(User user)
        {
            InitializeComponent();

            _user = user;

            _view = new WinFormView(
                "https://stockpilott.runasp.net/",
                labelFehler
            );

            _view.localUser = user;
            _view.CoinSelected += OnPortfolioCoinSelected;
            _view.WalletLoaded += OnWalletLoaded;

            // USER INFORMATION
            labelUserName.Text = user.Username;

            labelUserAvatar.Text = user.Username.Length > 0
                ? user.Username.Substring(0, 1).ToUpper()
                : "?";

            // FORM EVENTS
            FormClosing -= MainPanel_FormClosing;
            FormClosing += MainPanel_FormClosing;

            buttonLogout.Click -= buttonLogout_Click;
            buttonLogout.Click += buttonLogout_Click;

            // LOGOUT ICON: PictureBox lives inside the Logout button
            buttonLogout.Controls.Add(pictureBoxLogout);

            pictureBoxLogout.Location = new Point(0, 0);
            pictureBoxLogout.Size = new Size(44, 46);
            pictureBoxLogout.SizeMode = PictureBoxSizeMode.Zoom;
            pictureBoxLogout.Image = Theme.DrawIcon(Theme.IconKind.Logout, Theme.Negative);
            pictureBoxLogout.BackColor = Color.Transparent;
            pictureBoxLogout.Cursor = Cursors.Hand;
            pictureBoxLogout.BringToFront();
            pictureBoxLogout.Click += buttonLogout_Click;

            // ==============================
            // PAGES
            // ==============================

            // the old market grid is replaced by MarketPage
            tabMarket.Controls.Remove(dataGridMarket);
            tabMarket.Controls.Remove(panelMarketTop);
            dataGridMarket.Dispose();
            panelMarketTop.Dispose();

            _market = new MarketPage(_view, user);
            tabMarket.Controls.Add(_market);
            _market.TradeCompleted += async (s, e) =>
            {
                try { await RefreshPortfolioAsync(true); } catch { }
            };

            _create = new CreateCoinPage(_view, user);
            _myCoins = new MyCoinsPage(_view, user);
            AddTab(_tabCreate, "Create Coin", _create);
            AddTab(_tabMyCoins, "My Coins", _myCoins);

            BuildPortfolioSummary();

            // ==============================
            // NAVIGATION
            // ==============================

            _nav.Add((buttonPortfolio, pictureBoxPortfolio));
            _nav.Add((buttonMarket, pictureBoxMarket));
            _nav.Add(AddNavButton("Create Coin", 224, Theme.IconKind.Plus));
            _nav.Add(AddNavButton("My Coins", 276, Theme.IconKind.Coins));

            for (int i = 0; i < _nav.Count; i++)
            {
                int index = i;
                var (btn, pic) = _nav[i];

                btn.Click += async (s, e) => await NavigateAsync(index);
                pic.Click += (s, e) => btn.PerformClick();
                pic.Cursor = Cursors.Hand;

                btn.MouseEnter += (s, e) => pic.BackColor = btn.FlatAppearance.MouseOverBackColor;
                btn.MouseLeave += (s, e) => pic.BackColor = btn.BackColor;
                pic.MouseEnter += (s, e) => pic.BackColor = btn.FlatAppearance.MouseOverBackColor;
                pic.MouseLeave += (s, e) => pic.BackColor = btn.BackColor;
            }

            ShowTab(0);

            // ==============================
            // INITIAL DATA + AUTO REFRESH
            // ==============================

            Shown += async (s, e) =>
            {
                try { await RefreshPortfolioAsync(false); } catch { }
                _refreshTimer.Start();
            };

            _refreshTimer.Tick += async (s, e) => await TickAsync();

            FormClosed += (s, e) =>
            {
                _refreshTimer.Stop();
                _refreshTimer.Dispose();
            };
        }

        // ==============================
        // BUILD UI
        // ==============================

        private void AddTab(TabPage tab, string text, Control page)
        {
            tab.Text = text;
            tab.BackColor = Theme.Bg;
            tab.Padding = new Padding(24);
            tab.Controls.Add(page);
            tabController.TabPages.Add(tab);
        }

        private (Button, PictureBox) AddNavButton(string text, int y, Theme.IconKind icon)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(16, y),
                Size = new Size(208, 46),
                BackColor = Theme.SidebarBg,
                ForeColor = Theme.TextMuted,
                Cursor = Cursors.Hand,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                Padding = new Padding(45, 0, 0, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                UseVisualStyleBackColor = false
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(23, 41, 26);
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(20, 29, 35);

            var pic = new PictureBox
            {
                Location = new Point(16, y),
                Size = new Size(44, 46),
                Padding = new Padding(5),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Theme.SidebarBg,
                Image = Theme.DrawIcon(icon, Theme.Accent),
                TabStop = false
            };

            panelSidebar.Controls.Add(btn);
            panelSidebar.Controls.Add(pic);
            pic.BringToFront();

            return (btn, pic);
        }

        private void BuildPortfolioSummary()
        {
            var strip = new Panel { Dock = DockStyle.Top, Height = 108, BackColor = Theme.Bg };

            strip.Controls.Add(MakeTile(0, "PORTFOLIO VALUE", out _tilePortfolio));
            strip.Controls.Add(MakeTile(276, "CASH BALANCE", out _tileCash));
            strip.Controls.Add(MakeTile(552, "COINS OWNED", out _tileCoins));

            // added last = docked first = stays above the coin cards
            tabPortfolio.Controls.Add(strip);
        }

        private static Panel MakeTile(int x, string caption, out Label value)
        {
            var tile = new Panel
            {
                Location = new Point(x, 0),
                Size = new Size(260, 88),
                BackColor = Theme.Card
            };

            var cap = Theme.MakeLabel(caption, 8.5F, FontStyle.Bold, Theme.TextMuted);
            cap.Location = new Point(20, 16);

            var val = Theme.MakeLabel("—", 18F, FontStyle.Bold, Theme.TextMain);
            val.Location = new Point(20, 42);

            tile.Controls.Add(cap);
            tile.Controls.Add(val);

            value = val;
            return tile;
        }

        private void OnWalletLoaded(Wallet wallet)
        {
            var owned = wallet.UsersCoins
                .Where(uc => uc.Coin != null && uc.Quantity > 0)
                .ToList();

            _tilePortfolio.Text = Theme.Eur(owned.Sum(uc => uc.Quantity * uc.Coin.Value));
            _tileCash.Text = Theme.Eur(wallet.Balance);
            _tileCoins.Text = owned.Count.ToString();
        }

        // ==============================
        // DATA
        // ==============================

        private async Task RefreshPortfolioAsync(bool silent)
        {
            if (_view.localUser == null) return;

            await _view.LoadPortfolio(
                flowPortfolio,
                labelPortfolioEmpty,
                labelUserHint,
                silent
            );
        }

        private async Task TickAsync()
        {
            if (_refreshing) return;
            if (!Visible) return;
            if (WindowState == FormWindowState.Minimized) return;
            if (_view.localUser == null) return;

            _refreshing = true;

            try
            {
                switch (tabController.SelectedIndex)
                {
                    case 0:
                        await RefreshPortfolioAsync(true);
                        break;
                    case 1:
                        await _market.RefreshAsync();
                        break;
                }
            }
            catch
            {
            }
            finally
            {
                _refreshing = false;
            }
        }

        // ==============================
        // TAB NAVIGATION
        // ==============================

        private async Task NavigateAsync(int index)
        {
            ShowTab(index);

            try
            {
                switch (index)
                {
                    case 0:
                        await RefreshPortfolioAsync(false);
                        break;
                    case 1:
                        await _market.LoadAsync();
                        break;
                    case 2:
                        _create.Prepare();
                        break;
                    case 3:
                        await _myCoins.LoadAsync();
                        break;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ShowTab(int index)
        {
            tabController.SelectedIndex = index;
            labelPageTitle.Text = _titles[index];

            for (int i = 0; i < _nav.Count; i++)
            {
                SetActive(_nav[i].Button, i == index);
                _nav[i].Icon.BackColor = _nav[i].Button.BackColor;
            }
        }

        /// <summary>Click on a portfolio card: open the market with that coin selected.</summary>
        private async void OnPortfolioCoinSelected(int coinId, string coinName)
        {
            ShowTab(1);

            try
            {
                await _market.SelectCoinByIdAsync(coinId);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ==============================
        // BUTTON STYLE
        // ==============================

        private static void SetActive(Button b, bool active)
        {
            b.BackColor = active
                ? Color.FromArgb(23, 41, 26)
                : Color.FromArgb(14, 19, 27);

            b.ForeColor = active
                ? Color.FromArgb(182, 250, 100)
                : Color.FromArgb(140, 152, 169);

            b.FlatAppearance.MouseOverBackColor = active
                ? Color.FromArgb(23, 41, 26)
                : Color.FromArgb(20, 29, 35);
        }

        // ==============================
        // FORM CLOSING
        // ==============================

        private void MainPanel_FormClosing(
            object? sender,
            FormClosingEventArgs e)
        {
            if (isClosing || isLogOut)
                return;

            var result = MessageBox.Show(
                "Do you want to end the session?",
                "End Session Confirmation",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Question
            );

            if (result == DialogResult.Yes)
            {
                isClosing = true;
                Application.Exit();
            }
            else if (result == DialogResult.No)
            {
                e.Cancel = true;
                isLogOut = true;

                _refreshTimer.Stop();
                _view.localUser = null;

                FormLogIn login = new FormLogIn();
                login.Show();

                this.Hide();
            }
            else
            {
                e.Cancel = true;
            }
        }

        // ==============================
        // LOGOUT
        // ==============================

        private void buttonLogout_Click(object? sender, EventArgs e)
        {
            if (isLogOut)
                return;

            isLogOut = true;

            _refreshTimer.Stop();
            _view.localUser = null;

            FormLogIn login = new FormLogIn();
            login.Show();

            this.Close();
        }

        // referenced by MainPanel.Designer.cs
        private void buttonPortfolio_MouseEnter(
            object? sender,
            EventArgs e)
        {
        }
    }
}
