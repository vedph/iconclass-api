using System.Collections.Generic;

namespace Iconclass.Core;

/// <summary>
/// A single (non-compound) parsed Iconclass notation.
/// </summary>
public class IcoParsedNotation
{
    /// <summary>
    /// The normalized notation (e.g. <c>11H(ANTONY ABBOT)351</c> from
    /// <c>11 H (ANTONY ABBOT) 35 1</c>).
    /// </summary>
    public string Notation { get; set; } = "";

    /// <summary>
    /// The base notation, i.e. without the key (e.g. <c>25F23(LION)</c>
    /// from <c>25F23(LION)(+12)</c>).
    /// </summary>
    public string? Base { get; set; }

    /// <summary>
    /// The bracketed value, if any (e.g. <c>LION</c>).
    /// </summary>
    public string? Bracket { get; set; }

    /// <summary>
    /// The key suffix, if any (e.g. <c>12</c>).
    /// </summary>
    public string? Key { get; set; }

    /// <summary>
    /// The code of the key applicable to the base notation, if any (e.g.
    /// <c>25Fk</c>). When null, no key can be appended.
    /// </summary>
    public string? KeyCode { get; set; }

    /// <summary>
    /// True if the notation is valid.
    /// </summary>
    public bool IsValid { get; set; }

    /// <summary>
    /// The error message when the notation is not valid.
    /// </summary>
    public string? Error { get; set; }

    /// <summary>
    /// The full text of the notation, composed like the official one:
    /// <c>base text (+ key text)</c>.
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    /// True when the notation has children which can be appended to it
    /// (always false once a key has been appended, unless the key itself
    /// has children).
    /// </summary>
    public bool HasChildren { get; set; }

    /// <summary>
    /// The segments, from the root. When the notation is not valid, these
    /// are the segments of its longest valid ancestor, if any.
    /// </summary>
    public List<IcoSegment> Segments { get; set; } = [];

    /// <summary>
    /// Returns a string that represents this object.
    /// </summary>
    public override string ToString() =>
        IsValid ? $"{Notation}: {Text}" : $"{Notation}: {Error}";
}
