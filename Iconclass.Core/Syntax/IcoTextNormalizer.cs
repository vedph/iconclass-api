using System.Globalization;
using System.Text;

namespace Iconclass.Core;

/// <summary>
/// Normalizes texts for searching: lowercase, without diacritics, with
/// typographic apostrophes and quotes folded, and whitespace collapsed.
/// The same normalization must be applied when importing search terms
/// and when matching user input.
/// </summary>
public static class IcoTextNormalizer
{
    /// <summary>
    /// Normalizes the specified text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The normalized text (empty if the input is null or empty).
    /// </returns>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";

        string decomposed = text.Normalize(NormalizationForm.FormD);
        StringBuilder sb = new(decomposed.Length);
        bool pendingSpace = false;

        foreach (char c in decomposed)
        {
            UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(c);
            if (cat == UnicodeCategory.NonSpacingMark) continue;

            if (char.IsWhiteSpace(c))
            {
                pendingSpace = true;
                continue;
            }

            if (pendingSpace && sb.Length > 0) sb.Append(' ');
            pendingSpace = false;

            sb.Append(c switch
            {
                '‘' or '’' or 'ʼ' or '`' => '\'',
                '“' or '”' or '«' or '»' => '"',
                _ => char.ToLowerInvariant(c)
            });
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
