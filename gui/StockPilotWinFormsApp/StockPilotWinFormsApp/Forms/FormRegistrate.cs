using System.Net;
using view;

namespace StockPilotWinFormsApp.Forms
{
    public partial class FormRegistrate : Form
    {
        private WinFormView _view = null!;

        public FormRegistrate()
        {
            InitializeComponent();
            _view = new WinFormView("https://stockpilott.runasp.net/", labelFehler);

            var green = Color.FromArgb(182, 250, 100);
            var gray = Color.FromArgb(32, 41, 54);

            textBoxUsername.Enter += (s, e) => panelUsernameBorder.BackColor = green;
            textBoxUsername.Leave += (s, e) => panelUsernameBorder.BackColor = gray;
            textBoxEmail.Enter += (s, e) => panelEmailBorder.BackColor = green;
            textBoxEmail.Leave += (s, e) => panelEmailBorder.BackColor = gray;
            textBoxPassword.Enter += (s, e) => panelPasswordBorder.BackColor = green;
            textBoxPassword.Leave += (s, e) => panelPasswordBorder.BackColor = gray;
            textBoxPasswordRepeat.Enter += (s, e) => panelPasswordRepeatBorder.BackColor = green;
            textBoxPasswordRepeat.Leave += (s, e) => panelPasswordRepeatBorder.BackColor = gray;
        }

        private void FormRegistrate_FormClosed(object? sender, FormClosedEventArgs e)
        {
            Application.Exit();
        }

        private void linkLogin_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e)
        {
            this.Hide();
            FormLogIn login = new FormLogIn();
            login.Show();
        }

        private void ShowError(string text)
        {
            labelFehler.Text = text;
            labelFehler.Visible = true;
        }

        private async void buttonSubmit_Click(object? sender, EventArgs e)
        {
            labelFehler.Visible = false;

            string username = textBoxUsername.Text.Trim();
            string email = textBoxEmail.Text.Trim();
            string password = textBoxPassword.Text;

            if (string.IsNullOrWhiteSpace(username)) { ShowError("'Username' must be entered"); return; }
            if (string.IsNullOrWhiteSpace(email) || !email.Contains('@')) { ShowError("Enter a valid email"); return; }
            if (password.Length < 4) { ShowError("Password must be at least 4 characters"); return; }
            if (password != textBoxPasswordRepeat.Text) { ShowError("Passwords do not match"); return; }

            buttonSubmit.Enabled = false;
            try
            {
                var (status, user, error) = await _view.RegisterAsync(username, password, email);

                if ((int)status < 200 || (int)status >= 300)
                {
                    ShowError(string.IsNullOrWhiteSpace(error) ? "Registration failed. Please try again." : error);
                    return;
                }

                // the API sometimes answers without a user object: log in to get the real id
                if (user == null || user.Id <= 0)
                {
                    var login = await _view.LoginAsync(username, password);
                    user = login.Status == HttpStatusCode.OK ? login.User : null;
                }

                if (user != null && user.Id > 0)
                {
                    new MainPanel(user).Show();
                    this.Hide();
                }
                else
                {
                    MessageBox.Show("Account created. Please log in.", "StockPilot",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    new FormLogIn().Show();
                    this.Hide();
                }
            }
            catch (Exception ex)
            {
                ShowError("Error: " + ex.Message);
            }
            finally
            {
                buttonSubmit.Enabled = true;
            }
        }
    }
}
