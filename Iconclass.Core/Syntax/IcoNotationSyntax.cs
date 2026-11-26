using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Iconclass.Core;

/// <summary>
/// Syntax helpers for Iconclass notations. These are independent from data:
/// a syntactically valid notation is not necessarily an existing one.
/// </summary>
public static partial class IcoNotationSyntax
{
    // see README: prefix = division, digits, optional letter (A-Z but J) at
    // the 3rd position, optionally doubled, digits; then optional bracket
    // and digits; then optional key (digits with optional bracket)
    [GeneratedRegex(
        @"^(?<p>[0-9](?:[0-9](?:(?<l>[A-IK-Z])\k<l>?)?[0-9]*)?)" +
        @"(?:\((?<b>[^()+][^()]*)\)(?<a>[0-9]*))?" +
        @"(?:\(\+(?<k>[0-9]+(?:\([^()]+\))?)\))?$",
        RegexOptions.CultureInvariant)]
    private static partial Regex NotationRegex();

    // a key suffix: digits with an optional bracket
    [GeneratedRegex(@"^(?<d>[0-9]+)(?:\((?<b>[^()]+)\))?$",
        RegexOptions.CultureInvariant)]
    private static partial Regex KeyRegex();

    // a Wikidata ID as bracket value: wd:Q123
    [GeneratedRegex(@"^\s*wd\s*:\s*(Q[0-9]+)\s*$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex WikidataRegex();

    /// <summary>
    /// Gets the Wikidata entity ID from the specified bracket value, when it
    /// has the form <c>wd:Q123</c> (case-insensitive).
    /// </summary>
    /// <param name="value">The bracket value, or null.</param>
    /// <returns>The entity ID (e.g. <c>Q123</c>), or null.</returns>
    public static string? GetWikidataId(string? value)
    {
        if (string.IsNullOrEmpty(value)) return null;
        Match m = WikidataRegex().Match(value);
        return m.Success ? m.Groups[1].Value.ToUpperInvariant() : null;
    }

    // a doubled uppercase letter
    [GeneratedRegex(@"([A-Z])\1", RegexOptions.CultureInvariant)]
    private static partial Regex DoubledLetterRegex();

    /// <summary>
    /// Normalizes the specified identifier: whitespace is removed outside
    /// brackets and inside keys, and collapsed and trimmed inside bracketed
    /// text; letters outside bracketed text are uppercased.
    /// </summary>
    /// <param name="input">The input identifier.</param>
    /// <param name="normalized">The normalized identifier.</param>
    /// <param name="error">The error message when normalization fails.</param>
    /// <returns>True if normalized, false on error.</returns>
    public static bool TryNormalize(string? input, out string normalized,
        out string? error)
    {
        normalized = "";
        error = null;
        if (string.IsNullOrWhiteSpace(input))
        {
            error = "Empty identifier";
            return false;
        }

        StringBuilder sb = new(input.Length);
        int depth = 0;
        bool inKey = false;

        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            switch (c)
            {
                case '(':
                    depth++;
                    if (depth == 1)
                    {
                        // a key bracket starts with + (after any space)
                        int j = i + 1;
                        while (j < input.Length && char.IsWhiteSpace(input[j]))
                            j++;
                        inKey = j < input.Length && input[j] == '+';
                    }
                    else if (depth > 2 || !inKey)
                    {
                        error = $"Nested brackets at {i + 1}";
                        return false;
                    }
                    sb.Append(c);
                    break;

                case ')':
                    if (depth == 0)
                    {
                        error = $"Unbalanced ')' at {i + 1}";
                        return false;
                    }
                    // trim trailing spaces inside the bracket
                    while (sb.Length > 0 && sb[^1] == ' ') sb.Length--;
                    if (sb.Length > 0 && sb[^1] == '(')
                    {
                        error = $"Empty brackets at {i + 1}";
                        return false;
                    }
                    sb.Append(c);
                    depth--;
                    if (depth == 0) inKey = false;
                    break;

                default:
                    if (char.IsWhiteSpace(c))
                    {
                        // keep single spaces only inside bracketed text
                        bool isText = depth == 2 || (depth == 1 && !inKey);
                        if (isText && sb.Length > 0 && sb[^1] != ' '
                            && sb[^1] != '(')
                        {
                            sb.Append(' ');
                        }
                    }
                    else
                    {
                        // notation letters (outside brackets) are uppercase
                        sb.Append(depth == 0 ? char.ToUpperInvariant(c) : c);
                    }
                    break;
            }
        }

        if (depth != 0)
        {
            error = "Unbalanced '('";
            return false;
        }

        normalized = sb.ToString();
        if (normalized.Length == 0)
        {
            error = "Empty identifier";
            return false;
        }
        return true;
    }

    /// <summary>
    /// Splits a normalized compound identifier into its notations, using
    /// <c>:</c> outside brackets as the separator.
    /// </summary>
    /// <param name="notation">The normalized identifier.</param>
    /// <returns>The notations (empty parts are skipped).</returns>
    /// <exception cref="ArgumentNullException">notation</exception>
    public static IList<string> SplitCompound(string notation)
    {
        ArgumentNullException.ThrowIfNull(notation);

        List<string> parts = [];
        int depth = 0, start = 0;
        for (int i = 0; i < notation.Length; i++)
        {
            switch (notation[i])
            {
                case '(':
                    depth++;
                    break;
                case ')':
                    depth--;
                    break;
                case ':':
                    if (depth == 0)
                    {
                        if (i > start) parts.Add(notation[start..i]);
                        start = i + 1;
                    }
                    break;
            }
        }
        if (start < notation.Length) parts.Add(notation[start..]);
        return parts;
    }

    /// <summary>
    /// Parses the specified normalized single notation into its parts.
    /// </summary>
    /// <param name="notation">The normalized notation.</param>
    /// <returns>The parts, or null if the syntax is not valid.</returns>
    public static IcoNotationParts? Parse(string? notation)
    {
        if (string.IsNullOrEmpty(notation)) return null;

        Match m = NotationRegex().Match(notation);
        if (!m.Success) return null;

        return new IcoNotationParts(
            m.Groups["p"].Value,
            m.Groups["b"].Success ? m.Groups["b"].Value : null,
            m.Groups["a"].Value,
            m.Groups["k"].Success ? m.Groups["k"].Value : null);
    }

    /// <summary>
    /// Gets a specific error message for the specified normalized notation
    /// whose syntax is not valid.
    /// </summary>
    /// <param name="notation">The notation.</param>
    /// <returns>Error message.</returns>
    public static string GetSyntaxError(string notation)
    {
        ArgumentNullException.ThrowIfNull(notation);

        int key = notation.IndexOf("(+", StringComparison.Ordinal);
        if (key > -1)
        {
            if (notation.IndexOf("(+", key + 2, StringComparison.Ordinal) > -1)
                return $"Only one key is allowed: {notation}";
            int close = notation.LastIndexOf(')');
            if (close < notation.Length - 1)
                return $"The key must be at the end: {notation}";
            if (notation.IndexOf('q', key) > -1 ||
                notation.IndexOf('Q', key) > -1)
            {
                return $"Keys with q are not supported: {notation}";
            }
        }
        if (notation.Contains('J', StringComparison.Ordinal) &&
            Parse(notation.Replace('J', 'I')) != null)
        {
            return $"The letter J is not used in Iconclass: {notation}";
        }
        return $"Invalid notation syntax: {notation}";
    }

    /// <summary>
    /// Gets the parts of the base portion of a notation whose syntax is not
    /// valid because of its key part (e.g. <c>25F23(LION)</c> from
    /// <c>25F23(LION)(+12)(+1)</c>), or null.
    /// </summary>
    /// <param name="notation">The notation.</param>
    /// <returns>The base parts, or null.</returns>
    public static IcoNotationParts? ParseBaseOfInvalid(string notation)
    {
        ArgumentNullException.ThrowIfNull(notation);
        int key = notation.IndexOf("(+", StringComparison.Ordinal);
        if (key < 1) return null;
        IcoNotationParts? parts = Parse(notation[..key]);
        return parts?.Key == null ? parts : null;
    }

    /// <summary>
    /// Gets the template of the specified key suffix, i.e. the suffix with
    /// its bracket value (if any) replaced by the placeholder
    /// (e.g. <c>71(...)</c> from <c>71(MAGDALENIAN)</c>).
    /// </summary>
    /// <param name="suffix">The key suffix.</param>
    /// <param name="value">The bracket value, or null if the suffix has no
    /// bracket value.</param>
    /// <returns>The template, or null if the suffix has no bracket value.
    /// </returns>
    public static string? GetKeyTemplate(string suffix, out string? value)
    {
        value = null;
        Match m = KeyRegex().Match(suffix ?? "");
        if (!m.Success || !m.Groups["b"].Success) return null;

        string b = m.Groups["b"].Value;
        if (b == IcoNotationParts.PLACEHOLDER) return null;
        value = b;
        return $"{m.Groups["d"].Value}({IcoNotationParts.PLACEHOLDER})";
    }

    /// <summary>
    /// Gets the doubled letter pair in the specified notation's prefix
    /// (e.g. <c>HH</c> for <c>11HH1</c>), or null.
    /// </summary>
    /// <param name="notation">The notation.</param>
    /// <returns>The pair or null.</returns>
    public static string? GetDoubledLetter(string notation)
    {
        ArgumentNullException.ThrowIfNull(notation);
        int i = notation.IndexOf('(');
        Match m = DoubledLetterRegex().Match(i > -1 ? notation[..i] : notation);
        return m.Success ? m.Value : null;
    }

    /// <summary>
    /// Gets the undoubled twin of the specified notation, i.e. the notation
    /// with its doubled letter collapsed (e.g. <c>11D31</c> for
    /// <c>11DD31</c>), or null if it has no doubled letter.
    /// </summary>
    /// <param name="notation">The notation.</param>
    /// <returns>The twin or null.</returns>
    public static string? Undouble(string notation)
    {
        string? pair = GetDoubledLetter(notation);
        if (pair == null) return null;
        int i = notation.IndexOf(pair, StringComparison.Ordinal);
        return notation.Remove(i, 1);
    }

    /// <summary>
    /// Formats the specified notation for display, inserting spaces like the
    /// official formatter: digits after the letter and in keys are grouped
    /// in pairs (e.g. <c>43 C 78 61 1 (+31 11)</c>).
    /// </summary>
    /// <param name="notation">The normalized single notation.</param>
    /// <returns>The formatted notation, or the input if not valid.</returns>
    public static string Format(string notation)
    {
        IcoNotationParts? parts = Parse(notation);
        if (parts == null) return notation;

        StringBuilder sb = new();
        string prefix = parts.Prefix;
        int letter = -1;
        for (int i = 0; i < prefix.Length; i++)
        {
            if (char.IsLetter(prefix[i])) { letter = i; break; }
        }

        if (letter == -1)
        {
            sb.Append(prefix);
        }
        else
        {
            int end = letter + 1;
            while (end < prefix.Length && char.IsLetter(prefix[end])) end++;
            sb.Append(prefix, 0, letter).Append(' ')
              .Append(prefix, letter, end - letter);
            AppendPairs(sb, prefix[end..]);
        }

        if (parts.Bracket != null)
        {
            sb.Append(" (").Append(parts.Bracket).Append(')');
            AppendPairs(sb, parts.After);
        }

        if (parts.Key != null)
        {
            sb.Append(" (+");
            int b = parts.Key.IndexOf('(');
            string digits = b > -1 ? parts.Key[..b] : parts.Key;
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && i % 2 == 0) sb.Append(' ');
                sb.Append(digits[i]);
            }
            if (b > -1) sb.Append(parts.Key[b..]);
            sb.Append(')');
        }

        return sb.ToString();
    }

    private static void AppendPairs(StringBuilder sb, string digits)
    {
        for (int i = 0; i < digits.Length; i += 2)
        {
            sb.Append(' ').Append(digits.AsSpan(i,
                Math.Min(2, digits.Length - i)));
        }
    }

    /// <summary>
    /// Escapes the specified text for use in a SQL <c>LIKE</c> pattern
    /// with backslash as the escape character.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>Escaped text.</returns>
    public static string EscapeLike(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
    }
}
