using System.Text.RegularExpressions;

namespace pyttogpanne_api.Helpers
{
    /// <summary>Only https links are allowed in the about page, on buttons and in text.</summary>
    public static partial class HttpsUrl
    {
        private const int TimeoutMs = 200;

        [GeneratedRegex(@"\]\(\s*<?((?>[^)\s>]+))>?[^)]*\)", RegexOptions.None, TimeoutMs)]
        private static partial Regex InlineLink();

        [GeneratedRegex(@"<([a-zA-Z][a-zA-Z0-9+.-]*:[^>\s]*)>", RegexOptions.None, TimeoutMs)]
        private static partial Regex AutoLink();

        [GeneratedRegex(@"^[ \t]*\[[^\]]+\]:[ \t]*<?([^\s>]+)>?(?:[ \t]+.*)?$", RegexOptions.Multiline, TimeoutMs)]
        private static partial Regex ReferenceDefinition();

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

        /// <summary>The target of every Markdown link in the text: inline links, autolinks and reference definitions. Throws RegexMatchTimeoutException when the text takes too long to scan.</summary>
        public static IEnumerable<string> MarkdownLinkTargets(string? markdown)
        {
            if (string.IsNullOrEmpty(markdown)) yield break;

            var found = new[] { InlineLink(), AutoLink(), ReferenceDefinition() }
                .SelectMany(r => r.Matches(markdown).Select(m => m.Groups[1].Value))
                .Distinct();

            foreach (var target in found)
                yield return target;
        }
    }
}
