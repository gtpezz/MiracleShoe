using MiracleShoe.Desktop.DTOs;
using MiracleShoe.Desktop.Models;
using MiracleShoe.Desktop.Services;
using System.Windows;
using System.Windows.Controls;

namespace MiracleShoe.Desktop.Windows;

public partial class CheckoutWindow : Window
{
    private List<ProductCardDto> _products = [];
    private List<User> _clients = [];
    private CancellationTokenSource? _itemsCts;
    private bool _isInitializing = true;

    public CheckoutWindow()
    {
        InitializeComponent();

        CartDataGrid.ItemsSource = OrderService.Cart;

        ClientFullNameTextBlock.Text = string.IsNullOrWhiteSpace(AuthService.FullName)
            ? "Гость"
            : AuthService.FullName;

        Loaded += CheckoutWindow_Loaded;
    }

    private async void CheckoutWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            if (AuthService.IsManager || AuthService.IsAdmin)
            {
                ClientSelectionPanel.Visibility = Visibility.Visible;
                await LoadClientsAsync();
            }

            await LoadProductsAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось загрузить данные: {ex.Message}",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            _isInitializing = false;
            RecalculateTotal();
            CartDataGrid.Items.Refresh();
        }
    }

    private async Task LoadClientsAsync()
    {
        try
        {
            _clients = await AuthService.GetClientsAsync();

            if (_clients.Count == 0)
            {
                _clients = await AuthService.GetAllOrderableUsersAsync();
            }

            ClientComboBox.ItemsSource = null;
            ClientComboBox.ItemsSource = _clients;

            if (_clients.Count > 0)
            {
                var self = _clients.FirstOrDefault(u => u.Id == AuthService.CurrentUser?.Id);
                ClientComboBox.SelectedItem = self ?? _clients[0];
            }
            else
            {
                ClientComboBox.SelectedIndex = -1;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось загрузить список клиентов: {ex.Message}",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private async Task LoadProductsAsync()
    {
        var all = await ProductService.GetProductsAsync();

        _products = [.. all.Where(p => p.TotalQuantity > 0)];

        ProductComboBox.ItemsSource = null;
        ProductComboBox.ItemsSource = _products;
        ProductComboBox.SelectedIndex = -1;
    }

    private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsLoaded || _isInitializing)
        {
            return;
        }

        string term = SearchTextBox.Text.Trim();

        var filtered = string.IsNullOrWhiteSpace(term)
            ? _products
            : _products.Where(p => p.Name.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();

        ProductComboBox.ItemsSource = null;
        ProductComboBox.ItemsSource = filtered;
        ProductComboBox.SelectedIndex = -1;
    }

    private async void ProductComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _isInitializing)
        {
            return;
        }

        await LoadAvailableItemsAsync();
    }

    private async Task LoadAvailableItemsAsync()
    {
        _itemsCts?.Cancel();
        _itemsCts?.Dispose();
        _itemsCts = new CancellationTokenSource();
        var ct = _itemsCts.Token;

        try
        {
            if (ProductComboBox.SelectedItem is not ProductCardDto selectedProduct)
            {
                SizeComboBox.ItemsSource = null;
                return;
            }

            var items = await OrderService.GetAvailableItemsByProductAsync(selectedProduct.Id, ct);
            ct.ThrowIfCancellationRequested();

            SizeComboBox.ItemsSource = null;
            SizeComboBox.ItemsSource = items;
            SizeComboBox.SelectedIndex = items.Count > 0 ? 0 : -1;
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось загрузить размеры: {ex.Message}",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void SizeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
    }

    private void AddToOrderButton_Click(object sender, RoutedEventArgs e)
    {
        if (ProductComboBox.SelectedItem is not ProductCardDto selectedProduct)
        {
            MessageBox.Show("Выберите товар.", "Добавление в заказ", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (SizeComboBox.SelectedItem is not ItemDto selectedItem)
        {
            MessageBox.Show("Выберите размер.", "Добавление в заказ", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!int.TryParse(QuantityTextBox.Text.Trim(), out int quantity) || quantity <= 0)
        {
            MessageBox.Show("Введите корректное положительное количество.", "Добавление в заказ", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        int alreadyInCart = OrderService.Cart
            .Where(c => c.ItemId == selectedItem.ItemId)
            .Sum(c => c.Quantity);

        int remaining = selectedItem.AvailableQuantity - alreadyInCart;

        if (remaining <= 0)
        {
            MessageBox.Show(
                $"Товар «{selectedProduct.Name}» (размер {selectedItem.SizeValue}) уже в корзине в максимальном количестве.",
                "Добавление в заказ",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (quantity > remaining)
        {
            MessageBox.Show(
                $"Недостаточно товара. Доступно для добавления: {remaining} шт.",
                "Добавление в заказ",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        OrderService.AddToCart(selectedProduct, selectedItem, quantity);

        RecalculateTotal();
        CartDataGrid.Items.Refresh();

        QuantityTextBox.Text = "1";
    }

    private void QuantityCellTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        RecalculateTotal();
    }

    private void QuantityCellTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        if (sender is not TextBox textBox || textBox.DataContext is not CartItemDto item)
        {
            return;
        }

        if (!int.TryParse(textBox.Text.Trim(), out int value) || value <= 0)
        {
            MessageBox.Show(
                "Количество должно быть положительным целым числом.",
                "Некорректное количество",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            textBox.Text = item.Quantity.ToString();
            return;
        }

        if (value != item.Quantity)
        {
            item.Quantity = value;
            RecalculateTotal();
            CartDataGrid.Items.Refresh();
        }
    }

    private void RemoveCartItemButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not CartItemDto item)
        {
            return;
        }

        OrderService.Cart.Remove(item);
        RecalculateTotal();
        CartDataGrid.Items.Refresh();
    }

    private void RecalculateTotal()
    {
        decimal total = OrderService.Cart.Sum(c => c.Quantity * c.UnitPrice);
        TotalAmountTextBlock.Text = $"Итого к оплате: {total:N2} ₽";
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private async void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        if (OrderService.Cart.Count == 0)
        {
            MessageBox.Show(
                "Корзина пуста. Добавьте товары перед подтверждением заказа.",
                "Оформление заказа",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        int? userId = null;

        if (AuthService.IsManager || AuthService.IsAdmin)
        {
            if (ClientComboBox.SelectedValue is int clientId && clientId > 0)
            {
                userId = clientId;
            }
            else if (_clients.Count > 0)
            {
                userId = _clients[0].Id;
            }
            else
            {
                if (AuthService.CurrentUser is not null)
                {
                    userId = AuthService.CurrentUser.Id;
                }
            }
        }
        else
        {
            if (AuthService.CurrentUser is not null)
            {
                userId = AuthService.CurrentUser.Id;
            }
        }

        if (userId is null || userId.Value <= 0)
        {
            MessageBox.Show(
                "Не удалось определить клиента для заказа. Выберите клиента в списке.",
                "Оформление заказа",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        ConfirmButton.IsEnabled = false;

        try
        {
            var items = OrderService.Cart
                .Select(c => new CartItemDto
                {
                    ItemId = c.ItemId,
                    ProductName = c.ProductName,
                    SizeValue = c.SizeValue,
                    Quantity = c.Quantity,
                    UnitPrice = c.UnitPrice
                })
                .ToList();

            await OrderService.CreateOrderAsync(userId.Value, items);

            MessageBox.Show(
                "Заказ успешно оформлен!",
                "Оформление заказа",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            OrderService.ClearCart();

            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось оформить заказ: {ex.Message}",
                "Ошибка оформления заказа",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            ConfirmButton.IsEnabled = true;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _itemsCts?.Cancel();
        _itemsCts?.Dispose();
        base.OnClosed(e);
    }
}