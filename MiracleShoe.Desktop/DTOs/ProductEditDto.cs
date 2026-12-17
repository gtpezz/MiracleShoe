namespace MiracleShoe.Desktop.DTOs;

public class ProductEditDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Image { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int CategoryId { get; set; }
    public int ProdactionsId { get; set; }
    public List<int> CompositionIds { get; set; } = [];
    public List<SizeStockDto> SizeStocks { get; set; } = [];
}
