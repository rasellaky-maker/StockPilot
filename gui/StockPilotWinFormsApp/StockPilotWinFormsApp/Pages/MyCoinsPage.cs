using System.Drawing;
using System.Net;
using BO.Models;
using view;

namespace StockPilotWinFormsApp.Pages
{
    internal sealed class MyCoinsPage : UserControl
    {
        private readonly WinFormView _view;
        private readonly User _user;
        private readonly DataGridView _grid = new();
        private readonly Label _empty;

        public MyCoinsPage(WinFormView view, User user)
        {
            _view = view;
            _user = user;
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;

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

            _empty = Theme.MakeLabel("You haven't created any coins yet. Open \"Create Coin\" to make your first one.",
                11F, FontStyle.Regular, Theme.TextMuted);
            _empty.AutoSize = false;
            _empty.Dock = DockStyle.Fill;
            _empty.TextAlign = ContentAlignment.MiddleCenter;
            _empty.Visible = false;

            Controls.Add(_grid);
            Controls.Add(_empty);
        }

        public async Task LoadAsync()
        {
            var (status, coins, error) = await _view.GetCreatedCoinsAsync(_user.Id);

            if (status != HttpStatusCode.OK || coins == null)
            {
                _grid.Rows.Clear();
                _grid.Visible = false;
                _empty.Text = string.IsNullOrWhiteSpace(error) ? "Could not load your coins." : error;
                _empty.Visible = true;
                return;
            }

            var icons = await Task.WhenAll(coins.Select(c => CoinIcons.LoadAsync(c.Image)));

            _grid.Rows.Clear();
            for (int i = 0; i < coins.Count; i++)
            {
                var c = coins[i];
                _grid.Rows.Add(CoinIcons.Badge(c.Name, icons[i], 32), c.Name, c.Value.ToString("N2"), c.NumberOfBuyers);
            }
            _grid.ClearSelection();

            bool none = coins.Count == 0;
            _empty.Text = "You haven't created any coins yet. Open \"Create Coin\" to make your first one.";
            _empty.Visible = none;
            _grid.Visible = !none;
        }
    }
}
