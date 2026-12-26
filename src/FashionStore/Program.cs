using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using FashionStore.Extensions;
using FashionStore.Filters;
using FashionStore.Middleware;
using FashionStore.Services.Settings;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.WebEncoders;
using Serilog;

// Formalardakı rəqəm və tarixlər serverin dilindən asılı olmasın; ekrandakı yazılış DisplayText-dədir
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, logger) => logger.ReadFrom.Configuration(context.Configuration));

var cookieSecurity = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);
builder.Services.AddStoreProxy(builder.Configuration);
if (!builder.Environment.IsDevelopment()) builder.Services.AddStoreHosts();
builder.Services.AddStoreCompression();
builder.Services.AddStoreDataProtection(builder.Configuration);
builder.Services.AddStoreDatabase();
builder.Services.AddStoreIdentity(cookieSecurity);
builder.Services.AddStoreEmail(builder.Configuration);
builder.Services.AddStoreSettings();
builder.Services.AddStoreCatalog(builder.Configuration);
builder.Services.AddStoreShopping(cookieSecurity);
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add<FluentValidationFilter>();
    var messages = options.ModelBindingMessageProvider;
    messages.SetValueMustBeANumberAccessor(_ => "Rəqəm yazın.");
    messages.SetNonPropertyValueMustBeANumberAccessor(() => "Rəqəm yazın.");
    messages.SetAttemptedValueIsInvalidAccessor((_, _) => "Dəyər düzgün deyil.");
    messages.SetNonPropertyAttemptedValueIsInvalidAccessor(_ => "Dəyər düzgün deyil.");
    messages.SetUnknownValueIsInvalidAccessor(_ => "Dəyər düzgün deyil.");
    messages.SetValueIsInvalidAccessor(_ => "Dəyər düzgün deyil.");
    messages.SetValueMustNotBeNullAccessor(_ => "Bu sahəni doldurun.");
    options.MaxModelBindingCollectionSize = 10_000; // kampaniyanın məhsul siyahısı
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true; // qaydalar yalnız validatorlardadır
});
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = "fs.csrf";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = cookieSecurity;
});
// "ə", "ş", "ğ" HTML-də &#x259; kimi yox, olduğu kimi yazılır. <, >, & və dırnaqlar yenə kodlanır.
builder.Services.Configure<WebEncoderOptions>(options => options.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

builder.Services.Configure<CookieTempDataProviderOptions>(options =>
{
    options.Cookie.Name = "fs.temp";
    options.Cookie.SecurePolicy = cookieSecurity;
});

var app = builder.Build();

if (await app.RunDatabaseCommandAsync(args) is int exitCode) return exitCode;

app.WarnAboutMissingSettings();

app.UseForwardedHeaders(); // birinci olmalıdır: https yönləndirməsi, cookie və IP limiti nəticəsindən asılıdır
app.UseMiddleware<SecurityHeadersMiddleware>();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseStoreCompression();
app.UseStoreStaticFiles();
// Xəta emalından kənardadır: hər sorğu bir sətirdir, xəta səhifəsi ayrıca yazılmır. Yalnız metod, yol, status və müddət; parametrlər və gövdə yazılmır
app.UseSerilogRequestLogging();
app.UseMiddleware<HeadRequestMiddleware>();
if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/xeta/500");
app.UseMiddleware<RequestGuardMiddleware>();
app.UseStatusCodePagesWithReExecute("/xeta/{0}");
app.UseRouting();
app.Use(async (context, next) =>
{
    await context.RequestServices.GetRequiredService<StoreContext>().EnsureFreshAsync();
    await next(context);
});
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

try
{
    await app.StartAsync();
}
catch (Exception exception)
{
    app.Logger.LogCritical(exception, "Sayt işə düşmədi"); // app.Run() loggeri istisnadan əvvəl bağlayır, səbəb fayla düşmür
    throw;
}
await app.WaitForShutdownAsync();
await app.DisposeAsync();
return 0;

/// <summary>İnteqrasiya testləri WebApplicationFactory üçün istifadə edir.</summary>
public partial class Program { }
