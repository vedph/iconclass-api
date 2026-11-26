namespace Iconclass.Core;

/// <summary>
/// Options for <see cref="IconclassService"/>.
/// </summary>
public class IconclassServiceOptions
{
    /// <summary>
    /// The default language, used when none is requested (default:
    /// <c>en</c>).
    /// </summary>
    public string DefaultLanguage { get; set; } = "en";

    /// <summary>
    /// The fallback language for texts missing in the requested language
    /// (default: <c>en</c>). Set to null to disable fallback.
    /// </summary>
    public string? FallbackLanguage { get; set; } = "en";

    /// <summary>
    /// The maximum page size for lookups (default: 100).
    /// </summary>
    public int MaxPageSize { get; set; } = 100;

    /// <summary>
    /// The maximum number of thesaurus keywords searched when a lookup is
    /// extended via keyword references (default: 10).
    /// </summary>
    public int MaxExpandedTerms { get; set; } = 10;
}
