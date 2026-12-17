using Microsoft.EntityFrameworkCore;
using MiracleShoe.Desktop.Data;
using MiracleShoe.Desktop.DTOs;
using MiracleShoe.Desktop.Models;
using System.IO;

namespace MiracleShoe.Desktop.Services;

public static class ProductService
{
    private const string PlaceholderPackUri = "pack://application:,,,/Resources/picture.png";
    private const string ImagesPackPrefix = "pack://application:,,,/Resources/Images/";
    private static readonly string ProjectImagesFolder =
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Images");

    public static async Task<List<Category>> GetCategoriesAsync(CancellationToken ct = default)
    {
        using MiracleShoeContext context = new();

        var categories = await context.Categories
            .AsNoTracking()
            .Include(c => c.Parent)
            .OrderBy(c => c.ParentId ?? c.Id)
            .ThenBy(c => c.Id)
            .ToListAsync(ct);

        var result = new List<Category>
        {
            new() { Id = 0, Name = "Все категории" }
        };

        foreach (var cat in categories)
        {
            cat.Name = cat.Parent != null ? $"{cat.Parent.Name} — {cat.Name}" : cat.Name;
            result.Add(cat);
        }

        return result;
    }

    public static async Task<List<ProductCardDto>> GetProductsAsync(
        string? search = null,
        int? categoryId = null,
        bool? sortAscending = null,
        DateTime? calculationDate = null,
        CancellationToken ct = default)
    {
        using MiracleShoeContext context = new();

        DateTime refDate = calculationDate ?? DateTime.Now;
        DateTime firstDayCurrentMonth = new(refDate.Year, refDate.Month, 1);
        DateTime firstDayPrevMonth = firstDayCurrentMonth.AddMonths(-1);

        var orderedProductIdsLastMonth = await context.OrderItems
            .AsNoTracking()
            .Where(oi => oi.Order.OrderDate >= firstDayPrevMonth && oi.Order.OrderDate < firstDayCurrentMonth)
            .Select(oi => oi.Item.ProductId)
            .Distinct()
            .ToHashSetAsync(ct);

        var query = context.Products
            .AsNoTracking()
            .Include(p => p.Category)
                .ThenInclude(c => c.Parent)
            .Include(p => p.Prodactions)
            .Include(p => p.Compositions)
            .Include(p => p.Items)
                .ThenInclude(i => i.Size)
            .AsQueryable();

        if (categoryId.HasValue && categoryId.Value > 0)
        {
            int targetCatId = categoryId.Value;
            query = query.Where(p => p.CategoryId == targetCatId || p.Category.ParentId == targetCatId);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            query = query.Where(p =>
                p.Name.Contains(term) ||
                (p.Description != null && p.Description.Contains(term)) ||
                p.Prodactions.Name.Contains(term) ||
                p.Compositions.Any(c => c.Name.Contains(term)));
        }

        var products = await query.ToListAsync(ct);

        var cards = products.Select(p =>
        {
            bool hasDiscount = !orderedProductIdsLastMonth.Contains(p.Id);
            decimal discountPrice = hasDiscount ? Math.Round(p.Price * 0.75m, 2) : p.Price;

            int totalQty = p.Items.Sum(i => i.Quantity);

            var availableItems = p.Items
                .Where(i => i.Quantity > 0)
                .OrderBy(i => i.Size.Value)
                .Select(i => new ItemDto
                {
                    ItemId = i.Id,
                    SizeValue = i.Size.Value,
                    AvailableQuantity = i.Quantity
                })
                .ToList();

            var availableSizes = availableItems.Select(i => i.SizeValue);

            string categoryTitle = p.Category.Parent != null
                ? $"{p.Category.Parent.Name} ({p.Category.Name})"
                : p.Category.Name;

            return new ProductCardDto
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description ?? "Описание отсутствует",
                CategoryName = categoryTitle,
                ProductionName = p.Prodactions.Name,
                CompositionText = p.Compositions.Any()
                    ? string.Join(", ", p.Compositions.Select(c => c.Name))
                    : "Не указан",
                SizesText = availableSizes.Any()
                    ? string.Join(", ", availableSizes)
                    : "Нет в наличии",
                ImagePath = ResolveImagePath(p.Image),
                Price = p.Price,
                DiscountPrice = discountPrice,
                HasDiscount = hasDiscount,
                TotalQuantity = totalQty,
                AvailableItems = availableItems,
                SelectedItem = availableItems.FirstOrDefault()
            };
        });

        if (sortAscending.HasValue)
        {
            cards = sortAscending.Value
                ? cards.OrderBy(c => c.DiscountPrice)
                : cards.OrderByDescending(c => c.DiscountPrice);
        }

        return [.. cards];
    }

    private static string ResolveImagePath(string? imageFileName)
    {
        if (string.IsNullOrWhiteSpace(imageFileName))
        {
            return PlaceholderPackUri;
        }

        if (imageFileName.StartsWith("pack://", StringComparison.OrdinalIgnoreCase) ||
            imageFileName.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            imageFileName.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return imageFileName;
        }

        try
        {
            string projectPath = Path.Combine(ProjectImagesFolder, imageFileName);
            if (File.Exists(projectPath))
            {
                return new Uri(projectPath, UriKind.Absolute).AbsoluteUri; // file:///C:/.../Images/...
            }
        }
        catch
        {
        }

        try
        {
            string binPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "Images", imageFileName);
            if (File.Exists(binPath))
            {
                return new Uri(binPath, UriKind.Absolute).AbsoluteUri;
            }
        }
        catch
        {
        }

        return ImagesPackPrefix + imageFileName.TrimStart('/', '\\');
    }
}