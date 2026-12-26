using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using FashionStore.Models.ViewModels;
using FashionStore.Services.Images;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Marketing;

public class BannerService
{
    // Banner əlavə olunmayan yerlərdə dizaynın öz şəkli və mətni qalır
    private static readonly HomeBanner DefaultHero = new("Az geyim,\nçox kombin", "Neytral rənglər, təbii parçalar və illərlə geyiniləcək biçimlər.",
        "https://images.unsplash.com/photo-1762810664585-9e25b74bcdcd", "Açıq rəngli köynək və şalvar geyinmiş qadın və kişi qayalıqda oturub");
    private static readonly HomeBanner DefaultWomen = new("Qadın kolleksiyası", null,
        "https://images.unsplash.com/photo-1764298493197-a1c1cce57800", "Sərbəst biçimli açıq rəngli don geyinmiş qadın, beton divar qarşısında");
    private static readonly HomeBanner DefaultMen = new("Kişi kolleksiyası", null,
        "https://images.unsplash.com/photo-1763293203909-47fc323a9ac9", "Sahildə açıq rəngli kətan köynək geyinmiş kişi");
    private static readonly HomeBanner DefaultPromo = new("Mövsüm sonu endirimi", "Seçilmiş palto, trikotaj və cinslər endirimlə. Ölçülər məhduddur.",
        "https://images.unsplash.com/photo-1603189343302-e603f7add05a", "Geniş biçimli qara palto geyinmiş model, ağ fonda", "/magaza?sale=true", "Endirimə bax");

    private readonly ApplicationDbContext _db;
    private readonly ImageUploader _images;

    public BannerService(ApplicationDbContext db, ImageUploader images)
    {
        _db = db;
        _images = images;
    }

    /// <param name="hasSale">Endirimli məhsul yoxdursa, dizaynın hazır endirim bölməsi göstərilmir.</param>
    public async Task<HomeBanners> GetHomeAsync(bool hasSale, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var all = await _db.Banners.AsNoTracking().OrderBy(b => b.DisplayOrder).ThenByDescending(b => b.Id).ToListAsync(cancellationToken);
        HomeBanner? Find(BannerPlacement placement) => all
            .Where(b => b.Placement == placement && Schedule.State(b.IsActive, b.StartsAt, b.EndsAt, now) == ScheduleState.Active)
            .Select(b => new HomeBanner(b.Title, b.Subtitle, b.ImageUrl, b.AltText ?? "", b.LinkUrl, b.LinkText)).FirstOrDefault();
        // Admin bu yer üçün banner yaradıb dayandırıbsa, endirim bölməsi gizli qalır
        var promo = all.Any(b => b.Placement == BannerPlacement.HomePromo) || !hasSale ? null : DefaultPromo;
        return new HomeBanners(Find(BannerPlacement.HomeHero) ?? DefaultHero, Find(BannerPlacement.HomeWomen) ?? DefaultWomen,
            Find(BannerPlacement.HomeMen) ?? DefaultMen, Find(BannerPlacement.HomePromo) ?? promo);
    }

    public async Task<List<BannerRow>> GetListAsync(CancellationToken cancellationToken) =>
        (await _db.Banners.OrderBy(b => b.DisplayOrder).ThenByDescending(b => b.Id)
            .Select(b => new BannerRow(b.Id, b.Placement, b.Title, b.ImageUrl, b.DisplayOrder, b.IsActive, b.StartsAt, b.EndsAt)).ToListAsync(cancellationToken))
        .OrderBy(b => b.Placement).ToList();

    public async Task<BannerForm?> GetFormAsync(int id, CancellationToken cancellationToken)
    {
        var b = await _db.Banners.AsNoTracking().SingleOrDefaultAsync(b => b.Id == id, cancellationToken);
        return b == null ? null : new BannerForm
        {
            Id = b.Id, Placement = b.Placement, Title = b.Title, Subtitle = b.Subtitle, AltText = b.AltText, LinkUrl = b.LinkUrl, LinkText = b.LinkText,
            DisplayOrder = b.DisplayOrder, IsActive = b.IsActive, ImageUrl = b.ImageUrl,
            StartsAt = b.StartsAt == null ? null : StoreClock.ToLocal(b.StartsAt.Value), EndsAt = b.EndsAt == null ? null : StoreClock.ToLocal(b.EndsAt.Value)
        };
    }

    public async Task FillAsync(BannerForm form, CancellationToken cancellationToken) =>
        form.ImageUrl = await _db.Banners.Where(b => b.Id == form.Id).Select(b => b.ImageUrl).SingleOrDefaultAsync(cancellationToken);

    public async Task<OperationResult> SaveAsync(BannerForm form, CancellationToken cancellationToken)
    {
        var banner = form.Id == 0 ? new Banner() : await _db.Banners.FindAsync(new object[] { form.Id }, cancellationToken);
        if (banner == null) return OperationResult.Fail("Banner tapılmadı.");
        if (form.Id == 0 && form.Image == null) return OperationResult.Fail("Şəkil seçin.", nameof(form.Image));

        StoredImage? uploaded = null;
        if (form.Image != null)
        {
            var (result, saved) = await _images.SaveAsync(new[] { form.Image }, "banners", cancellationToken);
            if (!result.Succeeded) return result with { Field = nameof(form.Image) };
            uploaded = saved[0];
        }

        var oldImage = banner.ImagePublicId;
        banner.Placement = form.Placement!.Value;
        banner.Title = form.Title!.Trim().Replace("\r\n", "\n");
        banner.Subtitle = NullIfEmpty(form.Subtitle);
        banner.AltText = NullIfEmpty(form.AltText);
        banner.LinkUrl = NullIfEmpty(form.LinkUrl);
        banner.LinkText = NullIfEmpty(form.LinkText);
        banner.DisplayOrder = form.DisplayOrder ?? 0;
        banner.IsActive = form.IsActive;
        banner.StartsAt = form.StartsAt == null ? null : StoreClock.ToUtc(form.StartsAt.Value);
        banner.EndsAt = form.EndsAt == null ? null : StoreClock.ToUtc(form.EndsAt.Value);
        if (uploaded != null) (banner.ImageUrl, banner.ImagePublicId) = (uploaded.Url, uploaded.PublicId);
        if (form.Id == 0) _db.Banners.Add(banner);
        try
        {
            await _db.SaveChangesAsync(CancellationToken.None);
        }
        catch
        {
            await _images.DeleteAsync(new[] { uploaded?.PublicId });
            throw;
        }
        if (oldImage != banner.ImagePublicId) await _images.DeleteAsync(new[] { oldImage });
        return OperationResult.Success;
    }

    public async Task<OperationResult> DeleteAsync(int id)
    {
        var banner = await _db.Banners.FindAsync(id);
        if (banner == null) return OperationResult.Fail("Banner tapılmadı.");
        _db.Banners.Remove(banner);
        await _db.SaveChangesAsync();
        await _images.DeleteAsync(new[] { banner.ImagePublicId });
        return OperationResult.Success;
    }

    private static string? NullIfEmpty(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
