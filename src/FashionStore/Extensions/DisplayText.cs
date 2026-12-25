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

    /// <summary>1234.5 -> "1 234,50 AZN"</summary>
    public static string Money(decimal amount, string currency) => amount.ToString("N2", Format) + "\u00a0" + currency;

    public static string Count(decimal value) => value.ToString("#,0.##", Format);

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
