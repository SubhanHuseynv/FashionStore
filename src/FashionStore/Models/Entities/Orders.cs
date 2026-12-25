using FashionStore.Models.Enums;

namespace FashionStore.Models.Entities;

/// <summary>Alıcı, çatdırılma və məbləğlər sifariş anındakı surətdir; sonrakı dəyişikliklər köhnə sifarişə təsir etmir.</summary>
public class Order
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = null!;

    /// <summary>Qonaq sifarişində boşdur.</summary>
    public Guid? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    /// <summary>Qonağa verilən təsadüfi giriş tokeninin SHA-256 hash-i. Tokenin özü bazada saxlanmır.</summary>
    public string AccessTokenHash { get; set; } = null!;
    /// <summary>Checkout formasının birdəfəlik açarı: təkrar göndərilən form ikinci sifariş yaratmır.</summary>
    public Guid CheckoutKey { get; set; }

    public string FirstName { get; set; } = null!;
    public string LastName { get; set; } = null!;
    public string CustomerName => $"{FirstName} {LastName}";
    public string PhoneNumber { get; set; } = null!;
    public string? Email { get; set; }
    public string City { get; set; } = null!;
    public string Address { get; set; } = null!;
    public string? PostalCode { get; set; }
    public string? Note { get; set; }

    public int? DeliveryMethodId { get; set; }
    public DeliveryMethod? DeliveryMethod { get; set; }
    public string DeliveryMethodName { get; set; } = null!;

    public decimal Subtotal { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal TotalAmount { get; set; }

    public OrderStatus Status { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public PaymentStatus PaymentStatus { get; set; }

    /// <summary>
    /// Bu sifarişin malı hazırda stokdan çıxılıbmı. Ləğv yalnız true olanda stoku qaytarır,
    /// bərpa yalnız false olanda yenidən çıxır, ona görə statusu neçə dəfə dəyişmək stoku ikiqat artırmır.
    /// </summary>
    public bool IsStockDeducted { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public List<OrderItem> Items { get; } = new();
    public List<OrderStatusHistory> StatusHistory { get; } = new();
}

public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int ProductVariantId { get; set; }
    public ProductVariant ProductVariant { get; set; } = null!;

    public string ProductName { get; set; } = null!;
    public string Sku { get; set; } = null!;
    public string Size { get; set; } = null!;
    public string Color { get; set; } = null!;
    public string? ImageUrl { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalPrice { get; set; }
}

/// <summary>Sifariş statusunun audit tarixçəsi. Bazadakı trigger UPDATE və DELETE əməliyyatlarını rədd edir.</summary>
public class OrderStatusHistory
{
    public long Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;

    /// <summary>Yalnız ilk qeyddə (sifariş yaradılanda) boşdur.</summary>
    public OrderStatus? FromStatus { get; set; }
    public OrderStatus ToStatus { get; set; }
    public OrderStatusChangeType ChangeType { get; set; }
    public PaymentStatus? FromPaymentStatus { get; set; }
    public PaymentStatus ToPaymentStatus { get; set; }
    public StockEffect StockEffect { get; set; }

    /// <summary>Dəyişikliyi edən istifadəçi; qonaq və sistem qeydlərində boşdur.</summary>
    public Guid? ChangedByUserId { get; set; }
    public ApplicationUser? ChangedByUser { get; set; }
    public string ChangedByName { get; set; } = null!;
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Kritik əməliyyatların ümumi audit jurnalı (status düzəlişi, stok, ayarlar). Yalnız əlavə olunur.</summary>
public class AuditLog
{
    public long Id { get; set; }
    public string Action { get; set; } = null!;
    public string EntityType { get; set; } = null!;
    public string EntityId { get; set; } = null!;
    public Guid? UserId { get; set; }
    public ApplicationUser? User { get; set; }
    public string UserName { get; set; } = null!;
    public string? Reason { get; set; }
    /// <summary>JSON. Şifrə, token və digər secret-lər buraya yazılmır.</summary>
    public string? Details { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class DeliveryMethod
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;

    public List<DeliveryCity> Cities { get; } = new();
}

/// <summary>Şəhər checkout siyahısında görünür və çatdırılma üsulunu müəyyən edir.</summary>
public class DeliveryCity
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public int DeliveryMethodId { get; set; }
    public DeliveryMethod DeliveryMethod { get; set; } = null!;
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
