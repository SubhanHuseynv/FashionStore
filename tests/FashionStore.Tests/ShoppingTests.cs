using System.Net;
using System.Text.Json;
using FashionStore.Data;
using FashionStore.Models.Entities;
using FashionStore.Services.Shopping;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using static FashionStore.Tests.TestApp;

namespace FashionStore.Tests;

/// <summary>Səbət və istək siyahısının qaydaları. Hər test öz qonağı və öz məhsulları ilə işləyir.</summary>
public class ShoppingTests : IClassFixture<DatabaseFixture>
{
    private readonly DatabaseFixture _database;

    public ShoppingTests(DatabaseFixture database) => _database = database;

    private static Shopper NewGuest() => new(null, Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"));

    /// <summary>Hər stok dəyəri üçün bir ölçü.</summary>
    private async Task<(Product Product, int[] Variants)> AddProductAsync(decimal price, params int[] stocks)
    {
        await using var db = _database.CreateContext();
        var key = Guid.NewGuid().ToString("N")[..10];
        var color = new Color { Name = "Rəng " + key, Slug = key, HexCode = "#000000" };
        var product = new Product
        {
            Name = "Məhsul " + key, Slug = key, Description = "d", Price = price, IsActive = true, CreatedAt = DateTime.UtcNow,
            Category = new Category { Name = "Kateqoriya " + key, Slug = key }
        };
        for (var i = 0; i < stocks.Length; i++)
            product.Variants.Add(new ProductVariant { Color = color, Size = new Size { Name = $"{key}{i}" }, Sku = key + i, StockQuantity = stocks[i] });
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return (product, product.Variants.OrderBy(v => v.Sku).Select(v => v.Id).ToArray());
    }

    private async Task<T> CartAsync<T>(Func<CartService, Task<T>> action)
    {
        await using var db = _database.CreateContext();
        return await action(new CartService(db));
    }

    private async Task<string> LinesAsync(Shopper shopper) =>
        string.Join(", ", (await CartAsync(c => c.GetAsync(shopper, default))).Lines.Select(l => $"{l.VariantId}x{l.Quantity}"));

    [DatabaseFact]
    public async Task Quantity_never_exceeds_stock_or_limit()
    {
        var (_, v) = await AddProductAsync(20, 3, 50, 0);
        var guest = NewGuest();
        Assert.True((await CartAsync(c => c.AddAsync(guest, v[0], 2))).Succeeded);
        var limited = await CartAsync(c => c.AddAsync(guest, v[0], 2));
        Assert.True(limited.Succeeded);
        Assert.Contains("Stokda yalnız 3", limited.Message);
        Assert.False((await CartAsync(c => c.AddAsync(guest, v[0], 1))).Succeeded);
        await CartAsync(c => c.AddAsync(guest, v[1], 10));
        Assert.False((await CartAsync(c => c.AddAsync(guest, v[1], 1))).Succeeded);
        Assert.False((await CartAsync(c => c.AddAsync(guest, v[2], 1))).Succeeded); // stok bitib
        foreach (var quantity in new[] { 0, -1, 11, int.MaxValue })
        {
            Assert.False((await CartAsync(c => c.AddAsync(guest, v[1], quantity))).Succeeded);
            Assert.False((await CartAsync(c => c.SetQuantityAsync(guest, v[1], quantity))).Succeeded);
        }
        Assert.False((await CartAsync(c => c.AddAsync(guest, 999_999, 1))).Succeeded);
        Assert.Equal($"{v[0]}x3, {v[1]}x10", await LinesAsync(guest));
        Assert.True((await CartAsync(c => c.SetQuantityAsync(guest, v[1], 4))).Succeeded);
        Assert.Equal(7, await CartAsync(c => c.CountAsync(guest, default)));
    }

    [DatabaseFact]
    public async Task Cart_follows_current_price_stock_and_visibility()
    {
        var (product, v) = await AddProductAsync(20, 5, 5);
        var guest = NewGuest();
        await CartAsync(c => c.AddAsync(guest, v[0], 4));
        await CartAsync(c => c.AddAsync(guest, v[1], 1));

        await using var db = _database.CreateContext();
        var stored = await db.Products.Include(p => p.Variants).SingleAsync(p => p.Id == product.Id);
        stored.Price = 12.5m;
        stored.Variants.Single(x => x.Id == v[0]).StockQuantity = 2;
        stored.Variants.Single(x => x.Id == v[1]).IsActive = false;
        await db.SaveChangesAsync();
        var cart = await CartAsync(c => c.GetAsync(guest, default));
        Assert.Equal((25m, 2), (cart.Subtotal, cart.Count));
        Assert.Equal(cart.Count, await CartAsync(c => c.CountAsync(guest, default)));
        Assert.Contains("yalnız 2", cart.Lines[0].Notice);
        Assert.False(cart.Lines[1].IsAvailable);
        Assert.NotNull(cart.Lines[1].Slug);

        stored.IsActive = false;
        await db.SaveChangesAsync();
        cart = await CartAsync(c => c.GetAsync(guest, default));
        Assert.Equal((0m, 0), (cart.Subtotal, cart.Count));
        Assert.All(cart.Lines, line => Assert.Null(line.Slug));
        Assert.False((await CartAsync(c => c.SetQuantityAsync(guest, v[0], 1))).Succeeded);
        Assert.Equal(0, await CartAsync(c => c.CountAsync(guest, default)));
    }

    [DatabaseFact]
    public async Task Parallel_clicks_are_all_counted_in_one_cart()
    {
        var (product, v) = await AddProductAsync(20, 100, 100);
        var guest = NewGuest();
        await Task.WhenAll(Enumerable.Range(0, 8).Select(i => CartAsync(c => c.AddAsync(guest, v[i % 2], 1))));
        Assert.Equal(new[] { 4, 4 }, (await CartAsync(c => c.GetAsync(guest, default))).Lines.Select(l => l.Quantity));

        await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ =>
        {
            await using var db = _database.CreateContext();
            Assert.Null(await new WishlistService(db).AddAsync(guest, product.Id));
        }));
        await using var check = _database.CreateContext();
        Assert.Equal(new[] { product.Id }, await new WishlistService(check).GetIdsAsync(guest, default));
        await new WishlistService(check).RemoveAsync(guest, product.Id);
        Assert.Empty(await new WishlistService(check).GetIdsAsync(guest, default));
    }

    [DatabaseFact]
    public async Task Cart_has_a_line_limit()
    {
        var (_, v) = await AddProductAsync(20, Enumerable.Repeat(5, CartService.MaxLines + 1).ToArray());
        var guest = NewGuest();
        await using (var db = _database.CreateContext())
        {
            var cart = new Cart { GuestTokenHash = guest.GuestTokenHash, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
            cart.Items.AddRange(v.Take(CartService.MaxLines).Select(id => new CartItem { ProductVariantId = id, Quantity = 1 }));
            db.Carts.Add(cart);
            await db.SaveChangesAsync();
        }
        Assert.False((await CartAsync(c => c.AddAsync(guest, v[^1], 1))).Succeeded);
        Assert.True((await CartAsync(c => c.AddAsync(guest, v[0], 1))).Succeeded);
    }

    [DatabaseFact]
    public async Task Only_expired_guest_data_is_deleted()
    {
        await using var db = _database.CreateContext();
        var user = new ApplicationUser { UserName = NewEmail(), FullName = "Test", CreatedAt = DateTime.UtcNow };
        db.Users.Add(user);
        var old = DateTime.UtcNow.AddDays(-90);
        var (expired, fresh) = (NewGuest(), NewGuest());
        db.Carts.AddRange(
            new Cart { GuestTokenHash = expired.GuestTokenHash, CreatedAt = old, UpdatedAt = old },
            new Cart { GuestTokenHash = fresh.GuestTokenHash, CreatedAt = old, UpdatedAt = DateTime.UtcNow },
            new Cart { User = user, CreatedAt = old, UpdatedAt = old });
        db.Wishlists.Add(new Wishlist { GuestTokenHash = expired.GuestTokenHash, CreatedAt = old, UpdatedAt = old });
        await db.SaveChangesAsync();
        Assert.Equal(2, await GuestDataService.DeleteExpiredAsync(db, default));
        Assert.True(await db.Carts.AnyAsync(c => c.GuestTokenHash == fresh.GuestTokenHash));
        Assert.True(await db.Carts.AnyAsync(c => c.UserId == user.Id));
    }

    // ----- HTTP: cookie, CSRF, giriş -----

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    private static async Task<int[]> CartIdsAsync(HttpClient client) =>
        (await JsonAsync(await client.GetAsync("/sebet/melumat"))).GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("variantId").GetInt32()).ToArray();

    [DatabaseFact]
    public async Task Guest_is_known_only_by_a_secret_cookie()
    {
        var (product, v) = await AddProductAsync(20, 5);
        using var app = Create(_database);
        var guest = CreateClient(app);
        Assert.False((await guest.GetAsync("/sebet")).Headers.TryGetValues("Set-Cookie", out var visit) && visit.Any(c => c.StartsWith("fs.guest"))); // baxmaq cookie yaratmır

        var response = await FetchPostAsync(guest, "/sebet/elave", ("variantId", v[0]), ("quantity", 2));
        Assert.Equal(2, (await JsonAsync(response)).GetProperty("count").GetInt32());
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("fs.guest="));
        foreach (var flag in new[] { "httponly", "secure", "samesite=lax" }) Assert.Contains(flag, cookie, StringComparison.OrdinalIgnoreCase);
        var token = cookie.Split('=', 2)[1].Split(';')[0];
        await using var db = _database.CreateContext();
        var hash = (await db.CartItems.Include(i => i.Cart).SingleAsync(i => i.ProductVariantId == v[0])).Cart.GuestTokenHash;
        Assert.NotEqual(token, hash);

        await JsonAsync(await FetchPostAsync(guest, "/istek-siyahisi", ("productId", product.Id), ("added", true)));
        Assert.Contains(product.Name, await guest.GetStringAsync("/istek-siyahisi"));
        var html = await guest.GetStringAsync("/sebet");
        Assert.Contains(product.Name, html);
        Assert.Contains("data-cart-total=\"2\"", html);
        Assert.Contains($"data-wishlist=\"[{product.Id}]\"", html);

        // Başqa ziyarətçi, uydurma token və hash-in özü heç nə göstərmir
        Assert.Empty(await CartIdsAsync(CreateClient(app)));
        foreach (var forged in new[] { "x", new string('a', 43), hash!, "%00" })
        {
            var stranger = CreateClient(app);
            stranger.DefaultRequestHeaders.Add("Cookie", "fs.guest=" + forged);
            Assert.Empty(await CartIdsAsync(stranger));
        }
        // Yad adam variant id-ni bilsə də, başqasının səbətini dəyişə bilmir
        var other = CreateClient(app);
        await FetchPostAsync(other, "/sebet/sil", ("variantId", v[0]));
        await FetchPostAsync(other, "/sebet/say", ("variantId", v[0]), ("quantity", 1));
        Assert.Equal(2, (await db.CartItems.AsNoTracking().SingleAsync(i => i.ProductVariantId == v[0])).Quantity);
    }

    [DatabaseFact]
    public async Task Writing_requires_a_csrf_token_and_works_without_javascript()
    {
        var (_, v) = await AddProductAsync(20, 5);
        using var app = Create(_database);
        var client = CreateClient(app);
        await FetchPostAsync(client, "/sebet/elave", ("variantId", v[0]), ("quantity", 1));
        foreach (var url in new[] { "/sebet/elave", "/sebet/say", "/sebet/sil", "/istek-siyahisi" })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(url, new FormUrlEncodedContent(new Dictionary<string, string> { ["variantId"] = $"{v[0]}" }))).StatusCode);
        Assert.Equal(v, await CartIdsAsync(client));

        var plain = await PostAsync(client, "/sebet/say", new { variantId = v[0], quantity = 3 }, "/sebet");
        Assert.Equal("/sebet", plain.Headers.Location?.ToString());
        Assert.Contains("data-count=\"3\"", await client.GetStringAsync("/sebet"));
        var fragment = await (await FetchPostAsync(client, "/sebet/sil", ("variantId", v[0]))).Content.ReadAsStringAsync();
        Assert.Contains("Səbətiniz boşdur", fragment);
        Assert.DoesNotContain("<html", fragment);
    }

    [DatabaseFact]
    public async Task Guest_cart_moves_to_the_account_once()
    {
        var (product, v) = await AddProductAsync(20, 9, 9, 9);
        using var app = Create(_database);
        var email = NewEmail();
        var phone = CreateClient(app);
        await FetchPostAsync(phone, "/sebet/elave", ("variantId", v[0]), ("quantity", 2));
        await FetchPostAsync(phone, "/sebet/elave", ("variantId", v[1]), ("quantity", 1));
        await RegisterAsync(phone, email); // qeydiyyat da köçürür
        Assert.Equal(new[] { v[0], v[1] }, await CartIdsAsync(phone));

        var laptop = CreateClient(app);
        await FetchPostAsync(laptop, "/sebet/elave", ("variantId", v[0]), ("quantity", 3));
        await FetchPostAsync(laptop, "/sebet/elave", ("variantId", v[2]), ("quantity", 1));
        await FetchPostAsync(laptop, "/istek-siyahisi", ("productId", product.Id), ("added", true));
        await LoginAsync(laptop, email, "səhv-parol-1");
        Assert.Equal(2, (await CartIdsAsync(laptop)).Length); // uğursuz giriş heç nə köçürmür
        var login = await LoginAsync(laptop, email, Password);
        Assert.Contains(login.Headers.GetValues("Set-Cookie"), c => c.StartsWith("fs.guest=;"));

        await using var db = _database.CreateContext();
        var user = await db.Users.SingleAsync(u => u.Email == email);
        var lines = await db.CartItems.Where(i => i.Cart.UserId == user.Id).OrderBy(i => i.Id).Select(i => $"{i.ProductVariantId}x{i.Quantity}").ToListAsync();
        Assert.Equal(new[] { $"{v[0]}x3", $"{v[1]}x1", $"{v[2]}x1" }, lines); // eyni məhsulda böyük say qalır
        Assert.False(await db.CartItems.AnyAsync(i => i.Cart.UserId == null && v.Contains(i.ProductVariantId)));
        Assert.Contains($"data-wishlist=\"[{product.Id}]\"", await phone.GetStringAsync("/sebet")); // hesab hər cihazda eynidir

        await PostAsync(laptop, "/hesab/cixis", new { }, "/hesab");
        Assert.Empty(await CartIdsAsync(laptop));
        await LoginAsync(laptop, email, Password);
        Assert.Equal(v, await CartIdsAsync(laptop));
    }
}
