using System.Text;
using System.Text.Encodings.Web;
using FashionStore.Data;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using FashionStore.Services.Email;
using FashionStore.Services.Settings;

namespace FashionStore.Services.Orders;

/// <summary>Sifariş məktubları. Çağıranın SaveChanges-i ilə növbəyə yazılır: sifariş və ya status yazılmasa, məktub da getmir.</summary>
public class OrderEmails
{
    private readonly ApplicationDbContext _db;
    private readonly EmailQueue _emails;
    private readonly StoreContext _store;
    private readonly IConfiguration _configuration;
    private readonly ILogger<OrderEmails> _logger;

    public OrderEmails(ApplicationDbContext db, EmailQueue emails, StoreContext store, IConfiguration configuration, ILogger<OrderEmails> logger)
    {
        _db = db;
        _emails = emails;
        _store = store;
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>Tranzaksiya bitəndən sonra çağırılır.</summary>
    public void Wake() => _emails.Wake();

    /// <summary>Müştəriyə (e-poçt yazıbsa) təsdiq, mağazaya bildiriş. Sifarişin Id-si artıq olmalıdır: admin linki ona bağlıdır.</summary>
    public void AddCreated(Order order, string token)
    {
        if (order.Email != null)
        {
            var link = Link("/sifaris/izle?token=" + token, "Sifarişin vəziyyətinə baxın");
            Add(order.Email, $"Sifariş {order.OrderNumber} qəbul olundu",
                $"<p>Salam, {E(order.FirstName)}.</p><p>{order.OrderNumber} nömrəli sifarişiniz qəbul olundu.</p>{Items(order)}<p>Ödənişi məhsulları təhvil alarkən nağd edəcəksiniz.</p>"
                + (link == null ? "" : $"<p>{link}. Bu linki başqasına göndərməyin.</p>"));
        }

        if (_store.Settings.ContactEmail is not { Length: > 0 } recipient)
        {
            _logger.LogWarning("Ayarlarda əlaqə e-poçtu yoxdur, yeni sifariş bildirişi göndərilmədi: {OrderNumber}", order.OrderNumber);
            return;
        }
        var html = $"<p>Yeni sifariş: <b>{order.OrderNumber}</b></p><p>{E(order.CustomerName)}<br>{E(order.PhoneNumber)}{(order.Email == null ? "" : "<br>" + E(order.Email))}<br>"
            + $"{E(order.City)}, {E(order.Address)}{(order.PostalCode == null ? "" : ", " + E(order.PostalCode))}</p>"
            + (order.Note == null ? "" : $"<p>Qeyd: {string.Join("<br>", order.Note.Replace("\r\n", "\n").Split('\n').Select(E))}</p>")
            + Items(order) + (Link($"/admin/sifarisler/{order.Id}", "Sifarişi idarə panelində açın") is { } admin ? $"<p>{admin}</p>" : "");
        Add(recipient, $"Yeni sifariş {order.OrderNumber}", html, order.Email);
    }

    /// <summary>
    /// Adminin yazdığı səbəb daxili qeyddir, məktuba düşmür. Qonaq sifarişinin izləmə linki bazada yalnız hash kimi saxlanır,
    /// ona görə burada təkrarlanmır: müştəri təsdiq məktubundakı linki açır.
    /// </summary>
    public void AddStatusChanged(Order order)
    {
        if (order.Email == null) return;
        var text = order.Status switch
        {
            OrderStatus.Pending => "yenidən baxılır, təsdiqlənəndə sizə yazacağıq",
            OrderStatus.Confirmed => "təsdiqləndi",
            OrderStatus.Processing => "hazırlanır",
            OrderStatus.Shipped => "yola salındı. Kuryer çatdırılmadan əvvəl sizinlə əlaqə saxlaya bilər",
            OrderStatus.Delivered => "təhvil verildi. Bizi seçdiyiniz üçün təşəkkür edirik",
            OrderStatus.Cancelled => "ləğv olundu",
            _ => throw new ArgumentOutOfRangeException(nameof(order), order.Status, null)
        };
        var contact = string.Join(", ", new[] { _store.Settings.PhoneNumber, _store.Settings.ContactEmail }.Where(c => !string.IsNullOrEmpty(c)).Select(c => E(c!)));
        var link = order.UserId == null ? null : Link("/hesab/sifarisler/" + order.OrderNumber, "Sifarişə baxın");
        Add(order.Email, $"Sifariş {order.OrderNumber}: {Subject(order.Status)}",
            $"<p>Salam, {E(order.FirstName)}.</p><p>{order.OrderNumber} nömrəli sifarişiniz {text}.</p>"
            + (order.UserId != null ? link == null ? "" : $"<p>{link}</p>" : "<p>Sifarişin vəziyyətinə təsdiq məktubundakı linklə baxa bilərsiniz.</p>")
            + (contact.Length == 0 ? "" : $"<p>Sualınız varsa: {contact}</p>"));
    }

    private static string Subject(OrderStatus status) => status switch
    {
        OrderStatus.Pending => "yenidən baxılır", OrderStatus.Confirmed => "təsdiqləndi", OrderStatus.Processing => "hazırlanır",
        OrderStatus.Shipped => "yola salındı", OrderStatus.Delivered => "təhvil verildi", _ => "ləğv olundu"
    };

    private string Items(Order order)
    {
        var html = new StringBuilder("<table cellpadding=\"6\">");
        foreach (var item in order.Items)
            html.Append($"<tr><td>{E(item.ProductName)}<br><small>{E(item.Color)}, ölçü {E(item.Size)}, {item.Quantity} ədəd</small></td><td align=\"right\">{_store.Money(item.TotalPrice)}</td></tr>");
        return html.Append($"<tr><td>Çatdırılma: {E(order.DeliveryMethodName)}</td><td align=\"right\">{(order.DeliveryFee == 0 ? "Pulsuz" : _store.Money(order.DeliveryFee))}</td></tr>")
            .Append($"<tr><td><b>Ödəniləcək</b></td><td align=\"right\"><b>{_store.Money(order.TotalAmount)}</b></td></tr></table>").ToString();
    }

    /// <summary>Ünvan Host başlığından götürülmür, çünki onu göndərən dəyişə bilər.</summary>
    private string? Link(string path, string text)
    {
        var baseUrl = _configuration["Site:BaseUrl"];
        if (!string.IsNullOrWhiteSpace(baseUrl)) return $"<a href=\"{E(baseUrl.TrimEnd('/') + path)}\">{text}</a>";
        _logger.LogWarning("Site:BaseUrl təyin edilməyib, sifariş məktubuna link qoyulmadı.");
        return null;
    }

    private void Add(string to, string subject, string html, string? replyTo = null) => _emails.Add(_db, new EmailMessage(to, subject, html, replyTo));

    private static string E(string text) => HtmlEncoder.Default.Encode(text);
}
