using System.Text.Json.Serialization;

namespace Iconclass.Core;

/// <summary>
/// The sort order of lookup results.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<IcoLookupSort>))]
public enum IcoLookupSort
{
    /// <summary>
    /// Hierarchical order: by distance from the current notation, then by
    /// tree order. This is the default.
    /// </summary>
    Hierarchy = 0,

    /// <summary>
    /// Relevance order: entries whose texts or keywords best match the
    /// typed text as a whole word come first, then those where it occurs
    /// earlier, then by distance and tree order. Without a text, this is
    /// equal to <see cref="Hierarchy"/>.
    /// </summary>
    Relevance
}
