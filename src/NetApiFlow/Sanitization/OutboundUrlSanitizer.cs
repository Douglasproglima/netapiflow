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

    public static string? SanitizeHostAndPath(string? url)
    {
        if (url is null || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return null;
        }

        var hostAndPath = $"{uri.Authority}{MaskSegmentsThatLookLikeASecret(uri.AbsolutePath)}";
        return hostAndPath.Length > MaxLength ? hostAndPath[..MaxLength] : hostAndPath;
    }

    private static string MaskSegmentsThatLookLikeASecret(string path) =>
        string.Join('/', path.Split('/').Select(segment => LooksLikeASecret(segment) ? MaskedSegment : segment));

    private static bool LooksLikeASecret(string segment) =>
        IsLongAndMixesLettersAndDigits(segment) || NumberColonToken().IsMatch(segment);

    private static bool IsLongAndMixesLettersAndDigits(string segment) =>
        segment.Length >= ShortestSecretLength && segment.Any(char.IsAsciiLetter) && segment.Any(char.IsAsciiDigit);

    [GeneratedRegex(@"^[A-Za-z]*[0-9]+:.+$")]
    private static partial Regex NumberColonToken();
}
