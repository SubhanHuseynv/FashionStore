using System.Security.Cryptography;
using System.Text.Json;
using FashionStore.Data;
using FashionStore.Models.Entities;
using FashionStore.Services.Settings;
using MailKit.Net.Smtp;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Email;

/// <summary>
/// Məktublar arxa planda göndərilir: SMTP yavaş olanda səhifə gözləmir.
/// Növbə bazadadır: sayt dayansa və ya SMTP işləməsə, məktub itmir. Server göndərmə anında sönsə, məktub iki dəfə gedə bilər.
/// </summary>
public class EmailQueue : BackgroundService
{
    private static readonly TimeSpan[] RetryDelays =
    {
        TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(30), TimeSpan.FromHours(2), TimeSpan.FromHours(6)
    };
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan DatabaseRetryInterval = TimeSpan.FromMinutes(1);
    /// <summary>Götürülmüş məktuba bu müddətdə başqa server toxunmur. Göndərən server sönsə, məktub sonra yenidən götürülür.</summary>
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);

    private readonly IServiceScopeFactory _scopes;
    private readonly IEmailSender _sender;
    private readonly StoreContext _store;
    private readonly IDataProtector _protector;
    private readonly ILogger<EmailQueue> _logger;
    private readonly SemaphoreSlim _added = new(0);

    public EmailQueue(IServiceScopeFactory scopes, IEmailSender sender, StoreContext store, IDataProtectionProvider protection, ILogger<EmailQueue> logger)
    {
        _scopes = scopes;
        _sender = sender;
        _store = store;
        _protector = protection.CreateProtector("FashionStore.OutgoingEmail");
        _logger = logger;
    }

    /// <summary>
    /// Məktub çağıranın SaveChanges-i ilə, yəni sifariş və ya mesajla birlikdə yazılır. Sonra Wake çağırılır.
    /// Məzmun şifrələnir: içində şifrə bərpası və sifariş linki var, bazanı oxuyan onlardan istifadə edə bilməsin.
    /// </summary>
    public void Add(ApplicationDbContext db, EmailMessage message) => db.OutgoingEmails.Add(Create(JsonSerializer.SerializeToUtf8Bytes(message)));

    /// <summary>Göndərilməyən boş qeyd: hesab olmayanda da baza eyni işi görür, cavab müddəti hesabın olub-olmadığını bildirmir.</summary>
    public void AddDecoy(ApplicationDbContext db) => db.OutgoingEmails.Add(Create(Array.Empty<byte>()));

    /// <summary>Məktub 10 saniyəlik yoxlamanı gözləmədən götürülür.</summary>
    public void Wake() => _added.Release();

    private OutgoingEmail Create(byte[] content) => new() { Content = _protector.Protect(content), CreatedAt = DateTime.UtcNow, NextAttemptAt = DateTime.UtcNow };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var isFailing = false;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                while (await SendNextAsync(stoppingToken)) { }
                isFailing = false;
            }
            catch (Exception) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                if (!isFailing) _logger.LogError(exception, "E-poçt növbəsi oxunmadı"); // baza sönük qaldıqca hər dəfə yazılmır
                isFailing = true;
            }
            try
            {
                await _added.WaitAsync(isFailing ? DatabaseRetryInterval : PollInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    /// <summary>Vaxtı çatmış bir məktubu göndərir; belə məktub yoxdursa false.</summary>
    private async Task<bool> SendNextAsync(CancellationToken stoppingToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var now = DateTime.UtcNow;
        var claimed = await db.OutgoingEmails.FromSqlInterpolated($@"
UPDATE ""OutgoingEmails"" SET ""Attempts"" = ""Attempts"" + 1, ""NextAttemptAt"" = {now + Lease}
WHERE ""Id"" = (SELECT ""Id"" FROM ""OutgoingEmails"" WHERE ""NextAttemptAt"" <= {now} ORDER BY ""NextAttemptAt"", ""Id"" LIMIT 1 FOR UPDATE SKIP LOCKED)
RETURNING *").AsNoTracking().ToListAsync(stoppingToken);
        if (claimed.Count == 0) return false;

        var email = claimed[0];
        EmailMessage? message = null;
        try
        {
            var content = _protector.Unprotect(email.Content);
            if (content.Length > 0) message = JsonSerializer.Deserialize<EmailMessage>(content);
        }
        catch (CryptographicException)
        {
            _logger.LogError("Növbədəki məktub açılmadı (Data Protection açarı dəyişib), göndərilmədi: {EmailId}", email.Id);
        }

        if (message != null)
        {
            try
            {
                await _store.EnsureFreshAsync(); // göndərənin adı ayarlardandır, saytı açan ilk sorğu olmaya da bilər
                await _sender.SendAsync(message, stoppingToken);
            }
            catch (Exception) when (stoppingToken.IsCancellationRequested)
            {
                // Sayt dayanır: cəhd sayılmır, məktub növbəti açılışda dərhal gedir
                await db.Database.ExecuteSqlInterpolatedAsync($@"UPDATE ""OutgoingEmails"" SET ""Attempts"" = {email.Attempts - 1}, ""NextAttemptAt"" = {now} WHERE ""Id"" = {email.Id}", CancellationToken.None);
                return false;
            }
            catch (Exception exception)
            {
                // Ünvan, məktubun mətni və istisnanın mətni (ünvan ola bilər) loga yazılmır, yalnız növü və SMTP kodu
                var (error, status) = (exception.GetType().Name, (exception as SmtpCommandException)?.StatusCode);
                if (email.Attempts <= RetryDelays.Length)
                {
                    var delay = RetryDelays[email.Attempts - 1];
                    _logger.LogWarning("Məktub göndərilmədi, {Delay} sonra təkrar olunacaq: {Subject}. {ErrorType} {SmtpStatus}", delay, message.Subject, error, status);
                    await db.Database.ExecuteSqlInterpolatedAsync($@"UPDATE ""OutgoingEmails"" SET ""NextAttemptAt"" = {DateTime.UtcNow + delay} WHERE ""Id"" = {email.Id}", CancellationToken.None);
                    return true;
                }
                _logger.LogError("Məktub göndərilmədi, daha cəhd olunmayacaq: {Subject}. {ErrorType} {SmtpStatus}", message.Subject, error, status);
            }
        }
        await db.Database.ExecuteSqlInterpolatedAsync($@"DELETE FROM ""OutgoingEmails"" WHERE ""Id"" = {email.Id}", CancellationToken.None);
        return true;
    }

    public override void Dispose()
    {
        base.Dispose();
        _added.Dispose();
    }
}
