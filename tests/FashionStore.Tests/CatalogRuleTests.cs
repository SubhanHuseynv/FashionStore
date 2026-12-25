using System.Text;
using FashionStore.Areas.Admin.Models;
using FashionStore.Extensions;
using FashionStore.Models.Enums;
using FashionStore.Services.Images;
using FashionStore.Validators;

namespace FashionStore.Tests;

public class CatalogRuleTests
{
    [Theory]
    [InlineData("FFD8FFE000104A4649460001", ".jpg")]
    [InlineData("89504E470D0A1A0A0000000D", ".png")]
    [InlineData("524946460000000057454250", ".webp")]
    [InlineData("524946460000000057415645", null)] // WAV
    [InlineData("4749463839610000000000", null)] // GIF
    [InlineData("FFD8", null)]
    [InlineData("", null)]
    public void Image_type_comes_from_content(string hex, string? expected) =>
        Assert.Equal(expected, ImageUploader.DetectExtension(Convert.FromHexString(hex)));

    [Theory]
    [InlineData("https://images.unsplash.com/photo-1", "https://images.unsplash.com/photo-1?auto=format&q=75&fit=crop&w=100&h=133")]
    [InlineData("https://res.cloudinary.com/x/image/upload/v1/a/b.jpg", "https://res.cloudinary.com/x/image/upload/c_limit,f_auto,q_auto,w_100/v1/a/b.jpg")]
    [InlineData("/uploads/products/a.jpg", "/uploads/products/a.jpg")]
    public void Image_url_gets_a_width(string url, string expected) => Assert.Equal(expected, ImageUrls.Sized(url, 100));

    [Fact]
    public void Svg_and_html_are_not_images()
    {
        Assert.Null(ImageUploader.DetectExtension(Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" onload=\"alert(1)\">")));
        Assert.Null(ImageUploader.DetectExtension(Encoding.UTF8.GetBytes("<!DOCTYPE html><script>alert(1)</script>")));
    }

    [Theory]
    [InlineData(" Köynək ", "%koynek%")]
    [InlineData("50%_a\\", "%50\\%\\_a\\\\%")]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void Search_text_is_escaped(string? text, string? expected) => Assert.Equal(expected, SearchPattern.Create(text));

    [Theory]
    [InlineData(10, null, true)]
    [InlineData(10, 15.0, true)]
    [InlineData(10, 10.0, false)] // endirim olmalıdır
    [InlineData(0, null, false)]
    [InlineData(-5, null, false)]
    [InlineData(10.555, null, false)]
    [InlineData(1000000, null, false)]
    public void Product_prices(double price, double? oldPrice, bool valid)
    {
        var form = new ProductForm { Name = "Köynək", Description = "Pambıq", Price = (decimal)price, OldPrice = (decimal?)oldPrice, CategoryId = 1, Gender = Gender.Men };
        Assert.Equal(valid, new ProductFormValidator().Validate(form).IsValid);
    }

    [Fact]
    public void Decreasing_stock_needs_a_reason()
    {
        var validator = new StockFormValidator();
        Assert.False(validator.Validate(new StockForm { Quantity = 2, IsDecrease = true }).IsValid);
        Assert.True(validator.Validate(new StockForm { Quantity = 2, IsDecrease = true, Note = "Zədəli" }).IsValid);
        Assert.True(validator.Validate(new StockForm { Quantity = 2 }).IsValid);
        Assert.False(validator.Validate(new StockForm { Quantity = -2 }).IsValid);
    }
}
