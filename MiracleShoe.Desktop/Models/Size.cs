using System;
using System.Collections.Generic;

namespace MiracleShoe.Desktop.Models;

public partial class Size
{
    public int Id { get; set; }

    public string Value { get; set; } = null!;

    public virtual ICollection<Item> Items { get; set; } = new List<Item>();
}
