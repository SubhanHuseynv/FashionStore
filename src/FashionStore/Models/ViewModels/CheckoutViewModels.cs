using FashionStore.Models.Enums;

namespace FashionStore.Models.ViewModels;

/// <summary>Müştərinin yazdıqları. Seen* sahələri qiymət təyin etmir: yalnız alıcının gördüyü məbləğin hələ də düzgün olduğunu yoxlayır.</summary>
public class CheckoutForm
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }
    public string? City { get; set; }
    public string? PostalCode { get; set; }
    public string? Address { get; set; }
    public string? Note { get; set; }

    /// <summary>Form açılanda verilən birdəfəlik token: həm təkrar sifarişin qarşısını alır, həm də sifariş linkinin açarıdır.</summary>
    public string? Token { get; set; }
    public decimal? SeenSubtotal { get; set; }
    public decimal? SeenDeliveryFee { get; set; }
}

public record DeliveryOption(int Id, string Name, string? Description, decimal Fee);
public record CityOption(string Name, int MethodId);

public record CheckoutViewModel(CheckoutForm Form, CartViewModel Cart, IReadOnlyList<DeliveryOption> Methods, IReadOnlyList<CityOption> Cities)
{
    public DeliveryOption? Selected => Cities.FirstOrDefault(c => c.Name == Form.City) is { } city ? Methods.First(m => m.Id == city.MethodId) : null;
}

/// <summary>Müştərinin gördüyü sifariş. Ünvan və telefon göstərilmir: link başqasının əlinə keçə bilər.</summary>
public record OrderViewModel(string OrderNumber, string FirstName, OrderStatus Status, PaymentStatus PaymentStatus, DateTime CreatedAt, string City,
    string DeliveryMethodName, decimal Subtotal, decimal DeliveryFee, decimal TotalAmount, IReadOnlyList<OrderLine> Lines);
public record OrderLine(string Name, string Color, string Size, int Quantity, decimal UnitPrice, decimal TotalPrice, string? Image);

public record CustomerOrderRow(string OrderNumber, DateTime CreatedAt, OrderStatus Status, decimal TotalAmount, int ItemCount, IReadOnlyList<string?> Images);
public record CustomerOrderViewModel(OrderViewModel Order, string CustomerName, string PhoneNumber, string Address, string? PostalCode, string? Note,
    IReadOnlyList<OrderStep> Steps, IReadOnlyList<ReviewableProduct> Reviewable);
public record OrderStep(OrderStatus Status, DateTime At);
public record ReviewableProduct(string Name, string Slug, bool HasReview);
