using System.Collections.Generic;
using System.Linq;

namespace Iconclass.Core;

/// <summary>
/// The result of parsing an Iconclass identifier, which can be a single
/// notation or a compound of notations joined by <c>:</c>.
/// </summary>
public class IcoParseResult
{
    /// <summary>
    /// The input identifier as received.
    /// </summary>
    public string Input { get; set; } = "";

    /// <summary>
    /// The normalized identifier, or null if it could not be normalized.
    /// </summary>
    public string? Notation { get; set; }

    /// <summary>
    /// The language requested for texts.
    /// </summary>
    public string Language { get; set; } = "en";

    /// <summary>
    /// The error preventing the normalization of the input, if any.
    /// Errors specific to each notation are in <see cref="Notations"/>.
    /// </summary>
    public string? Error { get; set; }

    /// <summary>
    /// The parsed notations: one, or more for compound identifiers.
    /// </summary>
    public List<IcoParsedNotation> Notations { get; set; } = [];

    /// <summary>
    /// True if the identifier and all its notations are valid.
    /// </summary>
    public bool IsValid => Error == null && Notations.Count > 0 &&
        Notations.All(n => n.IsValid);

    /// <summary>
    /// The full text, joining the texts of all notations with <c>" : "</c>.
    /// </summary>
    public string? Text => Notations.Count == 0
        ? null
        : string.Join(" : ", Notations.Select(n => n.Text ?? n.Notation));

    /// <summary>
    /// Returns a string that represents this object.
    /// </summary>
    public override string ToString() => $"{Input}: {(IsValid ? Text : "!")}";
}
