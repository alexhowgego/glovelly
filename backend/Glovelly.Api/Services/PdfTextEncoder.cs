using System.Text;

namespace Glovelly.Api.Services;

internal static class PdfTextEncoder
{
    public const string FontEncoding = "/WinAnsiEncoding";

    // Codes 0x80–0x9F differ from Latin-1. Nulls mark slots with no assigned character.
    private const string WinAnsiExtensions =
        "€\0‚ƒ„…†‡ˆ‰Š‹Œ\0Ž\0" +
        "\0‘’“”•–—˜™š›œ\0žŸ";

    public static string EscapeLiteral(string text)
    {
        var literal = new StringBuilder(text.Length);
        // .NET rejects U+FFFE during normalization, so let it reach the replacement path as U+FFFD.
        var normalized = text.Replace('\uFFFE', '\uFFFD').Normalize(NormalizationForm.FormC);
        foreach (var character in normalized.EnumerateRunes())
        {
            var code = GetWinAnsiCode(character);
            if (code is '\\' or '(' or ')')
            {
                literal.Append('\\');
            }

            if (code is >= 0x20 and <= 0x7E)
            {
                literal.Append((char)code);
            }
            else
            {
                // Octal escapes keep the stream ASCII without losing the font's byte codes.
                literal.Append('\\').Append(Convert.ToString(code, 8).PadLeft(3, '0'));
            }
        }

        return literal.ToString();
    }

    private static int GetWinAnsiCode(Rune character)
    {
        var value = character.Value;
        if (value is <= 0x7E or (>= 0xA0 and <= 0xFF))
        {
            return value;
        }

        var extensionIndex = character.IsBmp ? WinAnsiExtensions.IndexOf((char)value) : -1;
        return extensionIndex >= 0 ? 0x80 + extensionIndex : '?';
    }
}
