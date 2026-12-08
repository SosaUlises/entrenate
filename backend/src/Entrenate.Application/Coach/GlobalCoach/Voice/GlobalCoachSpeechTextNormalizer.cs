using System.Text;
using System.Text.RegularExpressions;

namespace Entrenate.Application.Coach.GlobalCoach.Voice;

public sealed record NormalizedSpeechTextResult(
    string Text,
    bool IsEmpty,
    bool ExceedsMaxLength,
    int CharacterCount);

/// <summary>
/// Deterministic, minimal, conservative normalizer for spoken Coach replies.
/// Removes Markdown formatting syntax without altering negations, numbers, reps, weights, RIR,
/// durations, warnings, restrictions, or safety information. Never truncates text.
/// </summary>
public static partial class GlobalCoachSpeechTextNormalizer
{
    public static NormalizedSpeechTextResult Normalize(string? rawText, int maxSpokenChars)
    {
        if (string.IsNullOrWhiteSpace(rawText))
            return new NormalizedSpeechTextResult(string.Empty, true, false, 0);

        var text = rawText.Replace("\r\n", "\n").Replace('\r', '\n');

        // 1. Replace fenced code block markers while preserving inner content
        text = FencedCodeRegex().Replace(text, "\n");

        // 2. Convert Markdown links [label](url) -> label (preserve human label, drop raw URL)
        text = MarkdownLinkRegex().Replace(text, "$1");

        // 3. Remove bare http(s) URLs only when they would be read letter-by-letter; keep surrounding words
        text = BareUrlRegex().Replace(text, string.Empty);

        // 4. Process line by line to clean headings, blockquotes, and list markers cleanly
        var lines = text.Split('\n');
        var builder = new StringBuilder(text.Length);

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
                continue;

            // Skip pure horizontal rules (---, ***, ___)
            if (HorizontalRuleRegex().IsMatch(line))
                continue;

            // Strip heading prefix (#, ##, ###...)
            line = HeadingPrefixRegex().Replace(line, string.Empty);

            // Strip blockquote prefix (> )
            line = BlockquotePrefixRegex().Replace(line, string.Empty);

            // Strip unordered bullet prefix (- , * , • ) without touching negative numbers (-5)
            line = BulletPrefixRegex().Replace(line, string.Empty);

            // Strip inline Markdown emphasis/code markers while preserving words, numbers and symbols
            line = InlineCodeRegex().Replace(line, "$1");
            line = BoldAsteriskRegex().Replace(line, "$1");
            line = BoldUnderscoreRegex().Replace(line, "$1");
            line = ItalicAsteriskRegex().Replace(line, "$1");
            line = ItalicUnderscoreRegex().Replace(line, "$1");
            line = StrikethroughRegex().Replace(line, "$1");

            // Collapse internal whitespace
            line = MultiWhitespaceRegex().Replace(line, " ").Trim();
            if (line.Length == 0)
                continue;

            if (builder.Length > 0)
            {
                var lastChar = builder[^1];
                if (lastChar is '.' or '!' or '?' or ':' or ';')
                    builder.Append(' ');
                else
                    builder.Append(". ");
            }

            builder.Append(line);
        }

        var normalized = MultiWhitespaceRegex().Replace(builder.ToString(), " ").Trim();
        var isEmpty = normalized.Length == 0 || !normalized.Any(char.IsLetterOrDigit);

        if (isEmpty)
            return new NormalizedSpeechTextResult(string.Empty, true, false, 0);

        var exceedsMaxLength = maxSpokenChars > 0 && normalized.Length > maxSpokenChars;
        return new NormalizedSpeechTextResult(normalized, false, exceedsMaxLength, normalized.Length);
    }

    [GeneratedRegex(@"```[^\n]*\n?", RegexOptions.Compiled)]
    private static partial Regex FencedCodeRegex();

    [GeneratedRegex(@"\[([^\]]+)\]\((?:https?://|/)[^\)\s]+\)", RegexOptions.Compiled)]
    private static partial Regex MarkdownLinkRegex();

    [GeneratedRegex(@"https?://\S+", RegexOptions.Compiled)]
    private static partial Regex BareUrlRegex();

    [GeneratedRegex(@"^([-*_]\s*){3,}$", RegexOptions.Compiled)]
    private static partial Regex HorizontalRuleRegex();

    [GeneratedRegex(@"^#{1,6}\s+", RegexOptions.Compiled)]
    private static partial Regex HeadingPrefixRegex();

    [GeneratedRegex(@"^(?:>\s*)+", RegexOptions.Compiled)]
    private static partial Regex BlockquotePrefixRegex();

    [GeneratedRegex(@"^(?:[-*•]\s+)", RegexOptions.Compiled)]
    private static partial Regex BulletPrefixRegex();

    [GeneratedRegex(@"`([^`]+)`", RegexOptions.Compiled)]
    private static partial Regex InlineCodeRegex();

    [GeneratedRegex(@"\*\*([^\*\n]+)\*\*", RegexOptions.Compiled)]
    private static partial Regex BoldAsteriskRegex();

    [GeneratedRegex(@"__([^_\n]+)__", RegexOptions.Compiled)]
    private static partial Regex BoldUnderscoreRegex();

    [GeneratedRegex(@"(?<!\*)\*([^\*\n]+)\*(?!\*)", RegexOptions.Compiled)]
    private static partial Regex ItalicAsteriskRegex();

    [GeneratedRegex(@"(?<!\w)_([^_\n]+)_(?!\w)", RegexOptions.Compiled)]
    private static partial Regex ItalicUnderscoreRegex();

    [GeneratedRegex(@"~~([^~\n]+)~~", RegexOptions.Compiled)]
    private static partial Regex StrikethroughRegex();

    [GeneratedRegex(@"\s{2,}", RegexOptions.Compiled)]
    private static partial Regex MultiWhitespaceRegex();
}
