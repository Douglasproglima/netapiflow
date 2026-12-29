using NetApiFlow.Sanitization;
using Shouldly;
using Xunit;

namespace NetApiFlow.Tests.Sanitization;

public class OutboundUrlSanitizerTests
{
    [Theory]
    [InlineData("https://api.telegram.org/bot123456789:AAHdqTcvCH1vGWJxfSeofSAs0K5PALDsaw/sendMessage", "api.telegram.org/*/sendMessage")]
    [InlineData("https://api.telegram.org/bot12345:abc/getMe", "api.telegram.org/*/getMe")]
    [InlineData("https://hooks.example.com/services/T024BE7LD/B01234567/abcdefGHIJKL1234567890ab", "hooks.example.com/services/T024BE7LD/B01234567/*")]
    [InlineData("https://shop.example.com:8443/api/orders/42?token=secret#fragment", "shop.example.com:8443/api/orders/42")]
    public void SanitizeHostAndPath_MasksEachPathSegmentThatLooksLikeASecret(string url, string expected)
    {
        OutboundUrlSanitizer.SanitizeHostAndPath(url).ShouldBe(expected);
    }
}
