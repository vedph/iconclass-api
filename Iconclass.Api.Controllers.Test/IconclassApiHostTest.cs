using Fusi.DbManager.PgSql;
using Iconclass.PgSql.Test;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace Iconclass.Api.Controllers.Test;

/// <summary>
/// End-to-end tests running a real host with Iconclass services.
/// </summary>
public sealed class IconclassApiHostTest : IDisposable
{
    private const string CS_TEMPLATE =
        "User ID=postgres;Password=postgres;Host=localhost;Port=5432;Database={0}";
    private const string DB_NAME = "iconclass-test-host";

    private readonly PgSqlDbManager _dbManager = new(CS_TEMPLATE);
    private readonly string _dir;

    public IconclassApiHostTest()
    {
        RemoveDatabase();
        _dir = Path.Combine(Path.GetTempPath(), "ic-api-test-" +
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        RemoveDatabase();
        try { Directory.Delete(_dir, true); }
        catch (IOException) { /* best effort */ }
    }

    private void RemoveDatabase()
    {
        NpgsqlConnection.ClearAllPools();
        if (_dbManager.Exists(DB_NAME)) _dbManager.RemoveDatabase(DB_NAME);
    }

    private static async Task<WebApplication> StartAsync(string? dataDirectory)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddIconclassServices(o =>
        {
            o.ConnectionString = string.Format(CS_TEMPLATE, DB_NAME);
            o.DataDirectory = dataDirectory;
            o.EnableWikidata = false;
        });

        WebApplication app = builder.Build();
        app.MapControllers();
        app.MapHealthChecks("/health");
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static HttpClient CreateClient(WebApplication app) =>
        new() { BaseAddress = new Uri(app.Urls.First()) };

    [Fact]
    public async Task NoDataFiles_Unavailable503AndStatus()
    {
        await using WebApplication app = await StartAsync(_dir);
        await app.Services.GetRequiredService<IconclassStatus>()
            .WaitForSettledAsync(TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(30),
                TestContext.Current.CancellationToken);
        using HttpClient client = CreateClient(app);

        HttpResponseMessage roots = await client.GetAsync(
            "api/iconclass/roots", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, roots.StatusCode);

        HttpResponseMessage status = await client.GetAsync(
            "api/iconclass/status", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(
            await status.Content.ReadAsStringAsync(
                TestContext.Current.CancellationToken));
        Assert.Equal("Unavailable", doc.RootElement.GetProperty("state").GetString());

        HttpResponseMessage health = await client.GetAsync("health",
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, health.StatusCode);

        await app.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task DataFiles_SeededAndServed()
    {
        TestData.Create(_dir);
        await using WebApplication app = await StartAsync(_dir);
        IconclassStatus status = app.Services.GetRequiredService<IconclassStatus>();
        Assert.True(await status.WaitUntilReadyAsync(
            TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(60),
                TestContext.Current.CancellationToken));
        using HttpClient client = CreateClient(app);

        HttpResponseMessage roots = await client.GetAsync(
            "api/iconclass/roots?language=en",
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, roots.StatusCode);

        HttpResponseMessage health = await client.GetAsync("health",
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);

        await app.StopAsync(TestContext.Current.CancellationToken);
    }
}
