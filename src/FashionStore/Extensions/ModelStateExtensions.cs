using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace FashionStore.Extensions;

public static class ModelStateExtensions
{
    /// <summary>Sahənin ilk xətası; forms.js-in istifadə etdiyi data-error-for elementində göstərilir.</summary>
    public static string? FieldError(this ModelStateDictionary state, string name) =>
        state.TryGetValue(name, out var entry) && entry.Errors.Count > 0 ? entry.Errors[0].ErrorMessage : null;
}
