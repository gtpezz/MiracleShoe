using MiracleShoe.Desktop.DTOs;
using MiracleShoe.Desktop.Services;
using System.Windows;
using System.Windows.Media.Imaging;

namespace MiracleShoe.Desktop.Windows;

public partial class ProductDetailsWindow : Window
{
    private readonly ProductCardDto _product;
    private readonly List<ItemDto> _availableItems;

    public ProductDetailsWindow(ProductCardDto product)
    {
        InitializeComponent();

        _product = product ?? throw new ArgumentNullException(nameof(product));
        _availableItems = product.AvailableItems ?? new List<ItemDto>();

        Title = $"Чудо Обувь — {_product.Name}";
        TitleTextBlock.Text = $"{_product.ProductionName} | {_product.Name}";
        CategoryTextBlock.Text = _product.CategoryName;
        PriceTextBlock.Text = _product.FormattedDiscountPrice;
        OldPriceTextBlock.Text = _product.FormattedPrice;
        OldPriceTextBlock.Visibility = _product.DiscountVisibility;
        StockStatusTextBlock.Text = $"Количество: {_product.StockStatusText}";
        CompositionTextBlock.Text = $"Состав: {_product.CompositionText}";
        DescriptionTextBlock.Text = $"Описание: {_product.Description}";
        SizesTextBlock.Text = $"Размерный ряд: {_product.SizesText}";

        try
        {
            if (!string.IsNullOrWhiteSpace(_product.ImagePath))
            {
                ProductImage.Source = new BitmapImage(
                    new Uri(_product.ImagePath, UriKind.RelativeOrAbsolute));
            }
        }
        catch
        {
            ProductImage.Source = null;
        }

        SizeComboBox.ItemsSource = _availableItems;
        SizeComboBox.SelectedIndex = _availableItems.Count > 0 ? 0 : -1;
    }

    private void AddToCartButton_Click(object sender, RoutedEventArgs e)
    {
        if (AuthService.CurrentUser is null)
        {
            MessageBox.Show(
                "Для добавления товара в заказ необходимо авторизоваться.",
                "Добавление в заказ",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        if (SizeComboBox.SelectedItem is not ItemDto selectedItem)
        {
            MessageBox.Show(
                "Выберите размер.",
                "Добавление в заказ",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (!int.TryParse(QuantityTextBox.Text.Trim(), out int quantity) || quantity <= 0)
        {
            MessageBox.Show(
                "Введите корректное положительное количество.",
                "Добавление в заказ",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        int alreadyInCart = OrderService.Cart
            .Where(c => c.ItemId == selectedItem.ItemId)
            .Sum(c => c.Quantity);

        int remaining = selectedItem.AvailableQuantity - alreadyInCart;

        if (remaining <= 0)
        {
            MessageBox.Show(
                $"Товар «{_product.Name}» (размер {selectedItem.SizeValue}) уже в корзине в максимальном количестве.",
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

        bool added = OrderService.AddToCart(_product, selectedItem, quantity);
        if (!added)
        {
            MessageBox.Show(
                "Не удалось добавить товар в корзину.",
                "Добавление в заказ",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        MessageBox.Show(
            $"Товар «{_product.Name}» (размер {selectedItem.SizeValue}) добавлен в заказ.",
            "Добавление в заказ",
            MessageBoxButton.OK,
            MessageBoxImage.Information);

        DialogResult = true;
        Close();
    }
}