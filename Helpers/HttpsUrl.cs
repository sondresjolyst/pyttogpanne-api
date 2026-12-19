using System.Text.RegularExpressions;

namespace pyttogpanne_api.Helpers
{
    /// <summary>Only https links are allowed in the about page, on buttons and in text.</summary>
    public static partial class HttpsUrl
    {
        [GeneratedRegex(@"\[([^\]]+)\]\(([^)\s]+)\)")]
        private static partial Regex MarkdownLink();

        /// <summary>Trims and checks the value. On success the normalized absolute URI is returned.</summary>
        public static bool TryNormalize(string? value, out string normalized)
        {
            normalized = string.Empty;
            if (string.IsNullOrWhiteSpace(value)) return false;

            if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri)) return false;
            if (uri.Scheme != Uri.UriSchemeHttps) return false;
            if (string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo)) return false;

            normalized = uri.AbsoluteUri;
            return true;
        }

        /// <summary>The target of every Markdown link in the text, in order.</summary>
        public static IEnumerable<string> MarkdownLinkTargets(string? markdown)
        {
            if (string.IsNullOrEmpty(markdown)) yield break;
            foreach (Match match in MarkdownLink().Matches(markdown))
                yield return match.Groups[2].Value;
        }
    }
}
