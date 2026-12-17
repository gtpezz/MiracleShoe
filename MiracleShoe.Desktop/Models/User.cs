using System;
using System.Collections.Generic;

namespace MiracleShoe.Desktop.Models;

public partial class User
{
    public int Id { get; set; }

    public int RoleId { get; set; }

    public string Login { get; set; } = null!;

    public string LastName { get; set; } = null!;

    public string FirstName { get; set; } = null!;

    public string? MiddleName { get; set; }

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();

    public virtual Role Role { get; set; } = null!;

    public string FullName =>
        string.Join(" ", new[] { LastName, FirstName, MiddleName }
            .Where(s => !string.IsNullOrWhiteSpace(s)));
}
