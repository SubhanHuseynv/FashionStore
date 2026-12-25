namespace FashionStore.Services;

/// <summary>Gözlənilən uğursuzluq istisna deyil: mətn istifadəçiyə göstərilir, Field isə formadakı sahənin adıdır.</summary>
public record OperationResult(string? Error = null, string Field = "")
{
    public static readonly OperationResult Success = new();
    public bool Succeeded => Error == null;

    public static OperationResult Fail(string error, string field = "") => new(error, field);
}
