using FashionStore.Models.Enums;

namespace FashionStore.Models.Entities;

/// <summary>Mağazanın ayarları: cədvəldə həmişə bir sətir (Id = 1) var.</summary>
public class StoreSettings
{
    public const int SingletonId = 1;
    public const string DefaultName = "NARIN";

    public int Id { get; set; } = SingletonId;
    public string StoreName { get; set; } = null!;
    public string? LogoUrl { get; set; }
    public string? LogoPublicId { get; set; }
    public string? ContactEmail { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Address { get; set; }
    public string? WorkingHours { get; set; }
    public string? InstagramUrl { get; set; }

    /// <summary>Boşdursa pulsuz çatdırılma həddi yoxdur. Qiymətlər DeliveryMethod-dadır.</summary>
    public decimal? FreeDeliveryThreshold { get; set; }
    public string Currency { get; set; } = "AZN";
    public int ReturnPeriodDays { get; set; } = 14;
    public int LowStockThreshold { get; set; } = 5;

    public string PrimaryColor { get; set; } = "#161616";
    public string SecondaryColor { get; set; } = "#f4efe6";
    public string SaleColor { get; set; } = "#8c2f1f";
    public string? MetaTitle { get; set; }
    public string? MetaDescription { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>"Haqqımızda" səhifəsi: ən çoxu bir sətir (Id = 1). Sətir və ya şəkil yoxdursa, dizaynın hazır məzmunu göstərilir.</summary>
public class AboutPage
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;
    public string Lead { get; set; } = null!;
    public string? Title1 { get; set; }
    public string? Text1 { get; set; }
    public string? Title2 { get; set; }
    public string? Text2 { get; set; }
    public string? Title3 { get; set; }
    public string? Text3 { get; set; }
    public string? MainImageUrl { get; set; }
    public string? MainImagePublicId { get; set; }
    public string? MainImageAlt { get; set; }
    public string? LeftImageUrl { get; set; }
    public string? LeftImagePublicId { get; set; }
    public string? LeftImageAlt { get; set; }
    public string? RightImageUrl { get; set; }
    public string? RightImagePublicId { get; set; }
    public string? RightImageAlt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class Banner
{
    public int Id { get; set; }
    public BannerPlacement Placement { get; set; }
    public string Title { get; set; } = null!;
    public string? Subtitle { get; set; }
    public string ImageUrl { get; set; } = null!;
    public string? ImagePublicId { get; set; }
    public string? AltText { get; set; }
    public string? LinkUrl { get; set; }
    public string? LinkText { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime? StartsAt { get; set; }
    public DateTime? EndsAt { get; set; }
}

public class Campaign
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public DiscountType DiscountType { get; set; }
    public decimal DiscountValue { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public bool IsActive { get; set; } = true;

    public List<CampaignProduct> Products { get; } = new();
}

public class CampaignProduct
{
    public int CampaignId { get; set; }
    public Campaign Campaign { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
}

public class ContactMessage
{
    public int Id { get; set; }
    public string Name { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string Message { get; set; } = null!;
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class NewsletterSubscriber
{
    public int Id { get; set; }
    /// <summary>Kiçik hərflərlə saxlanır.</summary>
    public string Email { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
}

/// <summary>Göndərilməyi gözləyən məktub. Göndəriləndən sonra silinir.</summary>
public class OutgoingEmail
{
    public long Id { get; set; }
    /// <summary>Şifrələnmiş EmailMessage: içində ünvan və gizli linklər var.</summary>
    public byte[] Content { get; set; } = null!;
    public int Attempts { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime NextAttemptAt { get; set; }
}
