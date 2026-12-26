using FashionStore.Models.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FashionStore.Data.Configurations;

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.Property(o => o.OrderNumber).HasMaxLength(30);
        builder.Property(o => o.AccessTokenHash).HasMaxLength(64);
        builder.Property(o => o.FirstName).HasMaxLength(60);
        builder.Property(o => o.LastName).HasMaxLength(60);
        builder.Property(o => o.PhoneNumber).HasMaxLength(20);
        builder.Property(o => o.Email).HasMaxLength(256);
        builder.Property(o => o.City).HasMaxLength(60);
        builder.Property(o => o.Address).HasMaxLength(300);
        builder.Property(o => o.PostalCode).HasMaxLength(10);
        builder.Property(o => o.DeliveryMethodName).HasMaxLength(100);

        builder.HasIndex(o => o.OrderNumber).IsUnique();
        builder.HasIndex(o => o.CheckoutKey).IsUnique();
        builder.HasIndex(o => o.AccessTokenHash).IsUnique();
        builder.HasIndex(o => new { o.UserId, o.CreatedAt });
        builder.HasIndex(o => new { o.Status, o.CreatedAt });
        builder.HasIndex(o => o.CreatedAt);

        builder.HasOne(o => o.User).WithMany().HasForeignKey(o => o.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(o => o.DeliveryMethod).WithMany().HasForeignKey(o => o.DeliveryMethodId).OnDelete(DeleteBehavior.SetNull);
        // Eyni sifarişi iki admin eyni anda dəyişsə, ikincisi xəta alır
        builder.Property<uint>("xmin").IsRowVersion();
        builder.ToTable(t => t.HasCheckConstraint("CK_Orders_Amounts",
            "\"Subtotal\" >= 0 AND \"DeliveryFee\" >= 0 AND \"TotalAmount\" = \"Subtotal\" + \"DeliveryFee\""));
        // Aktiv sifarişin malı həmişə stokdan çıxılıb. Ləğv olunmuşda hər ikisi mümkündür: göndərilmiş mal hələ geri qayıtmaya bilər
        builder.ToTable(t => t.HasCheckConstraint("CK_Orders_ActiveHasStock", "\"IsStockDeducted\" OR \"Status\" = 'Cancelled'"));
    }
}

public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.Property(i => i.ProductName).HasMaxLength(200);
        builder.Property(i => i.Sku).HasMaxLength(60);
        builder.Property(i => i.Size).HasMaxLength(20);
        builder.Property(i => i.Color).HasMaxLength(50);
        builder.HasOne(i => i.Order).WithMany(o => o.Items).HasForeignKey(i => i.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Product).WithMany().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.ProductVariant).WithMany().HasForeignKey(i => i.ProductVariantId).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint("CK_OrderItems_Quantity", "\"Quantity\" > 0"));
        builder.ToTable(t => t.HasCheckConstraint("CK_OrderItems_Total", "\"UnitPrice\" >= 0 AND \"TotalPrice\" = \"UnitPrice\" * \"Quantity\""));
    }
}

public class OrderStatusHistoryConfiguration : IEntityTypeConfiguration<OrderStatusHistory>
{
    public void Configure(EntityTypeBuilder<OrderStatusHistory> builder)
    {
        builder.ToTable("OrderStatusHistory");
        builder.Property(h => h.ChangedByName).HasMaxLength(150);
        builder.HasIndex(h => new { h.OrderId, h.CreatedAt });
        builder.HasOne(h => h.Order).WithMany(o => o.StatusHistory).HasForeignKey(h => h.OrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(h => h.ChangedByUser).WithMany().HasForeignKey(h => h.ChangedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint("CK_OrderStatusHistory_FromStatus", "(\"FromStatus\" IS NULL) = (\"ChangeType\" = 'Created')"));
        builder.ToTable(t => t.HasCheckConstraint("CK_OrderStatusHistory_Reason",
            "\"ChangeType\" NOT IN ('Correction', 'Reopened') OR length(btrim(coalesce(\"Reason\", ''))) > 0"));
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.Property(a => a.Action).HasMaxLength(80);
        builder.Property(a => a.EntityType).HasMaxLength(80);
        builder.Property(a => a.EntityId).HasMaxLength(60);
        builder.Property(a => a.UserName).HasMaxLength(150);
        builder.Property(a => a.Details).HasMaxLength(8000).HasColumnType("jsonb");
        builder.HasIndex(a => new { a.EntityType, a.EntityId });
        builder.HasIndex(a => a.CreatedAt);
        builder.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class DeliveryMethodConfiguration : IEntityTypeConfiguration<DeliveryMethod>
{
    public void Configure(EntityTypeBuilder<DeliveryMethod> builder)
    {
        builder.Property(m => m.Name).HasMaxLength(100);
        builder.HasIndex(m => m.Name).IsUnique();
        builder.ToTable(t => t.HasCheckConstraint("CK_DeliveryMethods_Price", "\"Price\" >= 0"));
    }
}

public class DeliveryCityConfiguration : IEntityTypeConfiguration<DeliveryCity>
{
    public void Configure(EntityTypeBuilder<DeliveryCity> builder)
    {
        builder.Property(c => c.Name).HasMaxLength(60);
        builder.HasIndex(c => c.Name).IsUnique();
        builder.HasOne(c => c.DeliveryMethod).WithMany(m => m.Cities).HasForeignKey(c => c.DeliveryMethodId).OnDelete(DeleteBehavior.Restrict);
    }
}
