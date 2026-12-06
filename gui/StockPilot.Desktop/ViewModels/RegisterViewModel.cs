using System;
using System.ComponentModel;
using System.Net;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;
using StockPilot.Desktop.Models;
using StockPilot.Desktop.Services;

namespace StockPilot.Desktop.ViewModels;

public class RegisterViewModel : INotifyPropertyChanged
{
    private readonly SepClient _client = new("https://stockpilott.runasp.net/");

    private string _username = "";
    private string _email = "";
    private string _password = "";
    private string _confirmPassword = "";
    private string _errorMessage = "";
    private bool _hasError;
    private bool _isBusy;

    public string Username
    {
        get => _username;
        set { _username = value; OnPropertyChanged(); }
    }

    public string Email
    {
        get => _email;
        set { _email = value; OnPropertyChanged(); }
    }

    public string Password
    {
        get => _password;
        set { _password = value; OnPropertyChanged(); }
    }

    public string ConfirmPassword
    {
        get => _confirmPassword;
        set { _confirmPassword = value; OnPropertyChanged(); }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        set { _errorMessage = value; OnPropertyChanged(); }
    }

    public bool HasError
    {
        get => _hasError;
        set { _hasError = value; OnPropertyChanged(); }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            _isBusy = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsNotBusy));
            (RegisterCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    public bool IsNotBusy => !IsBusy;

    public event Action<User>? RegisterSucceeded;
    public event Action? NavigateToLogin;

    public ICommand RegisterCommand { get; }
    public ICommand GoToLoginCommand { get; }

    public RegisterViewModel()
    {
        RegisterCommand = new RelayCommand(async () => await RegisterAsync(), () => !IsBusy);
        GoToLoginCommand = new RelayCommand(() => NavigateToLogin?.Invoke());
    }

    private async Task RegisterAsync()
    {
        HasError = false;
        ErrorMessage = "";

        if (string.IsNullOrWhiteSpace(Username))
        {
            SetError("'Username' must be entered");
            return;
        }

        if (string.IsNullOrWhiteSpace(Email) || !Email.Contains('@'))
        {
            SetError("Enter a valid email");
            return;
        }

        if (string.IsNullOrWhiteSpace(Password) || Password.Length < 4)
        {
            SetError("Password must be at least 4 characters");
            return;
        }

        if (Password != ConfirmPassword)
        {
            SetError("Passwords do not match");
            return;
        }

        IsBusy = true;
        try
        {
            var (status, user, error) = await _client.RegisterAsync(
                Username.Trim(), Password, Email.Trim());

            if ((status == HttpStatusCode.OK || status == HttpStatusCode.Created) && user != null)
            {
                RegisterSucceeded?.Invoke(user);
                return;
            }

            // иногда API возвращает 2xx без тела User — всё равно считаем успехом
            if ((int)status is >= 200 and < 300)
            {
                RegisterSucceeded?.Invoke(user ?? new User { Username = Username.Trim(), Email = Email.Trim() });
                return;
            }

            SetError(error ?? "Registration failed. Please try again.");
        }
        catch (Exception ex)
        {
            SetError("Error: " + ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void SetError(string msg)
    {
        ErrorMessage = msg;
        HasError = true;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}