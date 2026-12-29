namespace NetApiFlow.Sanitization;

internal static class KnownServiceSecrets
{
    private const string SlackHost = "hooks.slack.com";
    private const string TelegramHost = "api.telegram.org";
    private const string TelegramTokenPrefix = "bot";

    private static readonly string[] DiscordHosts = ["discord.com", "discordapp.com"];
    private static readonly string[] ZapierHosts = ["hooks.zapier.com", "zapier.com"];

    public static bool KeepsASecretInThePath(ReadOnlySpan<char> host) =>
        IsHost(host, SlackHost) || IsAnyHost(host, DiscordHosts) || IsHost(host, TelegramHost) || IsAnyHost(host, ZapierHosts);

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

    private static bool IsSlackWebhookSecret(string[] segments, int index) =>
        IsSegment(segments, 1, "services") && IsBetween(index, 2, 4);

    private static bool IsDiscordWebhookSecret(string[] segments, int index)
    {
        var webhooks = IsApiVersion(segments, 2) ? 3 : 2;
        return IsSegment(segments, 1, "api") && IsSegment(segments, webhooks, "webhooks") && IsBetween(index, webhooks + 1, webhooks + 2);
    }

    private static bool IsZapierCatchHookSecret(string[] segments, int index) =>
        IsSegment(segments, 1, "hooks") && IsSegment(segments, 2, "catch") && IsBetween(index, 3, 4);

    private static bool IsTelegramBotToken(string segment)
    {
        if (!segment.StartsWith(TelegramTokenPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        var afterPrefix = segment.AsSpan(TelegramTokenPrefix.Length);
        var colon = afterPrefix.IndexOfAnyExceptInRange('0', '9');
        return colon > 0 && afterPrefix[colon] == ':' && colon < afterPrefix.Length - 1;
    }

    private static bool IsApiVersion(string[] segments, int position) =>
        segments.Length > position
        && segments[position].Length > 1
        && char.ToLowerInvariant(segments[position][0]) == 'v'
        && segments[position].AsSpan(1).IndexOfAnyExceptInRange('0', '9') < 0;

    private static bool IsSegment(string[] segments, int position, string expected) =>
        segments.Length > position && segments[position].Equals(expected, StringComparison.OrdinalIgnoreCase);

    private static bool IsBetween(int index, int first, int last) => index >= first && index <= last;

    private static bool IsHost(ReadOnlySpan<char> host, string expected) => host.Equals(expected, StringComparison.OrdinalIgnoreCase);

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
