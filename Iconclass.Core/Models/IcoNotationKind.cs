using System.Text.Json.Serialization;

namespace Iconclass.Core;

/// <summary>
/// The kind of an Iconclass notation node, according to its bracketed text.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<IcoNotationKind>))]
public enum IcoNotationKind
{
    /// <summary>
    /// A plain notation, ending with a digit or letter (e.g. <c>71H7</c>,
    /// or <c>11H(FRANCIS)59</c>).
    /// </summary>
    Plain = 0,

    /// <summary>
    /// A placeholder for bracketed text, ending with <c>(...)</c>
    /// (e.g. <c>11H(...)</c>).
    /// </summary>
    Placeholder,

    /// <summary>
    /// A notation ending with a filled-in bracket (e.g. <c>11H(FRANCIS)</c>).
    /// </summary>
    Named
}
