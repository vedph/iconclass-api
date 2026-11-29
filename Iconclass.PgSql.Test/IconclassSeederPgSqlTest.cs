using Fusi.Api.DataServices;
using Fusi.DbManager.PgSql;
using Iconclass.Import;
using Npgsql;
using System;
using System.IO;
using System.Threading.Tasks;

namespace Iconclass.PgSql.Test;

/// <summary>
/// Tests for <see cref="IconclassSeeder"/> with
/// <see cref="PgSqlIconclassRepository"/>, importing a small synthetic data
/// set into a local PostgreSQL database.
/// </summary>
public sealed class IconclassSeederPgSqlTest : IDisposable
{
    private const string CS_TEMPLATE =
        "User ID=postgres;Password=postgres;Host=localhost;Port=5432;Database={0}";
    private const string DB_NAME = "iconclass-test-seed";

    private readonly PgSqlDbManager _dbManager = new(CS_TEMPLATE);
    private readonly string _dir;

    public IconclassSeederPgSqlTest()
    {
        RemoveDatabase();
        _dir = Path.Combine(Path.GetTempPath(), "ic-pg-test-" +
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        TestData.Create(_dir);
    }

    public void Dispose()
    {
        RemoveDatabase();
        try { Directory.Delete(_dir, true); }
        catch (IOException) { /* best effort */ }
    }

    private static string ConnectionString => string.Format(CS_TEMPLATE, DB_NAME);

    private void RemoveDatabase()
    {
        NpgsqlConnection.ClearAllPools();
        if (_dbManager.Exists(DB_NAME)) _dbManager.RemoveDatabase(DB_NAME);
    }

    private static async Task ExecuteSqlAsync(string sql)
    {
        await using NpgsqlConnection connection = new(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using NpgsqlCommand cmd = new(sql, connection);
        await cmd.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private IconclassSeeder CreateSeeder(PgSqlIconclassRepository repository,
        string? dir = "") =>
        new(repository, dir == "" ? _dir : dir, null, "PostgreSQL test");

    [Fact]
    public async Task Missing_NotReady_ThenSeededAndReady()
    {
        await using PgSqlIconclassRepository repository = new(ConnectionString);
        IconclassSeeder seeder = CreateSeeder(repository);

        Assert.False((await seeder.CheckAsync(
            TestContext.Current.CancellationToken)).IsReady);
        Assert.Null(seeder.GetSeedingUnavailableReason());

        DataReadiness seeded = await seeder.SeedAsync(
            TestContext.Current.CancellationToken);

        Assert.True(seeded.IsReady);
        Assert.True(seeded.Metadata!.ContainsKey("import_completed"));
        Assert.True((await seeder.CheckAsync(
            TestContext.Current.CancellationToken)).IsReady);
        Assert.NotEmpty(await repository.GetRootsAsync("en", "en",
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Interrupted_NotReady_ThenReseeded()
    {
        await using (PgSqlIconclassRepository repository = new(ConnectionString))
            await CreateSeeder(repository).SeedAsync(
                TestContext.Current.CancellationToken);
        // simulate an interrupted import
        await ExecuteSqlAsync("DELETE FROM ic_meta WHERE name='import_completed'");
        NpgsqlConnection.ClearAllPools();

        await using PgSqlIconclassRepository repository2 = new(ConnectionString);
        IconclassSeeder seeder = CreateSeeder(repository2);
        Assert.False((await seeder.CheckAsync(
            TestContext.Current.CancellationToken)).IsReady);

        Assert.True((await seeder.SeedAsync(
            TestContext.Current.CancellationToken)).IsReady);
    }

    [Fact]
    public async Task EmptyDatabase_Recreated()
    {
        // a database without tables (e.g. a failed creation)
        _dbManager.CreateDatabase(DB_NAME, "SELECT 1;", null);
        await using PgSqlIconclassRepository repository = new(ConnectionString);
        IconclassSeeder seeder = CreateSeeder(repository);

        Assert.False((await seeder.CheckAsync(
            TestContext.Current.CancellationToken)).IsReady);
        Assert.True((await seeder.SeedAsync(
            TestContext.Current.CancellationToken)).IsReady);
    }

    [Fact]
    public async Task ForeignDatabase_NeverDropped()
    {
        _dbManager.CreateDatabase(DB_NAME,
            "CREATE TABLE other (a INT); INSERT INTO other VALUES (1);", null);
        await using PgSqlIconclassRepository repository = new(ConnectionString);
        IconclassSeeder seeder = CreateSeeder(repository);

        Assert.False((await seeder.CheckAsync(
            TestContext.Current.CancellationToken)).IsReady);
        InvalidOperationException error =
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => seeder.SeedAsync(TestContext.Current.CancellationToken));
        Assert.Contains("not an Iconclass database", error.Message);

        await using NpgsqlConnection connection = new(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using NpgsqlCommand cmd = new("SELECT COUNT(*) FROM other",
            connection);
        Assert.Equal(1L, await cmd.ExecuteScalarAsync(
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task NoDataDirectory_Unavailable()
    {
        await using PgSqlIconclassRepository repository = new(ConnectionString);
        IconclassSeeder seeder = CreateSeeder(repository, null);

        Assert.Contains("no Iconclass data files",
            seeder.GetSeedingUnavailableReason());
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => seeder.SeedAsync(TestContext.Current.CancellationToken));
        Assert.False(_dbManager.Exists(DB_NAME));
    }

    [Fact]
    public async Task UnreachableServer_TransientError()
    {
        await using PgSqlIconclassRepository repository = new(
            "User ID=postgres;Password=postgres;Host=localhost;Port=1;" +
            "Database=ic-none;Timeout=2");
        IconclassSeeder seeder = CreateSeeder(repository);

        Exception error = await Assert.ThrowsAnyAsync<Exception>(
            () => seeder.CheckAsync(TestContext.Current.CancellationToken));

        Assert.True(((IDataSeeder)seeder).IsTransient(error));
    }

    [Fact]
    public void Describe_NoPassword()
    {
        IconclassSeeder seeder = new(
            new PgSqlIconclassRepository(ConnectionString), _dir,
            new IconclassImportOptions { Languages = ["en", "it"] },
            "PostgreSQL " + ConnectionStringRedactor.Redact(ConnectionString));

        string description = seeder.Describe();

        Assert.DoesNotContain("Password=postgres", description);
        Assert.Contains(_dir, description);
        Assert.Contains("en, it", description);
    }
}
