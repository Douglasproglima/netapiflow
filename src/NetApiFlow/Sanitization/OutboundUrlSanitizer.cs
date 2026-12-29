using System.Text.RegularExpressions;

namespace NetApiFlow.Sanitization;

internal static partial class OutboundUrlSanitizer
{
    private const int MaxLength = 300;
    private const int ShortestSecretLength = 16;
    private const string MaskedSegment = "*";
    private const string SchemeSeparator = "://";
    private const string WordSeparators = "-_+/=";

    private static readonly char[] EndOfAuthority = ['/', '?', '#'];
    private static readonly char[] EndOfPath = ['?', '#'];

    public static string? SanitizeHostAndPath(string? url)
    {
        if (url is null || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return null;
        }

        var hostAndPath = $"{uri.Authority}{MaskSecretsInPath(uri.Host, uri.AbsolutePath)}";
        return hostAndPath.Length > MaxLength ? hostAndPath[..MaxLength] : hostAndPath;
    }

    internal static string MaskSecretsInPath(string host, string escapedPath)
    {
        var knownService = KnownServiceSecrets.PathKeepsASecret(host, escapedPath);
        if (!knownService && !PathHoldsASecret(escapedPath))
        {
            return escapedPath;
        }

        var segments = escapedPath.Split('/');
        var masked = false;
        for (var i = 0; i < segments.Length; i++)
        {
            if ((knownService && KnownServiceSecrets.IsSecretSegment(host, segments, i)) || SegmentHoldsASecret(segments[i]))
            {
                segments[i] = MaskedSegment;
                masked = true;
            }
        }

        return masked ? string.Join('/', segments) : escapedPath;
    }

    internal static string MaskSecretsInUrlsOf(string text)
    {
        if (!text.Contains(SchemeSeparator, StringComparison.Ordinal))
        {
            return text;
        }

        foreach (var match in UrlInText().EnumerateMatches(text))
        {
            if (UrlMayHoldASecret(text.AsSpan(match.Index, match.Length)))
            {
                return UrlInText().Replace(text, static url => MaskSecretsInUrl(url.Value));
            }
        }

        return text;
    }

    private static bool UrlMayHoldASecret(ReadOnlySpan<char> url)
    {
        var (authorityStart, authorityEnd, pathEnd) = PartsOf(url);
        var path = url[authorityEnd..pathEnd];
        return KnownServiceSecrets.PathKeepsASecret(HostOf(url[authorityStart..authorityEnd]), path) || PathHoldsASecret(path);
    }

    private static string MaskSecretsInUrl(string url)
    {
        var (authorityStart, authorityEnd, pathEnd) = PartsOf(url);
        if (authorityEnd == pathEnd)
        {
            return url;
        }

        var path = url[authorityEnd..pathEnd];
        var maskedPath = MaskSecretsInPath(HostOf(url.AsSpan(authorityStart, authorityEnd - authorityStart)).ToString(), path);
        return ReferenceEquals(maskedPath, path) ? url : $"{url[..authorityEnd]}{maskedPath}{url[pathEnd..]}";
    }

    private static (int AuthorityStart, int AuthorityEnd, int PathEnd) PartsOf(ReadOnlySpan<char> url)
    {
        var authorityStart = url.IndexOf(SchemeSeparator, StringComparison.Ordinal) + SchemeSeparator.Length;
        var authorityLength = url[authorityStart..].IndexOfAny(EndOfAuthority);
        var authorityEnd = authorityLength < 0 ? url.Length : authorityStart + authorityLength;
        if (authorityEnd == url.Length || url[authorityEnd] != '/')
        {
            return (authorityStart, authorityEnd, authorityEnd);
        }

        var pathLength = url[authorityEnd..].IndexOfAny(EndOfPath);
        return (authorityStart, authorityEnd, pathLength < 0 ? url.Length : authorityEnd + pathLength);
    }

    private static ReadOnlySpan<char> HostOf(ReadOnlySpan<char> authority)
    {
        var host = authority[(authority.LastIndexOf('@') + 1)..];
        var port = host.LastIndexOf(':');
        return port < 0 || host[^1] == ']' ? host : host[..port];
    }

    private static bool PathHoldsASecret(ReadOnlySpan<char> escapedPath)
    {
        if (!HasARunAsLongAsASecret(escapedPath))
        {
            return false;
        }

        var rest = escapedPath;
        while (true)
        {
            var slash = rest.IndexOf('/');
            if (SegmentHoldsASecret(slash < 0 ? rest : rest[..slash]))
            {
                return true;
            }

            if (slash < 0)
            {
                return false;
            }

            rest = rest[(slash + 1)..];
        }
    }

    private static bool SegmentHoldsASecret(ReadOnlySpan<char> escapedSegment) =>
        escapedSegment.Contains('%') ? LooksLikeASecret(Uri.UnescapeDataString(escapedSegment.ToString())) : LooksLikeASecret(escapedSegment);

    private static bool HasARunAsLongAsASecret(ReadOnlySpan<char> escapedPath)
    {
        var runLength = 0;
        foreach (var character in escapedPath)
        {
            runLength = character != '/' && (IsPartOfARun(character) || character == '%') ? runLength + 1 : 0;
            if (runLength >= ShortestSecretLength)
            {
                return true;
            }
        }

        return false;
    }

    private static bool LooksLikeASecret(ReadOnlySpan<char> segment) => KnownServiceSecrets.HasTheShapeOfAToken(segment) || HasASecretRun(segment);

    private static bool HasASecretRun(ReadOnlySpan<char> segment)
    {
        var runStart = 0;
        for (var i = 0; i <= segment.Length; i++)
        {
            if (i < segment.Length && IsPartOfARun(segment[i]))
            {
                continue;
            }

            if (IsSecretRun(segment[runStart..i]))
            {
                return true;
            }

            runStart = i + 1;
        }

        return false;
    }

    private static bool IsSecretRun(ReadOnlySpan<char> run) =>
        run.Length >= ShortestSecretLength && MixesLettersAndDigits(run) && !IsWordsAndNumbers(run);

    private static bool IsWordsAndNumbers(ReadOnlySpan<char> run)
    {
        while (true)
        {
            var separator = run.IndexOfAny(WordSeparators);
            if (!IsAWordOrANumber(separator < 0 ? run : run[..separator]))
            {
                return false;
            }

            if (separator < 0)
            {
                return true;
            }

            run = run[(separator + 1)..];
        }
    }

    private static bool IsAWordOrANumber(ReadOnlySpan<char> piece) => !MixesLettersAndDigits(piece) && IsWrittenAsAWord(piece);

    private static bool IsWrittenAsAWord(ReadOnlySpan<char> piece) =>
        piece.IndexOfAnyInRange('a', 'z') < 0 || piece.Length < 2 || piece[1..].IndexOfAnyInRange('A', 'Z') < 0;

    private static bool MixesLettersAndDigits(ReadOnlySpan<char> text)
    {
        var hasALetter = false;
        var hasADigit = false;
        foreach (var character in text)
        {
            hasALetter |= char.IsAsciiLetter(character);
            hasADigit |= char.IsAsciiDigit(character);
            if (hasALetter && hasADigit)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsPartOfARun(char character) => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '+' or '=' or '/';

    [GeneratedRegex(@"https?://[^\s""'<>\\`{}|^]*[^\s""'<>.,;:!?)\]\\`{}|^]", RegexOptions.IgnoreCase | RegexOptions.NonBacktracking)]
    private static partial Regex UrlInText();
}
