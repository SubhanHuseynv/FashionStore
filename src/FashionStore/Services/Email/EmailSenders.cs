using FashionStore.Services.Settings;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace FashionStore.Services.Email;

/// <param name="ReplyTo">"Cavabla" düyməsinin ünvanı; boşdursa cavab göndərən ünvana gedir.</param>
public record EmailMessage(string To, string Subject, string Html, string? ReplyTo = null);

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

/// <summary>"Smtp" bölməsi. UserName və Password yalnız User Secrets və ya environment variable-dan gəlir.</summary>
public class SmtpOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? UserName { get; set; }
    public string? Password { get; set; }
    public string? FromAddress { get; set; }
    /// <summary>Boşdursa mağazanın adı istifadə olunur.</summary>
    public string? FromName { get; set; }
    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(FromAddress);
}

public class SmtpEmailSender : IEmailSender
{
    private readonly SmtpOptions _options;
    private readonly StoreContext _store;

    public SmtpEmailSender(IOptions<SmtpOptions> options, StoreContext store)
    {
        _options = options.Value;
        _store = store;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (!_options.IsConfigured) throw new InvalidOperationException("Smtp:Host və Smtp:FromAddress təyin edilməyib.");

        using var client = new SmtpClient { Timeout = 20_000 };
        // Şifrələnməmiş bağlantıya geri düşmür: server TLS dəstəkləmirsə, məktub göndərilmir
        var security = _options.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await client.ConnectAsync(_options.Host!, _options.Port, security, cancellationToken);
        if (!string.IsNullOrEmpty(_options.UserName)) await client.AuthenticateAsync(_options.UserName, _options.Password ?? "", cancellationToken);
        await client.SendAsync(MimeMessageFactory.Create(message, _options, _store.Name), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }
}

/// <summary>Development-də SMTP yoxdursa, məktub mail/ qovluğuna .eml faylı kimi yazılır.</summary>
public class FileEmailSender : IEmailSender
{
    private readonly string _folder;
    private readonly SmtpOptions _options;
    private readonly StoreContext _store;

    public FileEmailSender(IWebHostEnvironment environment, IOptions<SmtpOptions> options, StoreContext store)
    {
        _folder = Path.Combine(environment.ContentRootPath, "mail");
        _options = options.Value;
        _store = store;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_folder);
        var file = Path.Combine(_folder, $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.eml");
        await MimeMessageFactory.Create(message, _options, _store.Name).WriteToAsync(file, cancellationToken);
    }
}

internal static class MimeMessageFactory
{
    public static MimeMessage Create(EmailMessage message, SmtpOptions options, string storeName)
    {
        var mime = new MimeMessage { Subject = message.Subject, Body = new BodyBuilder { HtmlBody = message.Html }.ToMessageBody() };
        mime.From.Add(new MailboxAddress(string.IsNullOrWhiteSpace(options.FromName) ? storeName : options.FromName, options.FromAddress ?? "noreply@localhost"));
        mime.To.Add(MailboxAddress.Parse(message.To));
        if (MailboxAddress.TryParse(message.ReplyTo ?? "", out var replyTo)) mime.ReplyTo.Add(replyTo);
        return mime;
    }
}
