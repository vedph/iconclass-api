using Iconclass.Core;
using Iconclass.Core.Data;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Iconclass.Import;

/// <summary>
/// Reads the Iconclass data files from a local copy of the
/// <c>iconclass/data</c> repository and builds a complete
/// <see cref="IconclassDataSet"/>, tolerating the known data issues
/// (duplicate records, missing children, dangling references, CRLF,
/// commented-out untranslated lines, malformed lines).
/// </summary>
public sealed partial class IconclassDataReader
{
    /// <summary>
    /// The name of the notations file.
    /// </summary>
    public const string NOTATIONS_FILE = "notations.txt";

    /// <summary>
    /// The name of the keys file.
    /// </summary>
    public const string KEYS_FILE = "keys.txt";

    private const string FALLBACK_LANGUAGE = "en";

    private readonly IconclassImportOptions _options;
    private readonly ILogger _logger;

    // per-read state
    private readonly Dictionary<string, RawNode> _raw =
        new(StringComparer.Ordinal);
    private readonly Dictionary<string, IcoNode> _nodes =
        new(StringComparer.Ordinal);
    private readonly Dictionary<string, IcoKey> _keys =
        new(StringComparer.Ordinal);
    private readonly Dictionary<string, IcoKeyValue> _keyValues =
        new(StringComparer.Ordinal);

    [GeneratedRegex(@", Act \d+, scene \d+\)$", RegexOptions.CultureInvariant)]
    private static partial Regex ShakespeareSceneRegex();

    private sealed class RawNode(string notation, int seq)
    {
        public string Notation { get; } = notation;
        public int Seq { get; } = seq;
        public List<string> Children { get; } = [];
        public List<string> Refs { get; } = [];
        public string? Key { get; set; }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="IconclassDataReader"/>
    /// class.
    /// </summary>
    /// <param name="options">The options, or null for defaults.</param>
    /// <param name="logger">The logger, or null.</param>
    public IconclassDataReader(IconclassImportOptions? options = null,
        ILogger? logger = null)
    {
        _options = options ?? new IconclassImportOptions();
        _logger = logger ?? NullLogger.Instance;
    }

    /// <summary>
    /// Checks whether the specified directory contains Iconclass data files,
    /// i.e. at least <c>notations.txt</c> and <c>keys.txt</c>.
    /// </summary>
    /// <param name="directory">The directory, or null.</param>
    /// <returns>True if available.</returns>
    public static bool IsSourceDirectory(string? directory) =>
        !string.IsNullOrEmpty(directory) &&
        File.Exists(Path.Combine(directory, NOTATIONS_FILE)) &&
        File.Exists(Path.Combine(directory, KEYS_FILE));

    private static string Inv(int n) =>
        n.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Reads the data files from the specified directory.
    /// </summary>
    /// <param name="directory">The directory with the data files, i.e. the
    /// root of a local copy of the <c>iconclass/data</c> repository.</param>
    /// <returns>The data set.</returns>
    /// <exception cref="ArgumentNullException">directory</exception>
    /// <exception cref="DirectoryNotFoundException">no data files</exception>
    public IconclassDataSet Read(string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);
        if (!IsSourceDirectory(directory))
        {
            throw new DirectoryNotFoundException(
                $"Iconclass data files not found in {directory}");
        }

        _raw.Clear();
        _nodes.Clear();
        _keys.Clear();
        _keyValues.Clear();
        _textOnly.Clear();

        IconclassDataSet data = new();

        ReadKeys(Path.Combine(directory, KEYS_FILE), data);
        ReadNotations(Path.Combine(directory, NOTATIONS_FILE));
        List<IcoLanguage> languages = GetLanguages(directory);
        data.Languages.AddRange(languages);

        // text-only nodes must be added before building the tree
        if (_options.IncludeShakespeare)
            AddShakespeareNodes(directory);

        BuildNodes(data);
        BuildRefs(data);
        ReadTexts(directory, languages, data);
        BuildSearch(languages, data);

        data.Metadata["source"] = Path.GetFullPath(directory);
        data.Metadata["imported"] = DateTime.UtcNow.ToString("o",
            CultureInfo.InvariantCulture);
        data.Metadata["languages"] = string.Join(",",
            languages.Select(l => l.Code));
        data.Metadata["notations"] = Inv(data.Nodes.Count);
        data.Metadata["key_values"] = Inv(data.KeyValues.Count);
        string? commit = GetGitCommit(directory);
        if (commit != null) data.Metadata["source_commit"] = commit;

        _logger.LogInformation("Iconclass data read: {Nodes} notations, " +
            "{Edges} edges, {Closure} closure rows, {Keys} keys, " +
            "{KeyValues} key values, {Texts} texts, {Keywords} keywords, " +
            "{Languages} languages",
            data.Nodes.Count, data.Edges.Count, data.Closure.Count,
            data.Keys.Count, data.KeyValues.Count,
            data.NodeTexts.Count + data.KeyValueTexts.Count,
            data.NodeKeywords.Count + data.KeyValueKeywords.Count,
            data.Languages.Count);

        return data;
    }

    #region Keys
    private static IcoKeyValueKind GetKeyValueKind(string suffix)
    {
        if (suffix.Contains('q', StringComparison.Ordinal))
            return IcoKeyValueKind.Q;
        if (suffix.EndsWith("(...)", StringComparison.Ordinal))
            return IcoKeyValueKind.Placeholder;
        return suffix.Contains('(', StringComparison.Ordinal)
            ? IcoKeyValueKind.Named : IcoKeyValueKind.Plain;
    }

    private static string? FindKeyParent(string suffix, HashSet<string> all)
    {
        string digits;
        int q = suffix.IndexOf('q', StringComparison.Ordinal);
        int b = suffix.IndexOf('(', StringComparison.Ordinal);

        if (q > -1)
        {
            digits = suffix[..q];
            return all.Contains(digits) ? digits : null;
        }

        if (b > -1)
        {
            digits = suffix[..b];
            // a named value is a child of its placeholder, if any
            string placeholder = digits + "(...)";
            if (suffix != placeholder && all.Contains(placeholder))
                return placeholder;
            if (all.Contains(digits)) return digits;
        }
        else
        {
            digits = suffix;
        }

        int start = b > -1 ? digits.Length : digits.Length - 1;
        for (int i = start; i > 0; i--)
        {
            if (all.Contains(digits[..i])) return digits[..i];
        }
        return null;
    }

    private void ReadKeys(string path, IconclassDataSet data)
    {
        _logger.LogInformation("Reading keys from {Path}", path);
        int id = 0;

        foreach (TextbaseRecord record in TextbaseReader.ReadFile(path))
        {
            string? code = record.Get("K");
            if (string.IsNullOrEmpty(code) || _keys.ContainsKey(code))
                continue;

            IcoKey key = new()
            {
                Code = code,
                IsQ = code.EndsWith("kq", StringComparison.Ordinal)
            };
            _keys[code] = key;
            data.Keys.Add(key);

            List<string> suffixes = [.. record.GetAll("S")
                .Where(s => s.Length > 0).Distinct()];
            HashSet<string> all = [.. suffixes];
            Dictionary<string, IcoKeyValue> values = [];

            short ordinal = 0;
            foreach (string suffix in suffixes)
            {
                IcoKeyValue kv = new()
                {
                    Id = ++id,
                    KeyCode = code,
                    Suffix = suffix,
                    Code = code + suffix,
                    Ordinal = ++ordinal,
                    Kind = GetKeyValueKind(suffix)
                };
                values[suffix] = kv;
            }

            // parents and depths
            foreach (IcoKeyValue kv in values.Values)
            {
                string? parent = FindKeyParent(kv.Suffix, all);
                if (parent != null) kv.ParentId = values[parent].Id;
            }
            Dictionary<int, int?> parents = values.Values.ToDictionary(
                v => v.Id, v => v.ParentId);
            Dictionary<int, short> depths = IconclassGraph.ComputeDepths(
                parents, parents.Keys);
            Dictionary<int, IcoKeyValue> byId = values.Values.ToDictionary(
                v => v.Id);
            foreach (IcoKeyValue kv in values.Values)
            {
                kv.Depth = depths[kv.Id];
                if (kv.ParentId.HasValue) byId[kv.ParentId.Value].ChildCount++;
                _keyValues[kv.Code] = kv;
            }
        }

        // parents must precede children
        data.KeyValues.AddRange(_keyValues.Values
            .OrderBy(v => v.Depth).ThenBy(v => v.Id));

        _logger.LogInformation("Keys: {Keys} keys, {Values} values",
            data.Keys.Count, data.KeyValues.Count);
    }
    #endregion

    #region Notations
    private void ReadNotations(string path)
    {
        _logger.LogInformation("Reading notations from {Path}", path);
        int seq = 0, duplicates = 0;

        foreach (TextbaseRecord record in TextbaseReader.ReadFile(path))
        {
            string? n = record.Get("N");
            if (string.IsNullOrEmpty(n)) continue;

            // merge duplicate records (e.g. 31AA22624)
            if (_raw.TryGetValue(n, out RawNode? raw))
            {
                duplicates++;
                _logger.LogWarning("Duplicate notation record merged: {N}",
                    n);
            }
            else
            {
                raw = new RawNode(n, ++seq);
                _raw[n] = raw;
            }

            foreach (string c in record.GetAll("C"))
            {
                if (c.Length > 0 && !raw.Children.Contains(c))
                    raw.Children.Add(c);
            }
            foreach (string r in record.GetAll("R"))
            {
                if (r.Length > 0 && !raw.Refs.Contains(r)) raw.Refs.Add(r);
            }
            raw.Key ??= record.Get("K");
        }

        _logger.LogInformation("Notations: {Count} records " +
            "({Duplicates} duplicates merged)", _raw.Count, duplicates);
    }

    private void AddShakespeareNodes(string directory)
    {
        string dir = Path.Combine(directory, "txt", "en");
        if (!Directory.Exists(dir)) return;

        int seq = _raw.Count == 0 ? 0 : _raw.Values.Max(r => r.Seq);
        int added = 0, orphans = 0;

        foreach (string file in Directory.EnumerateFiles(dir, "*.txt")
            .Where(f => Path.GetFileName(f).Contains("shakespeare",
                StringComparison.OrdinalIgnoreCase)))
        {
            foreach ((string notation, _) in ReadTextLines(file))
            {
                if (_raw.ContainsKey(notation)) continue;

                // attach the scene to its play, or to 83(...) if missing
                string play = ShakespeareSceneRegex().Replace(notation, ")");
                if (!_raw.TryGetValue(play, out RawNode? parent))
                {
                    orphans++;
                    if (!_raw.TryGetValue("83(...)", out parent)) continue;
                }

                RawNode raw = new(notation, ++seq) { Key = parent.Key };
                _raw[notation] = raw;
                parent.Children.Add(notation);
                _textOnly.Add(notation);
                added++;
            }
        }

        _logger.LogInformation("Shakespeare text-only notations: {Count} " +
            "added ({Orphans} attached to 83(...) as their play is missing)",
            added, orphans);
    }

    private readonly HashSet<string> _textOnly = new(StringComparer.Ordinal);

    private static IcoNotationKind GetKind(IcoNotationParts parts)
    {
        if (parts.Bracket == null || parts.After.Length > 0)
            return IcoNotationKind.Plain;
        return parts.Bracket == IcoNotationParts.PLACEHOLDER
            ? IcoNotationKind.Placeholder : IcoNotationKind.Named;
    }

    private void BuildNodes(IconclassDataSet data)
    {
        // create nodes
        int invalid = 0;
        foreach (RawNode raw in _raw.Values.OrderBy(r => r.Seq))
        {
            IcoNotationParts? parts = IcoNotationSyntax.Parse(raw.Notation);
            if (parts == null)
            {
                invalid++;
                _logger.LogWarning("Notation with invalid syntax: {N}",
                    raw.Notation);
                parts = new IcoNotationParts(raw.Notation, null, "", null);
            }

            _nodes[raw.Notation] = new IcoNode
            {
                Id = raw.Seq,
                Notation = raw.Notation,
                Prefix = parts.Prefix,
                Bracket = parts.Bracket,
                After = parts.After,
                Kind = GetKind(parts),
                KeyCode = raw.Key != null && _keys.ContainsKey(raw.Key)
                    ? raw.Key : null,
                Seq = raw.Seq,
                InTree = !_textOnly.Contains(raw.Notation)
            };
        }

        // edges and parents
        Dictionary<string, List<string>> parents =
            new(StringComparer.Ordinal);
        int missing = 0;
        foreach (RawNode raw in _raw.Values.OrderBy(r => r.Seq))
        {
            foreach (string child in raw.Children)
            {
                if (!_nodes.ContainsKey(child))
                {
                    missing++;
                    _logger.LogWarning("Missing child {Child} of {Parent}",
                        child, raw.Notation);
                    continue;
                }
                if (!parents.TryGetValue(child, out List<string>? list))
                {
                    list = [];
                    parents[child] = list;
                }
                list.Add(raw.Notation);
            }
        }

        // primary parents
        Dictionary<int, int?> primary = [];
        foreach (IcoNode node in _nodes.Values)
        {
            string? p = parents.TryGetValue(node.Notation,
                out List<string>? list)
                ? IconclassGraph.SelectPrimaryParent(node.Notation, list)
                : null;
            node.ParentId = p != null ? _nodes[p].Id : null;
            primary[node.Id] = node.ParentId;
        }

        foreach (RawNode raw in _raw.Values.OrderBy(r => r.Seq))
        {
            IcoNode parent = _nodes[raw.Notation];
            short ordinal = 0;
            foreach (string child in raw.Children)
            {
                if (!_nodes.TryGetValue(child, out IcoNode? c)) continue;
                data.Edges.Add(new IcoEdge(parent.Id, c.Id, ++ordinal,
                    c.ParentId == parent.Id));
                parent.ChildCount++;
            }
        }

        // depths
        Dictionary<int, short> depths = IconclassGraph.ComputeDepths(
            primary, primary.Keys);
        foreach (IcoNode node in _nodes.Values) node.Depth = depths[node.Id];

        // parents must precede children
        data.Nodes.AddRange(_nodes.Values
            .OrderBy(n => n.Depth).ThenBy(n => n.Seq));

        _logger.LogInformation("Computing closure...");
        data.Closure.AddRange(IconclassGraph.ComputeClosure(
            data.Nodes.Select(n => n.Id), data.Edges));

        _logger.LogInformation("Tree: {Nodes} nodes ({Roots} roots, " +
            "{Invalid} with invalid syntax), {Edges} edges ({Missing} " +
            "missing children skipped), max depth {Depth}",
            data.Nodes.Count, data.Nodes.Count(n => n.ParentId == null),
            invalid, data.Edges.Count, missing,
            data.Nodes.Max(n => n.Depth));
    }

    private void BuildRefs(IconclassDataSet data)
    {
        int dangling = 0;
        foreach (RawNode raw in _raw.Values.OrderBy(r => r.Seq))
        {
            IcoNode node = _nodes[raw.Notation];
            short ordinal = 0;
            foreach (string target in raw.Refs)
            {
                int? targetId = null, targetKeyId = null;
                IcoNotationParts? parts = IcoNotationSyntax.Parse(target);
                if (parts != null)
                {
                    if (!_nodes.TryGetValue(parts.Base, out IcoNode? t) &&
                        parts.HasBracketValue)
                    {
                        _nodes.TryGetValue(parts.Template, out t);
                    }
                    targetId = t?.Id;
                    if (t?.KeyCode != null && parts.Key != null &&
                        _keyValues.TryGetValue(t.KeyCode + parts.Key,
                        out IcoKeyValue? kv))
                    {
                        targetKeyId = kv.Id;
                    }
                }
                if (targetId == null) dangling++;
                data.Refs.Add(new IcoRef(node.Id, ++ordinal, target, targetId,
                    targetKeyId));
            }
        }
        _logger.LogInformation("Cross-references: {Count} ({Dangling} " +
            "dangling)", data.Refs.Count, dangling);
    }
    #endregion

    #region Texts
    private List<IcoLanguage> GetLanguages(string directory)
    {
        HashSet<string> codes = new(StringComparer.OrdinalIgnoreCase);
        foreach (string folder in new[] { "txt", "kw" })
        {
            string dir = Path.Combine(directory, folder);
            if (!Directory.Exists(dir)) continue;
            foreach (string sub in Directory.EnumerateDirectories(dir))
                codes.Add(Path.GetFileName(sub));
        }

        List<IcoLanguage> languages = [.. codes.Select(IcoLanguageMap.Get)
            .Where(l => _options.Languages == null ||
                _options.Languages.Count == 0 ||
                l.Code == FALLBACK_LANGUAGE ||
                _options.Languages.Any(c => IcoLanguageMap.Matches(l, c)))
            .OrderBy(l => l.Code, StringComparer.Ordinal)];

        _logger.LogInformation("Languages: {Languages}",
            string.Join(", ", languages.Select(l => l.Code)));
        return languages;
    }

    /// <summary>
    /// Reads the <c>notation|text</c> lines from the specified file, skipping
    /// comments (i.e. untranslated placeholders) and malformed lines.
    /// </summary>
    private static IEnumerable<(string Id, string Text)> ReadTextLines(
        string path)
    {
        using StreamReader reader = new(path, Encoding.UTF8);
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            if (line.Length == 0 || line[0] == '#') continue;
            string[] tokens = line.Split('|');
            if (tokens.Length != 2) continue;
            string id = tokens[0].Trim();
            string text = tokens[1].Trim();
            if (id.Length > 0 && text.Length > 0) yield return (id, text);
        }
    }

    private static void AddText(List<IcoText> target,
        Dictionary<(int, string), List<string>> seen, int ownerId,
        string language, string text)
    {
        if (!seen.TryGetValue((ownerId, language), out List<string>? list))
        {
            list = [];
            seen[(ownerId, language)] = list;
        }
        if (list.Contains(text)) return;
        list.Add(text);
        target.Add(new IcoText(ownerId, language, (short)list.Count, text));
    }

    // texts and keywords by (owner ID, language), used to build search terms
    private readonly Dictionary<(int, string), List<string>> _nodeTexts = [];
    private readonly Dictionary<(int, string), List<string>> _nodeKeywords =
        [];
    private readonly Dictionary<(int, string), List<string>> _kvTexts = [];
    private readonly Dictionary<(int, string), List<string>> _kvKeywords = [];

    private void ReadTexts(string directory, List<IcoLanguage> languages,
        IconclassDataSet data)
    {
        _nodeTexts.Clear();
        _nodeKeywords.Clear();
        _kvTexts.Clear();
        _kvKeywords.Clear();

        foreach (IcoLanguage lang in languages)
        {
            int skipped = 0;
            string txtDir = Path.Combine(directory, "txt", lang.SourceCode);
            if (Directory.Exists(txtDir))
            {
                foreach (string file in Directory.EnumerateFiles(txtDir,
                    "*.txt").Order(StringComparer.Ordinal))
                {
                    bool keys = Path.GetFileNameWithoutExtension(file)
                        .EndsWith("_keys", StringComparison.Ordinal);
                    foreach ((string id, string text) in ReadTextLines(file))
                    {
                        if (keys)
                        {
                            if (_keyValues.TryGetValue(id, out IcoKeyValue? kv))
                            {
                                AddText(data.KeyValueTexts, _kvTexts, kv.Id,
                                    lang.Code, text);
                            }
                            else skipped++;
                        }
                        else if (_nodes.TryGetValue(id, out IcoNode? node))
                        {
                            AddText(data.NodeTexts, _nodeTexts, node.Id,
                                lang.Code, text);
                        }
                        else skipped++;
                    }
                }
            }

            string kwDir = Path.Combine(directory, "kw", lang.SourceCode);
            if (Directory.Exists(kwDir))
            {
                foreach (string file in Directory.EnumerateFiles(kwDir,
                    "*.txt").Order(StringComparer.Ordinal))
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    if (name.EndsWith("_refs", StringComparison.Ordinal))
                    {
                        ReadKeywordRefs(file, lang.Code, data);
                        continue;
                    }

                    bool keys = name.EndsWith("_keys", StringComparison.Ordinal);
                    foreach ((string id, string kw) in ReadTextLines(file))
                    {
                        if (keys)
                        {
                            if (_keyValues.TryGetValue(id, out IcoKeyValue? kv))
                            {
                                AddText(data.KeyValueKeywords, _kvKeywords,
                                    kv.Id, lang.Code, kw);
                            }
                            else skipped++;
                        }
                        else if (_nodes.TryGetValue(id, out IcoNode? node))
                        {
                            AddText(data.NodeKeywords, _nodeKeywords, node.Id,
                                lang.Code, kw);
                        }
                        else skipped++;
                    }
                }
            }

            _logger.LogInformation("Language {Language}: {Texts} texts, " +
                "{Keywords} keywords ({Skipped} entries for unknown IDs " +
                "skipped)", lang.Code,
                _nodeTexts.Where(p => p.Key.Item2 == lang.Code)
                    .Sum(p => p.Value.Count) +
                _kvTexts.Where(p => p.Key.Item2 == lang.Code)
                    .Sum(p => p.Value.Count),
                _nodeKeywords.Where(p => p.Key.Item2 == lang.Code)
                    .Sum(p => p.Value.Count) +
                _kvKeywords.Where(p => p.Key.Item2 == lang.Code)
                    .Sum(p => p.Value.Count),
                skipped);
        }
    }

    private static void ReadKeywordRefs(string path, string language,
        IconclassDataSet data)
    {
        foreach (TextbaseRecord record in TextbaseReader.ReadFile(path))
        {
            string? source = record.Get("KW1");
            string? type = record.Get("REF");
            string? target = record.Get("KW2");
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(type) ||
                string.IsNullOrEmpty(target))
            {
                continue;
            }
            data.KeywordRefs.Add(new IcoKeywordRef(language, source,
                type.Trim().Equals("see", StringComparison.OrdinalIgnoreCase),
                target));
        }
    }

    private static string? BuildTerms(List<string>? texts,
        List<string>? keywords)
    {
        StringBuilder sb = new();
        if (texts != null)
        {
            foreach (string t in texts)
            {
                if (sb.Length > 0) sb.Append(" | ");
                sb.Append(IcoTextNormalizer.Normalize(t));
            }
        }
        if (keywords != null)
        {
            foreach (string k in keywords)
            {
                if (sb.Length > 0) sb.Append(" | ");
                sb.Append(IcoTextNormalizer.Normalize(k));
            }
        }
        return sb.Length > 0 ? sb.ToString() : null;
    }

    private static void BuildSearchFor(IEnumerable<int> ownerIds,
        List<IcoLanguage> languages,
        Dictionary<(int, string), List<string>> texts,
        Dictionary<(int, string), List<string>> keywords,
        List<IcoSearchTerms> target)
    {
        foreach (int id in ownerIds)
        {
            foreach (IcoLanguage lang in languages)
            {
                // texts missing in a language fall back to English, so
                // that untranslated entries can still be found
                if (!texts.TryGetValue((id, lang.Code), out List<string>? t))
                    texts.TryGetValue((id, FALLBACK_LANGUAGE), out t);
                keywords.TryGetValue((id, lang.Code), out List<string>? k);

                string? terms = BuildTerms(t, k);
                if (terms != null)
                    target.Add(new IcoSearchTerms(id, lang.Code, terms));
            }
        }
    }

    private void BuildSearch(List<IcoLanguage> languages,
        IconclassDataSet data)
    {
        BuildSearchFor(data.Nodes.Select(n => n.Id), languages, _nodeTexts,
            _nodeKeywords, data.NodeSearch);
        BuildSearchFor(data.KeyValues.Where(v => v.Kind != IcoKeyValueKind.Q)
            .Select(v => v.Id), languages, _kvTexts, _kvKeywords,
            data.KeyValueSearch);

        _logger.LogInformation("Search terms: {Nodes} for notations, " +
            "{Keys} for key values", data.NodeSearch.Count,
            data.KeyValueSearch.Count);
    }
    #endregion

    private static string? GetGitCommit(string directory)
    {
        try
        {
            string head = Path.Combine(directory, ".git", "HEAD");
            if (!File.Exists(head)) return null;
            string text = File.ReadAllText(head).Trim();
            if (!text.StartsWith("ref: ", StringComparison.Ordinal))
                return text;
            string refPath = Path.Combine(directory, ".git",
                text[5..].Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(refPath) ? File.ReadAllText(refPath).Trim() : null;
        }
        catch (IOException)
        {
            return null;
        }
    }
}
