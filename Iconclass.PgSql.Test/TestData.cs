using System;
using System.IO;

namespace Iconclass.PgSql.Test;

/// <summary>
/// A small synthetic Iconclass data directory (the same as in the import
/// tests).
/// </summary>
internal sealed class TestData
{
    private readonly string _dir;

    private TestData(string dir)
    {
        _dir = dir;
    }

    /// <summary>
    /// Creates the data files in the specified directory.
    /// </summary>
    /// <param name="dir">The directory.</param>
    public static void Create(string dir) => new TestData(dir).CreateData();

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
}
