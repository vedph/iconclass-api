namespace Iconclass.Core;

/// <summary>
/// A language available in the Iconclass data.
/// </summary>
public class IcoLanguage
{
    /// <summary>
    /// The BCP 47 language code (e.g. <c>en</c>, <c>ja</c>, <c>cs</c>).
    /// </summary>
    public string Code { get; set; } = "";

    /// <summary>
    /// The code used for the language folders in the Iconclass data
    /// repository (e.g. <c>en</c>, <c>jp</c>, <c>cz</c>).
    /// </summary>
    public string SourceCode { get; set; } = "";

    /// <summary>
    /// The English name of the language.
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// Returns a string that represents this object.
    /// </summary>
    public override string ToString() => $"{Code}: {Name}";
}
