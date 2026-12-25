using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace FashionStore.Services;

/// <summary>Təsadüfi 256 bitlik giriş tokeni (qonaq səbəti, sifariş linki). Bazaya yalnız hash-i yazılır.</summary>
public static class SecretToken
{
    private const int Bytes = 32;

    public static string Create() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(Bytes));

    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token)));

    public static bool IsValid(string? token)
    {
        if (token is not { Length: 43 }) return false;
        try
        {
            return WebEncoders.Base64UrlDecode(token).Length == Bytes;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
