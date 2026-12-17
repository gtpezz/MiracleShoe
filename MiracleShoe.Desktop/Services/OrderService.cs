using Microsoft.EntityFrameworkCore;
using MiracleShoe.Desktop.Data;
using MiracleShoe.Desktop.DTOs;
using MiracleShoe.Desktop.Models;

namespace MiracleShoe.Desktop.Services;

public static class OrderService
{
    public static List<CartItemDto> Cart { get; } = new();

    public static void ClearCart()
    {
        Cart.Clear();
    }

    public static int GetCartTotalQuantity()
    {
        return Cart.Sum(c => c.Quantity);
    }

    public static bool AddToCart(ProductCardDto product, ItemDto item, int quantity = 1)
    {
        ArgumentNullException.ThrowIfNull(product);

        ArgumentNullException.ThrowIfNull(item);

        if (quantity <= 0)
        {
            throw new ArgumentException("Количество должно быть положительным.", nameof(quantity));
        }

        int alreadyInCart = Cart
            .Where(c => c.ItemId == item.ItemId)
            .Sum(c => c.Quantity);

        int available = item.AvailableQuantity - alreadyInCart;

        if (available <= 0)
        {
            return false;
        }

        int toAdd = Math.Min(quantity, available);

        decimal unitPrice = product.DiscountPrice > 0
            ? product.DiscountPrice
            : product.Price;

        var existing = Cart.FirstOrDefault(c => c.ItemId == item.ItemId);

        if (existing is not null)
        {
            existing.Quantity += toAdd;
        }
        else
        {
            Cart.Add(new CartItemDto
            {
                ItemId = item.ItemId,
                ProductName = product.Name,
                SizeValue = item.SizeValue,
                Quantity = toAdd,
                UnitPrice = unitPrice
            });
        }

        return true;
    }

    public static async Task<List<ItemDto>> GetAvailableItemsByProductAsync(
        int productId,
        CancellationToken ct = default)
    {
        if (productId <= 0)
        {
            throw new ArgumentException("Некорректный идентификатор товара.", nameof(productId));
        }

        using MiracleShoeContext context = new();

        var items = await context.Items
            .AsNoTracking()
            .Where(i => i.ProductId == productId && i.Quantity > 0)
            .OrderBy(i => i.Size!.Value)
            .Select(i => new ItemDto
            {
                ItemId = i.Id,
                SizeValue = i.Size!.Value,
                AvailableQuantity = i.Quantity
            })
            .ToListAsync(ct);

        return items;
    }

    public static async Task<int> CreateOrderAsync(
        int userId,
        List<CartItemDto> items,
        CancellationToken ct = default)
    {
        if (userId <= 0)
        {
            throw new ArgumentException("Некорректный идентификатор пользователя.", nameof(userId));
        }

        if (items is null || items.Count == 0)
        {
            throw new InvalidOperationException("Корзина пуста. Добавьте товары перед оформлением заказа.");
        }

        if (items.Any(i => i.Quantity <= 0))
        {
            throw new ArgumentException("Количество товара в корзине должно быть положительным.", nameof(items));
        }

        var grouped = items
            .GroupBy(i => i.ItemId)
            .Select(g => new CartItemDto
            {
                ItemId = g.Key,
                ProductName = g.First().ProductName,
                SizeValue = g.First().SizeValue,
                Quantity = g.Sum(x => x.Quantity),
                UnitPrice = g.First().UnitPrice
            })
            .ToList();

        using MiracleShoeContext context = new();
        await using var transaction = await context.Database.BeginTransactionAsync(ct);

        try
        {
            var itemIds = grouped.Select(g => g.ItemId).ToList();

            var stockItems = await context.Items
                .Where(i => itemIds.Contains(i.Id))
                .Include(i => i.Product)
                .Include(i => i.Size)
                .ToListAsync(ct);

            if (stockItems.Count != itemIds.Count)
            {
                throw new KeyNotFoundException("Одна или несколько позиций не найдены на складе.");
            }

            foreach (var cartItem in grouped)
            {
                var stock = stockItems.First(s => s.Id == cartItem.ItemId);
                if (stock.Quantity < cartItem.Quantity)
                {
                    throw new InvalidOperationException(
                        $"Недостаточно товара «{stock.Product?.Name}» (размер {stock.Size?.Value}). " +
                        $"В наличии: {stock.Quantity}, требуется: {cartItem.Quantity}.");
                }
            }

            var order = new Order
            {
                UserId = userId,
                OrderDate = DateTime.Now,
                Total = 0m
            };

            context.Orders.Add(order);
            await context.SaveChangesAsync(ct);

            decimal total = 0m;

            foreach (var cartItem in grouped)
            {
                var stock = stockItems.First(s => s.Id == cartItem.ItemId);

                decimal unitPrice = cartItem.UnitPrice > 0
                    ? cartItem.UnitPrice
                    : (stock.Product?.Price ?? 0m);

                var orderItem = new OrderItem
                {
                    OrderId = order.Id,
                    ItemId = stock.Id,
                    Quantity = cartItem.Quantity,
                    UnitPrice = unitPrice
                };

                context.OrderItems.Add(orderItem);

                stock.Quantity -= cartItem.Quantity;

                total += unitPrice * cartItem.Quantity;
            }

            order.Total = total;

            await context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return order.Id;
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public static async Task<List<OrderDto>> GetAllOrdersAsync(CancellationToken ct = default)
    {
        using MiracleShoeContext context = new();

        var orders = await context.Orders
            .AsNoTracking()
            .Include(o => o.User)
            .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Item!)
                    .ThenInclude(i => i.Product!)
                        .ThenInclude(p => p.Prodactions)
            .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Item!)
                    .ThenInclude(i => i.Size)
            .OrderByDescending(o => o.OrderDate)
            .ToListAsync(ct);

        var result = new List<OrderDto>(orders.Count);

        foreach (var order in orders)
        {
            var orderItems = order.OrderItems
                .Select(oi => new OrderItemDto
                {
                    ItemId = oi.ItemId,
                    ProductName = oi.Item?.Product?.Name ?? string.Empty,
                    ProductionName = oi.Item?.Product?.Prodactions?.Name ?? string.Empty,
                    SizeValue = oi.Item?.Size?.Value ?? string.Empty,
                    Quantity = oi.Quantity,
                    UnitPrice = oi.UnitPrice
                })
                .ToList();

            string summary = orderItems.Count == 0
                ? "Нет позиций"
                : string.Join("; ", orderItems.Select(oi =>
                    $"{oi.ProductionName} | {oi.ProductName} (размер {oi.SizeValue}) x{oi.Quantity} по {oi.UnitPrice:N2} ₽"));

            string fullName = order.User is null
                ? "Неизвестный клиент"
                : $"{order.User.LastName} {order.User.FirstName} {order.User.MiddleName}".Trim();

            result.Add(new OrderDto
            {
                Id = order.Id,
                OrderDate = order.OrderDate,
                ClientFullName = fullName,
                Total = order.Total,
                ItemsSummary = summary,
                Items = orderItems
            });
        }

        return result;
    }

    public static async Task UpdateOrderAsync(
        int orderId,
        List<OrderItemDto> updatedItems,
        DateTime? newOrderDate = null,
        CancellationToken ct = default)
    {
        if (orderId <= 0)
        {
            throw new ArgumentException("Некорректный идентификатор заказа.", nameof(orderId));
        }

        ArgumentNullException.ThrowIfNull(updatedItems);

        if (updatedItems.Any(i => i.Quantity < 0))
        {
            throw new ArgumentException("Количество товара не может быть отрицательным.", nameof(updatedItems));
        }

        var normalized = updatedItems
            .Where(i => i.Quantity > 0)
            .GroupBy(i => i.ItemId)
            .Select(g => new OrderItemDto
            {
                ItemId = g.Key,
                ProductName = g.First().ProductName,
                ProductionName = g.First().ProductionName,
                SizeValue = g.First().SizeValue,
                Quantity = g.Sum(x => x.Quantity),
                UnitPrice = g.First().UnitPrice
            })
            .ToList();

        using MiracleShoeContext context = new();
        await using var transaction = await context.Database.BeginTransactionAsync(ct);

        try
        {
            var order = await context.Orders
                .Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.Id == orderId, ct);

            if (order is null)
            {
                throw new KeyNotFoundException($"Заказ с идентификатором {orderId} не найден.");
            }

            if (newOrderDate.HasValue)
            {
                order.OrderDate = newOrderDate.Value;
            }

            if (normalized.Count == 0)
            {
                await ReturnStockAndRemoveOrderAsync(context, order, ct);
                await transaction.CommitAsync(ct);
                return;
            }

            var oldItems = order.OrderItems.ToList();

            var allItemIds = oldItems.Select(oi => oi.ItemId)
                .Union(normalized.Select(n => n.ItemId))
                .ToList();

            var stockItems = await context.Items
                .Where(i => allItemIds.Contains(i.Id))
                .Include(i => i.Product)
                .Include(i => i.Size)
                .ToListAsync(ct);

            foreach (var old in oldItems)
            {
                var newItem = normalized.FirstOrDefault(n => n.ItemId == old.ItemId);
                int newQty = newItem?.Quantity ?? 0;

                if (newQty < old.Quantity)
                {
                    int delta = old.Quantity - newQty;
                    var stock = stockItems.FirstOrDefault(s => s.Id == old.ItemId);
                    if (stock is not null)
                    {
                        stock.Quantity += delta;
                    }
                }
            }

            foreach (var newItem in normalized)
            {
                var old = oldItems.FirstOrDefault(o => o.ItemId == newItem.ItemId);
                int oldQty = old?.Quantity ?? 0;

                if (newItem.Quantity > oldQty)
                {
                    int delta = newItem.Quantity - oldQty;
                    var stock = stockItems.FirstOrDefault(s => s.Id == newItem.ItemId) 
                        ?? throw new KeyNotFoundException(
                            $"Позиция с идентификатором {newItem.ItemId} не найдена на складе.");

                    if (stock.Quantity < delta)
                    {
                        throw new InvalidOperationException(
                            $"Недостаточно товара «{stock.Product?.Name}» (размер {stock.Size?.Value}). " +
                            $"В наличии: {stock.Quantity}, требуется дополнительно: {delta}.");
                    }

                    stock.Quantity -= delta;
                }
            }

            foreach (var old in oldItems)
            {
                if (normalized.All(n => n.ItemId != old.ItemId))
                {
                    context.OrderItems.Remove(old);
                }
            }

            foreach (var newItem in normalized)
            {
                var existing = oldItems.FirstOrDefault(o => o.ItemId == newItem.ItemId);

                if (existing is not null)
                {
                    existing.Quantity = newItem.Quantity;
                    if (newItem.UnitPrice > 0)
                    {
                        existing.UnitPrice = newItem.UnitPrice;
                    }
                }
                else
                {
                    var stock = stockItems.First(s => s.Id == newItem.ItemId);

                    decimal unitPrice = newItem.UnitPrice > 0
                        ? newItem.UnitPrice
                        : (stock.Product?.Price ?? 0m);

                    context.OrderItems.Add(new OrderItem
                    {
                        OrderId = order.Id,
                        ItemId = newItem.ItemId,
                        Quantity = newItem.Quantity,
                        UnitPrice = unitPrice
                    });
                }
            }

            await context.SaveChangesAsync(ct);

            var finalItems = await context.OrderItems
                .Where(oi => oi.OrderId == order.Id)
                .ToListAsync(ct);

            order.Total = finalItems.Sum(oi => oi.Quantity * oi.UnitPrice);

            await context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public static async Task DeleteOrderAsync(int orderId, CancellationToken ct = default)
    {
        if (orderId <= 0)
        {
            throw new ArgumentException("Некорректный идентификатор заказа.", nameof(orderId));
        }

        using MiracleShoeContext context = new();
        await using var transaction = await context.Database.BeginTransactionAsync(ct);

        try
        {
            var order = await context.Orders
                .Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.Id == orderId, ct);

            if (order is null)
            {
                throw new KeyNotFoundException($"Заказ с идентификатором {orderId} не найден.");
            }

            await ReturnStockAndRemoveOrderAsync(context, order, ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    private static async Task ReturnStockAndRemoveOrderAsync(
        MiracleShoeContext context,
        Order order,
        CancellationToken ct)
    {
        var itemIds = order.OrderItems.Select(oi => oi.ItemId).Distinct().ToList();

        var stockItems = await context.Items
            .Where(i => itemIds.Contains(i.Id))
            .ToListAsync(ct);

        foreach (var oi in order.OrderItems)
        {
            var stock = stockItems.FirstOrDefault(s => s.Id == oi.ItemId);
            if (stock is not null)
            {
                stock.Quantity += oi.Quantity;
            }
        }

        context.OrderItems.RemoveRange(order.OrderItems);
        context.Orders.Remove(order);

        await context.SaveChangesAsync(ct);
    }
}