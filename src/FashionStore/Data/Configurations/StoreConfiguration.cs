using FashionStore.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FashionStore.Data.Configurations;

public class StoreSettingsConfiguration : IEntityTypeConfiguration<StoreSettings>
{
    public void Configure(EntityTypeBuilder<StoreSettings> builder)
    {
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.StoreName).HasMaxLength(100);
        builder.Property(s => s.Currency).HasMaxLength(3);
        builder.Property(s => s.PrimaryColor).HasMaxLength(7);
        builder.Property(s => s.SecondaryColor).HasMaxLength(7);
        builder.Property(s => s.SaleColor).HasMaxLength(7);
        builder.ToTable(t => t.HasCheckConstraint("CK_StoreSettings_SingleRow", "\"Id\" = 1"));
        builder.ToTable(t => t.HasCheckConstraint("CK_StoreSettings_Values",
            "\"FreeDeliveryThreshold\" >= 0 AND \"ReturnPeriodDays\" >= 0 AND \"LowStockThreshold\" >= 0"));
        // Rənglər CSS-ə yazılacaq, ona görə yalnız #rrggbb qəbul olunur
        builder.ToTable(t => t.HasCheckConstraint("CK_StoreSettings_Colors",
            "\"PrimaryColor\" ~ '^#[0-9a-fA-F]{6}$' AND \"SecondaryColor\" ~ '^#[0-9a-fA-F]{6}$' AND \"SaleColor\" ~ '^#[0-9a-fA-F]{6}$'"));
    }
}

public class AboutPageConfiguration : IEntityTypeConfiguration<AboutPage>
{
    public void Configure(EntityTypeBuilder<AboutPage> builder)
    {
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Lead).HasMaxLength(600);
        foreach (var title in new[] { nameof(AboutPage.Title1), nameof(AboutPage.Title2), nameof(AboutPage.Title3) }) builder.Property(title).HasMaxLength(80);
        foreach (var text in new[] { nameof(AboutPage.Text1), nameof(AboutPage.Text2), nameof(AboutPage.Text3) }) builder.Property(text).HasMaxLength(1000);
        builder.ToTable(t => t.HasCheckConstraint("CK_AboutPages_SingleRow", "\"Id\" = 1"));
    }
}

public class BannerConfiguration : IEntityTypeConfiguration<Banner>
{
    public void Configure(EntityTypeBuilder<Banner> builder)
    {
        builder.HasIndex(b => new { b.Placement, b.IsActive, b.DisplayOrder });
        builder.ToTable(t => t.HasCheckConstraint("CK_Banners_Dates", "\"EndsAt\" > \"StartsAt\""));
    }
}

public class CampaignConfiguration : IEntityTypeConfiguration<Campaign>
{
    public void Configure(EntityTypeBuilder<Campaign> builder)
    {
        builder.Property(c => c.Name).HasMaxLength(150);
        builder.HasIndex(c => new { c.IsActive, c.StartsAt, c.EndsAt });
        builder.ToTable(t => t.HasCheckConstraint("CK_Campaigns_Dates", "\"EndsAt\" > \"StartsAt\""));
        builder.ToTable(t => t.HasCheckConstraint("CK_Campaigns_Discount",
            "\"DiscountValue\" > 0 AND (\"DiscountType\" <> 'Percentage' OR \"DiscountValue\" < 100)"));
    }
}

public class CampaignProductConfiguration : IEntityTypeConfiguration<CampaignProduct>
{
    public void Configure(EntityTypeBuilder<CampaignProduct> builder)
    {
        builder.HasKey(cp => new { cp.CampaignId, cp.ProductId });
        builder.HasOne(cp => cp.Campaign).WithMany(c => c.Products).HasForeignKey(cp => cp.CampaignId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(cp => cp.Product).WithMany().HasForeignKey(cp => cp.ProductId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ContactMessageConfiguration : IEntityTypeConfiguration<ContactMessage>
{
    public void Configure(EntityTypeBuilder<ContactMessage> builder)
    {
        builder.Property(m => m.Name).HasMaxLength(100);
        builder.Property(m => m.Email).HasMaxLength(256);
        builder.Property(m => m.Message).HasMaxLength(4000);
        builder.HasIndex(m => new { m.IsRead, m.CreatedAt });
    }
}

public class NewsletterSubscriberConfiguration : IEntityTypeConfiguration<NewsletterSubscriber>
{
    public void Configure(EntityTypeBuilder<NewsletterSubscriber> builder)
    {
        builder.Property(s => s.Email).HasMaxLength(256);
        builder.HasIndex(s => s.Email).IsUnique();
    }
}

public class OutgoingEmailConfiguration : IEntityTypeConfiguration<OutgoingEmail>
{
    public void Configure(EntityTypeBuilder<OutgoingEmail> builder) => builder.HasIndex(e => e.NextAttemptAt);
}
