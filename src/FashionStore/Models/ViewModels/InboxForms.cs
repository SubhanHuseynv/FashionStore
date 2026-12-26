namespace FashionStore.Models.ViewModels;

public class ContactForm
{
    public string? Name { get; set; }
    public string? Email { get; set; }
    public string? Message { get; set; }
    /// <summary>İnsana görünməyən sahə: doludursa, formanı bot göndərib.</summary>
    public string? Website { get; set; }
}

public class NewsletterForm
{
    public string? Email { get; set; }
    public string? Website { get; set; }
    /// <summary>JavaScript-siz göndərəndə qayıdılan səhifə.</summary>
    public string? ReturnUrl { get; set; }
}
