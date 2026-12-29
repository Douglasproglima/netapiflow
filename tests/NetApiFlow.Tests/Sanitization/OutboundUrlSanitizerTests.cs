using NetApiFlow.Sanitization;
using Shouldly;
using Xunit;

namespace NetApiFlow.Tests.Sanitization;

public class OutboundUrlSanitizerTests
{
    private const string LettersOnlySlackSecret = "ZxkQmNpLvRtYwBcJaHgFdSeQ";
    private const string TelegramToken = "123456:" + "ABC-DEF1234ghIkl-zyx57W2v1u123ew11";
    private const string SlackBotToken = "xox" + "b-123456789012-1234567890123-" + "AbcdefGhijklMnopqrStuvwx";

    public static TheoryData<string, string> SecretsAndTheirMaskedPath => new()
    {
        { "https://hooks.slack.com/services/" + "TEAM/CHANNEL/" + LettersOnlySlackSecret, "hooks.slack.com/services/*/*/*" },
        { "https://discord.com/api/webhooks/" + "1234567890/" + "short", "discord.com/api/webhooks/*/*" },
        { "https://discord.com/api/v10/webhooks/" + "1234567890/" + "short" + "/messages/42", "discord.com/api/v10/webhooks/*/*/messages/42" },
        { "https://discordapp.com/api/webhooks/" + "1234567890/" + "short", "discordapp.com/api/webhooks/*/*" },
        { "https://discordapp.com/api/v9/webhooks/" + "1234567890/" + "short", "discordapp.com/api/v9/webhooks/*/*" },
        { "https://api.telegram.org/bot" + TelegramToken + "/getMe", "api.telegram.org/*/getMe" },
        { "https://api.telegram.org/bot12345:abc/getMe", "api.telegram.org/*/getMe" },
        { "https://api.telegram.org/file/bot" + TelegramToken + "/photos/file_1.jpg", "api.telegram.org/file/*/photos/file_1.jpg" },
        { "https://hooks.zapier.com/hooks/catch/" + "123456/zbB61/", "hooks.zapier.com/hooks/catch/*/*/" },
        { "https://zapier.com/hooks/catch/" + "123456/zbB61,kzXC4,2Ajjn", "zapier.com/hooks/catch/*/*" },
        { "https://hooks.example.com/services/T024BE7LD/B01234567/abcdefGHIJKL1234567890ab", "hooks.example.com/services/T024BE7LD/B01234567/*" },
        { "https://api.example.com/reset/Xq3-_k9ZpL2mN8vB4cR7tY1wE6uI0oPa", "api.example.com/reset/*" },
        { "https://api.example.com/verify/eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.signature", "api.example.com/verify/*" },
        { "https://api.example.com/tokens/ghp_" + "a1B2c3D4e5F6g7H8i9J0k1L2m3N4o5P6q7R8", "api.example.com/tokens/*" },
        { "https://api.example.com/keys/sk_live_" + "a1B2c3D4e5F6g7H8i9J0k1L2", "api.example.com/keys/*" },
        { "https://api.example.com/orders/3f2504e0-4f89-11d3-9a0c-0305e82c3301", "api.example.com/orders/*" },
        { "https://HOOKS.SLACK.COM/services/" + "TEAM/CHANNEL/" + LettersOnlySlackSecret, "hooks.slack.com/services/*/*/*" },
        { "https://hooks.slack.com:8443/services/" + "TEAM/CHANNEL/" + LettersOnlySlackSecret, "hooks.slack.com:8443/services/*/*/*" },
        { "https://hooks.slack.com./services/" + "TEAM/CHANNEL/" + LettersOnlySlackSecret, "hooks.slack.com./services/*/*/*" },
        { "https://api.example.com/reset/q8Zr%2BHk2%2FLm9Ts4Vb7Xc1w%3D%3D", "api.example.com/reset/*" },
        { "https://api.example.com/reset/q8Zr+Hk2Lm9T+s4Vb7Xc1w==", "api.example.com/reset/*" },
        { "https://api.example.com/reset/AbCdEfGh-1234-IjKlMnOp", "api.example.com/reset/*" },
        { "https://api.example.com/tokens/" + SlackBotToken, "api.example.com/tokens/*" },
        { "https://docs.example.com/notes/iOS-17-release-notes", "docs.example.com/notes/*" },
        { "https://bots.example.com/bot" + "123456:" + "AAHdqTcvCHvGWJxfSeofSAsKPALDsaw" + "/sendMessage", "bots.example.com/*/sendMessage" },
    };

    public static TheoryData<string, string> PathsThatHoldNoSecret => new()
    {
        { "https://devblogs.microsoft.com/dotnet/dotnet-10-whats-new", "devblogs.microsoft.com/dotnet/dotnet-10-whats-new" },
        { "https://files.example.com/reports/report-2024-12-29.pdf", "files.example.com/reports/report-2024-12-29.pdf" },
        { "https://translation.googleapis.com/v3/projects/123456:translateText", "translation.googleapis.com/v3/projects/123456:translateText" },
        { "https://example.googleapis.com/v2:batch", "example.googleapis.com/v2:batch" },
        { "https://shop.example.com:8443/api/orders/42?token=secret#fragment", "shop.example.com:8443/api/orders/42" },
        { "https://loja.example.com/produtos/promoção/configuração/atualização2024", "loja.example.com/produtos/promo%C3%A7%C3%A3o/configura%C3%A7%C3%A3o/atualiza%C3%A7%C3%A3o2024" },
        { "https://discord.com/api/channels/1234567890/messages", "discord.com/api/channels/1234567890/messages" },
        { "https://discord.com/api/v10/channels/123/messages", "discord.com/api/v10/channels/123/messages" },
        { "https://gitlab.example.com/api/v4/projects/group%2Fsubgroup%2Fproject-2024", "gitlab.example.com/api/v4/projects/group%2Fsubgroup%2Fproject-2024" },
        { "https://api.example.com/users/user_profile_2024", "api.example.com/users/user_profile_2024" },
        { "https://api.slack.com/docs/xoxb-tokens", "api.slack.com/docs/xoxb-tokens" },
        { "https://api.example.com/tokens/xoxb-1234", "api.example.com/tokens/xoxb-1234" },
        { "https://gitlab.example.com/api/v4/projects/42/repository/files/docs%2Fadr%2F0030-storage.md", "gitlab.example.com/api/v4/projects/42/repository/files/docs%2Fadr%2F0030-storage.md" },
        { "https://api.example.com/search/c%2B%2B20-features-guide", "api.example.com/search/c%2B%2B20-features-guide" },
        { "https://api.example.com/tags/dotnet+aspnetcore+2024", "api.example.com/tags/dotnet+aspnetcore+2024" },
    };

    [Theory]
    [MemberData(nameof(SecretsAndTheirMaskedPath))]
    public void SanitizeHostAndPath_MasksEachPathSegmentThatLooksLikeASecret(string url, string expected)
    {
        OutboundUrlSanitizer.SanitizeHostAndPath(url).ShouldBe(expected);
    }

    [Theory]
    [MemberData(nameof(PathsThatHoldNoSecret))]
    public void SanitizeHostAndPath_APathThatHoldsNoSecret_KeepsEverySegment(string url, string expected)
    {
        OutboundUrlSanitizer.SanitizeHostAndPath(url).ShouldBe(expected);
    }

    [Theory]
    [InlineData("api.example.com", "/api/orders/42/items")]
    [InlineData("discord.com", "/api/v10/channels/123/messages")]
    [InlineData("hooks.slack.com", "/api/chat.postMessage")]
    public void MaskSecretsInPath_APathWithNoSecret_ReturnsTheSamePathWithoutAllocating(string host, string path)
    {
        OutboundUrlSanitizer.MaskSecretsInPath(host, path);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var masked = OutboundUrlSanitizer.MaskSecretsInPath(host, path);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        allocated.ShouldBe(0);
        masked.ShouldBeSameAs(path);
    }

    [Theory]
    [InlineData("Sending HTTP request GET https://api.example.com/v1/customers/12345/invoices/2024-12")]
    [InlineData("Sending HTTP request POST https://discord.com/api/v10/channels/123/messages")]
    public void MaskSecretsInUrlsOf_AMessageWithAUrlThatHoldsNoSecret_ReturnsTheSameMessageWithoutAllocating(string message)
    {
        OutboundUrlSanitizer.MaskSecretsInUrlsOf(message);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var masked = OutboundUrlSanitizer.MaskSecretsInUrlsOf(message);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        allocated.ShouldBe(0);
        masked.ShouldBeSameAs(message);
    }
}
