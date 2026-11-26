using System.Collections.Generic;

namespace Iconclass.Import;

/// <summary>
/// Options for importing Iconclass data files.
/// </summary>
public class IconclassImportOptions
{
    /// <summary>
    /// The languages to import, as BCP 47 (e.g. <c>ja</c>) or folder codes
    /// (e.g. <c>jp</c>). When null or empty, all languages are imported.
    /// English is always imported, as it is the fallback language.
    /// </summary>
    public IList<string>? Languages { get; set; }

    /// <summary>
    /// True to import the text-only Shakespeare scene notations from
    /// <c>txt/en/txt_en_shakespeare.txt</c> (default: true).
    /// </summary>
    public bool IncludeShakespeare { get; set; } = true;
}
