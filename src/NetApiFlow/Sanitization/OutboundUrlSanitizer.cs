using System.Text.RegularExpressions;

namespace NetApiFlow.Sanitization;

/// <summary>
/// Reduces an outbound URL to <c>host[:port]/path</c>, dropping query string and fragment, replacing with <c>*</c> each
/// path segment that looks like a secret, and truncating to the same 300-character limit as error messages.
/// </summary>
internal static partial class OutboundUrlSanitizer
{
    private const int MaxLength = 300;
    private const int ShortestSecretLength = 16;
    private const string MaskedSegment = "*";
    private const string EscapedColon = "%3A";

    public static string? SanitizeHostAndPath(string? url)
    {
        if (url is null || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return null;
        }

        var hostAndPath = $"{uri.Authority}{MaskSegmentsThatLookLikeASecret(uri.AbsolutePath)}";
        return hostAndPath.Length > MaxLength ? hostAndPath[..MaxLength] : hostAndPath;
    }

    internal static string MaskSegmentsThatLookLikeASecret(string escapedPath)
    {
        if (!MayHoldASecret(escapedPath))
        {
            return escapedPath;
        }

        var segments = escapedPath.Split('/');
        var masked = false;
        for (var i = 0; i < segments.Length; i++)
        {
            if (LooksLikeASecret(Uri.UnescapeDataString(segments[i])))
            {
                segments[i] = MaskedSegment;
                masked = true;
            }
        }

        return masked ? string.Join('/', segments) : escapedPath;
    }

    private static bool MayHoldASecret(string escapedPath) =>
        escapedPath.Contains(':')
        || escapedPath.Contains(EscapedColon, StringComparison.OrdinalIgnoreCase)
        || HasASegmentAsLongAsASecret(escapedPath);

    private static bool HasASegmentAsLongAsASecret(string escapedPath)
    {
        var segmentLength = 0;
        foreach (var character in escapedPath)
        {
            segmentLength = character == '/' ? 0 : segmentLength + 1;
            if (segmentLength >= ShortestSecretLength)
            {
                return true;
            }
        }

        return false;
    }

    private static bool LooksLikeASecret(string segment) =>
        IsLongAndMixesLettersAndDigits(segment) || NumberColonToken().IsMatch(segment);

    private static bool IsLongAndMixesLettersAndDigits(string segment) =>
        segment.Length >= ShortestSecretLength && HasAnAsciiLetter(segment) && segment.AsSpan().ContainsAnyInRange('0', '9');

    private static bool HasAnAsciiLetter(string segment) =>
        segment.AsSpan().ContainsAnyInRange('a', 'z') || segment.AsSpan().ContainsAnyInRange('A', 'Z');

    [GeneratedRegex(@"^[A-Za-z]*[0-9]+:.+$")]
    private static partial Regex NumberColonToken();
}
