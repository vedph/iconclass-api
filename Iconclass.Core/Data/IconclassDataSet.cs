using System.Collections.Generic;

namespace Iconclass.Core.Data;

/// <summary>
/// The complete, storage-independent Iconclass data set, as produced by
/// importing the Iconclass data files and consumed by repositories to
/// persist it. All the IDs are assigned by the producer, and all derived
/// data (canonical parents, depths, closure, search terms) is precomputed.
/// </summary>
public class IconclassDataSet
{
    /// <summary>
    /// Metadata about the import (e.g. source, date), as name=value pairs.
    /// </summary>
    public Dictionary<string, string> Metadata { get; } = [];

    /// <summary>
    /// The languages.
    /// </summary>
    public List<IcoLanguage> Languages { get; } = [];

    /// <summary>
    /// The keys.
    /// </summary>
    public List<IcoKey> Keys { get; } = [];

    /// <summary>
    /// The key values, sorted so that parents precede their children.
    /// </summary>
    public List<IcoKeyValue> KeyValues { get; } = [];

    /// <summary>
    /// The notation nodes, sorted so that parents precede their children.
    /// </summary>
    public List<IcoNode> Nodes { get; } = [];

    /// <summary>
    /// The parent-child edges (DAG).
    /// </summary>
    public List<IcoEdge> Edges { get; } = [];

    /// <summary>
    /// The transitive closure of <see cref="Edges"/>, including self rows
    /// with distance 0.
    /// </summary>
    public List<IcoClosureRow> Closure { get; } = [];

    /// <summary>
    /// The cross-references among notations.
    /// </summary>
    public List<IcoRef> Refs { get; } = [];

    /// <summary>
    /// The texts of notations.
    /// </summary>
    public List<IcoText> NodeTexts { get; } = [];

    /// <summary>
    /// The keywords of notations.
    /// </summary>
    public List<IcoText> NodeKeywords { get; } = [];

    /// <summary>
    /// The texts of key values.
    /// </summary>
    public List<IcoText> KeyValueTexts { get; } = [];

    /// <summary>
    /// The keywords of key values.
    /// </summary>
    public List<IcoText> KeyValueKeywords { get; } = [];

    /// <summary>
    /// The keyword thesaurus references.
    /// </summary>
    public List<IcoKeywordRef> KeywordRefs { get; } = [];

    /// <summary>
    /// The normalized search terms for notations, one per notation and
    /// language.
    /// </summary>
    public List<IcoSearchTerms> NodeSearch { get; } = [];

    /// <summary>
    /// The normalized search terms for key values, one per key value and
    /// language.
    /// </summary>
    public List<IcoSearchTerms> KeyValueSearch { get; } = [];
}

/// <summary>
/// A parent-child edge between notation nodes.
/// </summary>
/// <param name="ParentId">The parent node ID.</param>
/// <param name="ChildId">The child node ID.</param>
/// <param name="Ordinal">The position of the child in the parent's list
/// (1-N).</param>
/// <param name="IsPrimary">True if this is the canonical edge.</param>
public sealed record IcoEdge(int ParentId, int ChildId, short Ordinal,
    bool IsPrimary);

/// <summary>
/// A row of the transitive closure of notation edges.
/// </summary>
/// <param name="AncestorId">The ancestor node ID.</param>
/// <param name="DescendantId">The descendant node ID.</param>
/// <param name="Distance">The shortest distance (0 = self).</param>
public sealed record IcoClosureRow(int AncestorId, int DescendantId,
    short Distance);

/// <summary>
/// A cross-reference from a notation to another one.
/// </summary>
/// <param name="NodeId">The source node ID.</param>
/// <param name="Ordinal">The position of the reference (1-N).</param>
/// <param name="Target">The target as in the source data (e.g.
/// <c>25F(+12)</c>).</param>
/// <param name="TargetId">The resolved target base node ID, or null.</param>
/// <param name="TargetKeyId">The resolved target key value ID, or null.
/// </param>
public sealed record IcoRef(int NodeId, short Ordinal, string Target,
    int? TargetId, int? TargetKeyId);

/// <summary>
/// A text or keyword of a notation or key value.
/// </summary>
/// <param name="OwnerId">The notation or key value ID.</param>
/// <param name="Language">The BCP 47 language code.</param>
/// <param name="Ordinal">The position among the texts of the same owner
/// and language (1-N).</param>
/// <param name="Value">The text.</param>
public sealed record IcoText(int OwnerId, string Language, short Ordinal,
    string Value);

/// <summary>
/// A keyword thesaurus reference.
/// </summary>
/// <param name="Language">The BCP 47 language code.</param>
/// <param name="Source">The source keyword (KW1).</param>
/// <param name="IsSee">True for <c>see</c> (source is a non-preferred term),
/// false for <c>see also</c> (related term).</param>
/// <param name="Target">The target keyword (KW2).</param>
public sealed record IcoKeywordRef(string Language, string Source,
    bool IsSee, string Target);

/// <summary>
/// The normalized search terms of a notation or key value in a language.
/// </summary>
/// <param name="OwnerId">The notation or key value ID.</param>
/// <param name="Language">The BCP 47 language code.</param>
/// <param name="Terms">The normalized terms (text and keywords).</param>
public sealed record IcoSearchTerms(int OwnerId, string Language,
    string Terms);
