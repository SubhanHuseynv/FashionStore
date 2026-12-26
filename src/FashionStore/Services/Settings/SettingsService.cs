using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Services.Images;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Settings;

public class SettingsService
{
    private readonly ApplicationDbContext _db;
    private readonly ImageUploader _images;
    private readonly StoreContext _store;

    public SettingsService(ApplicationDbContext db, ImageUploader images, StoreContext store)
    {
        _db = db;
        _images = images;
        _store = store;
    }

    public async Task<SettingsForm> GetFormAsync(CancellationToken cancellationToken)
    {
        var s = await _db.StoreSettings.AsNoTracking().SingleOrDefaultAsync(cancellationToken) ?? new StoreSettings { StoreName = StoreSettings.DefaultName };
        var form = new SettingsForm
        {
            StoreName = s.StoreName, ContactEmail = s.ContactEmail, PhoneNumber = s.PhoneNumber, Address = s.Address, WorkingHours = s.WorkingHours,
            InstagramUrl = s.InstagramUrl, FreeDeliveryThreshold = s.FreeDeliveryThreshold, Currency = s.Currency, ReturnPeriodDays = s.ReturnPeriodDays,
            LowStockThreshold = s.LowStockThreshold, PrimaryColor = s.PrimaryColor, SecondaryColor = s.SecondaryColor, SaleColor = s.SaleColor,
            MetaTitle = s.MetaTitle, MetaDescription = s.MetaDescription
        };
        await FillAsync(form, cancellationToken);
        return form;
    }

    /// <summary>Formanın göndərilməyən hissəsi.</summary>
    public async Task FillAsync(SettingsForm form, CancellationToken cancellationToken)
    {
        var saved = await _db.StoreSettings.Select(s => new { s.LogoUrl, s.Currency }).SingleOrDefaultAsync(cancellationToken);
        form.LogoUrl = saved?.LogoUrl;
        form.IsCurrencyLocked = await _db.Orders.AnyAsync(cancellationToken);
        if (form.IsCurrencyLocked) form.Currency = saved?.Currency;
    }

    public async Task<OperationResult> SaveAsync(SettingsForm form, Guid adminId, CancellationToken cancellationToken)
    {
        var settings = await _db.StoreSettings.SingleOrDefaultAsync(cancellationToken);
        var isNew = settings == null;
        settings ??= new StoreSettings();
        var currency = await _db.Orders.AnyAsync(cancellationToken) ? settings.Currency : form.Currency ?? settings.Currency;

        StoredImage? uploaded = null;
        if (form.Logo != null)
        {
            var (result, saved) = await _images.SaveAsync(new[] { form.Logo }, "store", cancellationToken);
            if (!result.Succeeded) return result with { Field = nameof(form.Logo) };
            uploaded = saved[0];
        }

        var oldLogo = settings.LogoPublicId;
        settings.StoreName = form.StoreName!.Trim();
        settings.ContactEmail = NullIfEmpty(form.ContactEmail);
        settings.PhoneNumber = NullIfEmpty(form.PhoneNumber);
        settings.Address = NullIfEmpty(form.Address);
        settings.WorkingHours = NullIfEmpty(form.WorkingHours);
        settings.InstagramUrl = NullIfEmpty(form.InstagramUrl);
        settings.FreeDeliveryThreshold = form.FreeDeliveryThreshold;
        settings.Currency = currency;
        settings.ReturnPeriodDays = form.ReturnPeriodDays!.Value;
        settings.LowStockThreshold = form.LowStockThreshold!.Value;
        settings.PrimaryColor = form.PrimaryColor!;
        settings.SecondaryColor = form.SecondaryColor!;
        settings.SaleColor = form.SaleColor!;
        settings.MetaTitle = NullIfEmpty(form.MetaTitle);
        settings.MetaDescription = NullIfEmpty(form.MetaDescription);
        if (uploaded != null || form.RemoveLogo)
        {
            settings.LogoUrl = uploaded?.Url;
            settings.LogoPublicId = uploaded?.PublicId;
        }
        settings.UpdatedAt = DateTime.UtcNow;

        try
        {
            if (isNew) _db.StoreSettings.Add(settings);
            else if (_db.Changes(settings) is { Count: > 0 } changes) await _db.AddAuditAsync(adminId, "SettingsUpdated", nameof(StoreSettings), settings.Id, changes);
            await _db.SaveChangesAsync(CancellationToken.None);
        }
        catch
        {
            await _images.DeleteAsync(new[] { uploaded?.PublicId });
            throw;
        }
        if (oldLogo != settings.LogoPublicId) await _images.DeleteAsync(new[] { oldLogo });
        await _store.ReloadAsync();
        return OperationResult.Success;
    }

    private static string? NullIfEmpty(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
