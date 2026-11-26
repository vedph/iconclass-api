using Iconclass.Core;
using System;
using System.Collections.Generic;

namespace Iconclass.Import;

/// <summary>
/// Maps the language folder codes used in the Iconclass data repository
/// to BCP 47 codes and names.
/// </summary>
public static class IcoLanguageMap
{
    private static readonly Dictionary<string, (string Code, string Name)>
        _map = new(StringComparer.OrdinalIgnoreCase)
        {
            ["en"] = ("en", "English"),
            ["de"] = ("de", "German"),
            ["fr"] = ("fr", "French"),
            ["it"] = ("it", "Italian"),
            ["pt"] = ("pt", "Portuguese"),
            ["jp"] = ("ja", "Japanese"),
            ["cz"] = ("cs", "Czech"),
            ["es"] = ("es", "Spanish"),
            ["fi"] = ("fi", "Finnish"),
            ["zh"] = ("zh", "Chinese"),
            ["nl"] = ("nl", "Dutch"),
            ["pl"] = ("pl", "Polish"),
            ["hu"] = ("hu", "Hungarian")
        };

    /// <summary>
    /// Gets the language for the specified folder code. Unknown codes are
    /// used as they are.
    /// </summary>
    /// <param name="sourceCode">The folder code (e.g. <c>jp</c>).</param>
    /// <returns>Language.</returns>
    /// <exception cref="ArgumentNullException">sourceCode</exception>
    public static IcoLanguage Get(string sourceCode)
    {
        ArgumentNullException.ThrowIfNull(sourceCode);
        string src = sourceCode.ToLowerInvariant();
        return _map.TryGetValue(src, out var lang)
            ? new IcoLanguage { Code = lang.Code, SourceCode = src,
                Name = lang.Name }
            : new IcoLanguage { Code = src, SourceCode = src, Name = src };
    }

    /// <summary>
    /// Checks whether the specified language matches the requested code,
    /// which can be either a BCP 47 or a folder code.
    /// </summary>
    /// <param name="language">The language.</param>
    /// <param name="code">The requested code.</param>
    /// <returns>True if matching.</returns>
    public static bool Matches(IcoLanguage language, string code) =>
        string.Equals(language.Code, code, StringComparison.OrdinalIgnoreCase)
        || string.Equals(language.SourceCode, code,
            StringComparison.OrdinalIgnoreCase);
}
