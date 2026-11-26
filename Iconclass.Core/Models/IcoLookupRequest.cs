using Fusi.Tools.Data;

namespace Iconclass.Core;

/// <summary>
/// A paged request to look up the notations or keys which can be appended
/// to the identifier being built.
/// </summary>
public class IcoLookupRequest : PagingOptions
{
    /// <summary>
    /// The identifier built up to now. When empty, notations are looked up
    /// in the whole tree (or, with no <see cref="Text"/>, the roots are
    /// returned).
    /// </summary>
    public string? Id { get; set; }

    /// <summary>
    /// The portion of label typed by the user. Matching is case- and
    /// diacritics-insensitive, and finds this text anywhere in the
    /// entries' texts and keywords.
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    /// The type of entries to look up.
    /// </summary>
    public IcoLookupType Type { get; set; }

    /// <summary>
    /// The language for texts and matching (default: <c>en</c>).
    /// </summary>
    public string? Language { get; set; }

    /// <summary>
    /// True to return only direct children of the current identifier,
    /// false to return all descendants. When null, only children are
    /// returned when <see cref="Text"/> is empty, else all descendants.
    /// </summary>
    public bool? DirectOnly { get; set; }

    /// <summary>
    /// The sort order (default: hierarchical).
    /// </summary>
    public IcoLookupSort Sort { get; set; }

    /// <summary>
    /// True to extend the search via the keyword thesaurus when nothing is
    /// found for <see cref="Text"/>: the keywords which the typed text
    /// refers to (<c>see</c> and <c>see also</c>) are searched instead,
    /// and listed in <see cref="IcoLookupEntry.ExpandedTerms"/>.
    /// </summary>
    public bool ExpandRefs { get; set; }

    /// <summary>
    /// True to show Wikidata labels instead of Wikidata IDs used as free
    /// bracket values (e.g. <c>11H(wd:Q42)</c>) in texts.
    /// </summary>
    public bool ResolveWikidata { get; set; }

    /// <summary>
    /// Returns a string that represents this object.
    /// </summary>
    public override string ToString() =>
        $"{Type} {Id} \"{Text}\" [{Language}] {Sort} {base.ToString()}";
}
