using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MiracleShoe.Desktop.Models;

public class OrderItemDto : INotifyPropertyChanged
{
    private int _quantity;
    private decimal _unitPrice;

    public int ItemId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductionName { get; set; } = string.Empty;
    public string SizeValue { get; set; } = string.Empty;

    public int Quantity
    {
        get => _quantity;
        set
        {
            if (_quantity == value) return;
            _quantity = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SubTotal));
            OnPropertyChanged(nameof(FormattedSubTotal));
        }
    }

    public decimal UnitPrice
    {
        get => _unitPrice;
        set
        {
            if (_unitPrice == value) return;
            _unitPrice = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SubTotal));
            OnPropertyChanged(nameof(FormattedSubTotal));
            OnPropertyChanged(nameof(FormattedUnitPrice));
        }
    }

    public decimal SubTotal => Quantity * UnitPrice;
    public string FormattedUnitPrice => $"{UnitPrice:N2} ₽";
    public string FormattedSubTotal => $"{SubTotal:N2} ₽";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}