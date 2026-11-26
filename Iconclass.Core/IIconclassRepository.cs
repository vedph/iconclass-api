using Fusi.Tools.Data;
using Iconclass.Core.Data;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Iconclass.Core;

/// <summary>
/// Iconclass data repository. This abstracts the storage technology:
/// the parsing and building logic in <see cref="IconclassService"/> only
/// depends on this interface.
/// </summary>
public interface IIconclassRepository
{
    #region Lifecycle
    /// <summary>
    /// Checks whether the store exists and contains a completely imported
    /// data set.
    /// </summary>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>True if ready.</returns>
    Task<bool> IsReadyAsync(CancellationToken cancel = default);

    /// <summary>
    /// Creates the store (e.g. database and schema) if it does not exist.
    /// </summary>
    /// <param name="recreate">True to remove the store first if it exists.
    /// </param>
    /// <param name="cancel">The cancellation token.</param>
    Task CreateAsync(bool recreate, CancellationToken cancel = default);

    /// <summary>
    /// Removes the store if it exists.
    /// </summary>
    /// <param name="cancel">The cancellation token.</param>
    Task RemoveAsync(CancellationToken cancel = default);

    /// <summary>
    /// Writes the specified data set into the store, which must have been
    /// created and be empty. The data set is marked as complete only when
    /// all its data have been written.
    /// </summary>
    /// <param name="data">The data set.</param>
    /// <param name="progress">The optional progress reporter.</param>
    /// <param name="cancel">The cancellation token.</param>
    Task WriteAsync(IconclassDataSet data, IProgress<string>? progress = null,
        CancellationToken cancel = default);

    /// <summary>
    /// Gets the metadata stored with the data set (e.g. import date).
    /// </summary>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Metadata, empty if none.</returns>
    Task<IReadOnlyDictionary<string, string>> GetMetadataAsync(
        CancellationToken cancel = default);
    #endregion

    #region Read
    /// <summary>
    /// Gets the available languages.
    /// </summary>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Languages.</returns>
    Task<IList<IcoLanguage>> GetLanguagesAsync(
        CancellationToken cancel = default);

    /// <summary>
    /// Gets the nodes with the specified notations (exact match).
    /// </summary>
    /// <param name="notations">The notations.</param>
    /// <param name="language">The language for texts, or null to skip
    /// texts.</param>
    /// <param name="fallbackLanguage">The fallback language for texts,
    /// or null.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The nodes found, in any order.</returns>
    Task<IList<IcoNode>> GetNodesAsync(IEnumerable<string> notations,
        string? language, string? fallbackLanguage,
        CancellationToken cancel = default);

    /// <summary>
    /// Gets the canonical path of the specified node, from its root down
    /// to the node itself, with texts.
    /// </summary>
    /// <param name="nodeId">The node ID.</param>
    /// <param name="language">The language for texts.</param>
    /// <param name="fallbackLanguage">The fallback language, or null.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The path, empty if the node was not found.</returns>
    Task<IList<IcoNode>> GetPathAsync(int nodeId, string language,
        string? fallbackLanguage, CancellationToken cancel = default);

    /// <summary>
    /// Gets the path of the specified key value, from its first-level
    /// ancestor down to the value itself, with texts.
    /// </summary>
    /// <param name="keyCode">The key code (e.g. <c>25Fk</c>).</param>
    /// <param name="suffix">The suffix (e.g. <c>12</c>).</param>
    /// <param name="language">The language for texts.</param>
    /// <param name="fallbackLanguage">The fallback language, or null.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The path, empty if the value was not found.</returns>
    Task<IList<IcoKeyValue>> GetKeyPathAsync(string keyCode, string suffix,
        string language, string? fallbackLanguage,
        CancellationToken cancel = default);

    /// <summary>
    /// Gets the root nodes (divisions <c>0</c>-<c>9</c>), with texts.
    /// </summary>
    /// <param name="language">The language for texts.</param>
    /// <param name="fallbackLanguage">The fallback language, or null.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Roots.</returns>
    Task<IList<IcoNode>> GetRootsAsync(string language,
        string? fallbackLanguage, CancellationToken cancel = default);

    /// <summary>
    /// Gets the keywords which the specified text refers to in the keyword
    /// thesaurus, i.e. the targets (KW2) of the references whose source
    /// (KW1) contains the text. Exact source matches come first, then
    /// <c>see</c> references, then shorter sources.
    /// </summary>
    /// <param name="language">The language.</param>
    /// <param name="text">The normalized text.</param>
    /// <param name="limit">The maximum number of targets.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The distinct normalized targets, best first.</returns>
    Task<IList<string>> GetKeywordRefTargetsAsync(string language,
        string text, int limit, CancellationToken cancel = default);

    /// <summary>
    /// Looks up the specified page of notations. Entries have
    /// <see cref="IcoLookupEntry.Notation"/> and
    /// <see cref="IcoLookupEntry.Code"/> equal to the node notation.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Page.</returns>
    Task<DataPage<IcoLookupEntry>> LookupNotationsAsync(IcoNotationQuery query,
        CancellationToken cancel = default);

    /// <summary>
    /// Looks up the specified page of key values (excluding <c>q</c>
    /// values). Entries have <see cref="IcoLookupEntry.Code"/> equal to the
    /// key value code, and <see cref="IcoLookupEntry.Notation"/> and
    /// <see cref="IcoLookupEntry.Value"/> equal to its suffix.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Page.</returns>
    Task<DataPage<IcoLookupEntry>> LookupKeysAsync(IcoKeyQuery query,
        CancellationToken cancel = default);
    #endregion
}
