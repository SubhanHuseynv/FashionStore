using FashionStore.Extensions;

namespace FashionStore.Tests;

public class SlugHelperTests
{
    [Theory]
    [InlineData("Qolsuz kətan don", "qolsuz-ketan-don")]
    [InlineData("İkisıra düyməli yun palto", "ikisira-duymeli-yun-palto")]
    [InlineData("Isti ÇƏHRAYI şərf, №2 ", "isti-cehrayi-serf-2")]
    [InlineData("<b>&", "b")]
    public void Create_builds_url_safe_slug(string text, string expected) => Assert.Equal(expected, SlugHelper.Create(text));
}
