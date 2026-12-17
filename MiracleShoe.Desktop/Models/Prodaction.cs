using System;
using System.Collections.Generic;

namespace MiracleShoe.Desktop.Models;

public partial class Prodaction
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public virtual ICollection<Product> Products { get; set; } = new List<Product>();
}
