using System.Collections.Generic;

namespace Iconclass.Core;

/// <summary>
/// A repository-level query for notations, used by the builder lookup.
/// </summary>
public class IcoNotationQuery
{
    /// <summary>
    /// The ID of the node to search below, or null to search the whole tree.
    /// </summary>
    public int? AncestorId { get; set; }

    /// <summary>
    /// True to return only placeholder-based nodes (bracket <c>...</c>), as
    /// needed when the ancestor was resolved via a template for a free
    /// bracketed value.
    /// </summary>
    public bool TemplateOnly { get; set; }

    /// <summary>
    /// True to return only direct children (or roots, when
    /// <see cref="AncestorId"/> is null).
    /// </summary>
    public bool DirectOnly { get; set; }

    /// <summary>
    /// The normalized texts to find anywhere in texts or keywords (an entry
    /// matches if any of them is found), or null for no text filter.
    /// See <see cref="IcoTextNormalizer"/>.
    /// </summary>
    public IList<string>? Texts { get; set; }

    /// <summary>
    /// The sort order. <see cref="IcoLookupSort.Relevance"/> ranks by the
    /// best match among <see cref="Texts"/>, and requires them.
    /// </summary>
    public IcoLookupSort Sort { get; set; }

    /// <summary>
    /// The language for texts and matching.
    /// </summary>
    public string Language { get; set; } = "en";

    /// <summary>
    /// The fallback language for texts, or null.
    /// </summary>
    public string? FallbackLanguage { get; set; }

    /// <summary>
    /// The page number (1-N).
    /// </summary>
    public int PageNumber { get; set; } = 1;

    /// <summary>
    /// The page size.
    /// </summary>
    public int PageSize { get; set; } = 20;
}
