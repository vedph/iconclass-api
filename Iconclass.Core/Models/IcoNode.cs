namespace Iconclass.Core;

/// <summary>
/// A node of the Iconclass tree, i.e. a base notation (without keys).
/// </summary>
public class IcoNode
{
    /// <summary>
    /// The node's numeric identifier.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// The notation exactly as in the source data (e.g.
    /// <c>11H(FRANCIS)59</c>).
    /// </summary>
    public string Notation { get; set; } = "";

    /// <summary>
    /// The portion of the notation before the bracket, or the whole
    /// notation when there is no bracket (e.g. <c>11H</c>).
    /// </summary>
    public string Prefix { get; set; } = "";

    /// <summary>
    /// The bracket content without parentheses (e.g. <c>FRANCIS</c>,
    /// <c>...</c>), or null when there is no bracket.
    /// </summary>
    public string? Bracket { get; set; }

    /// <summary>
    /// The digits after the bracket (e.g. <c>59</c>), or empty.
    /// </summary>
    public string After { get; set; } = "";

    /// <summary>
    /// The kind of node.
    /// </summary>
    public IcoNotationKind Kind { get; set; }

    /// <summary>
    /// The code of the key applicable to this node, or null when no keys
    /// can be appended to it.
    /// </summary>
    public string? KeyCode { get; set; }

    /// <summary>
    /// The canonical (primary) parent node ID, or null for roots.
    /// </summary>
    public int? ParentId { get; set; }

    /// <summary>
    /// The length of the canonical path from the root (roots are 1).
    /// </summary>
    public short Depth { get; set; }

    /// <summary>
    /// The order of the record in the source data, used for sorting.
    /// </summary>
    public int Seq { get; set; }

    /// <summary>
    /// False for text-only nodes, not part of the official tree (e.g.
    /// Shakespeare scenes).
    /// </summary>
    public bool InTree { get; set; } = true;

    /// <summary>
    /// The count of children (all edges, including secondary ones).
    /// </summary>
    public short ChildCount { get; set; }

    /// <summary>
    /// The text (label) of this node in the requested language, when
    /// loaded.
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    /// The language of <see cref="Text"/>, which can differ from the
    /// requested one when falling back.
    /// </summary>
    public string? TextLanguage { get; set; }

    /// <summary>
    /// Returns a string that represents this object.
    /// </summary>
    public override string ToString() => $"#{Id} {Notation}";
}
