using System;
using System.ComponentModel;
using System.Net;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;
using StockPilot.Desktop.Models;
using StockPilot.Desktop.Services;

namespace StockPilot.Desktop.ViewModels;

public class MainViewModel : INotifyPropertyChanged
{
    private readonly SepClient _client = new("https://stockpilott.runasp.net/");

    private string _username = "";
    private string _password = "";
    private string _errorMessage = "";
    private bool _hasError;
    private bool _isBusy;

    public string Username
    {
        get => _username;
        set { _username = value; OnPropertyChanged(); }
    }

    public string Password
    {
        get => _password;
        set { _password = value; OnPropertyChanged(); }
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
            (LoginCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }
    }

    public bool IsNotBusy => !IsBusy;

    public event Action<User>? LoginSucceeded;
    public event Action? NavigateToRegister;

    public ICommand LoginCommand { get; }
    public ICommand GoToRegisterCommand { get; }

    public MainViewModel()
    {
        LoginCommand = new RelayCommand(async () => await LoginAsync(), () => !IsBusy);
        GoToRegisterCommand = new RelayCommand(() => NavigateToRegister?.Invoke());
    }

    private async Task LoginAsync()
    {
        HasError = false;
        ErrorMessage = "";

        if (string.IsNullOrWhiteSpace(Username))
        {
            ErrorMessage = "'Username' must be entered";
            HasError = true;
            return;
        }

        if (string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "'Password' must be entered";
            HasError = true;
            return;
        }

        IsBusy = true;
        try
        {
            var (status, user, error) = await _client.LoginAsync(Username.Trim(), Password);

            if (status == HttpStatusCode.OK && user != null)
            {
                LoginSucceeded?.Invoke(user);
                return;
            }

            ErrorMessage = error ?? "Login failed. Please try again.";
            HasError = true;
        }
        catch (Exception ex)
        {
            ErrorMessage = "Error: " + ex.Message;
            HasError = true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public class RelayCommand : ICommand
{
    private readonly Func<Task>? _asyncExecute;
    private readonly Action? _execute;
    private readonly Func<bool>? _canExecute;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public RelayCommand(Func<Task> asyncExecute, Func<bool>? canExecute = null)
    {
        _asyncExecute = asyncExecute;
        _canExecute = canExecute;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

    public async void Execute(object? parameter)
    {
        if (_asyncExecute != null)
            await _asyncExecute();
        else
            _execute?.Invoke();
    }

    public event EventHandler? CanExecuteChanged;

    public void RaiseCanExecuteChanged()
        => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}