using System.Security.Claims;
using FashionStore.Models.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace FashionStore.Services;

/// <summary>Deaktiv edilmiş hesab daxil ola bilmir, açıq sessiyası da növbəti yoxlamada bağlanır.</summary>
public class StoreSignInManager : SignInManager<ApplicationUser>
{
    public StoreSignInManager(UserManager<ApplicationUser> userManager, IHttpContextAccessor contextAccessor,
        IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory, IOptions<IdentityOptions> options, ILogger<SignInManager<ApplicationUser>> logger,
        IAuthenticationSchemeProvider schemes, IUserConfirmation<ApplicationUser> confirmation)
        : base(userManager, contextAccessor, claimsFactory, options, logger, schemes, confirmation) { }

    public override async Task<bool> CanSignInAsync(ApplicationUser user) => user.IsActive && await base.CanSignInAsync(user);

    public override async Task<ApplicationUser> ValidateSecurityStampAsync(ClaimsPrincipal? principal)
    {
        var user = await base.ValidateSecurityStampAsync(principal);
        return user is { IsActive: true } ? user : null!; // .NET 6 imzası null-u göstərmir, amma null "sessiya etibarsızdır" deməkdir
    }
}
