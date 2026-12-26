namespace FashionStore.Models.ViewModels;

public class LoginViewModel
{
    public string? Email { get; set; }
    public string? Password { get; set; }
    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Password { get; set; }
    public string? ConfirmPassword { get; set; }
    public string? ReturnUrl { get; set; }
}

public class ConfirmEmailViewModel
{
    public Guid UserId { get; set; }
    public string? Token { get; set; }
    public string? Password { get; set; }
    public string? ReturnUrl { get; set; }
}

public class ForgotPasswordViewModel
{
    public string? Email { get; set; }
}

public class ResetPasswordViewModel
{
    public Guid UserId { get; set; }
    public string? Token { get; set; }
    public string? Password { get; set; }
    public string? ConfirmPassword { get; set; }
}

/// <summary>Giriş və qeydiyyat bir səhifənin iki tabıdır. Şifrələr heç vaxt səhifəyə geri yazılmır.</summary>
public class AuthPageViewModel
{
    public bool IsRegister { get; set; }
    public string? ReturnUrl { get; set; }
    public string? LoginEmail { get; set; }
    public RegisterViewModel Register { get; set; } = new();
}

public class ProfileViewModel
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? PhoneNumber { get; set; }
    public string? City { get; set; }
    public string? Address { get; set; }
}

public record ProfilePageViewModel(ProfileViewModel Form, string Email, IReadOnlyList<string> Cities);

public class ChangePasswordViewModel
{
    public string? CurrentPassword { get; set; }
    public string? Password { get; set; }
    public string? ConfirmPassword { get; set; }
}
