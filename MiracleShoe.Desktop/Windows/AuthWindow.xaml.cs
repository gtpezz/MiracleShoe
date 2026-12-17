using MiracleShoe.Desktop.Services;
using System.Windows;

namespace MiracleShoe.Desktop.Windows;

public partial class AuthWindow : Window
{
    public AuthWindow()
    {
        InitializeComponent();
    }

    private async void LoginButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var user = await AuthService.LoginAsync(LoginTextBox.Text.Trim());

            if (user is null)
            {
                MessageBox.Show(
                    "Не удалось выполнить вход. Проверьте логин.",
                    "Ошибка авторизации",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return;
            }

            DialogResult = true;
            Close();
        }
        catch (KeyNotFoundException ex)
        {
            MessageBox.Show(ex.Message, "Ошибка авторизации", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Ошибка подключения: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void GuestButton_Click(object sender, RoutedEventArgs e)
    {
        AuthService.Logout();

        DialogResult = false;
        Close();
    }
}