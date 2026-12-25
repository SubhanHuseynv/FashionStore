using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using FashionStore.Services.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FashionStore.Tests;

/// <summary>Test bazası ilə işləyən sayt və hesab formaları üçün köməkçilər.</summary>
internal static class TestApp
{
    public const string Password = "test-Parol-1";

    public sealed class FakeEmailSender : IEmailSender
    {
        public ConcurrentQueue<EmailMessage> Sent { get; } = new();

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            Sent.Enqueue(message);
            return Task.CompletedTask;
        }
    }

    // "Testing" mühitində User Secrets oxunmur, baza da açıq şəkildə əvəzlənir: testlər real bazaya çata bilməz
    public static WebApplicationFactory<Program> Create(DatabaseFixture database, FakeEmailSender? emails = null, params (string Key, string Value)[] settings) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string> { ["Site:BaseUrl"] = "https://magaza.test", ["RateLimit:AccountFormsPerMinute"] = "1000" }
                    .Concat(settings.ToDictionary(s => s.Key, s => s.Value)).GroupBy(p => p.Key).Select(g => g.Last())));
            builder.ConfigureTestServices(services =>
            {
                services.AddScoped(_ => database.CreateContext());
                services.AddSingleton<IEmailSender>(emails ?? new FakeEmailSender());
            });
        });

    public static HttpClient CreateClient(WebApplicationFactory<Program> app) =>
        app.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });

    public static async Task<HttpResponseMessage> PostAsync(HttpClient client, string url, object fields, string? formPage = null)
    {
        var html = await client.GetStringAsync(formPage ?? url);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        var values = fields.GetType().GetProperties().ToDictionary(p => p.Name, p => p.GetValue(fields)?.ToString() ?? "");
        values["__RequestVerificationToken"] = token;
        return await client.PostAsync(url, new FormUrlEncodedContent(values));
    }

    public static string NewEmail() => $"{Guid.NewGuid():N}@mail.az";

    public static Task<HttpResponseMessage> RegisterAsync(HttpClient client, string email, string returnUrl = "") => PostAsync(client, "/hesab/qeydiyyat", new
    {
        FirstName = "Aysel", LastName = "Məmmədova", Email = email, PhoneNumber = "050 123 45 67", Password, ConfirmPassword = Password, ReturnUrl = returnUrl
    });

    public static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password, string returnUrl = "") =>
        PostAsync(client, "/hesab/giris", new { Email = email, Password = password, ReturnUrl = returnUrl });
}
