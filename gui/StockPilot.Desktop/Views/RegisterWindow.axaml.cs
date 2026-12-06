using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using StockPilot.Desktop.Models;
using StockPilot.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;

namespace StockPilot.Desktop.Views;

public partial class RegisterWindow : Window
{
    private readonly RegisterViewModel _vm;
    private static readonly IBrush TextBrush = Brush.Parse("#F1F5F9");
    private static readonly IBrush CaretBrushColor = Brush.Parse("#B6FA64");
    private static readonly IBrush InputBg = Brush.Parse("#0C1118");

    public RegisterWindow()
    {
        InitializeComponent();

        _vm = new RegisterViewModel();
        DataContext = _vm;

        ApplyInputColors(UsernameBox);
        ApplyInputColors(EmailBox);
        ApplyInputColors(PasswordBox);
        ApplyInputColors(ConfirmBox);

        _vm.RegisterSucceeded += OnRegisterSucceeded;
        _vm.NavigateToLogin += OnNavigateToLogin;

        WireFocus(UsernameBox, UsernameFrame);
        WireFocus(EmailBox, EmailFrame);
        WireFocus(PasswordBox, PasswordFrame);
        WireFocus(ConfirmBox, ConfirmFrame);

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && _vm.RegisterCommand.CanExecute(null))
                _vm.RegisterCommand.Execute(null);
        };
    }

    private static void ApplyInputColors(TextBox box)
    {
        box.Foreground = TextBrush;
        box.CaretBrush = CaretBrushColor;
        box.Background = InputBg;
        box.BorderThickness = new Avalonia.Thickness(0);
    }

    private static void WireFocus(TextBox box, Border frame)
    {
        box.GotFocus += (_, _) => frame.Classes.Add("focus");
        box.LostFocus += (_, _) => frame.Classes.Remove("focus");
    }

    private void OnRegisterSucceeded(User user)
    {
        var dashboard = new DashboardWindow(user);

        if (Application.Current?.ApplicationLifetime
            is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = dashboard;
        }

        dashboard.Show();
        Close();
    }

    private void OnNavigateToLogin()
    {
        OpenLoginWindow();
    }

    private void OpenLoginWindow()
    {
        var login = new MainWindow();

        if (Application.Current?.ApplicationLifetime
            is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = login;
        }

        login.Show();
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        _vm.RegisterSucceeded -= OnRegisterSucceeded;
        _vm.NavigateToLogin -= OnNavigateToLogin;
        base.OnClosed(e);
    }
    
}