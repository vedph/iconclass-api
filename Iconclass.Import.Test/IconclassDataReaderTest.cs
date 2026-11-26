using Iconclass.Core;
using Iconclass.Core.Data;
using System;
using System.IO;
using System.Linq;

namespace Iconclass.Import.Test;

/// <summary>
/// Tests for <see cref="IconclassDataReader"/> on a small synthetic data
/// directory reproducing the known quirks of the Iconclass data.
/// </summary>
public sealed class IconclassDataReaderTest : IDisposable
{
    private readonly string _dir;

    public IconclassDataReaderTest()
    {
        _dir = Path.Combine(Path.GetTempPath(), "ic-test-" +
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        CreateData();
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); }
        catch (IOException) { /* best effort */ }
    }

    private void Write(string path, string content, bool crlf = false)
    {
        string full = Path.Combine(_dir, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, crlf
            ? content.Replace("\n", "\r\n", StringComparison.Ordinal)
            : content);
    }

    private void CreateData()
    {
        // 11HH is a child of both 11 and 11H (doubled letter);
        // 11H(...) is a placeholder with an official name and a template;
        // 11H1 is listed twice (duplicate record: children are merged);
        // 11H9 is a missing child
        Write("notations.txt", """
            N 1
            C 11
            $
            N 11
            K 11k
            C 11H
            ; 11HH
            R 11H(FRANCIS)
            ; 99X
            $
            N 11H
            K 11k
            C 11H(...)
            ; 11H1
            ; 11HH
            ; 11H9
            $
            N 11HH
            K 11k
            $
            N 11H(...)
            K 11k
            C 11H(...)5
            ; 11H(FRANCIS)
            $
            N 11H(...)5
            K 11k
            $
            N 11H(FRANCIS)
            K 11k
            $
            N 11H1
            K 11k
            $
            N 11H1
            C 11H11
            $
            N 11H11
            K 11k
            $
            N 8
            C 83(...)
            $
            N 83(...)
            K 8k
            C 83(SHAKESPEARE, Hamlet)
            $
            N 83(SHAKESPEARE, Hamlet)
            K 8k
            $

            """, crlf: true);

        Write("keys.txt", """
            K 11k
            S 0
            ; 1
            ; 11
            ; 12
            $
            K 8k
            S 0
            ; 4
            ; 4(...)
            ; 4(BALL)
            ; 7q15
            $

            """);

        Write("txt/en/txt_en_0_1.txt", """
            1|Religion and Magic
            11|Christian religion
            11H|saints
            11HH|female saints
            11H(...)|male saints (with NAME)
            11H(...)5|male saints (with NAME) - miracles
            11H(FRANCIS)|Francis of Assisi
            11H1|first
            11H11|first first
            11H11|first first, again
            11H11|first first, again
            8|Literature
            83(...)|works (with AUTHOR, Title)
            83(SHAKESPEARE, Hamlet)|Hamlet
            """, crlf: true);
        Write("txt/en/txt_en_keys.txt", """
            11k0|variant
            11k1|Holy Trinity
            11k12|Christ
            8k4|ball
            NOPE|unknown id
            """);
        Write("txt/en/txt_en_shakespeare.txt", """
            83(SHAKESPEARE, Hamlet, Act 1, scene 1)|Ghost on the battlements.
            83(SHAKESPEARE, Lear, Act 1, scene 1)|Division of the kingdom.
            """);
        Write("txt/jp/txt_jp_0_1.txt", """
            11H|聖人
            #11HH|female saints
            """);
        Write("kw/en/kw_en_0_1.txt", """
            11H|saint
            11H|saint
            11HH|woman
            malformed line
            """);
        Write("kw/en/kw_en_keys.txt", "11k1|Trinity\n");
        Write("kw/en/kw_en_refs.txt", """
            KW1 Abaddon
            REF see
            KW2 Apollyon
            $
            KW1 abandoning
            REF see also
            KW2 exposing
            $
            $

            """);
    }

    private IconclassDataSet Read(IconclassImportOptions? options = null) =>
        new IconclassDataReader(options).Read(_dir);

    private static IcoNode Node(IconclassDataSet data, string notation) =>
        data.Nodes.Single(n => n.Notation == notation);

    [Fact]
    public void IsSourceDirectory_Ok()
    {
        Assert.True(IconclassDataReader.IsSourceDirectory(_dir));
        Assert.False(IconclassDataReader.IsSourceDirectory(
            Path.Combine(_dir, "txt")));
        Assert.False(IconclassDataReader.IsSourceDirectory(null));
    }

    [Fact]
    public void Read_Nodes_KindsAndKeys()
    {
        IconclassDataSet data = Read();

        Assert.Equal(IcoNotationKind.Placeholder, Node(data, "11H(...)").Kind);
        Assert.Equal(IcoNotationKind.Named, Node(data, "11H(FRANCIS)").Kind);
        Assert.Equal(IcoNotationKind.Plain, Node(data, "11H(...)5").Kind);
        Assert.Equal("11k", Node(data, "11H").KeyCode);
        Assert.Null(Node(data, "1").KeyCode);
        Assert.Equal("11H", Node(data, "11H(...)").Prefix);
        Assert.Equal("5", Node(data, "11H(...)5").After);
    }

    [Fact]
    public void Read_DuplicateRecord_Merged()
    {
        IconclassDataSet data = Read();

        IcoNode n = Node(data, "11H1");
        Assert.Equal("11k", n.KeyCode);
        Assert.Equal(1, n.ChildCount);
        Assert.Equal(n.Id, Node(data, "11H11").ParentId);
    }

    [Fact]
    public void Read_DoubledLetter_PrimaryParentAndEdges()
    {
        IconclassDataSet data = Read();
        IcoNode n11 = Node(data, "11");
        IcoNode n11H = Node(data, "11H");
        IcoNode n11HH = Node(data, "11HH");

        Assert.Equal(n11.Id, n11HH.ParentId);
        Assert.Equal(3, n11HH.Depth);
        Assert.Contains(data.Edges, e => e.ParentId == n11.Id &&
            e.ChildId == n11HH.Id && e.IsPrimary);
        Assert.Contains(data.Edges, e => e.ParentId == n11H.Id &&
            e.ChildId == n11HH.Id && !e.IsPrimary);

        // the closure includes the secondary edge
        Assert.Contains(data.Closure, c => c.AncestorId == n11H.Id &&
            c.DescendantId == n11HH.Id && c.Distance == 1);
    }

    [Fact]
    public void Read_MissingChild_Skipped()
    {
        IconclassDataSet data = Read();
        Assert.DoesNotContain(data.Nodes, n => n.Notation == "11H9");
        // 11H(...), 11H1, 11HH: the missing 11H9 is not counted
        Assert.Equal(3, Node(data, "11H").ChildCount);
    }

    [Fact]
    public void Read_ParentsPrecedeChildren()
    {
        IconclassDataSet data = Read();
        var index = data.Nodes.Select((n, i) => (n.Id, i))
            .ToDictionary(p => p.Id, p => p.i);
        Assert.All(data.Nodes.Where(n => n.ParentId.HasValue),
            n => Assert.True(index[n.ParentId!.Value] < index[n.Id]));
    }

    [Fact]
    public void Read_Refs_ResolvedOrDangling()
    {
        IconclassDataSet data = Read();
        IcoNode n11 = Node(data, "11");

        IcoRef r1 = data.Refs.Single(r => r.NodeId == n11.Id &&
            r.Target == "11H(FRANCIS)");
        Assert.Equal(Node(data, "11H(FRANCIS)").Id, r1.TargetId);
        Assert.Null(data.Refs.Single(r => r.Target == "99X").TargetId);
    }

    [Fact]
    public void Read_Keys_ValuesWithParentsAndKinds()
    {
        IconclassDataSet data = Read();
        IcoKeyValue v1 = data.KeyValues.Single(v => v.Code == "11k1");
        IcoKeyValue v12 = data.KeyValues.Single(v => v.Code == "11k12");
        IcoKeyValue p = data.KeyValues.Single(v => v.Code == "8k4(...)");
        IcoKeyValue named = data.KeyValues.Single(v => v.Code == "8k4(BALL)");
        IcoKeyValue q = data.KeyValues.Single(v => v.Code == "8k7q15");

        Assert.Equal(v1.Id, v12.ParentId);
        Assert.Equal(2, v12.Depth);
        Assert.Equal(2, v1.ChildCount);
        Assert.Equal(IcoKeyValueKind.Placeholder, p.Kind);
        Assert.Equal(p.Id, named.ParentId);
        Assert.Equal(IcoKeyValueKind.Named, named.Kind);
        Assert.Equal(IcoKeyValueKind.Q, q.Kind);
    }

    [Fact]
    public void Read_Texts_DedupedCommentsAndCrlfSkipped()
    {
        IconclassDataSet data = Read();
        int id = Node(data, "11H11").Id;

        // two distinct lines, the exact duplicate is dropped
        Assert.Equal(["first first", "first first, again"], data.NodeTexts
            .Where(t => t.OwnerId == id && t.Language == "en")
            .OrderBy(t => t.Ordinal).Select(t => t.Value));

        // no \r from CRLF files
        Assert.DoesNotContain(data.NodeTexts, t => t.Value.Contains('\r'));

        // jp is mapped to ja, and the #-commented line is skipped
        Assert.Contains(data.Languages, l => l.Code == "ja" &&
            l.SourceCode == "jp");
        Assert.Single(data.NodeTexts, t => t.Language == "ja");

        // keywords deduplicated, malformed line skipped
        int h = Node(data, "11H").Id;
        Assert.Single(data.NodeKeywords, k => k.OwnerId == h);

        // key texts and keywords
        Assert.Contains(data.KeyValueTexts, t => t.Value == "Holy Trinity");
        Assert.Contains(data.KeyValueKeywords, t => t.Value == "Trinity");
    }

    [Fact]
    public void Read_KeywordRefs_SeeAndSeeAlso()
    {
        IconclassDataSet data = Read();
        Assert.Equal(2, data.KeywordRefs.Count);
        Assert.True(data.KeywordRefs.Single(r => r.Source == "Abaddon").IsSee);
        Assert.False(data.KeywordRefs.Single(
            r => r.Source == "abandoning").IsSee);
    }

    [Fact]
    public void Read_Shakespeare_TextOnlyNodes()
    {
        IconclassDataSet data = Read();

        IcoNode scene = Node(data,
            "83(SHAKESPEARE, Hamlet, Act 1, scene 1)");
        Assert.False(scene.InTree);
        Assert.Equal(Node(data, "83(SHAKESPEARE, Hamlet)").Id, scene.ParentId);

        // the play is missing: attached to 83(...)
        IcoNode orphan = Node(data, "83(SHAKESPEARE, Lear, Act 1, scene 1)");
        Assert.Equal(Node(data, "83(...)").Id, orphan.ParentId);

        IconclassDataSet without = Read(new IconclassImportOptions
        {
            IncludeShakespeare = false
        });
        Assert.DoesNotContain(without.Nodes, n => !n.InTree);
    }

    [Fact]
    public void Read_Search_FallsBackToEnglishAndIncludesKeywords()
    {
        IconclassDataSet data = Read();
        int hh = Node(data, "11HH").Id;

        // ja has no (uncommented) text for 11HH: English text is used
        Assert.Equal("female saints",
            data.NodeSearch.Single(s => s.OwnerId == hh &&
                s.Language == "ja").Terms);
        Assert.Equal("female saints | woman",
            data.NodeSearch.Single(s => s.OwnerId == hh &&
                s.Language == "en").Terms);
    }

    [Fact]
    public void Read_LanguageFilter_KeepsEnglish()
    {
        IconclassDataSet data = Read(new IconclassImportOptions
        {
            Languages = ["jp"]
        });
        Assert.Equal(["en", "ja"], data.Languages.Select(l => l.Code));
    }
}
