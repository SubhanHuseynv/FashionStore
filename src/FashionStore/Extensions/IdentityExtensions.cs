using FashionStore.Data;
using FashionStore.Filters;
using FashionStore.Models.Entities;
using FashionStore.Services;
using FashionStore.Services.Email;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace FashionStore.Extensions;

public static class IdentityExtensions
{
    public static IServiceCollection AddStoreIdentity(this IServiceCollection services, CookieSecurePolicy cookieSecurity)
    {
        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.User.AllowedUserNameCharacters = ""; // istifadəçi adı e-poçtdur, onu validator yoxlayır
                // Uzunluq simvol növü tələbindən daha faydalıdır
                options.Password.RequiredLength = 8;
                options.Password.RequiredUniqueChars = 4;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders()
            .AddSignInManager<StoreSignInManager>()
            .AddErrorDescriber<StoreIdentityErrorDescriber>();

        // .NET 6-da standart 10 000-dir; OWASP PBKDF2-SHA256 üçün 600 000 tövsiyə edir. Köhnə hash növbəti girişdə yenilənir
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = 600_000);
        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(2));
        // Şifrə dəyişəndə və ya hesab deaktiv olanda digər sessiyalar ən gec bir dəqiqəyə bağlanır
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(1));
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "fs.auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = cookieSecurity;
            options.ExpireTimeSpan = TimeSpan.FromDays(14);
            options.SlidingExpiration = true;
            options.LoginPath = "/hesab/giris";
            options.AccessDeniedPath = "/xeta/403";
            options.ReturnUrlParameter = "returnUrl";
            options.Events.OnValidatePrincipal = ValidateSessionAsync;
        });

        services.AddScoped<AccountService>();
        services.AddScoped<CustomerService>();
        services.AddScoped<DashboardService>();
        services.AddScoped<InboxService>();
        services.AddSingleton<AttemptLimiter>();
        return services;
    }

    /// <summary>Baza işləməyəndə sessiya yoxlanmır: sorğu qonaq kimi davam edir və xəta səhifəsi açılır. Cookie qalır, baza qayıdanda istifadəçi yenə daxildir.</summary>
    private static async Task ValidateSessionAsync(CookieValidatePrincipalContext context)
    {
        try
        {
            await SecurityStampValidator.ValidatePrincipalAsync(context);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            context.HttpContext.RequestServices.GetRequiredService<ILogger<StoreSignInManager>>().LogError(exception, "Sessiya yoxlanmadı");
            context.RejectPrincipal();
        }
    }

    public static IServiceCollection AddStoreEmail(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<SmtpOptions>(configuration.GetSection("Smtp"));
        services.AddSingleton<IEmailSender>(provider =>
        {
            var useFile = provider.GetRequiredService<IWebHostEnvironment>().IsDevelopment()
                && !provider.GetRequiredService<IOptions<SmtpOptions>>().Value.IsConfigured;
            return useFile ? ActivatorUtilities.CreateInstance<FileEmailSender>(provider) : ActivatorUtilities.CreateInstance<SmtpEmailSender>(provider);
        });
        services.AddSingleton<EmailQueue>();
        services.AddHostedService(provider => provider.GetRequiredService<EmailQueue>());
        return services;
    }
}
