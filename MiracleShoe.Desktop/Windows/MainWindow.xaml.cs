using MiracleShoe.Desktop.DTOs;
using MiracleShoe.Desktop.Services;
using MiracleShoe.Desktop.Windows;
using System.Windows;
using System.Windows.Controls;

namespace MiracleShoes.Desktop;

public partial class MainWindow : Window
{
    private CancellationTokenSource? _loadCts;
    private bool _isInitializing = true;
    private List<ProductCardDto> _allProducts = new();

    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await LoadCategoriesAsync();
            await LoadProductsAsync();

            _isInitializing = false;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Ошибка при загрузке окна: {ex.Message}",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }

        UpdateUserUI();
        UpdateCheckoutButtonText();
    }

    private async Task LoadCategoriesAsync()
    {
        try
        {
            var categories = await ProductService.GetCategoriesAsync();

            CategoryComboBox.ItemsSource = null;
            CategoryComboBox.ItemsSource = categories;
            CategoryComboBox.SelectedValue = 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось загрузить категории: {ex.Message}",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private async Task LoadProductsAsync()
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = new CancellationTokenSource();
        var ct = _loadCts.Token;

        try
        {
            string? search = string.IsNullOrWhiteSpace(SearchTextBox.Text)
                ? null
                : SearchTextBox.Text.Trim();

            int? categoryId = null;
            if (CategoryComboBox.SelectedValue is int selectedId && selectedId > 0)
            {
                categoryId = selectedId;
            }

            bool? sortAscending = null;
            if (SortComboBox.SelectedIndex == 1)
            {
                sortAscending = true;
            }
            else if (SortComboBox.SelectedIndex == 2)
            {
                sortAscending = false;
            }

            DateTime? calculationDate = DateTime.Now;

            var products = await ProductService.GetProductsAsync(
                search: search,
                categoryId: categoryId,
                sortAscending: sortAscending,
                calculationDate: calculationDate,
                ct: ct);

            ct.ThrowIfCancellationRequested();

            _allProducts = products;
            ProductsListBox.ItemsSource = products;

            UpdateItemsCount(products.Count, products.Count);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось загрузить товары: {ex.Message}",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void UpdateItemsCount(int shown, int total)
    {
        ItemsCountTextBlock.Text = $"Показано: {shown} из {total}";
    }

    private async void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsLoaded || _isInitializing)
        {
            return;
        }

        await LoadProductsAsync();
    }

    private async void SortComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isInitializing)
        {
            return;
        }

        await LoadProductsAsync();
    }

    private async void CategoryComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isInitializing)
        {
            return;
        }

        await LoadProductsAsync();
    }

    private void AddToCartButton_Click(object sender, RoutedEventArgs e)
    {
        if (AuthService.CurrentUser is null)
        {
            return;
        }

        if (sender is not Button button || button.Tag is not ProductCardDto product)
        {
            return;
        }

        var selectedItem = product.SelectedItem;
        if (selectedItem is null)
        {
            MessageBox.Show(
                "Выберите размер.",
                "Добавление в корзину",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        bool added = OrderService.AddToCart(product, selectedItem, 1);

        if (!added)
        {
            MessageBox.Show(
                $"Товар «{product.Name}» (размер {selectedItem.SizeValue}) уже в корзине в максимальном количестве.",
                "Добавление в корзину",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        UpdateCheckoutButtonText();

        Title = $"Чудо Обувь — Каталог товаров  •  Добавлено: {product.Name} ({selectedItem.SizeValue})";

        _ = ResetTitleAfterDelayAsync();
    }

    private async Task ResetTitleAfterDelayAsync()
    {
        await Task.Delay(1500);
        if (IsLoaded)
        {
            Title = "Чудо Обувь — Каталог товаров";
        }
    }

    private void UpdateCheckoutButtonText()
    {
        int count = OrderService.GetCartTotalQuantity();
        CheckoutButton.Content = $"Оформить заказ ({count})";
    }

    private async void LoginButton_Click(object sender, RoutedEventArgs e)
    {
        if (AuthService.CurrentUser is null)
        {
            try
            {
                var authWindow = new AuthWindow
                {
                    Owner = this
                };

                bool? result = authWindow.ShowDialog();
                if (result == true)
                {
                    UpdateUserUI();
                    UpdateCheckoutButtonText();
                    await LoadProductsAsync();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Ошибка при открытии окна авторизации: {ex.Message}",
                    "Ошибка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
        else
        {
            AuthService.Logout();

            UpdateUserUI();
            UpdateCheckoutButtonText();
            await LoadProductsAsync();
        }
    }

    private void UpdateUserUI()
    {
        UserFullNameLabel.Text = string.IsNullOrWhiteSpace(AuthService.FullName)
            ? "Гость"
            : AuthService.FullName;

        LoginButton.Content = AuthService.CurrentUser is null ? "Войти" : "Выйти";

        CheckoutButton.Visibility = AuthService.CurrentUser != null
            ? Visibility.Visible
            : Visibility.Collapsed;

        OrdersButton.Visibility = (AuthService.IsManager || AuthService.IsAdmin)
            ? Visibility.Visible
            : Visibility.Collapsed;

        AddProductButton.Visibility = AuthService.IsAdmin
            ? Visibility.Visible
            : Visibility.Collapsed;

        DeleteProductButton.Visibility = AuthService.IsAdmin
            ? Visibility.Visible
            : Visibility.Collapsed;
    }
    private async void CheckoutButton_Click(object sender, RoutedEventArgs e)
    {
        if (AuthService.CurrentUser is null)
        {
            return;
        }

        try
        {
            var checkoutWindow = new CheckoutWindow
            {
                Owner = this
            };

            bool? result = checkoutWindow.ShowDialog();

            UpdateCheckoutButtonText();

            if (result == true)
            {
                await LoadProductsAsync();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Ошибка при открытии окна оформления заказа: {ex.Message}",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void OrdersButton_Click(object sender, RoutedEventArgs e)
    {
        if (!(AuthService.IsManager || AuthService.IsAdmin))
        {
            return;
        }

        try
        {
            var ordersWindow = new OrdersWindow
            {
                Owner = this
            };

            bool? result = ordersWindow.ShowDialog();
            if (result == true)
            {
                _ = LoadProductsAsync();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Ошибка при открытии окна управления заказами: {ex.Message}",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void AddProductButton_Click(object sender, RoutedEventArgs e)
    {
        if (!AuthService.IsAdmin)
        {
            return;
        }

        try
        {
            var editWindow = new ProductEditWindow
            {
                Owner = this
            };

            bool? result = editWindow.ShowDialog();
            if (result == true)
            {
                _ = LoadProductsAsync();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Ошибка при открытии окна добавления товара: {ex.Message}",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void DeleteProductButton_Click(object sender, RoutedEventArgs e)
    {
        if (!AuthService.IsAdmin)
        {
            return;
        }

        if (ProductsListBox.SelectedItem is not ProductCardDto selected)
        {
            MessageBox.Show(
                "Выберите товар для удаления.",
                "Удалить товар",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(
            $"Удалить товар «{selected.Name}»?",
            "Удалить товар",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            await ProductManagerService.DeleteProductAsync(selected.Id);

            MessageBox.Show(
                "Товар удалён.",
                "Удалить товар",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            await LoadProductsAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось удалить товар: {ex.Message}",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        base.OnClosed(e);
    }

    private async void ProductsListBox_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (ProductsListBox.SelectedItem is not ProductCardDto selected)
        {
            return;
        }

        OpenProductDetails(selected);
        await LoadProductsAsync();
    }

    private void OpenProductDetails(ProductCardDto product)
    {
        try
        {
            var detailsWindow = new ProductDetailsWindow(product)
            {
                Owner = this
            };

            detailsWindow.ShowDialog();

            UpdateCheckoutButtonText();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Ошибка при открытии формы просмотра товара: {ex.Message}",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }
}