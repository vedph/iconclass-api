namespace Iconclass.Core;

/// <summary>
/// The syntactic parts of a single Iconclass notation:
/// <c>prefix[(bracket)after][(+key)]</c>.
/// </summary>
/// <param name="Prefix">The portion before the bracket, or the whole base
/// notation when there is no bracket (e.g. <c>11H</c>).</param>
/// <param name="Bracket">The bracket content without parentheses, or null.
/// </param>
/// <param name="After">The digits after the bracket, or empty.</param>
/// <param name="Key">The key suffix without <c>(+</c> and <c>)</c>, or null.
/// </param>
public sealed record IcoNotationParts(string Prefix, string? Bracket,
    string After, string? Key)
{
    /// <summary>
    /// The text used as bracket content for placeholders.
    /// </summary>
    public const string PLACEHOLDER = "...";

    /// <summary>
    /// Gets the base notation, i.e. the notation without the key.
    /// </summary>
    public string Base => Bracket == null
        ? Prefix
        : $"{Prefix}({Bracket}){After}";

    /// <summary>
    /// Gets the template notation, i.e. the base with the bracket value
    /// replaced by the placeholder (e.g. <c>11H(...)59</c>).
    /// </summary>
    public string Template => Bracket == null
        ? Prefix
        : $"{Prefix}({PLACEHOLDER}){After}";

    /// <summary>
    /// True if the bracket contains a value rather than the placeholder.
    /// </summary>
    public bool HasBracketValue => Bracket != null && Bracket != PLACEHOLDER;

    /// <summary>
    /// Gets the full notation.
    /// </summary>
    public override string ToString() =>
        Key == null ? Base : $"{Base}(+{Key})";
}
