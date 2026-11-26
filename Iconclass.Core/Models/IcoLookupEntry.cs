using System.Collections.Generic;

namespace Iconclass.Core;

/// <summary>
/// An entry found when looking up notations or keys to build an
/// Iconclass identifier.
/// </summary>
public class IcoLookupEntry
{
    /// <summary>
    /// The full notation which results from picking this entry, i.e. the
    /// new identifier being built (e.g. <c>71H7</c>, or
    /// <c>25F23(LION)(+12)</c>).
    /// </summary>
    public string Notation { get; set; } = "";

    /// <summary>
    /// The code of the data entry: the node notation (e.g.
    /// <c>11H(...)59</c>) or the full key value code (e.g. <c>25Fk12</c>).
    /// </summary>
    public string Code { get; set; } = "";

    /// <summary>
    /// The entry type. A <see cref="IcoSegmentType.Placeholder"/> entry
    /// means that the user can fill its bracket with a free value.
    /// </summary>
    public IcoSegmentType Type { get; set; }

    /// <summary>
    /// The bracketed value for named entries, or the key suffix for keys.
    /// </summary>
    public string? Value { get; set; }

    /// <summary>
    /// The entry's text (label) in the requested language.
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    /// The language of <see cref="Text"/>.
    /// </summary>
    public string? TextLanguage { get; set; }

    /// <summary>
    /// The distance from the current notation (1 = child).
    /// </summary>
    public int Distance { get; set; }

    /// <summary>
    /// The count of children of this entry.
    /// </summary>
    public int ChildCount { get; set; }

    /// <summary>
    /// True if keys can be appended to this entry (always false for keys).
    /// </summary>
    public bool HasKeys { get; set; }

    /// <summary>
    /// The relevance score (0-1, higher is better), when sorting by
    /// relevance; else null.
    /// </summary>
    public double? Score { get; set; }

    /// <summary>
    /// The thesaurus keywords searched instead of the typed text, when the
    /// search was extended via references because the text found nothing;
    /// else null.
    /// </summary>
    public IList<string>? ExpandedTerms { get; set; }

    /// <summary>
    /// Returns a string that represents this object.
    /// </summary>
    public override string ToString() => $"{Notation}: {Text}";
}
