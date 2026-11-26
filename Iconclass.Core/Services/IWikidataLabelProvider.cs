using System.Threading;
using System.Threading.Tasks;

namespace Iconclass.Core;

/// <summary>
/// Provider of labels for Wikidata entities, used to display Wikidata IDs
/// used as bracket values (e.g. <c>11H(wd:Q42)</c>).
/// </summary>
public interface IWikidataLabelProvider
{
    /// <summary>
    /// Gets the label of the specified entity.
    /// </summary>
    /// <param name="id">The entity ID (e.g. <c>Q42</c>).</param>
    /// <param name="language">The preferred language.</param>
    /// <param name="fallbackLanguage">The fallback language, or null.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The label, or null if not found or not available.</returns>
    Task<string?> GetLabelAsync(string id, string language,
        string? fallbackLanguage, CancellationToken cancel = default);
}
