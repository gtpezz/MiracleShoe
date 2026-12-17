namespace MiracleShoe.Desktop.DTOs;

public class ItemDto
{
    public int ItemId { get; set; }
    public string SizeValue { get; set; } = string.Empty;
    public int AvailableQuantity { get; set; }

    public string DisplayText => $"{SizeValue} ({AvailableQuantity} шт.)";
}
