using Fusi.DbManager.PgSql;
using Fusi.Tools.Data;
using Iconclass.Core;
using Iconclass.Core.Data;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NpgsqlTypes;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Iconclass.PgSql;

/// <summary>
/// PostgreSQL implementation of <see cref="IIconclassRepository"/>.
/// The database is created from the embedded <c>Assets/Schema.pgsql</c>,
/// bulk-loaded via binary <c>COPY</c>, and then constrained and indexed
/// from <c>Assets/PostLoad.pgsql</c>.
/// </summary>
public sealed class PgSqlIconclassRepository : IIconclassRepository,
    IDisposable, IAsyncDisposable
{
    private const string META_COMPLETED = "import_completed";
    private const short KIND_Q = (short)IcoKeyValueKind.Q;

    private readonly string _connectionString;
    private readonly string _databaseName;
    private readonly PgSqlDbManager _dbManager;
    private readonly ILogger _logger;
    private readonly Lock _lock = new();
    private NpgsqlDataSource? _dataSource;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="PgSqlIconclassRepository"/>
    /// class.
    /// </summary>
    /// <param name="connectionString">The connection string, including the
    /// database name.</param>
    /// <param name="logger">The logger, or null.</param>
    /// <exception cref="ArgumentNullException">connectionString</exception>
    /// <exception cref="ArgumentException">no database name</exception>
    public PgSqlIconclassRepository(string connectionString,
        ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(connectionString);

        NpgsqlConnectionStringBuilder builder = new(connectionString);
        _databaseName = builder.Database ?? throw new ArgumentException(
            "Database name missing from connection string",
            nameof(connectionString));
        _connectionString = connectionString;

        // DbManager wants a template with {0} for the database name
        builder.Database = "{0}";
        _dbManager = new PgSqlDbManager(builder.ConnectionString);
        _logger = logger ?? NullLogger.Instance;
    }

    #region Infrastructure
    private NpgsqlDataSource DataSource
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            lock (_lock)
            {
                _dataSource ??= NpgsqlDataSource.Create(_connectionString);
                return _dataSource;
            }
        }
    }

    // a dropped/recreated database invalidates pooled connections
    private void ResetDataSource()
    {
        NpgsqlDataSource? old;
        lock (_lock)
        {
            old = _dataSource;
            _dataSource = null;
        }
        old?.Dispose();
        NpgsqlConnection.ClearAllPools();
    }

    private static string LoadResourceText(string name)
    {
        using Stream stream = typeof(PgSqlIconclassRepository).Assembly
            .GetManifestResourceStream($"Iconclass.PgSql.Assets.{name}") ??
            throw new InvalidOperationException(
                $"Cannot load embedded resource {name}");
        using StreamReader reader = new(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static NpgsqlParameter Param(string name, object? value,
        NpgsqlDbType type) =>
        new(name, type) { Value = value ?? DBNull.Value };

    /// <summary>
    /// Releases the resources used by this repository.
    /// </summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _dataSource?.Dispose();
    }

    /// <summary>
    /// Releases the resources used by this repository.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        if (_dataSource != null) await _dataSource.DisposeAsync();
    }
    #endregion

    #region Lifecycle
    /// <inheritdoc/>
    public async Task<bool> IsReadyAsync(CancellationToken cancel = default)
    {
        if (!_dbManager.Exists(_databaseName)) return false;
        try
        {
            await using NpgsqlCommand cmd = DataSource.CreateCommand(
                "SELECT 1 FROM ic_meta WHERE name=@name");
            cmd.Parameters.Add(Param("name", META_COMPLETED,
                NpgsqlDbType.Varchar));
            return await cmd.ExecuteScalarAsync(cancel) != null;
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
            // undefined table: not an Iconclass database, or incomplete
            return false;
        }
    }

    // the names of the tables in the public schema not belonging to
    // Iconclass (whose tables all have prefix ic_)
    private List<string> GetForeignTables()
    {
        using NpgsqlConnection connection = DataSource.OpenConnection();
        using NpgsqlCommand cmd = new("SELECT tablename FROM pg_tables " +
            "WHERE schemaname='public' AND tablename NOT LIKE 'ic\\_%' " +
            "ORDER BY tablename", connection);
        List<string> tables = [];
        using NpgsqlDataReader reader = cmd.ExecuteReader();
        while (reader.Read()) tables.Add(reader.GetString(0));
        return tables;
    }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">the existing database
    /// to recreate contains tables not belonging to Iconclass: it is not
    /// an Iconclass database, and it is never dropped.</exception>
    public Task CreateAsync(bool recreate, CancellationToken cancel = default)
    {
        if (_dbManager.Exists(_databaseName))
        {
            if (!recreate) return Task.CompletedTask;

            // never drop a database containing anything else than Iconclass
            // data (e.g. a wrong connection string)
            List<string> foreign = GetForeignTables();
            if (foreign.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Database {_databaseName} contains tables not " +
                    "belonging to Iconclass (" +
                    string.Join(", ", foreign.Take(10)) +
                    (foreign.Count > 10 ? ", ..." : "") +
                    "): it is not an Iconclass database, and it is never " +
                    "dropped. Use another database name.");
            }

            _logger.LogInformation("Removing database {Database}",
                _databaseName);
            _dbManager.RemoveDatabase(_databaseName);
            ResetDataSource();
        }

        _logger.LogInformation("Creating database {Database}", _databaseName);
        _dbManager.CreateDatabase(_databaseName,
            LoadResourceText("Schema.pgsql"), null);
        ResetDataSource();
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task RemoveAsync(CancellationToken cancel = default)
    {
        if (_dbManager.Exists(_databaseName))
        {
            _logger.LogInformation("Removing database {Database}",
                _databaseName);
            _dbManager.RemoveDatabase(_databaseName);
            ResetDataSource();
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<string, string>> GetMetadataAsync(
        CancellationToken cancel = default)
    {
        Dictionary<string, string> meta = [];
        await using NpgsqlCommand cmd = DataSource.CreateCommand(
            "SELECT name, value FROM ic_meta ORDER BY name");
        await using NpgsqlDataReader reader =
            await cmd.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel))
            meta[reader.GetString(0)] = reader.GetString(1);
        return meta;
    }
    #endregion

    #region Write
    private static void WriteNullable(NpgsqlBinaryImporter imp, int? value)
    {
        if (value.HasValue) imp.Write(value.Value, NpgsqlDbType.Integer);
        else imp.WriteNull();
    }

    private static void WriteNullable(NpgsqlBinaryImporter imp,
        string? value)
    {
        if (value != null) imp.Write(value, NpgsqlDbType.Varchar);
        else imp.WriteNull();
    }

    private static int Copy<T>(NpgsqlConnection connection, string table,
        string columns, IEnumerable<T> rows,
        Action<NpgsqlBinaryImporter, T> write, CancellationToken cancel)
    {
        using NpgsqlBinaryImporter imp = connection.BeginBinaryImport(
            $"COPY {table} ({columns}) FROM STDIN (FORMAT BINARY)");
        int count = 0;
        foreach (T row in rows)
        {
            if (++count % 50000 == 0) cancel.ThrowIfCancellationRequested();
            imp.StartRow();
            write(imp, row);
        }
        imp.Complete();
        return count;
    }

    private static void CopyTexts(NpgsqlConnection connection, string table,
        string ownerColumn, string valueColumn, IEnumerable<IcoText> rows,
        IProgress<string>? progress, CancellationToken cancel)
    {
        int n = Copy(connection, table,
            $"{ownerColumn}, language, ordinal, {valueColumn}", rows,
            (imp, t) =>
            {
                imp.Write(t.OwnerId, NpgsqlDbType.Integer);
                imp.Write(t.Language, NpgsqlDbType.Varchar);
                imp.Write(t.Ordinal, NpgsqlDbType.Smallint);
                imp.Write(t.Value, NpgsqlDbType.Varchar);
            }, cancel);
        progress?.Report($"{table}: {n} rows");
    }

    private static void CopySearch(NpgsqlConnection connection, string table,
        string ownerColumn, IEnumerable<IcoSearchTerms> rows,
        IProgress<string>? progress, CancellationToken cancel)
    {
        int n = Copy(connection, table, $"{ownerColumn}, language, terms",
            rows, (imp, s) =>
            {
                imp.Write(s.OwnerId, NpgsqlDbType.Integer);
                imp.Write(s.Language, NpgsqlDbType.Varchar);
                imp.Write(s.Terms, NpgsqlDbType.Text);
            }, cancel);
        progress?.Report($"{table}: {n} rows");
    }

    private void WriteData(IconclassDataSet data, IProgress<string>? progress,
        CancellationToken cancel)
    {
        // a dedicated connection without command timeout, as bulk loading
        // and indexing can take a while
        NpgsqlConnectionStringBuilder csb = new(_connectionString)
        {
            CommandTimeout = 0
        };
        using NpgsqlConnection connection = new(csb.ConnectionString);
        connection.Open();
        using NpgsqlTransaction tx = connection.BeginTransaction();

        int n = Copy(connection, "ic_language", "code, source_code, name",
            data.Languages, (imp, l) =>
            {
                imp.Write(l.Code, NpgsqlDbType.Varchar);
                imp.Write(l.SourceCode, NpgsqlDbType.Varchar);
                imp.Write(l.Name, NpgsqlDbType.Varchar);
            }, cancel);
        progress?.Report($"ic_language: {n} rows");

        n = Copy(connection, "ic_key", "code, is_q", data.Keys, (imp, k) =>
        {
            imp.Write(k.Code, NpgsqlDbType.Varchar);
            imp.Write(k.IsQ, NpgsqlDbType.Boolean);
        }, cancel);
        progress?.Report($"ic_key: {n} rows");

        n = Copy(connection, "ic_key_value",
            "id, key_code, suffix, code, parent_id, depth, ordinal, kind, " +
            "child_count", data.KeyValues, (imp, v) =>
            {
                imp.Write(v.Id, NpgsqlDbType.Integer);
                imp.Write(v.KeyCode, NpgsqlDbType.Varchar);
                imp.Write(v.Suffix, NpgsqlDbType.Varchar);
                imp.Write(v.Code, NpgsqlDbType.Varchar);
                WriteNullable(imp, v.ParentId);
                imp.Write(v.Depth, NpgsqlDbType.Smallint);
                imp.Write(v.Ordinal, NpgsqlDbType.Smallint);
                imp.Write((short)v.Kind, NpgsqlDbType.Smallint);
                imp.Write(v.ChildCount, NpgsqlDbType.Smallint);
            }, cancel);
        progress?.Report($"ic_key_value: {n} rows");

        n = Copy(connection, "ic_notation",
            "id, notation, prefix, bracket, after, kind, key_code, " +
            "parent_id, depth, seq, in_tree, child_count", data.Nodes,
            (imp, node) =>
            {
                imp.Write(node.Id, NpgsqlDbType.Integer);
                imp.Write(node.Notation, NpgsqlDbType.Varchar);
                imp.Write(node.Prefix, NpgsqlDbType.Varchar);
                WriteNullable(imp, node.Bracket);
                imp.Write(node.After, NpgsqlDbType.Varchar);
                imp.Write((short)node.Kind, NpgsqlDbType.Smallint);
                WriteNullable(imp, node.KeyCode);
                WriteNullable(imp, node.ParentId);
                imp.Write(node.Depth, NpgsqlDbType.Smallint);
                imp.Write(node.Seq, NpgsqlDbType.Integer);
                imp.Write(node.InTree, NpgsqlDbType.Boolean);
                imp.Write(node.ChildCount, NpgsqlDbType.Smallint);
            }, cancel);
        progress?.Report($"ic_notation: {n} rows");

        n = Copy(connection, "ic_notation_child",
            "parent_id, child_id, ordinal, is_primary", data.Edges,
            (imp, e) =>
            {
                imp.Write(e.ParentId, NpgsqlDbType.Integer);
                imp.Write(e.ChildId, NpgsqlDbType.Integer);
                imp.Write(e.Ordinal, NpgsqlDbType.Smallint);
                imp.Write(e.IsPrimary, NpgsqlDbType.Boolean);
            }, cancel);
        progress?.Report($"ic_notation_child: {n} rows");

        n = Copy(connection, "ic_notation_closure",
            "ancestor_id, descendant_id, distance", data.Closure, (imp, c) =>
            {
                imp.Write(c.AncestorId, NpgsqlDbType.Integer);
                imp.Write(c.DescendantId, NpgsqlDbType.Integer);
                imp.Write(c.Distance, NpgsqlDbType.Smallint);
            }, cancel);
        progress?.Report($"ic_notation_closure: {n} rows");

        n = Copy(connection, "ic_notation_ref",
            "notation_id, ordinal, target, target_id, target_key", data.Refs,
            (imp, r) =>
            {
                imp.Write(r.NodeId, NpgsqlDbType.Integer);
                imp.Write(r.Ordinal, NpgsqlDbType.Smallint);
                imp.Write(r.Target, NpgsqlDbType.Varchar);
                WriteNullable(imp, r.TargetId);
                WriteNullable(imp, r.TargetKeyId);
            }, cancel);
        progress?.Report($"ic_notation_ref: {n} rows");

        CopyTexts(connection, "ic_notation_text", "notation_id", "text",
            data.NodeTexts, progress, cancel);
        CopyTexts(connection, "ic_notation_keyword", "notation_id", "keyword",
            data.NodeKeywords, progress, cancel);
        CopyTexts(connection, "ic_key_value_text", "key_value_id", "text",
            data.KeyValueTexts, progress, cancel);
        CopyTexts(connection, "ic_key_value_keyword", "key_value_id",
            "keyword", data.KeyValueKeywords, progress, cancel);

        n = Copy(connection, "ic_keyword_ref",
            "language, source, source_norm, is_see, target, target_norm",
            data.KeywordRefs, (imp, r) =>
            {
                imp.Write(r.Language, NpgsqlDbType.Varchar);
                imp.Write(r.Source, NpgsqlDbType.Varchar);
                imp.Write(IcoTextNormalizer.Normalize(r.Source),
                    NpgsqlDbType.Varchar);
                imp.Write(r.IsSee, NpgsqlDbType.Boolean);
                imp.Write(r.Target, NpgsqlDbType.Varchar);
                imp.Write(IcoTextNormalizer.Normalize(r.Target),
                    NpgsqlDbType.Varchar);
            }, cancel);
        progress?.Report($"ic_keyword_ref: {n} rows");

        CopySearch(connection, "ic_notation_search", "notation_id",
            data.NodeSearch, progress, cancel);
        CopySearch(connection, "ic_key_value_search", "key_value_id",
            data.KeyValueSearch, progress, cancel);

        n = Copy(connection, "ic_meta", "name, value", data.Metadata,
            (imp, p) =>
            {
                imp.Write(p.Key, NpgsqlDbType.Varchar);
                imp.Write(p.Value, NpgsqlDbType.Varchar);
            }, cancel);

        tx.Commit();

        // constraints and indexes are built after loading, as this is
        // much faster
        progress?.Report("Building constraints and indexes...");
        using (NpgsqlCommand cmd = connection.CreateCommand())
        {
            cmd.CommandText = LoadResourceText("PostLoad.pgsql");
            cmd.CommandTimeout = 0;
            cmd.ExecuteNonQuery();
        }

        // mark the import as completed
        using (NpgsqlCommand cmd = connection.CreateCommand())
        {
            cmd.CommandText = "INSERT INTO ic_meta (name, value) " +
                "VALUES (@name, @value)";
            cmd.Parameters.Add(Param("name", META_COMPLETED,
                NpgsqlDbType.Varchar));
            cmd.Parameters.Add(Param("value", DateTime.UtcNow.ToString("o",
                CultureInfo.InvariantCulture), NpgsqlDbType.Varchar));
            cmd.ExecuteNonQuery();
        }
        progress?.Report("Import marked as completed");
    }

    /// <inheritdoc/>
    public Task WriteAsync(IconclassDataSet data,
        IProgress<string>? progress = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(data);
        // binary COPY is used synchronously, so run it in the background
        return Task.Run(() => WriteData(data, progress, cancel), cancel);
    }
    #endregion

    #region Read
    // the lateral join getting the text of a notation (alias n) in the
    // requested language (@lang) or in the fallback one (@fb)
    private const string NODE_TEXT_JOIN = """
        LEFT JOIN LATERAL (
          SELECT string_agg(x.text, E'\n' ORDER BY x.ordinal) AS text,
                 x.language
          FROM ic_notation_text x
          WHERE x.notation_id = n.id AND x.language IN (@lang, @fb)
          GROUP BY x.language
          ORDER BY (x.language = @lang) DESC
          LIMIT 1) t ON true
        """;

    // the same for key values (alias v)
    private const string KV_TEXT_JOIN = """
        LEFT JOIN LATERAL (
          SELECT string_agg(x.text, E'\n' ORDER BY x.ordinal) AS text,
                 x.language
          FROM ic_key_value_text x
          WHERE x.key_value_id = v.id AND x.language IN (@lang, @fb)
          GROUP BY x.language
          ORDER BY (x.language = @lang) DESC
          LIMIT 1) t ON true
        """;

    private const string NODE_COLUMNS = "n.id, n.notation, n.prefix, " +
        "n.bracket, n.after, n.kind, n.key_code, n.parent_id, n.depth, " +
        "n.seq, n.in_tree, n.child_count";

    private const string KV_COLUMNS = "v.id, v.key_code, v.suffix, v.code, " +
        "v.parent_id, v.depth, v.ordinal, v.kind, v.child_count";

    private static void AddLanguageParams(NpgsqlCommand cmd, string? language,
        string? fallback)
    {
        cmd.Parameters.Add(Param("lang", language, NpgsqlDbType.Varchar));
        cmd.Parameters.Add(Param("fb", fallback, NpgsqlDbType.Varchar));
    }

    private static IcoNode ReadNode(NpgsqlDataReader reader, bool withText)
    {
        IcoNode node = new()
        {
            Id = reader.GetInt32(0),
            Notation = reader.GetString(1),
            Prefix = reader.GetString(2),
            Bracket = reader.IsDBNull(3) ? null : reader.GetString(3),
            After = reader.GetString(4),
            Kind = (IcoNotationKind)reader.GetInt16(5),
            KeyCode = reader.IsDBNull(6) ? null : reader.GetString(6),
            ParentId = reader.IsDBNull(7) ? null : reader.GetInt32(7),
            Depth = reader.GetInt16(8),
            Seq = reader.GetInt32(9),
            InTree = reader.GetBoolean(10),
            ChildCount = reader.GetInt16(11)
        };
        if (withText)
        {
            node.Text = reader.IsDBNull(12) ? null : reader.GetString(12);
            node.TextLanguage = reader.IsDBNull(13)
                ? null : reader.GetString(13);
        }
        return node;
    }

    private static IcoKeyValue ReadKeyValue(NpgsqlDataReader reader)
    {
        return new IcoKeyValue
        {
            Id = reader.GetInt32(0),
            KeyCode = reader.GetString(1),
            Suffix = reader.GetString(2),
            Code = reader.GetString(3),
            ParentId = reader.IsDBNull(4) ? null : reader.GetInt32(4),
            Depth = reader.GetInt16(5),
            Ordinal = reader.GetInt16(6),
            Kind = (IcoKeyValueKind)reader.GetInt16(7),
            ChildCount = reader.GetInt16(8),
            Text = reader.IsDBNull(9) ? null : reader.GetString(9),
            TextLanguage = reader.IsDBNull(10) ? null : reader.GetString(10)
        };
    }

    private static async Task<IList<IcoNode>> ReadNodesAsync(
        NpgsqlCommand cmd, bool withText, CancellationToken cancel)
    {
        List<IcoNode> nodes = [];
        await using NpgsqlDataReader reader =
            await cmd.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel))
            nodes.Add(ReadNode(reader, withText));
        return nodes;
    }

    /// <inheritdoc/>
    public async Task<IList<IcoLanguage>> GetLanguagesAsync(
        CancellationToken cancel = default)
    {
        List<IcoLanguage> languages = [];
        await using NpgsqlCommand cmd = DataSource.CreateCommand(
            "SELECT code, source_code, name FROM ic_language ORDER BY code");
        await using NpgsqlDataReader reader =
            await cmd.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel))
        {
            languages.Add(new IcoLanguage
            {
                Code = reader.GetString(0),
                SourceCode = reader.GetString(1),
                Name = reader.GetString(2)
            });
        }
        return languages;
    }

    /// <inheritdoc/>
    public async Task<IList<IcoNode>> GetNodesAsync(
        IEnumerable<string> notations, string? language,
        string? fallbackLanguage, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(notations);
        string[] array = [.. notations.Distinct()];
        if (array.Length == 0) return [];

        bool withText = language != null;
        string sql = withText
            ? $"SELECT {NODE_COLUMNS}, t.text, t.language " +
              $"FROM ic_notation n {NODE_TEXT_JOIN} " +
              "WHERE n.notation = ANY(@ns)"
            : $"SELECT {NODE_COLUMNS} FROM ic_notation n " +
              "WHERE n.notation = ANY(@ns)";

        await using NpgsqlCommand cmd = DataSource.CreateCommand(sql);
        cmd.Parameters.Add(Param("ns", array,
            NpgsqlDbType.Array | NpgsqlDbType.Varchar));
        if (withText) AddLanguageParams(cmd, language, fallbackLanguage);
        return await ReadNodesAsync(cmd, withText, cancel);
    }

    /// <inheritdoc/>
    public async Task<IList<IcoNode>> GetPathAsync(int nodeId,
        string language, string? fallbackLanguage,
        CancellationToken cancel = default)
    {
        await using NpgsqlCommand cmd = DataSource.CreateCommand($"""
            WITH RECURSIVE p AS (
              SELECT id, parent_id, 0 AS lvl FROM ic_notation WHERE id = @id
              UNION ALL
              SELECT x.id, x.parent_id, p.lvl + 1
              FROM ic_notation x JOIN p ON x.id = p.parent_id)
            SELECT {NODE_COLUMNS}, t.text, t.language
            FROM p JOIN ic_notation n ON n.id = p.id
            {NODE_TEXT_JOIN}
            ORDER BY p.lvl DESC
            """);
        cmd.Parameters.Add(Param("id", nodeId, NpgsqlDbType.Integer));
        AddLanguageParams(cmd, language, fallbackLanguage);
        return await ReadNodesAsync(cmd, true, cancel);
    }

    /// <inheritdoc/>
    public async Task<IList<IcoKeyValue>> GetKeyPathAsync(string keyCode,
        string suffix, string language, string? fallbackLanguage,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(keyCode);
        ArgumentNullException.ThrowIfNull(suffix);

        await using NpgsqlCommand cmd = DataSource.CreateCommand($"""
            WITH RECURSIVE p AS (
              SELECT id, parent_id, 0 AS lvl FROM ic_key_value
              WHERE key_code = @k AND suffix = @s
              UNION ALL
              SELECT x.id, x.parent_id, p.lvl + 1
              FROM ic_key_value x JOIN p ON x.id = p.parent_id)
            SELECT {KV_COLUMNS}, t.text, t.language
            FROM p JOIN ic_key_value v ON v.id = p.id
            {KV_TEXT_JOIN}
            ORDER BY p.lvl DESC
            """);
        cmd.Parameters.Add(Param("k", keyCode, NpgsqlDbType.Varchar));
        cmd.Parameters.Add(Param("s", suffix, NpgsqlDbType.Varchar));
        AddLanguageParams(cmd, language, fallbackLanguage);

        List<IcoKeyValue> path = [];
        await using NpgsqlDataReader reader =
            await cmd.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel)) path.Add(ReadKeyValue(reader));
        return path;
    }

    /// <inheritdoc/>
    public async Task<IList<IcoNode>> GetRootsAsync(string language,
        string? fallbackLanguage, CancellationToken cancel = default)
    {
        await using NpgsqlCommand cmd = DataSource.CreateCommand(
            $"SELECT {NODE_COLUMNS}, t.text, t.language " +
            $"FROM ic_notation n {NODE_TEXT_JOIN} " +
            "WHERE n.parent_id IS NULL AND n.depth = 1 ORDER BY n.notation");
        AddLanguageParams(cmd, language, fallbackLanguage);
        return await ReadNodesAsync(cmd, true, cancel);
    }

    private static IcoSegmentType ToSegmentType(IcoNotationKind kind) =>
        kind switch
        {
            IcoNotationKind.Placeholder => IcoSegmentType.Placeholder,
            IcoNotationKind.Named => IcoSegmentType.Name,
            _ => IcoSegmentType.Notation
        };

    /// <summary>
    /// The SQL fragments for matching and ranking a set of alternative
    /// texts against a search terms column, with their parameters.
    /// </summary>
    private sealed class TextFilter
    {
        private readonly string[] _texts;

        /// <summary>
        /// The condition: any text found in the terms.
        /// </summary>
        public string Where { get; }

        /// <summary>
        /// The relevance score (0-1), the best of any text: a tier (2 =
        /// whole-word match, 1 = match at a word start, 0 = elsewhere) plus
        /// the pg_trgm strict word similarity (0-1), divided by 3.
        /// </summary>
        public string Score { get; }

        /// <summary>
        /// The position of the first text in the terms (earlier is better;
        /// the terms start with the entry's text, followed by keywords).
        /// </summary>
        public string Position { get; }

        public TextFilter(IList<string> texts, string column)
        {
            _texts = [.. texts.Where(t => !string.IsNullOrEmpty(t))
                .Distinct()];
            Where = "(" + string.Join(" OR ", _texts.Select((_, i) =>
                $"{column} LIKE @p{i}")) + ")";
            // \m and \M are word start and end in PostgreSQL regexes
            Score = "GREATEST(" + string.Join(", ", _texts.Select((_, i) =>
                $"((CASE WHEN {column} ~ ('\\m' || @r{i} || '\\M') THEN 2 " +
                $"WHEN {column} ~ ('\\m' || @r{i}) THEN 1 ELSE 0 END) + " +
                $"strict_word_similarity(@q{i}, {column})) / 3.0")) + ")";
            Position = $"strpos({column}, @q0)";
        }

        public bool IsEmpty => _texts.Length == 0;

        // escapes all the non-alphanumeric characters for a regex
        private static string EscapeRegex(string text)
        {
            StringBuilder sb = new(text.Length * 2);
            foreach (char c in text)
            {
                if (!char.IsLetterOrDigit(c) && c != ' ') sb.Append('\\');
                sb.Append(c);
            }
            return sb.ToString();
        }

        public void AddParams(NpgsqlCommand cmd)
        {
            for (int i = 0; i < _texts.Length; i++)
            {
                cmd.Parameters.Add(Param($"p{i}",
                    "%" + IcoNotationSyntax.EscapeLike(_texts[i]) + "%",
                    NpgsqlDbType.Text));
                cmd.Parameters.Add(Param($"q{i}", _texts[i],
                    NpgsqlDbType.Text));
                cmd.Parameters.Add(Param($"r{i}", EscapeRegex(_texts[i]),
                    NpgsqlDbType.Text));
            }
        }
    }

    private static TextFilter? GetTextFilter(IList<string>? texts,
        string column)
    {
        if (texts == null || texts.Count == 0) return null;
        TextFilter filter = new(texts, column);
        return filter.IsEmpty ? null : filter;
    }

    private async Task<DataPage<IcoLookupEntry>> RunPagedAsync(
        string countSql, string pageSql, Action<NpgsqlCommand> addParams,
        Func<NpgsqlDataReader, IcoLookupEntry> read, int pageNumber,
        int pageSize, CancellationToken cancel)
    {
        await using NpgsqlConnection connection =
            await DataSource.OpenConnectionAsync(cancel);

        int total;
        await using (NpgsqlCommand cmd = new(countSql, connection))
        {
            addParams(cmd);
            total = Convert.ToInt32(await cmd.ExecuteScalarAsync(cancel),
                CultureInfo.InvariantCulture);
        }
        if (total == 0)
            return new DataPage<IcoLookupEntry>(pageNumber, pageSize, 0, []);

        List<IcoLookupEntry> items = [];
        await using (NpgsqlCommand cmd = new(pageSql, connection))
        {
            addParams(cmd);
            cmd.Parameters.Add(Param("skip", (pageNumber - 1) * pageSize,
                NpgsqlDbType.Integer));
            cmd.Parameters.Add(Param("take", pageSize, NpgsqlDbType.Integer));
            await using NpgsqlDataReader reader =
                await cmd.ExecuteReaderAsync(cancel);
            while (await reader.ReadAsync(cancel)) items.Add(read(reader));
        }
        return new DataPage<IcoLookupEntry>(pageNumber, pageSize, total,
            items);
    }

    /// <inheritdoc/>
    public async Task<IList<string>> GetKeywordRefTargetsAsync(
        string language, string text, int limit,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0 || limit < 1) return [];

        // best references first: exact source, then 'see' (the source is
        // a non-preferred term), then shorter sources
        await using NpgsqlCommand cmd = DataSource.CreateCommand("""
            SELECT target_norm
            FROM (
              SELECT target_norm,
                     min(CASE WHEN source_norm = @t THEN 0 ELSE 1 END) AS e,
                     min(CASE WHEN is_see THEN 0 ELSE 1 END) AS s,
                     min(length(source_norm)) AS l
              FROM ic_keyword_ref
              WHERE language = @lang AND source_norm LIKE @pat
              GROUP BY target_norm) x
            ORDER BY e, s, l, target_norm
            LIMIT @limit
            """);
        cmd.Parameters.Add(Param("lang", language, NpgsqlDbType.Varchar));
        cmd.Parameters.Add(Param("t", text, NpgsqlDbType.Varchar));
        cmd.Parameters.Add(Param("pat",
            "%" + IcoNotationSyntax.EscapeLike(text) + "%",
            NpgsqlDbType.Varchar));
        cmd.Parameters.Add(Param("limit", limit, NpgsqlDbType.Integer));

        List<string> targets = [];
        await using NpgsqlDataReader reader =
            await cmd.ExecuteReaderAsync(cancel);
        while (await reader.ReadAsync(cancel)) targets.Add(reader.GetString(0));
        return targets;
    }

    /// <inheritdoc/>
    public Task<DataPage<IcoLookupEntry>> LookupNotationsAsync(
        IcoNotationQuery query, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        // FROM/WHERE according to the scope, with distance and order
        string from, where, distance, order;
        if (query.AncestorId == null)
        {
            from = "ic_notation n";
            where = query.DirectOnly ? "n.parent_id IS NULL AND n.depth = 1"
                : "true";
            distance = "n.depth";
            order = "n.depth, n.seq";
        }
        else if (query.DirectOnly)
        {
            from = "ic_notation_child e " +
                "JOIN ic_notation n ON n.id = e.child_id";
            where = "e.parent_id = @anc";
            distance = "1";
            order = "e.ordinal";
        }
        else
        {
            from = "ic_notation_closure c " +
                "JOIN ic_notation n ON n.id = c.descendant_id";
            where = "c.ancestor_id = @anc AND c.distance > 0";
            distance = "c.distance";
            order = "c.distance, n.seq";
        }

        if (query.TemplateOnly) where += " AND n.bracket = '...'";

        TextFilter? filter = GetTextFilter(query.Texts, "s.terms");
        string score = "NULL::real";
        if (filter != null)
        {
            from += " JOIN ic_notation_search s ON s.notation_id = n.id " +
                "AND s.language = @lang";
            where += " AND " + filter.Where;
            if (query.Sort == IcoLookupSort.Relevance)
            {
                score = filter.Score;
                order = $"{score} DESC, {filter.Position}, {order}";
            }
        }

        string countSql = $"SELECT count(*) FROM {from} WHERE {where}";
        // the page is selected first, then texts are joined only for its
        // rows; rn preserves the page order through the join
        string pageSql = $"""
            WITH m AS (
              SELECT row_number() OVER (ORDER BY {order}) AS rn,
                     n.id, {distance} AS distance, {score} AS score
              FROM {from}
              WHERE {where}
              ORDER BY {order}
              OFFSET @skip LIMIT @take)
            SELECT {NODE_COLUMNS}, t.text, t.language, m.distance::int,
                   m.score::float8
            FROM m JOIN ic_notation n ON n.id = m.id
            {NODE_TEXT_JOIN}
            ORDER BY m.rn
            """;

        return RunPagedAsync(countSql, pageSql, cmd =>
        {
            if (query.AncestorId != null)
            {
                cmd.Parameters.Add(Param("anc", query.AncestorId,
                    NpgsqlDbType.Integer));
            }
            AddLanguageParams(cmd, query.Language, query.FallbackLanguage);
            filter?.AddParams(cmd);
        },
        reader =>
        {
            IcoNode node = ReadNode(reader, true);
            return new IcoLookupEntry
            {
                Notation = node.Notation,
                Code = node.Notation,
                Type = ToSegmentType(node.Kind),
                Value = node.Kind == IcoNotationKind.Named
                    ? node.Bracket : null,
                Text = node.Text,
                TextLanguage = node.TextLanguage,
                Distance = reader.GetInt32(14),
                Score = reader.IsDBNull(15) ? null : reader.GetDouble(15),
                ChildCount = node.ChildCount,
                HasKeys = node.KeyCode != null
            };
        }, query.PageNumber, query.PageSize, cancel);
    }

    /// <inheritdoc/>
    public Task<DataPage<IcoLookupEntry>> LookupKeysAsync(IcoKeyQuery query,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        // the scope as a CTE d(id, distance)
        string scope;
        if (query.ParentId == null)
        {
            scope = "SELECT id, depth::int AS distance FROM ic_key_value " +
                "WHERE key_code = @k" +
                (query.DirectOnly ? " AND parent_id IS NULL" : "");
        }
        else if (query.DirectOnly)
        {
            scope = "SELECT id, 1 AS distance FROM ic_key_value " +
                "WHERE parent_id = @p";
        }
        else
        {
            scope = "SELECT id, 1 AS distance FROM ic_key_value " +
                "WHERE parent_id = @p " +
                "UNION ALL SELECT x.id, d.distance + 1 " +
                "FROM ic_key_value x JOIN d ON x.parent_id = d.id";
        }

        string from = "d JOIN ic_key_value v ON v.id = d.id";
        string where = $"v.kind <> {KIND_Q}";
        string order = "v.ordinal";
        string score = "NULL::real";
        TextFilter? filter = GetTextFilter(query.Texts, "s.terms");
        if (filter != null)
        {
            from += " JOIN ic_key_value_search s ON s.key_value_id = v.id " +
                "AND s.language = @lang";
            where += " AND " + filter.Where;
            if (query.Sort == IcoLookupSort.Relevance)
            {
                score = filter.Score;
                order = $"{score} DESC, {filter.Position}, d.distance, " +
                    "v.ordinal";
            }
        }

        string with = $"WITH RECURSIVE d AS ({scope})";
        string countSql = $"{with} SELECT count(*) FROM {from} WHERE {where}";
        string pageSql = $"""
            {with}
            SELECT {KV_COLUMNS}, t.text, t.language, d.distance,
                   ({score})::float8 AS score
            FROM {from}
            {KV_TEXT_JOIN}
            WHERE {where}
            ORDER BY {order}
            OFFSET @skip LIMIT @take
            """;

        return RunPagedAsync(countSql, pageSql, cmd =>
        {
            cmd.Parameters.Add(Param("k", query.KeyCode,
                NpgsqlDbType.Varchar));
            cmd.Parameters.Add(Param("p", query.ParentId,
                NpgsqlDbType.Integer));
            AddLanguageParams(cmd, query.Language, query.FallbackLanguage);
            filter?.AddParams(cmd);
        },
        reader =>
        {
            IcoKeyValue kv = ReadKeyValue(reader);
            return new IcoLookupEntry
            {
                Notation = kv.Suffix,
                Code = kv.Code,
                Type = kv.Kind == IcoKeyValueKind.Placeholder
                    ? IcoSegmentType.Placeholder : IcoSegmentType.Key,
                Value = kv.Suffix,
                Text = kv.Text,
                TextLanguage = kv.TextLanguage,
                Distance = reader.GetInt32(11),
                Score = reader.IsDBNull(12) ? null : reader.GetDouble(12),
                ChildCount = kv.ChildCount
            };
        }, query.PageNumber, query.PageSize, cancel);
    }
    #endregion
}
