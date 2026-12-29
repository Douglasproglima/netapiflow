namespace NetApiFlow.Sanitization;

internal static class KnownServiceSecrets
{
    private const string SlackHost = "hooks.slack.com";
    private const string SlackWebhookPath = "/services/";
    private const string DiscordApiPath = "/api/";
    private const string DiscordWebhooksSegment = "webhooks/";
    private const string ZapierCatchHookPath = "/hooks/catch/";
    private const string TelegramHost = "api.telegram.org";
    private const string TelegramBotPath = "/bot";
    private const string TelegramFilePath = "/file/bot";
    private const string TelegramTokenPrefix = "bot";

    private static readonly string[] DiscordHosts = ["discord.com", "discordapp.com"];
    private static readonly string[] ZapierHosts = ["hooks.zapier.com", "zapier.com"];
    private static readonly string[] SlackTokenPrefixes = ["xoxb-", "xoxp-", "xoxa-"];

    public static bool PathKeepsASecret(ReadOnlySpan<char> host, ReadOnlySpan<char> escapedPath)
    {
        if (IsHost(host, SlackHost))
        {
            return escapedPath.StartsWith(SlackWebhookPath, StringComparison.OrdinalIgnoreCase);
        }

        if (IsAnyHost(host, DiscordHosts))
        {
            return IsDiscordWebhookPath(escapedPath);
        }

        if (IsAnyHost(host, ZapierHosts))
        {
            return escapedPath.StartsWith(ZapierCatchHookPath, StringComparison.OrdinalIgnoreCase);
        }

        return IsHost(host, TelegramHost)
            && (escapedPath.StartsWith(TelegramBotPath, StringComparison.Ordinal) || escapedPath.StartsWith(TelegramFilePath, StringComparison.Ordinal));
    }

    public static bool IsSecretSegment(string host, string[] segments, int index)
    {
        if (IsHost(host, SlackHost))
        {
            return IsSlackWebhookSecret(segments, index);
        }

        if (IsAnyHost(host, DiscordHosts))
        {
            return IsDiscordWebhookSecret(segments, index);
        }

        if (IsAnyHost(host, ZapierHosts))
        {
            return IsZapierCatchHookSecret(segments, index);
        }

        return IsHost(host, TelegramHost) && IsTelegramBotToken(Uri.UnescapeDataString(segments[index]));
    }

    public static bool HasTheShapeOfAToken(ReadOnlySpan<char> segment) => IsTelegramBotToken(segment) || HoldsASlackToken(segment);

    private static bool IsDiscordWebhookPath(ReadOnlySpan<char> escapedPath)
    {
        if (!escapedPath.StartsWith(DiscordApiPath, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var afterApi = escapedPath[DiscordApiPath.Length..];
        var versionEnd = afterApi.IndexOf('/');
        if (versionEnd > 0 && IsApiVersion(afterApi[..versionEnd]))
        {
            afterApi = afterApi[(versionEnd + 1)..];
        }

        return afterApi.StartsWith(DiscordWebhooksSegment, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSlackWebhookSecret(string[] segments, int index) =>
        IsSegment(segments, 1, "services") && IsBetween(index, 2, 4);

    private static bool IsDiscordWebhookSecret(string[] segments, int index)
    {
        var webhooks = segments.Length > 2 && IsApiVersion(segments[2]) ? 3 : 2;
        return IsSegment(segments, 1, "api") && IsSegment(segments, webhooks, "webhooks") && IsBetween(index, webhooks + 1, webhooks + 2);
    }

    private static bool IsZapierCatchHookSecret(string[] segments, int index) =>
        IsSegment(segments, 1, "hooks") && IsSegment(segments, 2, "catch") && IsBetween(index, 3, 4);

    private static bool IsTelegramBotToken(ReadOnlySpan<char> segment)
    {
        if (!segment.StartsWith(TelegramTokenPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        var afterPrefix = segment[TelegramTokenPrefix.Length..];
        var colon = LengthOfTheLeadingDigits(afterPrefix);
        return colon > 0 && colon < afterPrefix.Length - 1 && afterPrefix[colon] == ':';
    }

    private static bool HoldsASlackToken(ReadOnlySpan<char> segment)
    {
        foreach (var prefix in SlackTokenPrefixes)
        {
            var start = segment.IndexOf(prefix, StringComparison.Ordinal);
            if (start >= 0 && start + prefix.Length < segment.Length && char.IsAsciiDigit(segment[start + prefix.Length]))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsApiVersion(ReadOnlySpan<char> segment) =>
        segment.Length > 1 && segment[0] is 'v' or 'V' && LengthOfTheLeadingDigits(segment[1..]) == segment.Length - 1;

    private static int LengthOfTheLeadingDigits(ReadOnlySpan<char> text)
    {
        var length = 0;
        while (length < text.Length && char.IsAsciiDigit(text[length]))
        {
            length++;
        }

        return length;
    }

    private static bool IsSegment(string[] segments, int position, string expected) =>
        segments.Length > position && segments[position].Equals(expected, StringComparison.OrdinalIgnoreCase);

    private static bool IsBetween(int index, int first, int last) => index >= first && index <= last;

    private static bool IsHost(ReadOnlySpan<char> host, string expected) =>
        WithoutTheRootDot(host).Equals(expected, StringComparison.OrdinalIgnoreCase);

    private static ReadOnlySpan<char> WithoutTheRootDot(ReadOnlySpan<char> host) => host is [.., '.'] ? host[..^1] : host;

    private static bool IsAnyHost(ReadOnlySpan<char> host, string[] expected)
    {
        foreach (var candidate in expected)
        {
            if (IsHost(host, candidate))
            {
                return true;
            }
        }

        return false;
    }
}
