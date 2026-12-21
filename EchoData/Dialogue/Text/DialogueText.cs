using System;
using System.Text;

namespace EchoData.Dialogue;

/// <summary>
/// Normalization of displayed dialogue text, identical to Echosync's <c>LineIdentity</c> plus the game's
/// hyphenation rule (see <see cref="Collapse"/>), so sheet text and text shown in game compare equal.
/// </summary>
public static class DialogueText
{
    /// <summary>Stands in for the player's name in normalized text.</summary>
    public const string PlayerPlaceholder = "<pc>";

    /// <summary>
    /// Drops line breaks and soft hyphens, collapses every other whitespace run to one space and trims
    /// leading and trailing whitespace. A hyphen directly followed by a lone CR (no LF after it) is dropped
    /// with the CR: the game shows that when it wraps a word at a soft hyphen (<c>ver-\rnachlaessigen</c>).
    /// </summary>
    /// <param name="text">The text to collapse.</param>
    /// <returns>The collapsed text.</returns>
    public static string Collapse(string text)
    {
        var builder = new StringBuilder(text.Length);
        var pendingSpace = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '-' && IsLoneCarriageReturn(text, i + 1))
                continue;
            if (c is '\r' or '\n' or '\u00AD')
                continue;
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }
            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }
            builder.Append(c);
        }
        return builder.ToString();
    }

    private static bool IsLoneCarriageReturn(string text, int i) =>
        i < text.Length && text[i] == '\r' && (i + 1 >= text.Length || text[i + 1] != '\n');

    /// <summary>
    /// Collapses the text and replaces the full, last and first name of the player, each only where it is
    /// not part of a longer ASCII word, with <see cref="PlayerPlaceholder"/>.
    /// </summary>
    /// <param name="text">The displayed text.</param>
    /// <param name="name">The local character's name.</param>
    /// <returns>The normalized text.</returns>
    public static string Normalize(string text, PlayerName name)
    {
        var normalized = Collapse(text);
        normalized = ReplaceName(normalized, Collapse(name.Full));
        normalized = ReplaceName(normalized, name.Last);
        return ReplaceName(normalized, name.First);
    }

    private static string ReplaceName(string text, string name)
    {
        if (name.Length == 0)
            return text;

        var builder = new StringBuilder(text.Length);
        var copied = 0;
        var from = 0;
        while (from <= text.Length)
        {
            var index = text.IndexOf(name, from, StringComparison.Ordinal);
            if (index < 0)
                break;
            var end = index + name.Length;
            if (IsBoundary(text, index - 1) && IsBoundary(text, end))
            {
                builder.Append(text, copied, index - copied).Append(PlayerPlaceholder);
                copied = end;
                from = end;
            }
            else
            {
                from = index + 1;
            }
        }
        if (copied == 0)
            return text;
        return builder.Append(text, copied, text.Length - copied).ToString();
    }

    private static bool IsBoundary(string text, int index) =>
        index < 0 || index >= text.Length || !char.IsAsciiLetterOrDigit(text[index]);
}
