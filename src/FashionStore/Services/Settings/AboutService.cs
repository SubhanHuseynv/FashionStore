using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Models.Entities;
using FashionStore.Models.ViewModels;
using FashionStore.Services.Images;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FashionStore.Services.Settings;

/// <summary>"Haqqımızda" səhifəsi. Admin heç nə yazmayıbsa, dizaynın hazır mətni və şəkilləri göstərilir.</summary>
public class AboutService
{
    private static readonly AboutPhoto DefaultMain = new("https://images.unsplash.com/photo-1763152750611-fea3ec4b914c", "Açıq rəngli palto geyinmiş qadın, dağ mənzərəsi, ağ-qara foto");
    private static readonly AboutPhoto DefaultLeft = new("https://images.unsplash.com/photo-1606707951429-5dbb61ab34c2", "Yumşaq bej trikotajın yaxın planı");
    private static readonly AboutPhoto DefaultRight = new("https://images.unsplash.com/photo-1504563126294-c4df6546b61e", "Sahildə uzun kətan don geyinmiş qadın");

    private readonly ApplicationDbContext _db;
    private readonly ImageUploader _images;
    private readonly StoreContext _store;
    private readonly ILogger<AboutService> _logger;

    public AboutService(ApplicationDbContext db, ImageUploader images, StoreContext store, ILogger<AboutService> logger)
    {
        _db = db;
        _images = images;
        _store = store;
        _logger = logger;
    }

    private AboutPage CreateDefault() => new()
    {
        Lead = $"{_store.Name} Bakıda qurulub. Biz çox yox, yerində geyim hazırlayırıq: hər mövsüm bir-biri ilə uyğunlaşan kiçik kolleksiya, neytral rənglər, uzun ömürlü parçalar.",
        Title1 = "Parça", Text1 = "Əsas materiallarımız pambıq, kətan, yun və sıx denimdir. Parçanı əvvəlcə toxunuşuna, sonra yuyulandan sonrakı görünüşünə görə seçirik.",
        Title2 = "Biçim", Text2 = "Qəlibləri mövsümdən mövsümə dəyişmirik, təkmilləşdiririk. Bu il aldığınız şalvar gələn ilin pencəyi ilə də geyiniləcək.",
        Title3 = "Xidmət", Text3 = (_store.Settings.ReturnPeriodDays > 0 ? $"Ölçü uyğun gəlməsə, {_store.Settings.ReturnPeriodDays} gün ərzində dəyişirik. " : "") + "Sifarişi qapıda, məhsulu gördükdən sonra ödəyirsiniz."
    };

    private Task<AboutPage?> FindAsync(CancellationToken cancellationToken) => _db.AboutPages.AsNoTracking().SingleOrDefaultAsync(cancellationToken)!;

    public async Task<AboutViewModel> GetAsync(CancellationToken cancellationToken)
    {
        AboutPage? saved = null;
        try
        {
            saved = await FindAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is NpgsqlException || exception.InnerException is NpgsqlException)
        {
            _logger.LogError(exception, "\"Haqqımızda\" səhifəsi oxunmadı, hazır mətn göstərilir"); // səhifə bazasız da açılır
        }
        var page = saved ?? CreateDefault();
        var sections = new[] { (page.Title1, page.Text1), (page.Title2, page.Text2), (page.Title3, page.Text3) }
            .Where(s => s.Item1 != null || s.Item2 != null).Select(s => new AboutSection(s.Item1, s.Item2)).ToList();
        // Adminin öz şəklində təsvir yoxdursa, hazır şəklin təsviri yazılmır
        static AboutPhoto Photo(string? url, string? alt, AboutPhoto original) => url == null ? original : new AboutPhoto(url, alt ?? "");
        return new AboutViewModel(page.Lead, sections, Photo(page.MainImageUrl, page.MainImageAlt, DefaultMain),
            Photo(page.LeftImageUrl, page.LeftImageAlt, DefaultLeft), Photo(page.RightImageUrl, page.RightImageAlt, DefaultRight));
    }

    public async Task<AboutForm> GetFormAsync(CancellationToken cancellationToken)
    {
        var page = await FindAsync(cancellationToken) ?? CreateDefault();
        var form = new AboutForm
        {
            Lead = page.Lead, Title1 = page.Title1, Text1 = page.Text1, Title2 = page.Title2, Text2 = page.Text2, Title3 = page.Title3, Text3 = page.Text3,
            MainImage = new AboutImageForm { Alt = page.MainImageAlt }, LeftImage = new AboutImageForm { Alt = page.LeftImageAlt }, RightImage = new AboutImageForm { Alt = page.RightImageAlt }
        };
        Fill(form, page);
        return form;
    }

    /// <summary>Formanın göndərilməyən hissəsi: hazırkı şəkillər.</summary>
    public async Task FillAsync(AboutForm form, CancellationToken cancellationToken) => Fill(form, await FindAsync(cancellationToken));

    private static void Fill(AboutForm form, AboutPage? page)
    {
        static void Set(AboutImageForm image, string? url, AboutPhoto original) => (image.Url, image.IsOriginal) = (url ?? original.Url, url == null);
        Set(form.MainImage, page?.MainImageUrl, DefaultMain);
        Set(form.LeftImage, page?.LeftImageUrl, DefaultLeft);
        Set(form.RightImage, page?.RightImageUrl, DefaultRight);
    }

    public async Task<OperationResult> SaveAsync(AboutForm form, Guid adminId, CancellationToken cancellationToken)
    {
        var page = await _db.AboutPages.SingleOrDefaultAsync(cancellationToken);
        var isNew = page == null;
        page ??= new AboutPage();
        var images = new[] { form.MainImage, form.LeftImage, form.RightImage };
        var before = new[] { page.MainImagePublicId, page.LeftImagePublicId, page.RightImagePublicId };

        // Üç şəkil bir yerdə yüklənir: biri alınmasa, heç biri saxlanmır
        var files = images.Where(i => i.File != null).Select(i => i.File!).ToList();
        var uploaded = new List<StoredImage>();
        if (files.Count > 0)
        {
            var (result, saved) = await _images.SaveAsync(files, "about", cancellationToken);
            if (!result.Succeeded) return result;
            uploaded = saved;
        }

        var next = new Queue<StoredImage>(uploaded);
        (string? Url, string? Id, string? Alt) Next(AboutImageForm image, string? url, string? id)
        {
            if (image.File != null) (url, id) = (next.Peek().Url, next.Dequeue().PublicId);
            else if (image.Restore) (url, id) = (null, null);
            return (url, id, url == null ? null : NullIfEmpty(image.Alt));
        }
        (page.MainImageUrl, page.MainImagePublicId, page.MainImageAlt) = Next(form.MainImage, page.MainImageUrl, page.MainImagePublicId);
        (page.LeftImageUrl, page.LeftImagePublicId, page.LeftImageAlt) = Next(form.LeftImage, page.LeftImageUrl, page.LeftImagePublicId);
        (page.RightImageUrl, page.RightImagePublicId, page.RightImageAlt) = Next(form.RightImage, page.RightImageUrl, page.RightImagePublicId);
        page.Lead = Lines(form.Lead)!;
        (page.Title1, page.Text1) = (NullIfEmpty(form.Title1), Lines(form.Text1));
        (page.Title2, page.Text2) = (NullIfEmpty(form.Title2), Lines(form.Text2));
        (page.Title3, page.Text3) = (NullIfEmpty(form.Title3), Lines(form.Text3));
        page.UpdatedAt = DateTime.UtcNow;

        try
        {
            if (isNew) _db.AboutPages.Add(page);
            // Mətnin özü audit-ə yazılmır, yalnız hansı sahələrin dəyişdiyi
            var changed = isNew ? new[] { "*" } : _db.Changes(page).Keys.ToArray();
            if (changed.Length > 0) await _db.AddAuditAsync(adminId, "AboutPageUpdated", nameof(AboutPage), page.Id, new { Fields = changed });
            await _db.SaveChangesAsync(CancellationToken.None);
        }
        catch
        {
            await _images.DeleteAsync(uploaded.Select(i => (string?)i.PublicId));
            throw;
        }
        await _images.DeleteAsync(before.Except(new[] { page.MainImagePublicId, page.LeftImagePublicId, page.RightImagePublicId }));
        return OperationResult.Success;
    }

    private static string? NullIfEmpty(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static string? Lines(string? text) => NullIfEmpty(text)?.Replace("\r\n", "\n");
}
