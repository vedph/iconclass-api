using Fusi.Tools.Data;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Iconclass.Core;

/// <summary>
/// Iconclass service, providing storage-independent parsing and building
/// logic on top of an <see cref="IIconclassRepository"/>.
/// </summary>
public sealed class IconclassService
{
    // language aliases for the folder codes used in the Iconclass data
    private static readonly Dictionary<string, string> _langAliases =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["jp"] = "ja",
            ["cz"] = "cs"
        };

    private readonly IIconclassRepository _repository;
    private readonly IconclassServiceOptions _options;
    private readonly IWikidataLabelProvider? _wikidata;

    /// <summary>
    /// Initializes a new instance of the <see cref="IconclassService"/> class.
    /// </summary>
    /// <param name="repository">The repository.</param>
    /// <param name="options">The options, or null for defaults.</param>
    /// <param name="wikidata">The Wikidata label provider, or null to
    /// disable Wikidata label resolution.</param>
    /// <exception cref="ArgumentNullException">repository</exception>
    public IconclassService(IIconclassRepository repository,
        IconclassServiceOptions? options = null,
        IWikidataLabelProvider? wikidata = null)
    {
        _repository = repository ??
            throw new ArgumentNullException(nameof(repository));
        _options = options ?? new IconclassServiceOptions();
        _wikidata = wikidata;
    }

    /// <summary>
    /// Gets the label to display for the specified free bracket value: its
    /// Wikidata label when it is a Wikidata ID and resolution is requested
    /// and available; else null.
    /// </summary>
    private async Task<string?> GetValueLabelAsync(string? value,
        bool resolveWikidata, string language, CancellationToken cancel)
    {
        if (!resolveWikidata || _wikidata == null) return null;
        string? qid = IcoNotationSyntax.GetWikidataId(value);
        return qid == null
            ? null
            : await _wikidata.GetLabelAsync(qid, language, Fallback(language),
                cancel);
    }

    #region Helpers
    /// <summary>
    /// Resolves the specified requested language into a BCP 47 code,
    /// falling back to the default language.
    /// </summary>
    /// <param name="language">The requested language or null.</param>
    /// <returns>Language code.</returns>
    public string ResolveLanguage(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
            return _options.DefaultLanguage;
        string code = language.Trim().ToLowerInvariant();
        return _langAliases.TryGetValue(code, out string? alias)
            ? alias : code;
    }

    private string? Fallback(string language) =>
        _options.FallbackLanguage == language
            ? null : _options.FallbackLanguage;

    private sealed class BaseResolution(IcoNotationParts parts)
    {
        public IcoNotationParts Parts { get; } = parts;
        public IcoNode? Node { get; set; }

        /// <summary>
        /// The free bracket value when the node was resolved via its
        /// template, else null.
        /// </summary>
        public string? FreeValue { get; set; }
    }

    private static BaseResolution ResolveFrom(IcoNotationParts parts,
        Dictionary<string, IcoNode> nodes)
    {
        BaseResolution r = new(parts);
        if (nodes.TryGetValue(parts.Base, out IcoNode? node))
        {
            r.Node = node;
        }
        else if (parts.HasBracketValue &&
            nodes.TryGetValue(parts.Template, out node))
        {
            r.Node = node;
            r.FreeValue = parts.Bracket;
        }
        return r;
    }

    private async Task<BaseResolution> ResolveBaseAsync(
        IcoNotationParts parts, CancellationToken cancel)
    {
        List<string> candidates = [parts.Base];
        if (parts.HasBracketValue) candidates.Add(parts.Template);

        IList<IcoNode> nodes = await _repository.GetNodesAsync(candidates,
            null, null, cancel);
        return ResolveFrom(parts, nodes.ToDictionary(n => n.Notation));
    }

    /// <summary>
    /// Gets the candidate ancestors of the specified notation, from the
    /// shortest to the longest, in the user's form (i.e. with the bracket
    /// value, if any).
    /// </summary>
    private static List<IcoNotationParts> GetAncestorCandidates(
        IcoNotationParts parts)
    {
        List<IcoNotationParts> list = [];
        int prefixEnd = parts.Bracket == null
            ? parts.Prefix.Length - 1
            : parts.Prefix.Length;
        for (int i = 1; i <= prefixEnd; i++)
            list.Add(new IcoNotationParts(parts.Prefix[..i], null, "", null));

        if (parts.Bracket != null)
        {
            if (parts.HasBracketValue)
            {
                list.Add(new IcoNotationParts(parts.Prefix,
                    IcoNotationParts.PLACEHOLDER, "", null));
            }
            for (int j = 0; j < parts.After.Length; j++)
            {
                list.Add(new IcoNotationParts(parts.Prefix, parts.Bracket,
                    parts.After[..j], null));
            }
        }
        return list;
    }

    private async Task<BaseResolution?> ResolveLongestAncestorAsync(
        IcoNotationParts parts, CancellationToken cancel)
    {
        List<IcoNotationParts> candidates = GetAncestorCandidates(parts);
        if (candidates.Count == 0) return null;

        HashSet<string> notations = [];
        foreach (IcoNotationParts c in candidates)
        {
            notations.Add(c.Base);
            if (c.HasBracketValue) notations.Add(c.Template);
        }

        Dictionary<string, IcoNode> nodes = (await _repository.GetNodesAsync(
            notations, null, null, cancel)).ToDictionary(n => n.Notation);

        for (int i = candidates.Count - 1; i >= 0; i--)
        {
            BaseResolution r = ResolveFrom(candidates[i], nodes);
            if (r.Node != null) return r;
        }
        return null;
    }

    private static string? GetStep(string? previous, string current,
        out bool isVariant)
    {
        isVariant = false;
        if (previous == null) return current;
        if (current.StartsWith(previous, StringComparison.Ordinal))
            return current[previous.Length..];
        isVariant = true;
        return null;
    }

    private static IcoSegmentType ToSegmentType(IcoNotationKind kind) =>
        kind switch
        {
            IcoNotationKind.Placeholder => IcoSegmentType.Placeholder,
            IcoNotationKind.Named => IcoSegmentType.Name,
            _ => IcoSegmentType.Notation
        };

    /// <summary>
    /// Builds the notation segments from the specified canonical path.
    /// </summary>
    /// <param name="path">The canonical path.</param>
    /// <param name="freeValue">The free bracket value, or null.</param>
    /// <param name="valueLabel">The label to display in texts in place of
    /// the free value (e.g. a Wikidata label), or null.</param>
    private static List<IcoSegment> BuildNodeSegments(IList<IcoNode> path,
        string? freeValue, string? valueLabel = null)
    {
        List<IcoSegment> segments = [];
        string? shownValue = valueLabel ?? freeValue;
        // the notation to compare with to get the step: for placeholders
        // the prefix, as the next step replaces (...) with a value
        string? previous = null;
        string? hint = null;

        foreach (IcoNode node in path)
        {
            bool free = freeValue != null &&
                node.Bracket == IcoNotationParts.PLACEHOLDER;

            if (free && node.Kind == IcoNotationKind.Placeholder)
            {
                // the placeholder itself, then a synthetic name segment
                segments.Add(new IcoSegment
                {
                    Type = IcoSegmentType.Placeholder,
                    Notation = node.Notation,
                    Code = node.Notation,
                    Step = GetStep(previous, node.Prefix, out bool v1) is
                        { } s1 ? s1 + $"({IcoNotationParts.PLACEHOLDER})"
                        : null,
                    IsVariant = v1,
                    Text = node.Text,
                    TextLanguage = node.TextLanguage
                });
                hint = IcoPlaceholderText.GetHint(node.Text);

                string named = $"{node.Prefix}({freeValue})";
                segments.Add(new IcoSegment
                {
                    Type = IcoSegmentType.Name,
                    Notation = named,
                    Code = node.Notation,
                    Step = $"({freeValue})",
                    Value = freeValue,
                    ValueLabel = valueLabel,
                    Text = IcoPlaceholderText.BuildValueText(node.Text,
                        shownValue!),
                    TextLanguage = node.TextLanguage,
                    IsFreeValue = true
                });
                previous = named;
                continue;
            }

            string notation = free
                ? $"{node.Prefix}({freeValue}){node.After}"
                : node.Notation;
            IcoSegmentType type = ToSegmentType(node.Kind);

            string? step;
            bool variant;
            if (type == IcoSegmentType.Name &&
                segments.Count > 0 &&
                segments[^1].Type == IcoSegmentType.Placeholder)
            {
                // official name filling the previous placeholder
                step = $"({node.Bracket})";
                variant = false;
            }
            else
            {
                step = GetStep(previous, type == IcoSegmentType.Placeholder
                    ? node.Prefix : notation, out variant);
                if (step != null && type == IcoSegmentType.Placeholder)
                    step += $"({IcoNotationParts.PLACEHOLDER})";
            }

            segments.Add(new IcoSegment
            {
                Type = type,
                Notation = notation,
                Code = node.Notation,
                Step = step,
                Value = type == IcoSegmentType.Name ? node.Bracket : null,
                IsVariant = variant,
                Text = free
                    ? IcoPlaceholderText.Substitute(node.Text, hint,
                        shownValue!)
                    : node.Text,
                TextLanguage = node.TextLanguage,
                IsFreeValue = free
            });

            previous = type == IcoSegmentType.Placeholder
                ? node.Prefix : notation;
        }

        return segments;
    }

    private async Task<(IList<IcoKeyValue> Path, string? FreeValue)>
        ResolveKeyPathAsync(string keyCode, string suffix, string language,
        CancellationToken cancel)
    {
        IList<IcoKeyValue> path = await _repository.GetKeyPathAsync(
            keyCode, suffix, language, Fallback(language), cancel);
        if (path.Count > 0) return (path, null);

        string? template = IcoNotationSyntax.GetKeyTemplate(suffix,
            out string? value);
        if (template == null) return (path, null);

        path = await _repository.GetKeyPathAsync(keyCode, template,
            language, Fallback(language), cancel);
        return (path, path.Count > 0 ? value : null);
    }

    private static List<IcoSegment> BuildKeySegments(string baseNotation,
        IList<IcoKeyValue> path, string? freeValue)
    {
        List<IcoSegment> segments = [];
        string? previous = null;

        foreach (IcoKeyValue kv in path)
        {
            segments.Add(new IcoSegment
            {
                Type = kv.Kind == IcoKeyValueKind.Placeholder
                    ? IcoSegmentType.Placeholder : IcoSegmentType.Key,
                Notation = $"{baseNotation}(+{kv.Suffix})",
                Code = kv.Code,
                Step = previous != null && kv.Suffix.StartsWith(previous,
                    StringComparison.Ordinal)
                    ? kv.Suffix[previous.Length..] : kv.Suffix,
                Value = kv.Suffix,
                Text = kv.Text,
                TextLanguage = kv.TextLanguage
            });
            previous = kv.Suffix;
        }

        if (freeValue != null && path.Count > 0)
        {
            IcoKeyValue last = path[^1];
            string suffix = last.Suffix.Replace(
                $"({IcoNotationParts.PLACEHOLDER})", $"({freeValue})",
                StringComparison.Ordinal);
            segments.Add(new IcoSegment
            {
                Type = IcoSegmentType.Key,
                Notation = $"{baseNotation}(+{suffix})",
                Code = last.Code,
                Step = $"({freeValue})",
                Value = suffix,
                Text = IcoPlaceholderText.BuildValueText(last.Text, freeValue),
                TextLanguage = last.TextLanguage,
                IsFreeValue = true
            });
        }

        return segments;
    }
    #endregion

    #region Languages and roots
    /// <summary>
    /// Gets the available languages.
    /// </summary>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Languages.</returns>
    public Task<IList<IcoLanguage>> GetLanguagesAsync(
        CancellationToken cancel = default) =>
        _repository.GetLanguagesAsync(cancel);

    private static IcoLookupEntry ToLookupEntry(IcoNode node, int distance) =>
        new()
        {
            Notation = node.Notation,
            Code = node.Notation,
            Type = ToSegmentType(node.Kind),
            Value = node.Kind == IcoNotationKind.Named ? node.Bracket : null,
            Text = node.Text,
            TextLanguage = node.TextLanguage,
            Distance = distance,
            ChildCount = node.ChildCount,
            HasKeys = node.KeyCode != null
        };

    /// <summary>
    /// Gets the root classes (divisions <c>0</c>-<c>9</c>).
    /// </summary>
    /// <param name="language">The language for texts, or null for the
    /// default language.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Roots.</returns>
    public async Task<IList<IcoLookupEntry>> GetRootsAsync(string? language,
        CancellationToken cancel = default)
    {
        string lang = ResolveLanguage(language);
        IList<IcoNode> roots = await _repository.GetRootsAsync(lang,
            Fallback(lang), cancel);
        return [.. roots.Select(r => ToLookupEntry(r, 1))];
    }
    #endregion

    #region Parse
    /// <summary>
    /// Parses the specified Iconclass identifier, which can be a compound
    /// of notations joined by <c>:</c>.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <param name="language">The language for texts, or null for the
    /// default language.</param>
    /// <param name="resolveWikidata">True to show the Wikidata labels of
    /// Wikidata IDs used as free bracket values (e.g. <c>(wd:Q42)</c>) in
    /// texts. This requires a Wikidata label provider.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Result.</returns>
    public async Task<IcoParseResult> ParseAsync(string? id, string? language,
        bool resolveWikidata = false, CancellationToken cancel = default)
    {
        string lang = ResolveLanguage(language);
        IcoParseResult result = new()
        {
            Input = id ?? "",
            Language = lang
        };

        if (!IcoNotationSyntax.TryNormalize(id, out string normalized,
            out string? error))
        {
            result.Error = error;
            return result;
        }
        result.Notation = normalized;

        foreach (string part in IcoNotationSyntax.SplitCompound(normalized))
        {
            result.Notations.Add(await ParseNotationAsync(part, lang,
                resolveWikidata, cancel));
        }

        if (result.Notations.Count == 0) result.Error = "Empty identifier";
        return result;
    }

    /// <summary>
    /// Parses the specified single, normalized notation.
    /// </summary>
    /// <param name="notation">The normalized notation.</param>
    /// <param name="language">The resolved language code.</param>
    /// <param name="resolveWikidata">True to resolve Wikidata labels.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Parsed notation.</returns>
    private async Task<IcoParsedNotation> ParseNotationAsync(string notation,
        string language, bool resolveWikidata, CancellationToken cancel)
    {
        IcoParsedNotation parsed = new() { Notation = notation };

        IcoNotationParts? parts = IcoNotationSyntax.Parse(notation);
        if (parts == null)
        {
            parsed.Error = IcoNotationSyntax.GetSyntaxError(notation);

            // provide the segments of the base, if valid
            IcoNotationParts? baseParts =
                IcoNotationSyntax.ParseBaseOfInvalid(notation);
            if (baseParts != null)
            {
                BaseResolution b = await ResolveBaseAsync(baseParts, cancel);
                if (b.Node != null)
                {
                    parsed.Base = baseParts.Base;
                    parsed.Segments = BuildNodeSegments(
                        await _repository.GetPathAsync(b.Node.Id, language,
                            Fallback(language), cancel), b.FreeValue,
                        await GetValueLabelAsync(b.FreeValue, resolveWikidata,
                            language, cancel));
                }
            }
            return parsed;
        }
        parsed.Base = parts.Base;
        parsed.Bracket = parts.Bracket;
        parsed.Key = parts.Key;

        // resolve the base node, directly or via its template
        BaseResolution r = await ResolveBaseAsync(parts, cancel);
        if (r.Node == null)
        {
            parsed.Error = $"Notation not found: {parts.Base}";

            // provide the segments of the longest valid ancestor
            BaseResolution? a = await ResolveLongestAncestorAsync(parts,
                cancel);
            if (a?.Node != null)
            {
                IList<IcoNode> apath = await _repository.GetPathAsync(
                    a.Node.Id, language, Fallback(language), cancel);
                parsed.Segments = BuildNodeSegments(apath, a.FreeValue,
                    await GetValueLabelAsync(a.FreeValue, resolveWikidata,
                        language, cancel));
                parsed.Error += $" (longest valid ancestor: {a.Parts.Base})";
            }
            return parsed;
        }

        IList<IcoNode> path = await _repository.GetPathAsync(r.Node.Id,
            language, Fallback(language), cancel);
        parsed.Segments = BuildNodeSegments(path, r.FreeValue,
            await GetValueLabelAsync(r.FreeValue, resolveWikidata, language,
                cancel));
        parsed.KeyCode = r.Node.KeyCode;
        parsed.HasChildren = r.Node.ChildCount > 0;
        string? baseText = parsed.Segments.Count > 0
            ? parsed.Segments[^1].Text : null;
        parsed.Text = baseText;

        // resolve the key, if any
        if (parts.Key != null)
        {
            parsed.HasChildren = false;
            if (r.Node.KeyCode == null)
            {
                parsed.Error = $"Notation {parts.Base} does not accept keys";
                return parsed;
            }

            (IList<IcoKeyValue> kpath, string? freeValue) =
                await ResolveKeyPathAsync(r.Node.KeyCode, parts.Key,
                language, cancel);

            if (kpath.Count == 0 ||
                kpath.Any(kv => kv.Kind == IcoKeyValueKind.Q))
            {
                parsed.Error = $"Key (+{parts.Key}) is not valid for " +
                    $"{parts.Base} (key {r.Node.KeyCode})";
                return parsed;
            }

            List<IcoSegment> keySegments = BuildKeySegments(parts.Base,
                kpath, freeValue);
            parsed.Segments.AddRange(keySegments);
            parsed.HasChildren = freeValue == null && kpath[^1].ChildCount > 0;
            parsed.Text = $"{baseText} (+ {keySegments[^1].Text})";
        }

        parsed.IsValid = true;
        return parsed;
    }
    #endregion

    #region Lookup
    private int ClampPageSize(int size) =>
        size < 1 ? 20 : Math.Min(size, _options.MaxPageSize);

    private async Task<Dictionary<string, string>> GetPlaceholderHintsAsync(
        string placeholder, string language, CancellationToken cancel)
    {
        Dictionary<string, string> hints = [];
        foreach (string? lang in new[] { language, Fallback(language) })
        {
            if (lang == null) continue;
            IcoNode? node = (await _repository.GetNodesAsync([placeholder],
                lang, null, cancel)).FirstOrDefault();
            string? hint = IcoPlaceholderText.GetHint(node?.Text);
            if (hint != null) hints[lang] = hint;
        }
        return hints;
    }

    // the resolved parameters of a lookup request
    private sealed record LookupContext(string Language, int PageNumber,
        int PageSize, string? Text, bool DirectOnly, IcoLookupSort Sort,
        bool ExpandRefs, bool ResolveWikidata);

    /// <summary>
    /// Runs the specified lookup with the context text, and, if nothing is
    /// found and expansion was requested, again with the thesaurus keywords
    /// which the text refers to.
    /// </summary>
    private async Task<DataPage<IcoLookupEntry>?> RunWithExpansionAsync(
        LookupContext ctx,
        Func<IList<string>?, Task<DataPage<IcoLookupEntry>?>> run,
        CancellationToken cancel)
    {
        DataPage<IcoLookupEntry>? page = await run(
            ctx.Text == null ? null : [ctx.Text]);
        if (page == null || page.Total > 0 || !ctx.ExpandRefs ||
            ctx.Text == null)
        {
            return page;
        }

        IList<string> targets = await _repository.GetKeywordRefTargetsAsync(
            ctx.Language, ctx.Text, Math.Max(1, _options.MaxExpandedTerms),
            cancel);
        if (targets.Count == 0) return page;

        page = await run(targets);
        if (page != null)
        {
            foreach (IcoLookupEntry entry in page.Items)
                entry.ExpandedTerms = targets;
        }
        return page;
    }

    /// <summary>
    /// Looks up the specified page of notations or keys which can be
    /// appended to the identifier being built.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Page, or null if the current identifier is not valid.
    /// </returns>
    /// <exception cref="ArgumentNullException">request</exception>
    public async Task<DataPage<IcoLookupEntry>?> LookupAsync(
        IcoLookupRequest request, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        string? text = IcoTextNormalizer.Normalize(request.Text);
        if (text.Length == 0) text = null;
        LookupContext ctx = new(
            ResolveLanguage(request.Language),
            Math.Max(1, request.PageNumber),
            ClampPageSize(request.PageSize),
            text,
            request.DirectOnly ?? text == null,
            text == null ? IcoLookupSort.Hierarchy : request.Sort,
            request.ExpandRefs,
            request.ResolveWikidata);
        DataPage<IcoLookupEntry> empty = new(ctx.PageNumber, ctx.PageSize, 0,
            []);

        // no current ID: search the whole tree (or get roots)
        if (string.IsNullOrWhiteSpace(request.Id))
        {
            if (request.Type == IcoLookupType.Key) return empty;
            return await RunWithExpansionAsync(ctx, async texts =>
                await _repository.LookupNotationsAsync(new IcoNotationQuery
                {
                    DirectOnly = ctx.DirectOnly,
                    Texts = texts,
                    Sort = ctx.Sort,
                    Language = ctx.Language,
                    FallbackLanguage = Fallback(ctx.Language),
                    PageNumber = ctx.PageNumber,
                    PageSize = ctx.PageSize
                }, cancel), cancel);
        }

        // normalize and resolve the current ID; for compounds, only the
        // last notation is being built
        if (!IcoNotationSyntax.TryNormalize(request.Id, out string normalized,
            out _))
        {
            return null;
        }
        IList<string> compound = IcoNotationSyntax.SplitCompound(normalized);
        if (compound.Count == 0) return null;
        string head = compound.Count > 1
            ? string.Join(':', compound.Take(compound.Count - 1)) + ":"
            : "";

        IcoNotationParts? parts = IcoNotationSyntax.Parse(compound[^1]);
        if (parts == null) return null;
        BaseResolution r = await ResolveBaseAsync(parts, cancel);
        if (r.Node == null) return null;

        return request.Type == IcoLookupType.Key
            ? await LookupKeysAsync(r, head, ctx, cancel)
            : await LookupNotationsAsync(r, head, ctx, cancel);
    }

    private async Task<DataPage<IcoLookupEntry>?> LookupNotationsAsync(
        BaseResolution r, string head, LookupContext ctx,
        CancellationToken cancel)
    {
        // no notation segments can follow a key
        if (r.Parts.Key != null)
        {
            return new DataPage<IcoLookupEntry>(ctx.PageNumber, ctx.PageSize,
                0, []);
        }

        DataPage<IcoLookupEntry>? page = await RunWithExpansionAsync(ctx,
            async texts => await _repository.LookupNotationsAsync(
                new IcoNotationQuery
                {
                    AncestorId = r.Node!.Id,
                    TemplateOnly = r.FreeValue != null,
                    DirectOnly = ctx.DirectOnly,
                    Texts = texts,
                    Sort = ctx.Sort,
                    Language = ctx.Language,
                    FallbackLanguage = Fallback(ctx.Language),
                    PageNumber = ctx.PageNumber,
                    PageSize = ctx.PageSize
                }, cancel), cancel);
        if (page == null) return null;

        // substitute the free value into template entries (notations get
        // the value, texts its label if requested and available)
        Dictionary<string, string>? hints = null;
        string? shownValue = null;
        if (r.FreeValue != null && page.Items.Count > 0)
        {
            hints = await GetPlaceholderHintsAsync(
                $"{r.Parts.Prefix}({IcoNotationParts.PLACEHOLDER})",
                ctx.Language, cancel);
            shownValue = await GetValueLabelAsync(r.FreeValue,
                ctx.ResolveWikidata, ctx.Language, cancel) ?? r.FreeValue;
        }

        foreach (IcoLookupEntry entry in page.Items)
        {
            if (r.FreeValue != null)
            {
                entry.Notation = entry.Notation.Replace(
                    $"({IcoNotationParts.PLACEHOLDER})",
                    $"({r.FreeValue})", StringComparison.Ordinal);
                if (entry.TextLanguage != null &&
                    hints!.TryGetValue(entry.TextLanguage, out string? hint))
                {
                    entry.Text = IcoPlaceholderText.Substitute(entry.Text,
                        hint, shownValue!);
                }
            }
            entry.Notation = head + entry.Notation;
        }
        return page;
    }

    private async Task<DataPage<IcoLookupEntry>?> LookupKeysAsync(
        BaseResolution r, string head, LookupContext ctx,
        CancellationToken cancel)
    {
        DataPage<IcoLookupEntry> empty = new(ctx.PageNumber, ctx.PageSize, 0,
            []);
        if (r.Node!.KeyCode == null) return empty;

        int? parentId = null;
        if (r.Parts.Key != null)
        {
            (IList<IcoKeyValue> kpath, string? freeValue) =
                await ResolveKeyPathAsync(r.Node.KeyCode, r.Parts.Key,
                ctx.Language, cancel);
            if (kpath.Count == 0) return null;
            if (freeValue != null) return empty;
            parentId = kpath[^1].Id;
        }

        DataPage<IcoLookupEntry>? page = await RunWithExpansionAsync(ctx,
            async texts => await _repository.LookupKeysAsync(new IcoKeyQuery
            {
                KeyCode = r.Node.KeyCode,
                ParentId = parentId,
                DirectOnly = ctx.DirectOnly,
                Texts = texts,
                Sort = ctx.Sort,
                Language = ctx.Language,
                FallbackLanguage = Fallback(ctx.Language),
                PageNumber = ctx.PageNumber,
                PageSize = ctx.PageSize
            }, cancel), cancel);
        if (page == null) return null;

        foreach (IcoLookupEntry entry in page.Items)
            entry.Notation = $"{head}{r.Parts.Base}(+{entry.Value})";
        return page;
    }
    #endregion
}
