using Iconclass.Core;
using System.ComponentModel.DataAnnotations;

namespace Iconclass.Api.Controllers;

/// <summary>
/// Query parameters for looking up the notations or keys which can be
/// appended to the identifier being built.
/// </summary>
public class IconclassLookupBindingModel
{
    /// <summary>
    /// The identifier built up to now. When empty, notations are looked up
    /// in the whole tree (or the roots are returned, if no text).
    /// </summary>
    [MaxLength(500)]
    public string? Id { get; set; }

    /// <summary>
    /// The portion of label typed by the user (case- and
    /// diacritics-insensitive substring of texts and keywords).
    /// </summary>
    [MaxLength(100)]
    public string? Text { get; set; }

    /// <summary>
    /// The type of entries to look up: <c>Notation</c> (default) or
    /// <c>Key</c>.
    /// </summary>
    public IcoLookupType Type { get; set; }

    /// <summary>
    /// The language (BCP 47 code; default: <c>en</c>).
    /// </summary>
    [MaxLength(8)]
    public string? Language { get; set; }

    /// <summary>
    /// True for direct children only, false for all descendants. When not
    /// set, only children are returned when no text is specified.
    /// </summary>
    public bool? DirectOnly { get; set; }

    /// <summary>
    /// The sort order: <c>Hierarchy</c> (default: by distance, then tree
    /// order) or <c>Relevance</c> (best whole-word matches first; requires
    /// <see cref="Text"/>). With relevance, each entry has a <c>score</c>.
    /// </summary>
    public IcoLookupSort Sort { get; set; }

    /// <summary>
    /// True to extend the search via the keyword thesaurus when nothing is
    /// found for <see cref="Text"/>: the keywords it refers to (e.g.
    /// <c>Abaddon</c> → <c>Apollyon</c>) are searched instead, and listed in
    /// each entry's <c>expandedTerms</c>.
    /// </summary>
    public bool ExpandRefs { get; set; }

    /// <summary>
    /// True to show Wikidata labels for Wikidata IDs used as free bracket
    /// values (e.g. <c>11H(wd:Q42)</c>) in texts.
    /// </summary>
    public bool Wikidata { get; set; }

    /// <summary>
    /// The page number (1-N; default: 1).
    /// </summary>
    [Range(1, int.MaxValue)]
    public int PageNumber { get; set; } = 1;

    /// <summary>
    /// The page size (1-100; default: 20).
    /// </summary>
    [Range(1, 100)]
    public int PageSize { get; set; } = 20;

    /// <summary>
    /// Converts this model into a lookup request.
    /// </summary>
    /// <returns>Request.</returns>
    public IcoLookupRequest ToRequest() => new()
    {
        Id = Id,
        Text = Text,
        Type = Type,
        Language = Language,
        DirectOnly = DirectOnly,
        Sort = Sort,
        ExpandRefs = ExpandRefs,
        ResolveWikidata = Wikidata,
        PageNumber = PageNumber,
        PageSize = PageSize
    };
}
