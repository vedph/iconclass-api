using System.Text.Json.Serialization;

namespace Iconclass.Core;

/// <summary>
/// The kind of an Iconclass key value (i.e. of a key suffix).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<IcoKeyValueKind>))]
public enum IcoKeyValueKind
{
    /// <summary>
    /// A plain suffix made of digits (e.g. <c>12</c>).
    /// </summary>
    Plain = 0,

    /// <summary>
    /// A suffix ending with a placeholder (e.g. <c>71(...)</c>).
    /// </summary>
    Placeholder,

    /// <summary>
    /// A suffix ending with filled-in bracketed text (e.g. <c>4(BALL)</c>).
    /// </summary>
    Named,

    /// <summary>
    /// A suffix including <c>q</c> (e.g. <c>7q15</c>). These are not
    /// supported by the official tools and are never offered.
    /// </summary>
    Q
}
