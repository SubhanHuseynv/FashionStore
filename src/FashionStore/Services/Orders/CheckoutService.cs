using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using FashionStore.Data;
using FashionStore.Extensions;
using FashionStore.Models.Entities;
using FashionStore.Models.Enums;
using FashionStore.Models.ViewModels;
using FashionStore.Services.Email;
using FashionStore.Services.Shopping;
using Microsoft.EntityFrameworkCore;

namespace FashionStore.Services.Orders;

/// <summary>Sifarişin yaradılması. Qonaq və qeydiyyatlı müştəri üçün qaydalar eynidir, fərq yalnız Order.UserId-dədir.</summary>
public class CheckoutService
{
    private const string AmountChanged = "Səbətdəki qiymət, say və ya çatdırılma haqqı dəyişib. Yeni məbləğə baxıb sifarişi yenidən təsdiqləyin.";

    private readonly ApplicationDbContext _db;
    private readonly CartService _cart;
    private readonly EmailQueue _emails;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CheckoutService> _logger;

    public CheckoutService(ApplicationDbContext db, CartService cart, EmailQueue emails, IConfiguration configuration, ILogger<CheckoutService> logger)
    {
        _db = db;
        _cart = cart;
        _emails = emails;
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>Boş form: hesabı olan müştərinin məlumatları əvvəlcədən yazılır.</summary>
    public async Task<CheckoutForm> CreateFormAsync(Shopper? shopper, CancellationToken cancellationToken)
    {
        var form = new CheckoutForm { Token = SecretToken.Create() };
        if (shopper?.UserId is not { } userId) return form;
        var user = await _db.Users.AsNoTracking().SingleAsync(u => u.Id == userId, cancellationToken);
        var name = user.FullName.Split(' ', 2);
        (form.FirstName, form.LastName) = (name[0], name.Length > 1 ? name[1] : null);
        (form.PhoneNumber, form.Email, form.City, form.Address) = (user.PhoneNumber, user.Email, user.City, user.Address);
        return form;
    }

    public async Task<CheckoutViewModel> GetPageAsync(CheckoutForm form, Shopper? shopper, CancellationToken cancellationToken)
    {
        var cart = await _cart.GetAsync(shopper, cancellationToken);
        var methods = await _db.DeliveryMethods.Where(m => m.IsActive).OrderBy(m => m.DisplayOrder).ThenBy(m => m.Id)
            .Select(m => new DeliveryOption(m.Id, m.Name, m.Description, m.Price)).ToListAsync(cancellationToken);
        var cities = await _db.DeliveryCities.Where(c => c.IsActive && c.DeliveryMethod.IsActive).OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name)
            .Select(c => new CityOption(c.Name, c.DeliveryMethodId)).ToListAsync(cancellationToken);
        return new CheckoutViewModel(form, cart, cart.IsDeliveryFree ? methods.Select(m => m with { Fee = 0 }).ToList() : methods, cities);
    }

    /// <summary>
    /// Form artıq validatordan keçib. Qiymət, stok, çatdırılma haqqı və yekun yalnız bazadan hesablanır.
    /// Eyni form ikinci dəfə göndərilsə, yeni sifariş yaranmır və ilk sifariş uğurlu sayılır.
    /// </summary>
    public async Task<OperationResult> CreateOrderAsync(CheckoutForm form, Shopper? shopper)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await TryCreateOrderAsync(form, shopper);
            }
            catch (DbUpdateException exception) when (exception.IsUniqueViolation() && attempt < 3)
            {
                _db.ChangeTracker.Clear(); // təsadüfi sifariş nömrəsi üst-üstə düşüb
            }
        }
    }

    private async Task<OperationResult> TryCreateOrderAsync(CheckoutForm form, Shopper? shopper)
    {
        var tokenHash = SecretToken.Hash(form.Token!);
        if (await _db.Orders.AnyAsync(o => o.AccessTokenHash == tokenHash)) return OperationResult.Success;
        if (shopper == null) return OperationResult.Fail("Səbətiniz boşdur.");

        await using var transaction = await _db.Database.BeginTransactionAsync();
        var stored = await _cart.LockAsync(shopper);
        // Eyni formanın paralel sorğusu kilidi gözləyib: ilki sifarişi artıq yarada bilər
        if (await _db.Orders.AnyAsync(o => o.AccessTokenHash == tokenHash)) return OperationResult.Success;
        if (stored == null || stored.Items.Count == 0) return OperationResult.Fail("Səbətiniz boşdur.");

        // Əvvəl kilid, sonra oxunuş: buradan sonra stok bu tranzaksiya bitənə qədər dəyişmir
        await OrderStock.LockAsync(_db, stored.Items.Select(i => i.ProductVariantId));
        var cart = await _cart.GetAsync(shopper, default);
        var lines = cart.Lines.Where(l => l.IsAvailable).ToList();
        if (lines.Count == 0) return OperationResult.Fail("Səbətdəki məhsullar artıq stokda yoxdur.");

        var delivery = await _db.DeliveryCities.Where(c => c.IsActive && c.DeliveryMethod.IsActive && c.Name == form.City).Select(c => c.DeliveryMethod).SingleOrDefaultAsync();
        if (delivery == null) return OperationResult.Fail("Şəhəri siyahıdan seçin.", nameof(CheckoutForm.City));
        var fee = cart.IsDeliveryFree ? 0 : delivery.Price;
        if (form.SeenSubtotal != cart.Subtotal || (form.SeenDeliveryFee != null && form.SeenDeliveryFee != fee)) return OperationResult.Fail(AmountChanged);

        var now = DateTime.UtcNow;
        var order = new Order
        {
            OrderNumber = RandomNumberGenerator.GetInt32(10_000_000, 100_000_000).ToString(),
            UserId = shopper.UserId,
            AccessTokenHash = tokenHash,
            CheckoutKey = new Guid(SHA256.HashData(Encoding.ASCII.GetBytes("checkout:" + form.Token))[..16]),
            FirstName = form.FirstName!.Trim(), LastName = form.LastName!.Trim(),
            PhoneNumber = PhoneNumbers.Normalize(form.PhoneNumber)!, Email = NullIfEmpty(form.Email),
            City = form.City!, Address = form.Address!.Trim(), PostalCode = NullIfEmpty(form.PostalCode), Note = NullIfEmpty(form.Note),
            DeliveryMethodId = delivery.Id, DeliveryMethodName = delivery.Name,
            Subtotal = cart.Subtotal, DeliveryFee = fee, TotalAmount = cart.Subtotal + fee,
            CreatedAt = now, UpdatedAt = now
        };
        var ids = lines.Select(l => l.VariantId).ToList();
        var variants = await _db.ProductVariants.Where(v => ids.Contains(v.Id)).Select(v => new
        {
            v.Id, v.ProductId, v.Sku, Image = v.Product.Images.Where(i => i.IsMain).Select(i => i.ImageUrl).FirstOrDefault()
        }).ToDictionaryAsync(v => v.Id);
        foreach (var line in lines)
        {
            var variant = variants[line.VariantId];
            order.Items.Add(new OrderItem
            {
                ProductId = variant.ProductId, ProductVariantId = variant.Id, ProductName = line.Name, Sku = variant.Sku, Size = line.Size, Color = line.Color,
                ImageUrl = variant.Image, Quantity = line.Quantity, UnitPrice = line.Price, TotalPrice = line.LineTotal
            });
        }
        order.StatusHistory.Add(new OrderStatusHistory
        {
            ToStatus = OrderStatus.Pending, ChangeType = OrderStatusChangeType.Created, ToPaymentStatus = PaymentStatus.Pending, StockEffect = StockEffect.Deducted,
            ChangedByUserId = shopper.UserId, ChangedByName = shopper.UserId == null ? "Qonaq" : order.CustomerName, CreatedAt = now
        });
        if (await OrderStock.DeductAsync(_db, order, StockMovementType.Order, shopper.UserId) != null) return OperationResult.Fail(AmountChanged);

        _db.Orders.Add(order);
        _db.CartItems.RemoveRange(stored.Items.Where(i => ids.Contains(i.ProductVariantId)).ToList()); // satışda olmayan sətir səbətdə qalır
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        _logger.LogInformation("Sifariş yaradıldı: {OrderNumber}", order.OrderNumber);
        if (order.Email != null) _emails.Enqueue(CreateEmail(order, form.Token!));
        return OperationResult.Success;
    }

    /// <summary>Yalnız token ilə açılır; sifariş nömrəsi giriş vermir.</summary>
    public async Task<OrderViewModel?> FindByTokenAsync(string? token, CancellationToken cancellationToken)
    {
        if (!SecretToken.IsValid(token)) return null;
        var hash = SecretToken.Hash(token!);
        return await _db.Orders.Where(o => o.AccessTokenHash == hash).Select(o => new OrderViewModel(
                o.OrderNumber, o.FirstName, o.Status, o.PaymentStatus, o.CreatedAt, o.City, o.DeliveryMethodName, o.Subtotal, o.DeliveryFee, o.TotalAmount,
                o.Items.OrderBy(i => i.Id).Select(i => new OrderLine(i.ProductName, i.Color, i.Size, i.Quantity, i.UnitPrice, i.TotalPrice, i.ImageUrl)).ToList()))
            .SingleOrDefaultAsync(cancellationToken);
    }

    private EmailMessage CreateEmail(Order order, string token)
    {
        static string E(string text) => HtmlEncoder.Default.Encode(text);
        var html = new StringBuilder($"<p>Salam, {E(order.FirstName)}.</p><p>{order.OrderNumber} nömrəli sifarişiniz qəbul olundu.</p><table cellpadding=\"6\">");
        foreach (var item in order.Items)
            html.Append($"<tr><td>{E(item.ProductName)}<br><small>{E(item.Color)}, ölçü {E(item.Size)}, {item.Quantity} ədəd</small></td><td align=\"right\">{DisplayText.Money(item.TotalPrice)}</td></tr>");
        html.Append($"<tr><td>Çatdırılma: {E(order.DeliveryMethodName)}</td><td align=\"right\">{(order.DeliveryFee == 0 ? "Pulsuz" : DisplayText.Money(order.DeliveryFee))}</td></tr>")
            .Append($"<tr><td><b>Ödəniləcək</b></td><td align=\"right\"><b>{DisplayText.Money(order.TotalAmount)}</b></td></tr></table><p>Ödənişi məhsulları təhvil alarkən nağd edəcəksiniz.</p>");
        var baseUrl = _configuration["Site:BaseUrl"]; // Host başlığından götürülmür, çünki onu göndərən dəyişə bilər
        if (string.IsNullOrWhiteSpace(baseUrl)) _logger.LogWarning("Site:BaseUrl təyin edilməyib, sifariş məktubuna link qoyulmadı.");
        else html.Append($"<p><a href=\"{E($"{baseUrl.TrimEnd('/')}/sifaris/izle?token={token}")}\">Sifarişin vəziyyətinə baxın</a>. Bu linki başqasına göndərməyin.</p>");
        return new EmailMessage(order.Email!, $"Sifariş {order.OrderNumber} qəbul olundu", html.ToString());
    }

    private static string? NullIfEmpty(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
