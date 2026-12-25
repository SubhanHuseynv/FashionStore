using FashionStore.Extensions;

namespace FashionStore.Tests;

public class PhoneNumbersTests
{
    [Theory]
    [InlineData("+994 50 123 45 67", "+994501234567")]
    [InlineData("050 123 45 67", "+994501234567")]
    [InlineData("501234567", "+994501234567")]
    [InlineData("+994 13 123 45 67", null)]
    [InlineData("050 123 45", null)]
    [InlineData(null, null)]
    public void Normalize(string? input, string? expected) => Assert.Equal(expected, PhoneNumbers.Normalize(input));
}
