using System.Text.Json.Serialization;

namespace Iconclass.Core;

/// <summary>
/// The type of a segment of a parsed Iconclass notation, or of a lookup
/// result.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<IcoSegmentType>))]
public enum IcoSegmentType
{
    /// <summary>
    /// A hierarchical step of the notation (digit, letter, doubled letter).
    /// </summary>
    Notation = 0,

    /// <summary>
    /// A placeholder for bracketed text, i.e. <c>(...)</c>.
    /// </summary>
    Placeholder,

    /// <summary>
    /// Bracketed text filling a placeholder, either official
    /// (e.g. <c>(FRANCIS)</c>) or free.
    /// </summary>
    Name,

    /// <summary>
    /// A key step, i.e. a <c>(+...)</c> suffix.
    /// </summary>
    Key
}
