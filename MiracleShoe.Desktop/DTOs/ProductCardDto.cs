using MiracleShoe.Desktop.Services;
using System.Windows;

namespace MiracleShoe.Desktop.DTOs;

public class ProductCardDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string ProductionName { get; set; } = string.Empty;
    public string CompositionText { get; set; } = string.Empty;
    public string SizesText { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;

    public decimal Price { get; set; }
    public decimal DiscountPrice { get; set; }
    public bool HasDiscount { get; set; }

    public int TotalQuantity { get; set; }
    public string StockStatusText => TotalQuantity > 5 ? "много" : "мало";
    public bool IsLowStock => TotalQuantity <= 3;

    public Visibility DiscountVisibility => HasDiscount ? Visibility.Visible : Visibility.Collapsed;
    public string FormattedPrice => $"{Price:N2} ₽";
    public string FormattedDiscountPrice => $"{DiscountPrice:N2} ₽";

    public string DiscountBadgeText
    {
        get
        {
            if (!HasDiscount || Price <= 0)
            {
                return string.Empty;
            }

            int percent = (int)Math.Round((1 - DiscountPrice / Price) * 100);
            return $"Скидка {percent}%";
        }
    }

    public List<ItemDto> AvailableItems { get; set; } = new();

    public ItemDto? SelectedItem { get; set; }

    public Visibility CanOrderVisibility =>
        AuthService.CurrentUser != null && AvailableItems.Count > 0
            ? Visibility.Visible
            : Visibility.Collapsed;
}