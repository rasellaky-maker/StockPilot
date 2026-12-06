using System;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using StockPilot.Desktop.Models;
using StockPilot.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using StockPilot.Desktop.Views;

namespace StockPilot.Desktop.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private static readonly IBrush TextBrush = Brush.Parse("#F1F5F9");
    private static readonly IBrush CaretBrushColor = Brush.Parse("#B6FA64");
    private static readonly IBrush InputBg = Brush.Parse("#0C1118");

    public MainWindow()
    {
        InitializeComponent();

        _vm = new MainViewModel();
        DataContext = _vm;

        ApplyInputColors(UsernameBox);
        ApplyInputColors(PasswordBox);

        _vm.LoginSucceeded += OnLoginSucceeded;
        _vm.NavigateToRegister += OnNavigateToRegister;

        UsernameBox.GotFocus += (_, _) => UsernameFrame.Classes.Add("focus");
        UsernameBox.LostFocus += (_, _) => UsernameFrame.Classes.Remove("focus");
        PasswordBox.GotFocus += (_, _) => PasswordFrame.Classes.Add("focus");
        PasswordBox.LostFocus += (_, _) => PasswordFrame.Classes.Remove("focus");

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && _vm.LoginCommand.CanExecute(null))
                _vm.LoginCommand.Execute(null);
        };
    }

    private static void ApplyInputColors(TextBox box)
    {
        box.Foreground = TextBrush;
        box.CaretBrush = CaretBrushColor;
        box.Background = InputBg;
        box.BorderThickness = new Avalonia.Thickness(0);
    }

    private void OnLoginSucceeded(User user)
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

    private void OnNavigateToRegister()
    {
        var reg = new RegisterWindow();

        if (Application.Current?.ApplicationLifetime
            is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = reg;
        }

        reg.Show();
        Close();
    }
    protected override void OnClosed(EventArgs e)
    {
        _vm.LoginSucceeded -= OnLoginSucceeded;
        _vm.NavigateToRegister -= OnNavigateToRegister;
        base.OnClosed(e);
    }

    
}