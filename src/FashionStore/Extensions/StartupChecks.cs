using FashionStore.Services.Email;
using FashionStore.Services.Images;
using Microsoft.Extensions.Options;

namespace FashionStore.Extensions;

public static class StartupChecks
{
    /// <summary>Çatışmayan ayar ilk müştəridə yox, saytı işə salanda bilinsin. Dəyərlər loga yazılmır. Development-də bunların lokal əvəzi var.</summary>
    public static void WarnAboutMissingSettings(this WebApplication app)
    {
        if (app.Environment.IsDevelopment()) return;
        void Check(bool isSet, string setting, string effect)
        {
            if (!isSet) app.Logger.LogWarning("{Setting} təyin edilməyib: {Effect}", setting, effect);
        }
        Check(!string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString(DatabaseExtensions.ConnectionName)), "ConnectionStrings:" + DatabaseExtensions.ConnectionName, "sayt işləməyəcək");
        Check(!string.IsNullOrWhiteSpace(app.Configuration["Site:BaseUrl"]), "Site:BaseUrl", "qeydiyyat və şifrə bərpası işləmir");
        Check(app.Services.GetRequiredService<IOptions<SmtpOptions>>().Value.IsConfigured, "Smtp", "məktublar göndərilmir");
        Check(app.Services.GetRequiredService<IOptions<CloudinaryOptions>>().Value.IsConfigured, "Cloudinary", "şəkil yüklənmir");
    }
}
