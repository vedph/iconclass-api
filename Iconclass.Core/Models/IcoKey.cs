namespace Iconclass.Core;

/// <summary>
/// An Iconclass key, i.e. a sub-tree of suffixes which can be appended
/// to the notations whose <see cref="IcoNode.KeyCode"/> refers to it.
/// </summary>
public class IcoKey
{
    /// <summary>
    /// The key code (e.g. <c>25Fk</c>, <c>41Cm</c>).
    /// </summary>
    public string Code { get; set; } = "";

    /// <summary>
    /// True if this is one of the unsupported <c>q</c> lists (e.g.
    /// <c>25FFkq</c>).
    /// </summary>
    public bool IsQ { get; set; }

    /// <summary>
    /// Returns a string that represents this object.
    /// </summary>
    public override string ToString() => Code;
}
