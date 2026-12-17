namespace MiracleShoe.Desktop.DTOs;

public class ProductLookupsDto
{
    public List<LookupDto> Categories { get; set; } = [];
    public List<LookupDto> Prodactions { get; set; } = [];
    public List<LookupDto> Compositions { get; set; } = [];
    public List<LookupDto> Sizes { get; set; } = [];
}
