using System.Globalization;
using FashionStore.Models.Enums;

namespace FashionStore.Extensions;

/// <summary>Məbləğ, say və statusların ekrandakı yazılışı.</summary>
public static class DisplayText
{
    private static readonly NumberFormatInfo Format = new()
    {
        NumberDecimalSeparator = ",", NumberGroupSeparator = "\u00a0"
    };

    /// <summary>1234.5 -> "1 234,50 AZN". Valyutanı StoreContext.Money özü verir.</summary>
    public static string Money(decimal amount, string currency) => amount.ToString("N2", Format) + "\u00a0" + currency;

    public static string Count(decimal value) => value.ToString("#,0.##", Format);

    public static string Name(this Gender gender) => gender == Gender.Women ? "Qadın" : "Kişi";

    public static string Name(this StockMovementType type) => type switch
    {
        StockMovementType.Initial => "İlkin stok",
        StockMovementType.Order => "Sifariş",
        StockMovementType.OrderCancelled => "Sifariş ləğv olundu",
        StockMovementType.OrderReopened => "Sifariş bərpa olundu",
        StockMovementType.ManualIncrease => "Əl ilə artırıldı",
        StockMovementType.ManualDecrease => "Əl ilə azaldıldı",
        _ => type.ToString()
    };

    public static string Name(this BannerPlacement placement) => placement switch
    {
        BannerPlacement.HomeHero => "Ana səhifə: baş şəkil",
        BannerPlacement.HomeWomen => "Ana səhifə: qadın bölməsi",
        BannerPlacement.HomeMen => "Ana səhifə: kişi bölməsi",
        BannerPlacement.HomePromo => "Ana səhifə: kampaniya bölməsi",
        _ => placement.ToString()
    };

    public static string Name(this ReviewStatus status) => status switch
    {
        ReviewStatus.Pending => "Gözləyir",
        ReviewStatus.Approved => "Təsdiqlənib",
        ReviewStatus.Rejected => "Rədd edilib",
        _ => status.ToString()
    };

    public static string Name(this PaymentStatus status) => status switch
    {
        PaymentStatus.Pending => "Ödənilməyib",
        PaymentStatus.Paid => "Ödənilib",
        PaymentStatus.Refunded => "Geri qaytarılıb",
        _ => status.ToString()
    };

    public static string Name(this PaymentMethod method) => method == PaymentMethod.CashOnDelivery ? "Qapıda nağd" : method.ToString();

    public static string Name(this OrderStatusChangeType type) => type switch
    {
        OrderStatusChangeType.Created => "Sifariş yaradıldı",
        OrderStatusChangeType.Transition => "İrəli keçid",
        OrderStatusChangeType.Correction => "Düzəliş",
        OrderStatusChangeType.Cancellation => "Ləğv",
        OrderStatusChangeType.Reopened => "Bərpa",
        _ => type.ToString()
    };

    public static string Name(this StockEffect effect) => effect switch
    {
        StockEffect.Deducted => "Stokdan çıxıldı",
        StockEffect.Restored => "Stoka qaytarıldı",
        _ => "Dəyişmədi"
    };

    public static string Name(this OrderStatus status) => status switch
    {
        OrderStatus.Pending => "Gözləyir",
        OrderStatus.Confirmed => "Təsdiqlənib",
        OrderStatus.Processing => "Hazırlanır",
        OrderStatus.Shipped => "Göndərilib",
        OrderStatus.Delivered => "Təhvil verilib",
        OrderStatus.Cancelled => "Ləğv olunub",
        _ => status.ToString()
    };
}
