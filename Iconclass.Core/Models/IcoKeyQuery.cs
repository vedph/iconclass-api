using System.Collections.Generic;

namespace Iconclass.Core;

/// <summary>
/// A repository-level query for key values, used by the builder lookup.
/// </summary>
public class IcoKeyQuery
{
    /// <summary>
    /// The key code (e.g. <c>25Fk</c>).
    /// </summary>
    public string KeyCode { get; set; } = "";

    /// <summary>
    /// The ID of the key value to search below, or null to search the
    /// whole key.
    /// </summary>
    public int? ParentId { get; set; }

    /// <summary>
    /// True to return only direct children (or first-level values, when
    /// <see cref="ParentId"/> is null).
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
