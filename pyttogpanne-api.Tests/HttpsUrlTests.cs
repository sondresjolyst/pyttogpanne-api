using pyttogpanne_api.Helpers;
using Xunit;

namespace pyttogpanne_api.Tests;

public class HttpsUrlTests
{
    [Theory]
    [InlineData("https://www.instagram.com/pyttogpanne/", "https://www.instagram.com/pyttogpanne/")]
    [InlineData("  HTTPS://Example.com/Side  ", "https://example.com/Side")]
    public void Accepts_https(string input, string expected)
    {
        Assert.True(HttpsUrl.TryNormalize(input, out var normalized));
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData("http://example.com")]
    [InlineData("javascript:alert(1)")]
    [InlineData("mailto:a@b.no")]
    [InlineData("/no/terms")]
    [InlineData("https://user:pw@example.com")]
    [InlineData("")]
    [InlineData(null)]
    public void Rejects_everything_else(string? input) => Assert.False(HttpsUrl.TryNormalize(input, out _));

    [Fact]
    public void Finds_markdown_link_targets() =>
        Assert.Equal(["https://a.no", "/no/terms"], HttpsUrl.MarkdownLinkTargets("Se [a](https://a.no) og [vilkår](/no/terms)."));
}
