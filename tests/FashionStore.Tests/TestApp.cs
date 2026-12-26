using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using FashionStore.Services;
using FashionStore.Services.Email;
using FashionStore.Services.Images;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FashionStore.Tests;

/// <summary>Test bazası ilə işləyən sayt və hesab formaları üçün köməkçilər.</summary>
internal static class TestApp
{
    /// <summary>Testlər saytın öz logs/ qovluğuna yazmır.</summary>
    private static readonly string LogFolder = Path.Combine(Path.GetTempPath(), "fashionstore-tests");

    public const string Password = "test-Parol-1";

    public sealed class FakeEmailSender : IEmailSender
    {
        /// <summary>Qeydiyyat az qala hər testdə var, ona görə təsdiq məktubları Sent-ə düşmür.</summary>
        public static ConcurrentDictionary<string, string> Confirmations { get; } = new(StringComparer.OrdinalIgnoreCase);

        public ConcurrentQueue<EmailMessage> Sent { get; } = new();

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            if (message.Subject == AccountService.ConfirmationSubject) Confirmations[message.To] = message.Html;
            else Sent.Enqueue(message);
            return Task.CompletedTask;
        }
    }

    /// <summary>Faylları yaddaşda "saxlayır"; FailAfter sayından sonra xidmət xətası verir.</summary>
    public sealed class FakeImageStorage : IImageStorage
    {
        public ConcurrentDictionary<string, string> Files { get; } = new();
        public int FailAfter { get; set; } = int.MaxValue;

        public Task<StoredImage> SaveAsync(Stream content, string folder, string extension, CancellationToken cancellationToken)
        {
            if (Files.Count >= FailAfter) throw new ImageStorageException("Şəkil xidməti cavab vermir.");
            var id = $"{folder}/{Guid.NewGuid():N}{extension}";
            Files[id] = folder;
            return Task.FromResult(new StoredImage("https://res.cloudinary.com/test/" + id, id));
        }

        public Task DeleteAsync(string publicId)
        {
            Files.TryRemove(publicId, out _);
            return Task.CompletedTask;
        }
    }

    // "Testing" mühitində User Secrets oxunmur, baza da açıq şəkildə əvəzlənir: testlər real bazaya çata bilməz
    public static WebApplicationFactory<Program> Create(DatabaseFixture database, FakeEmailSender? emails = null, params (string Key, string Value)[] settings) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["Site:BaseUrl"] = "https://magaza.test", ["RateLimit:AccountFormsPerMinute"] = "1000", ["RateLimit:OrdersPerHour"] = "1000",
                        ["Serilog:WriteTo:1:Args:path"] = Path.Combine(LogFolder, "app-.log"), ["Serilog:WriteTo:2:Args:path"] = Path.Combine(LogFolder, "error-.log") }
                    .Concat(settings.ToDictionary(s => s.Key, s => (string?)s.Value)).GroupBy(p => p.Key).Select(g => g.Last())));
            builder.ConfigureTestServices(services =>
            {
                services.AddScoped(_ => database.CreateContext());
                services.Configure<PasswordHasherOptions>(options => options.IterationCount = 1_000); // testlər tez getsin
                services.AddSingleton<IImageStorage, FakeImageStorage>();
                services.AddSingleton<IEmailSender>(emails ?? new FakeEmailSender());
            });
        });

    public static HttpClient CreateClient(WebApplicationFactory<Program> app) =>
        app.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });

    /// <summary>Token hər POST formasında olmalıdır: brauzer onu başqa formadan (məsələn, "Çıxış") götürmür.</summary>
    public static string FormToken(string html)
    {
        const string token = "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"";
        var forms = Regex.Matches(html, "<form[^>]*method=\"post\".*?</form>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        Assert.All(forms, form => Assert.Matches(token, form.Value));
        return Regex.Match(html, token).Groups[1].Value;
    }

    public static async Task<HttpResponseMessage> PostAsync(HttpClient client, string url, object fields, string? formPage = null)
    {
        var html = await client.GetStringAsync(formPage ?? url);
        var token = FormToken(html);
        var values = fields.GetType().GetProperties().ToDictionary(p => p.Name, p => p.GetValue(fields)?.ToString() ?? "");
        values["__RequestVerificationToken"] = token;
        return await client.PostAsync(url, new FormUrlEncodedContent(values));
    }

    /// <summary>Saytın skripti kimi: token header elementindən oxunur, sorğu başlığında göndərilir.</summary>
    public static async Task<HttpResponseMessage> FetchPostAsync(HttpClient client, string url, params (string Key, object Value)[] fields)
    {
        var token = Regex.Match(await client.GetStringAsync("/elaqe"), "data-token=\"([^\"]+)\"").Groups[1].Value;
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new FormUrlEncodedContent(fields.Select(f => new KeyValuePair<string, string>(f.Key, f.Value.ToString()!)))
        };
        request.Headers.Add("RequestVerificationToken", token);
        request.Headers.Add("X-Requested-With", "fetch");
        return await client.SendAsync(request);
    }

    public static string NewEmail() => $"{Guid.NewGuid():N}@mail.az";

    /// <summary>Yalnız qeydiyyat forması: hesab hələ təsdiqlənməyib.</summary>
    public static Task<HttpResponseMessage> SubmitRegistrationAsync(HttpClient client, string email, string returnUrl = "", string password = Password) => PostAsync(client, "/hesab/qeydiyyat", new
    {
        FirstName = "Aysel", LastName = "Məmmədova", Email = email, PhoneNumber = "050 123 45 67", Password = password, ConfirmPassword = password, ReturnUrl = returnUrl
    });

    /// <summary>Ünvana göndərilən son təsdiq linki (yol və parametrlər).</summary>
    public static async Task<string> ConfirmationLinkAsync(string email)
    {
        for (var i = 0; i < 200; i++, await Task.Delay(25))
            if (FakeEmailSender.Confirmations.TryGetValue(email, out var html)) return new Uri(System.Net.WebUtility.HtmlDecode(Regex.Match(html, "href=\"([^\"]+)\"").Groups[1].Value)).PathAndQuery;
        throw new InvalidOperationException("Təsdiq məktubu gəlmədi.");
    }

    public static Task<HttpResponseMessage> ConfirmAsync(HttpClient client, string link, string password)
    {
        var query = System.Web.HttpUtility.ParseQueryString(new Uri("https://localhost" + link).Query);
        return PostAsync(client, "/hesab/tesdiq", new { UserId = query["userId"], Token = query["token"], ReturnUrl = query["returnUrl"], Password = password }, link);
    }

    /// <summary>Qeydiyyat, e-poçtun təsdiqi və giriş.</summary>
    public static async Task<HttpResponseMessage> RegisterAsync(HttpClient client, string email)
    {
        await SubmitRegistrationAsync(client, email);
        return await ConfirmAsync(client, await ConfirmationLinkAsync(email), Password);
    }

    public static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password, string returnUrl = "") =>
        PostAsync(client, "/hesab/giris", new { Email = email, Password = password, ReturnUrl = returnUrl });
}
