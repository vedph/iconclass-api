using System.Text.Json.Serialization;

namespace Iconclass.Core;

/// <summary>
/// The type of entries being looked up when building a notation.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<IcoLookupType>))]
public enum IcoLookupType
{
    /// <summary>
    /// Notations below the current one ("keywords" in the builder UI).
    /// </summary>
    Notation = 0,

    /// <summary>
    /// Keys applicable to the current notation.
    /// </summary>
    Key
}
