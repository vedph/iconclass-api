namespace Iconclass.Core;

/// <summary>
/// A value of an Iconclass key, i.e. a node of the key's sub-tree.
/// </summary>
public class IcoKeyValue
{
    /// <summary>
    /// The key value's numeric identifier.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// The key code (e.g. <c>25Fk</c>).
    /// </summary>
    public string KeyCode { get; set; } = "";

    /// <summary>
    /// The suffix (e.g. <c>12</c>), as appended in a notation:
    /// <c>(+12)</c>.
    /// </summary>
    public string Suffix { get; set; } = "";

    /// <summary>
    /// The full code (key code + suffix, e.g. <c>25Fk12</c>), used to
    /// identify the key value in text and keyword files.
    /// </summary>
    public string Code { get; set; } = "";

    /// <summary>
    /// The parent key value ID, or null for first-level values.
    /// </summary>
    public int? ParentId { get; set; }

    /// <summary>
    /// The depth in the key's sub-tree (first-level values are 1).
    /// </summary>
    public short Depth { get; set; }

    /// <summary>
    /// The order of the suffix in the source key record.
    /// </summary>
    public short Ordinal { get; set; }

    /// <summary>
    /// The kind of key value.
    /// </summary>
    public IcoKeyValueKind Kind { get; set; }

    /// <summary>
    /// The count of children values.
    /// </summary>
    public short ChildCount { get; set; }

    /// <summary>
    /// The text of this key value in the requested language, when loaded.
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    /// The language of <see cref="Text"/>.
    /// </summary>
    public string? TextLanguage { get; set; }

    /// <summary>
    /// Returns a string that represents this object.
    /// </summary>
    public override string ToString() => $"#{Id} {Code}";
}
