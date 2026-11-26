using System;

namespace Iconclass.Core;

/// <summary>
/// Helpers for texts of placeholder notations, like <c>11H(...)</c>
/// "male saints (with NAME)", whose hint group (here <c>(with NAME)</c>)
/// gets replaced by the bracket value when a free value is used
/// (e.g. "male saints (FOO)").
/// </summary>
public static class IcoPlaceholderText
{
    /// <summary>
    /// Gets the hint group from the specified placeholder text, i.e. its
    /// last balanced parenthesized group, including parentheses (e.g.
    /// <c>(with NAME)</c>, <c>(mit NAMEN)</c>,
    /// <c>(with BOOK CHAPTER:VERSE)</c>).
    /// </summary>
    /// <param name="placeholderText">The placeholder text.</param>
    /// <returns>The hint group or null if not found.</returns>
    public static string? GetHint(string? placeholderText)
    {
        if (string.IsNullOrEmpty(placeholderText)) return null;

        int end = placeholderText.LastIndexOf(')');
        if (end == -1) return null;

        int depth = 0;
        for (int i = end; i >= 0; i--)
        {
            switch (placeholderText[i])
            {
                case ')':
                    depth++;
                    break;
                case '(':
                    if (--depth == 0) return placeholderText[i..(end + 1)];
                    break;
            }
        }
        return null;
    }

    /// <summary>
    /// Substitutes the first occurrence of the hint group in the specified
    /// text with the bracketed value.
    /// </summary>
    /// <param name="text">The text (e.g. "male saints (with NAME) -
    /// stigmatization of male saint").</param>
    /// <param name="hint">The hint group (see <see cref="GetHint"/>), or null.
    /// </param>
    /// <param name="value">The bracket value (e.g. <c>FOO</c>).</param>
    /// <returns>The text with the value (e.g. "male saints (FOO) -
    /// stigmatization of male saint"), or the input text when the hint
    /// is not found.</returns>
    public static string? Substitute(string? text, string? hint, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(hint))
            return text;

        int i = text.IndexOf(hint, StringComparison.Ordinal);
        if (i == -1) return text;
        return string.Concat(text.AsSpan(0, i), $"({value})",
            text.AsSpan(i + hint.Length));
    }

    /// <summary>
    /// Builds the text for a free bracketed value from the placeholder's
    /// text (e.g. "male saints (FOO)" from "male saints (with NAME)").
    /// </summary>
    /// <param name="placeholderText">The placeholder text.</param>
    /// <param name="value">The bracket value.</param>
    /// <returns>The text.</returns>
    public static string BuildValueText(string? placeholderText, string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (string.IsNullOrEmpty(placeholderText)) return $"({value})";

        string? hint = GetHint(placeholderText);
        return hint != null
            ? Substitute(placeholderText, hint, value)!
            : $"{placeholderText}: {value}";
    }
}
