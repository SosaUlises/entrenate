using System.Globalization;
using System.Text;

namespace Entrenate.Application.Coach.GlobalCoach.Persistence
{
    public static class GlobalCoachConversationCursor
    {
        public const int MaxFirstUserMessageChars = 120;

        public static string Encode(DateTime lastActivityAtUtc, Guid conversationId)
        {
            var utc = lastActivityAtUtc.Kind == DateTimeKind.Utc
                ? lastActivityAtUtc
                : DateTime.SpecifyKind(lastActivityAtUtc, DateTimeKind.Utc);
            var raw = $"{utc.Ticks}|{conversationId:N}";
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw))
                .Replace('+', '-')
                .Replace('/', '_')
                .TrimEnd('=');
        }

        public static bool TryDecode(
            string? cursor,
            out DateTime lastActivityAtUtc,
            out Guid conversationId)
        {
            lastActivityAtUtc = default;
            conversationId = Guid.Empty;

            if (string.IsNullOrWhiteSpace(cursor) || cursor.Length > 128)
                return false;

            try
            {
                var padded = cursor.Trim().Replace('-', '+').Replace('_', '/');
                switch (padded.Length % 4)
                {
                    case 2: padded += "=="; break;
                    case 3: padded += "="; break;
                    case 1: return false;
                }

                var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(padded));
                var parts = decoded.Split('|');
                if (parts.Length != 2)
                    return false;

                if (!long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks))
                    return false;

                if (ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks)
                    return false;

                if (!Guid.TryParseExact(parts[1], "N", out var id) || id == Guid.Empty)
                    return false;

                lastActivityAtUtc = new DateTime(ticks, DateTimeKind.Utc);
                conversationId = id;
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Normalizes whitespace and truncates safely at Unicode text-element boundaries
        /// so surrogate pairs and multi-codepoint emojis are never corrupted.
        /// </summary>
        public static string? FormatFirstUserMessagePreview(string? rawMessage)
        {
            if (string.IsNullOrWhiteSpace(rawMessage))
                return null;

            var sb = new StringBuilder(Math.Min(rawMessage.Length, MaxFirstUserMessageChars + 8));
            var prevWasSpace = true;

            foreach (var ch in rawMessage)
            {
                if (char.IsWhiteSpace(ch))
                {
                    if (!prevWasSpace)
                    {
                        sb.Append(' ');
                        prevWasSpace = true;
                    }
                }
                else
                {
                    sb.Append(ch);
                    prevWasSpace = false;
                }
            }

            var normalized = sb.ToString().Trim();
            if (normalized.Length == 0)
                return null;

            var info = new StringInfo(normalized);
            if (info.LengthInTextElements <= MaxFirstUserMessageChars)
                return normalized;

            var truncated = info.SubstringByTextElements(0, MaxFirstUserMessageChars - 1).TrimEnd();
            return $"{truncated}…";
        }
    }
}
