using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using MiracleShoe.Desktop.Data;
using MiracleShoe.Desktop.Models;

namespace MiracleShoe.Desktop.Services;

public static class AuthService
{
    private const string AdminRoleName = "Администратор";
    private const string ManagerRoleName = "Менеджер";
    private const string ClientRoleName = "Авторизованный пользователь";

    public static User? CurrentUser { get; set; }

    public static string FullName =>
        CurrentUser is null
            ? "Гость"
            : CurrentUser.FullName;

    public static bool IsAdmin =>
        CurrentUser?.Role is not null && CurrentUser.Role.Name == AdminRoleName;

    public static bool IsManager =>
        CurrentUser?.Role is not null && CurrentUser.Role.Name == ManagerRoleName;

    public static bool IsClient =>
        CurrentUser?.Role is not null && CurrentUser.Role.Name == ClientRoleName;

    public static async Task<User?> LoginAsync(string login, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(login))
        {
            throw new KeyNotFoundException("Введите логин.");
        }

        using MiracleShoeContext context = new();

        var user = await context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Login == login.Trim(), ct);

        if (user is null)
        {
            throw new KeyNotFoundException(
                $"Пользователь с логином «{login}» не найден. Проверьте логин и попробуйте снова.");
        }

        CurrentUser = user;
        return user;
    }

    public static void Logout()
    {
        CurrentUser = null;
        OrderService.ClearCart();
    }

    public static async Task<List<User>> GetClientsAsync(CancellationToken ct = default)
    {
        using MiracleShoeContext context = new();

        return await context.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .Where(u => u.Role != null && u.Role.Name == ClientRoleName)
            .OrderBy(u => u.LastName)
            .ThenBy(u => u.FirstName)
            .ToListAsync(ct);
    }

    public static async Task<List<User>> GetAllOrderableUsersAsync(CancellationToken ct = default)
    {
        using MiracleShoeContext context = new();

        return await context.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .Where(u => u.Role == null ||
                        (u.Role.Name != AdminRoleName && u.Role.Name != ManagerRoleName))
            .OrderBy(u => u.LastName)
            .ThenBy(u => u.FirstName)
            .ToListAsync(ct);
    }
}