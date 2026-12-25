using FashionStore.Models.Enums;
using FashionStore.Models.ViewModels;

namespace FashionStore.Areas.Admin.Models;

public class StockFilter
{
    public const string Low = "azalan";
    public const string Out = "biten";

    public string? Q { get; set; }
    public string? Status { get; set; }
    public int Page { get; set; } = 1;
}

public class StockForm
{
    public bool IsDecrease { get; set; }
    public int? Quantity { get; set; }
    public string? Note { get; set; }
}

public record StockListViewModel(StockFilter Filter, int Threshold, PagedList<StockRow> Rows);
public record StockRow(int VariantId, string ProductName, string Color, string Size, string Sku, int StockQuantity, bool IsOnSale);
public record StockDetailsViewModel(int VariantId, int ProductId, string ProductName, string Color, string Size, string Sku, int StockQuantity, IReadOnlyList<StockMovementRow> History);
public record StockMovementRow(DateTime CreatedAt, StockMovementType Type, int QuantityChange, int StockAfter, string? UserName, string? OrderNumber, string? Note);
