using MiracleShoe.Desktop.Models;

namespace MiracleShoe.Desktop.DTOs;

public class OrderDto
{
    public int Id { get; set; }
    public DateTime OrderDate { get; set; }
    public string ClientFullName { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public string ItemsSummary { get; set; } = string.Empty;
    public List<OrderItemDto> Items { get; set; } = [];
}
