using System.Text;
using System.Text.Encodings.Web;
using FashionStore.Areas.Admin.Models;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Models.ViewModels;
using FashionStore.Services.Email;
using FashionStore.Services.Settings;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services;

/// <summary>Saytdan gələn mesajlar və xəbər bülleteninin abunəçiləri. Ad, ünvan və mətn loga və audit qeydinə yazılmır.</summary>
public class InboxService
{
    public const int MaxMessageLength = 1000;
    private const int PageSize = 25;
    private static readonly TimeSpan RepeatWindow = TimeSpan.FromMinutes(10);

    /// <summary>Saatda ən çoxu bu qədər bildiriş: mesaj axını poçt xidmətinin limitini bitirib sifariş məktublarını dayandırmasın.</summary>
    private const int NotificationsPerHour = 20;

    private readonly ApplicationDbContext _db;
    private readonly EmailQueue _emails;
    private readonly StoreContext _store;
    private readonly IConfiguration _configuration;

    public InboxService(ApplicationDbContext db, EmailQueue emails, StoreContext store, IConfiguration configuration)
    {
        _db = db;
        _emails = emails;
        _store = store;
        _configuration = configuration;
    }

    /// <summary>Brauzer sətir sonunu iki simvolla göndərir, amma maxlength onu bir simvol sayır.</summary>
    public static string Normalize(string? text) => (text ?? "").Replace("\r\n", "\n").Trim();

    // ----- Mağaza -----

    public async Task SendMessageAsync(ContactForm form)
    {
        if (!string.IsNullOrEmpty(form.Website)) return; // bot cavabdan fərqi görmür
        var (email, text, since) = (NormalizeEmail(form.Email), Normalize(form.Message), DateTime.UtcNow - RepeatWindow);
        if (await _db.ContactMessages.AnyAsync(m => m.Email == email && m.Message == text && m.CreatedAt > since)) return; // təkrar göndərmə
        var message = new ContactMessage { Name = form.Name!.Trim(), Email = email, Message = text, CreatedAt = DateTime.UtcNow };
        var hourAgo = message.CreatedAt.AddHours(-1);
        if (_store.Settings.ContactEmail is { Length: > 0 } recipient && await _db.ContactMessages.CountAsync(m => m.CreatedAt > hourAgo) < NotificationsPerHour)
            _emails.Add(_db, CreateNotification(message, recipient));
        _db.ContactMessages.Add(message);
        await _db.SaveChangesAsync();
        _emails.Wake();
    }

    private EmailMessage CreateNotification(ContactMessage message, string recipient)
    {
        static string E(string text) => HtmlEncoder.Default.Encode(text);
        var html = $"<p><b>{E(message.Name)}</b> ({E(message.Email)}) saytdan yazıb:</p><p>{string.Join("<br>", message.Message.Split('\n').Select(E))}</p>";
        var baseUrl = _configuration["Site:BaseUrl"];
        html += "<p>Bu məktuba cavab yazsanız, cavab birbaşa göndərənə gedəcək."
            + (string.IsNullOrWhiteSpace(baseUrl) ? "" : $" <a href=\"{E(baseUrl.TrimEnd('/') + "/admin/mesajlar")}\">Bütün mesajlar</a>") + "</p>";
        return new EmailMessage(recipient, "Saytdan yeni mesaj", html, message.Email);
    }

    /// <summary>Ünvanın artıq siyahıda olub-olmadığı bildirilmir.</summary>
    public async Task SubscribeAsync(NewsletterForm form)
    {
        if (!string.IsNullOrEmpty(form.Website)) return;
        await _db.Database.ExecuteSqlInterpolatedAsync($@"
INSERT INTO ""NewsletterSubscribers"" (""Email"", ""CreatedAt"") VALUES ({NormalizeEmail(form.Email)}, {DateTime.UtcNow}) ON CONFLICT (""Email"") DO NOTHING");
    }

    private static string NormalizeEmail(string? email) => email!.Trim().ToLowerInvariant();

    // ----- Admin panel -----

    public Task<int> CountUnreadAsync() => _db.ContactMessages.CountAsync(m => !m.IsRead);

    public async Task<MessageListViewModel> GetMessagesAsync(bool showAll, int page, CancellationToken cancellationToken)
    {
        var query = _db.ContactMessages.AsNoTracking().Where(m => showAll || !m.IsRead).OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id);
        return new MessageListViewModel(showAll, await CountUnreadAsync(), await PagedList<ContactMessage>.CreateAsync(query, page, PageSize, cancellationToken));
    }

    public async Task<OperationResult> SetReadAsync(int id, bool isRead)
    {
        if (await _db.ContactMessages.FindAsync(id) is not { } message) return OperationResult.Fail("Mesaj tapılmadı.");
        message.IsRead = isRead;
        await _db.SaveChangesAsync();
        return OperationResult.Success;
    }

    public async Task<OperationResult> DeleteMessageAsync(int id, Guid adminId) =>
        await DeleteAsync(await _db.ContactMessages.FindAsync(id), id, adminId, "ContactMessageDeleted", "Mesaj tapılmadı.");

    public async Task<SubscriberListViewModel> GetSubscribersAsync(string? q, int page, CancellationToken cancellationToken)
    {
        var query = _db.NewsletterSubscribers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var text = SearchPattern.CreateRaw(q);
            query = query.Where(s => EF.Functions.ILike(s.Email, text, SearchPattern.Escape));
        }
        return new SubscriberListViewModel(q, await PagedList<NewsletterSubscriber>.CreateAsync(query.OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id), page, PageSize, cancellationToken));
    }

    public async Task<OperationResult> DeleteSubscriberAsync(int id, Guid adminId) =>
        await DeleteAsync(await _db.NewsletterSubscribers.FindAsync(id), id, adminId, "SubscriberDeleted", "Abunəçi tapılmadı.");

    /// <summary>Bütün siyahı CSV kimi. Müştəri məlumatı çıxarıldığı üçün audit-ə yazılır.</summary>
    public async Task<byte[]> ExportSubscribersAsync(Guid adminId)
    {
        var rows = await _db.NewsletterSubscribers.AsNoTracking().OrderBy(s => s.Id).ToListAsync();
        await _db.AddAuditAsync(adminId, "SubscribersExported", nameof(NewsletterSubscriber), "*", new { rows.Count });
        await _db.SaveChangesAsync();
        var csv = new StringBuilder("Email,SubscribedAt\r\n");
        foreach (var row in rows) csv.Append(CsvCell(row.Email)).Append(',').Append(StoreClock.ToLocal(row.CreatedAt).ToString("yyyy-MM-dd HH:mm")).Append("\r\n");
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
    }

    /// <summary>"=", "+", "-", "@" ilə başlayan xananı Excel düstur kimi icra edir; apostrof onu mətn saxlayır.</summary>
    private static string CsvCell(string value) => $"\"{(value[0] is '=' or '+' or '-' or '@' ? "'" : "")}{value.Replace("\"", "\"\"")}\"";

    private async Task<OperationResult> DeleteAsync<T>(T? entity, int id, Guid adminId, string action, string missing) where T : class
    {
        if (entity == null) return OperationResult.Fail(missing);
        _db.Remove(entity);
        await _db.AddAuditAsync(adminId, action, typeof(T).Name, id);
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return OperationResult.Fail(missing); } // başqa admin eyni anda silib
        return OperationResult.Success;
    }
}
