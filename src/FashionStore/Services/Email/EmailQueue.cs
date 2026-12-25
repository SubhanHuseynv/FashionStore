using System.Threading.Channels;

namespace FashionStore.Services.Email;

/// <summary>
/// Məktublar arxa planda göndərilir: SMTP yavaş olanda səhifə gözləmir, cavab müddəti də hesabın olub-olmadığını bildirmir.
/// Növbə yaddaşdadır, tətbiq dayananda göndərilməmiş məktub itir.
/// </summary>
public class EmailQueue : BackgroundService
{
    private static readonly TimeSpan[] RetryDelays = { TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30) };

    private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(1000);
    private readonly IEmailSender _sender;
    private readonly ILogger<EmailQueue> _logger;

    public EmailQueue(IEmailSender sender, ILogger<EmailQueue> logger)
    {
        _sender = sender;
        _logger = logger;
    }

    public void Enqueue(EmailMessage message)
    {
        if (!_channel.Writer.TryWrite(message)) _logger.LogError("E-poçt növbəsi doludur, məktub göndərilmədi: {Subject}", message.Subject);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in _channel.Reader.ReadAllAsync(stoppingToken)) await SendWithRetryAsync(message, stoppingToken);
    }

    // Ünvan və məktubun mətni (şifrə bərpası linki) loga yazılmır
    private async Task SendWithRetryAsync(EmailMessage message, CancellationToken stoppingToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await _sender.SendAsync(message, stoppingToken);
                return;
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                if (attempt == RetryDelays.Length)
                {
                    _logger.LogError("Məktub göndərilmədi: {Subject}. {ErrorType}", message.Subject, exception.GetType().Name);
                    return;
                }
                await Task.Delay(RetryDelays[attempt], stoppingToken);
            }
        }
    }
}
