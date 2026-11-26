namespace Iconclass.Core;

/// <summary>
/// A segment of a parsed Iconclass notation, i.e. one step of its canonical
/// path from the root, including key steps.
/// </summary>
public class IcoSegment
{
    /// <summary>
    /// The segment type.
    /// </summary>
    public IcoSegmentType Type { get; set; }

    /// <summary>
    /// The full notation up to and including this segment (e.g. <c>71H</c>
    /// for the third segment of <c>71H7</c>; <c>25F23(LION)(+12)</c> for a
    /// key segment).
    /// </summary>
    public string Notation { get; set; } = "";

    /// <summary>
    /// The code of the data entry this segment was resolved from: the
    /// node notation (e.g. <c>11H(...)59</c> when resolved via a template),
    /// or the full key value code (e.g. <c>25Fk12</c>).
    /// </summary>
    public string Code { get; set; } = "";

    /// <summary>
    /// The characters added by this segment to the previous one (e.g.
    /// <c>H</c>, <c>HH</c>, <c>(FRANCIS)</c>, or the key suffix digit);
    /// null for variant steps (see <see cref="IsVariant"/>).
    /// </summary>
    public string? Step { get; set; }

    /// <summary>
    /// The bracketed value for <see cref="IcoSegmentType.Name"/> segments
    /// (e.g. <c>FRANCIS</c>), or the full key suffix for
    /// <see cref="IcoSegmentType.Key"/> segments (e.g. <c>12</c>).
    /// </summary>
    public string? Value { get; set; }

    /// <summary>
    /// The label of <see cref="Value"/> when it is a Wikidata ID (e.g.
    /// <c>wd:Q42</c>) and Wikidata resolution was requested; else null.
    /// </summary>
    public string? ValueLabel { get; set; }

    /// <summary>
    /// The segment's text (label) in the requested language.
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    /// The language of <see cref="Text"/>, which can differ from the
    /// requested one when falling back.
    /// </summary>
    public string? TextLanguage { get; set; }

    /// <summary>
    /// True when this step does not extend the previous notation, but is
    /// its doubled-letter variant (e.g. <c>11D3</c> → <c>11DD3</c>).
    /// </summary>
    public bool IsVariant { get; set; }

    /// <summary>
    /// True when this segment depends on a free bracketed value, not
    /// listed in the official data, and was thus resolved via a template
    /// (e.g. <c>11H(FOO)59</c> via <c>11H(...)59</c>).
    /// </summary>
    public bool IsFreeValue { get; set; }

    /// <summary>
    /// Returns a string that represents this object.
    /// </summary>
    public override string ToString() => $"[{Type}] {Notation}: {Text}";
}
