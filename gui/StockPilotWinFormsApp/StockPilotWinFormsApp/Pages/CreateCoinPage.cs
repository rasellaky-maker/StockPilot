using System.Drawing;
using System.Globalization;
using System.Net;
using BO.Models;
using view;

namespace StockPilotWinFormsApp.Pages
{
    internal sealed class CreateCoinPage : UserControl
    {
        private readonly WinFormView _view;
        private readonly User _user;
        private readonly TextBox _name, _price, _image;
        private readonly Label _slots, _status;
        private readonly Button _submit;

        public event EventHandler? CoinCreated;

        public CreateCoinPage(WinFormView view, User user)
        {
            _view = view;
            _user = user;
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;

            var card = new Panel { Location = new Point(0, 0), Size = new Size(524, 500), BackColor = Theme.Card };

            var title = Theme.MakeLabel("Create your own coin", 16F, FontStyle.Bold, Theme.TextMain);
            title.Location = new Point(30, 26);
            var sub = Theme.MakeLabel("Pick a name and a start price. Other users can then buy your coin.", 9.5F, FontStyle.Regular, Theme.TextMuted);
            sub.Location = new Point(30, 62);
            _slots = Theme.MakeLabel("", 9.5F, FontStyle.Bold, Theme.Accent);
            _slots.Location = new Point(30, 90);

            var l1 = Theme.MakeLabel("COIN NAME", 8.5F, FontStyle.Bold, Theme.TextMuted);
            l1.Location = new Point(30, 128);
            var i1 = Theme.MakeInput(out _name, 464, "e.g. Nexora");
            i1.Location = new Point(30, 150);

            var l2 = Theme.MakeLabel("START PRICE (EUR)", 8.5F, FontStyle.Bold, Theme.TextMuted);
            l2.Location = new Point(30, 206);
            var i2 = Theme.MakeInput(out _price, 464, "e.g. 25.00");
            i2.Location = new Point(30, 228);

            var l3 = Theme.MakeLabel("IMAGE URL (OPTIONAL)", 8.5F, FontStyle.Bold, Theme.TextMuted);
            l3.Location = new Point(30, 284);
            var i3 = Theme.MakeInput(out _image, 464, "https://... (png / jpg)");
            i3.Location = new Point(30, 306);

            _submit = Theme.MakeButton("Create coin", true, 464, 46);
            _submit.Location = new Point(30, 374);
            _submit.Click += async (s, e) => await SubmitAsync();

            _status = Theme.MakeLabel("", 9.5F, FontStyle.Regular, Theme.TextMuted);
            _status.Location = new Point(30, 434);

            card.Controls.AddRange(new Control[] { title, sub, _slots, l1, i1, l2, i2, l3, i3, _submit, _status });
            Controls.Add(card);
        }

        public void Prepare()
        {
            _status.Text = "";
            _slots.Text = $"Coin slots left: {_user.AvailableCoins}";
        }

        private async Task SubmitAsync()
        {
            string name = _name.Text.Trim();
            string priceText = _price.Text.Trim().Replace(',', '.');
            string image = _image.Text.Trim();

            if (name.Length == 0)
            {
                Show("Please enter a name.", true);
                return;
            }

            if (!decimal.TryParse(priceText, NumberStyles.Number, CultureInfo.InvariantCulture, out var price) || price <= 0)
            {
                Show("Start price must be greater than 0.", true);
                return;
            }

            _submit.Enabled = false;
            try
            {
                var (status, coin, error) = await _view.CreateCoinAsync(_user.Id, name, price, image.Length == 0 ? null : image);

                if (status == HttpStatusCode.OK && coin != null)
                {
                    if (_user.AvailableCoins > 0)
                        _user.AvailableCoins--;

                    _slots.Text = $"Coin slots left: {_user.AvailableCoins}";
                    Show($"Coin \"{coin.Name}\" created.", false);
                    _name.Text = _price.Text = _image.Text = "";
                    CoinCreated?.Invoke(this, EventArgs.Empty);
                }
                else
                {
                    Show(string.IsNullOrWhiteSpace(error) ? "Could not create the coin." : error, true);
                }
            }
            catch (Exception ex)
            {
                Show("Error: " + ex.Message, true);
            }
            finally
            {
                _submit.Enabled = true;
            }
        }

        private void Show(string text, bool error)
        {
            _status.Text = text;
            _status.ForeColor = error ? Theme.Negative : Theme.Accent;
        }
    }
}
