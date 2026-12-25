using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using FashionStore.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Catalog;

public class StockService
{
    public const int MaxStock = 100_000;
    private const int PageSize = 30;
    private const int HistorySize = 100;

    private readonly ApplicationDbContext _db;

    public StockService(ApplicationDbContext db) => _db = db;

    /// <summary>Son rəqəm yox, fərq yazılır: admin formanı açandan sonra gələn sifariş itmir.</summary>
    public async Task<OperationResult> AdjustAsync(int variantId, int change, string? note, Guid userId)
    {
        if (change == 0) return OperationResult.Fail("Sayı yazın.", nameof(StockForm.Quantity));
        await using var transaction = await _db.Database.BeginTransactionAsync();
        var variant = (await _db.ProductVariants
            .FromSqlInterpolated($"SELECT * FROM \"ProductVariants\" WHERE \"Id\" = {variantId} FOR UPDATE").ToListAsync()).SingleOrDefault();
        if (variant == null) return OperationResult.Fail("Variant tapılmadı.");

        var stock = (long)variant.StockQuantity + change;
        if (stock < 0) return OperationResult.Fail($"Stokda yalnız {variant.StockQuantity} ədəd var.", nameof(StockForm.Quantity));
        if (stock > MaxStock) return OperationResult.Fail($"Stok ən çoxu {MaxStock} ədəd ola bilər.", nameof(StockForm.Quantity));

        variant.StockQuantity = (int)stock;
        _db.StockMovements.Add(new StockMovement
        {
            ProductVariantId = variantId,
            Type = change > 0 ? StockMovementType.ManualIncrease : StockMovementType.ManualDecrease,
            QuantityChange = change,
            StockAfter = (int)stock,
            UserId = userId,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return OperationResult.Success;
    }

    public async Task<StockListViewModel> GetListAsync(StockFilter filter, CancellationToken cancellationToken)
    {
        var threshold = await _db.StoreSettings.Select(s => (int?)s.LowStockThreshold).SingleOrDefaultAsync(cancellationToken) ?? new StoreSettings().LowStockThreshold;
        var query = _db.ProductVariants.Where(v => !v.Product.IsDeleted);
        if (filter.Status == StockFilter.Low) query = query.Where(v => v.StockQuantity > 0 && v.StockQuantity <= threshold);
        if (filter.Status == StockFilter.Out) query = query.Where(v => v.StockQuantity == 0);
        if (SearchPattern.Create(filter.Q) is { } text)
        {
            var sku = SearchPattern.CreateRaw(filter.Q!);
            query = query.Where(v => EF.Functions.Like(v.Product.SearchText, text, SearchPattern.Escape) || EF.Functions.ILike(v.Sku, sku, SearchPattern.Escape));
        }
        var rows = query.OrderBy(v => v.StockQuantity).ThenBy(v => v.Product.Name).ThenBy(v => v.Sku)
            .Select(v => new StockRow(v.Id, v.Product.Name, v.Color.Name, v.Size.Name, v.Sku, v.StockQuantity, v.IsActive && v.Product.IsActive));
        return new StockListViewModel(filter, threshold, await PagedList<StockRow>.CreateAsync(rows, filter.Page, PageSize, cancellationToken));
    }

    public async Task<StockDetailsViewModel?> GetDetailsAsync(int variantId, CancellationToken cancellationToken)
    {
        var variant = await _db.ProductVariants.Where(v => v.Id == variantId)
            .Select(v => new { v.ProductId, v.Product.Name, Color = v.Color.Name, Size = v.Size.Name, v.Sku, v.StockQuantity })
            .SingleOrDefaultAsync(cancellationToken);
        if (variant == null) return null;
        var history = await _db.StockMovements.Where(m => m.ProductVariantId == variantId)
            .OrderByDescending(m => m.Id).Take(HistorySize)
            .Select(m => new StockMovementRow(m.CreatedAt, m.Type, m.QuantityChange, m.StockAfter,
                m.User != null ? m.User.FullName : null, m.Order != null ? m.Order.OrderNumber : null, m.Note))
            .ToListAsync(cancellationToken);
        return new StockDetailsViewModel(variantId, variant.ProductId, variant.Name, variant.Color, variant.Size, variant.Sku, variant.StockQuantity, history);
    }
}
