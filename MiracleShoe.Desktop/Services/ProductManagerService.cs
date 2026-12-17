using Microsoft.EntityFrameworkCore;
using MiracleShoe.Desktop.Data;
using MiracleShoe.Desktop.DTOs;
using MiracleShoe.Desktop.Models;

namespace MiracleShoe.Desktop.Services;

public class ProductManagerService
{
    public static async Task<ProductLookupsDto> GetLookupsAsync(CancellationToken ct = default)
    {
        using MiracleShoeContext context = new();

        var categories = await context.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new LookupDto { Id = c.Id, Name = c.Name })
            .ToListAsync(ct);

        var prodactions = await context.Prodactions
            .AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => new LookupDto { Id = p.Id, Name = p.Name })
            .ToListAsync(ct);

        var compositions = await context.Compositions
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new LookupDto { Id = c.Id, Name = c.Name })
            .ToListAsync(ct);

        var sizes = await context.Sizes
            .AsNoTracking()
            .OrderBy(s => s.Value)
            .Select(s => new LookupDto { Id = s.Id, Name = s.Value })
            .ToListAsync(ct);

        return new ProductLookupsDto
        {
            Categories = categories,
            Prodactions = prodactions,
            Compositions = compositions,
            Sizes = sizes
        };
    }

    public static async Task<ProductEditDto> GetProductForEditAsync(
        int productId,
        CancellationToken ct = default)
    {
        if (productId <= 0)
        {
            throw new ArgumentException("Некорректный идентификатор товара.", nameof(productId));
        }

        using MiracleShoeContext context = new();

        var product = await context.Products
            .AsNoTracking()
            .Include(p => p.Compositions)
            .Include(p => p.Items)
                .ThenInclude(i => i.Size)
            .FirstOrDefaultAsync(p => p.Id == productId, ct)
            ?? throw new KeyNotFoundException($"Товар с идентификатором {productId} не найден.");

        var dto = new ProductEditDto
        {
            Id = product.Id,
            Name = product.Name ?? string.Empty,
            Description = product.Description ?? string.Empty,
            Image = product.Image ?? string.Empty,
            Price = product.Price,
            CategoryId = product.CategoryId,
            ProdactionsId = product.ProdactionsId,
            CompositionIds = [.. product.Compositions.Select(c => c.Id)],
            SizeStocks = [.. product.Items
                .Select(i => new SizeStockDto
                {
                    SizeId = i.SizeId,
                    SizeValue = i.Size?.Value ?? string.Empty,
                    Quantity = i.Quantity
                })
                .OrderBy(s => s.SizeValue)]
        };

        return dto;
    }

    public static async Task<int> SaveProductAsync(
        ProductEditDto dto,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(dto);

        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            throw new ArgumentException("Название товара не может быть пустым.", nameof(dto));
        }

        if (dto.Price < 0)
        {
            throw new ArgumentException("Цена товара не может быть отрицательной.", nameof(dto));
        }

        if (dto.CategoryId <= 0)
        {
            throw new ArgumentException("Не выбрана категория товара.", nameof(dto));
        }

        if (dto.ProdactionsId <= 0)
        {
            throw new ArgumentException("Не выбран производитель товара.", nameof(dto));
        }

        using MiracleShoeContext context = new();

        bool categoryExists = await context.Categories
            .AnyAsync(c => c.Id == dto.CategoryId, ct);
        if (!categoryExists)
        {
            throw new KeyNotFoundException($"Категория с идентификатором {dto.CategoryId} не найдена.");
        }

        bool prodactionExists = await context.Prodactions
            .AnyAsync(p => p.Id == dto.ProdactionsId, ct);
        if (!prodactionExists)
        {
            throw new KeyNotFoundException($"Производитель с идентификатором {dto.ProdactionsId} не найден.");
        }

        await using var transaction = await context.Database.BeginTransactionAsync(ct);

        try
        {
            Product product;

            if (dto.Id > 0)
            {
                product = await context.Products
                    .Include(p => p.Compositions)
                    .Include(p => p.Items)
                    .FirstOrDefaultAsync(p => p.Id == dto.Id, ct)
                    ?? throw new KeyNotFoundException($"Товар с идентификатором {dto.Id} не найден.");
            }
            else
            {
                product = new Product();
                context.Products.Add(product);
            }

            product.Name = dto.Name.Trim();
            product.Description = dto.Description;
            product.Image = dto.Image;
            product.Price = dto.Price;
            product.CategoryId = dto.CategoryId;
            product.ProdactionsId = dto.ProdactionsId;

            await SyncCompositionsAsync(context, product, dto.CompositionIds, ct);

            await SyncSizeStocksAsync(context, product, dto.SizeStocks, ct);

            await context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return product.Id;
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    private static async Task SyncCompositionsAsync(
        MiracleShoeContext context,
        Product product,
        List<int>? compositionIds,
        CancellationToken ct)
    {
        var targetIds = (compositionIds ?? new List<int>()).Distinct().ToList();

        if (targetIds.Count > 0)
        {
            var existingIds = await context.Compositions
                .Where(c => targetIds.Contains(c.Id))
                .Select(c => c.Id)
                .ToListAsync(ct);

            if (existingIds.Count != targetIds.Count)
            {
                var missing = targetIds.Except(existingIds).ToList();
                throw new KeyNotFoundException(
                    $"Составы с идентификаторами {string.Join(", ", missing)} не найдены.");
            }
        }

        var currentIds = product.Compositions.Select(c => c.Id).ToList();

        if (product.Compositions is ICollection<Composition> collection)
        {
            var toRemove = product.Compositions
                .Where(c => !targetIds.Contains(c.Id))
                .ToList();

            foreach (var comp in toRemove)
            {
                collection.Remove(comp);
            }
        }

        var toAddIds = targetIds.Except(currentIds).ToList();
        if (toAddIds.Count > 0)
        {
            var toAdd = await context.Compositions
                .Where(c => toAddIds.Contains(c.Id))
                .ToListAsync(ct);

            foreach (var comp in toAdd)
            {
                product.Compositions.Add(comp);
            }
        }
    }

    private static async Task SyncSizeStocksAsync(
        MiracleShoeContext context,
        Product product,
        List<SizeStockDto>? sizeStocks,
        CancellationToken ct)
    {
        var targetStocks = (sizeStocks ?? new List<SizeStockDto>())
            .Where(s => s.Quantity >= 0)
            .GroupBy(s => s.SizeId)
            .Select(g => new SizeStockDto
            {
                SizeId = g.Key,
                SizeValue = g.First().SizeValue,
                Quantity = g.Sum(x => x.Quantity)
            })
            .ToList();

        if (targetStocks.Any(s => s.Quantity < 0))
        {
            throw new ArgumentException("Остаток товара не может быть отрицательным.", nameof(sizeStocks));
        }

        var sizeIds = targetStocks.Select(s => s.SizeId).Distinct().ToList();
        if (sizeIds.Count > 0)
        {
            var existingSizeIds = await context.Sizes
                .Where(s => sizeIds.Contains(s.Id))
                .Select(s => s.Id)
                .ToListAsync(ct);

            if (existingSizeIds.Count != sizeIds.Count)
            {
                var missing = sizeIds.Except(existingSizeIds).ToList();
                throw new KeyNotFoundException(
                    $"Размеры с идентификаторами {string.Join(", ", missing)} не найдены.");
            }
        }

        var currentItems = product.Items.ToList();

        foreach (var target in targetStocks)
        {
            var existing = currentItems.FirstOrDefault(i => i.SizeId == target.SizeId);

            if (existing is not null)
            {
                if (target.Quantity > 0)
                {
                    existing.Quantity = target.Quantity;
                }
                else
                {
                    bool usedInOrders = await context.OrderItems
                        .AnyAsync(oi => oi.ItemId == existing.Id, ct);

                    if (!usedInOrders)
                    {
                        context.Items.Remove(existing);
                    }
                    else
                    {
                        existing.Quantity = 0;
                    }
                }
            }
            else
            {
                if (target.Quantity > 0)
                {
                    product.Items.Add(new Item
                    {
                        Product = product,
                        SizeId = target.SizeId,
                        Quantity = target.Quantity
                    });
                }
            }
        }

        foreach (var existing in currentItems)
        {
            if (targetStocks.All(t => t.SizeId != existing.SizeId))
            {
                bool usedInOrders = await context.OrderItems
                    .AnyAsync(oi => oi.ItemId == existing.Id, ct);

                if (!usedInOrders)
                {
                    context.Items.Remove(existing);
                }
                else
                {
                    existing.Quantity = 0;
                }
            }
        }
    }

    public static async Task DeleteProductAsync(int productId, CancellationToken ct = default)
    {
        if (productId <= 0)
        {
            throw new ArgumentException("Некорректный идентификатор товара.", nameof(productId));
        }

        using MiracleShoeContext context = new();
        await using var transaction = await context.Database.BeginTransactionAsync(ct);

        try
        {
            var product = await context.Products
                .Include(p => p.Compositions)
                .Include(p => p.Items)
                .FirstOrDefaultAsync(p => p.Id == productId, ct)
                ?? throw new KeyNotFoundException($"Товар с идентификатором {productId} не найден.");

            bool usedInOrders = await context.OrderItems
                .AnyAsync(oi => oi.Item.ProductId == productId, ct);

            if (usedInOrders)
            {
                throw new InvalidOperationException(
                    "Невозможно удалить товар, так как он присутствует в оформленных заказах.");
            }

            if (product.Items.Count > 0)
            {
                context.Items.RemoveRange(product.Items);
            }

            if (product.Compositions is ICollection<Composition> collection && collection.Count > 0)
            {
                var toRemove = collection.ToList();
                foreach (var comp in toRemove)
                {
                    collection.Remove(comp);
                }
            }

            await context.SaveChangesAsync(ct);

            context.Products.Remove(product);
            await context.SaveChangesAsync(ct);

            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }
}
