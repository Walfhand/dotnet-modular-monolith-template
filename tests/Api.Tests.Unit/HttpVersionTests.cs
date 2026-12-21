using Engine.EFCore;
using Microsoft.Extensions.Primitives;

namespace Api.Tests.Unit;

public sealed class HttpVersionTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("*", null)]
    [InlineData("12", 12L)]
    [InlineData("\"0\"", 0L)]
    [InlineData("W/\"42\"", 42L)]
    public void TryParseIfMatch_ShouldReadTheVersion_WhenGivenASingleValidator(string? header, long? expected)
    {
        IfMatchConcurrencyInterceptor.TryParseIfMatch(new StringValues(header), out var value).Should().BeTrue();
        value.Should().Be(expected);
    }

    [Theory]
    [InlineData("\"-1\"")]
    [InlineData("\"\"")]
    [InlineData("\"foo\"")]
    [InlineData("\"1\", \"2\"")]
    [InlineData("9223372036854775808")]
    public void TryParseIfMatch_ShouldRejectAmbiguousInput_WhenAValidatorCannotBeParsed(string header)
    {
        IfMatchConcurrencyInterceptor.TryParseIfMatch(header, out var value).Should().BeFalse();
        value.Should().BeNull();
    }
}
