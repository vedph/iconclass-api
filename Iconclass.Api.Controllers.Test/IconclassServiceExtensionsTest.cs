using Fusi.Api.DataServices;
using Fusi.Api.DataServices.Mvc;
using Iconclass.Core;
using Iconclass.Import;
using Iconclass.PgSql;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;

namespace Iconclass.Api.Controllers.Test;

public sealed class IconclassServiceExtensionsTest
{
    private const string CS =
        "Host=localhost;Username=postgres;Password=secret;Database=iconclass";

    private sealed class FakeLifetime : IHostApplicationLifetime
    {
        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopping => CancellationToken.None;
        public CancellationToken ApplicationStopped => CancellationToken.None;
        public void StopApplication() { }
    }

    private static ServiceCollection CreateServices()
    {
        ServiceCollection services = new();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        services.AddSingleton<IHostApplicationLifetime, FakeLifetime>();
        return services;
    }

    private static int CountInitServices(IServiceProvider provider) =>
        provider.GetServices<IHostedService>().Count(s =>
            s is DataInitializationService<IconclassStatus, IconclassSeeder>);

    private static IConfiguration BuildConfiguration(
        Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    [Fact]
    public void AddIconclassServices_RegistersAll()
    {
        ServiceCollection services = CreateServices();

        services.AddIconclassServices(o => o.ConnectionString = CS);

        using ServiceProvider provider = services.BuildServiceProvider();
        Assert.IsType<PgSqlIconclassRepository>(
            provider.GetRequiredService<IIconclassRepository>());
        Assert.NotNull(provider.GetRequiredService<IconclassService>());
        Assert.NotNull(provider.GetRequiredService<IWikidataLabelProvider>());
        IconclassStatus status = provider.GetRequiredService<IconclassStatus>();
        Assert.Equal(DataServiceState.Initializing, status.State);
        Assert.Same(status, provider.GetRequiredService<DataServiceStatus>());
        Assert.Equal(1, CountInitServices(provider));
        Assert.DoesNotContain("secret",
            provider.GetRequiredService<IconclassSeeder>().Describe());

        HealthCheckRegistration health = Assert.Single(provider
            .GetRequiredService<IOptions<HealthCheckServiceOptions>>()
            .Value.Registrations);
        Assert.Equal("iconclass", health.Name);
    }

    [Fact]
    public void AddIconclassServices_NoConnectionString_Throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            CreateServices().AddIconclassServices(_ => { }));
    }

    [Fact]
    public void AddIconclassServices_RepositoryFactory_NoConnectionString()
    {
        ServiceCollection services = CreateServices();

        services.AddIconclassServices(o => o.RepositoryFactory =
            _ => new PgSqlIconclassRepository(CS));

        using ServiceProvider provider = services.BuildServiceProvider();
        Assert.NotNull(provider.GetRequiredService<IIconclassRepository>());
        Assert.Contains("custom repository",
            provider.GetRequiredService<IconclassSeeder>().Describe());
    }

    [Fact]
    public void AddIconclassServices_WikidataDisabled_NoProvider()
    {
        ServiceCollection services = CreateServices();

        services.AddIconclassServices(o =>
        {
            o.ConnectionString = CS;
            o.EnableWikidata = false;
        });

        using ServiceProvider provider = services.BuildServiceProvider();
        Assert.Null(provider.GetService<IWikidataLabelProvider>());
    }

    [Fact]
    public void AddIconclassServices_AutoInitDisabled_Ready()
    {
        ServiceCollection services = CreateServices();

        services.AddIconclassServices(o =>
        {
            o.ConnectionString = CS;
            o.EnableAutoInitialization = false;
        });

        using ServiceProvider provider = services.BuildServiceProvider();
        Assert.Equal(0, CountInitServices(provider));
        Assert.True(provider.GetRequiredService<IconclassStatus>().IsReady);
    }

    [Fact]
    public void AddIconclassServices_Twice_RegistersOnce()
    {
        ServiceCollection services = CreateServices();

        services.AddIconclassServices(o => o.ConnectionString = CS);
        services.AddIconclassServices(o => o.ConnectionString = CS);

        using ServiceProvider provider = services.BuildServiceProvider();
        Assert.Equal(1, CountInitServices(provider));
        Assert.Single(provider.GetServices<IIconclassRepository>());
    }

    [Fact]
    public void AddIconclassServices_Configuration_Bound()
    {
        ServiceCollection services = CreateServices();
        IConfiguration config = BuildConfiguration(new()
        {
            ["ConnectionStrings:Iconclass"] = CS,
            ["Iconclass:DataDirectory"] = "/data/iconclass",
            ["Iconclass:Languages:0"] = "en",
            ["Iconclass:Languages:1"] = "it",
            ["Iconclass:IncludeShakespeare"] = "false",
            ["Iconclass:InitializationRetryCount"] = "4",
            ["Iconclass:StopOnInitializationFailure"] = "false",
            ["Iconclass:DefaultLanguage"] = "it",
            ["Iconclass:MaxPageSize"] = "50",
            ["Iconclass:WikidataUserAgent"] = "Test/1.0"
        });

        services.AddIconclassServices(config);

        using ServiceProvider provider = services.BuildServiceProvider();
        IconclassServicesOptions options =
            provider.GetRequiredService<IconclassServicesOptions>();
        Assert.Equal(CS, options.ConnectionString);
        Assert.Equal("/data/iconclass", options.DataDirectory);
        Assert.Equal(["en", "it"], options.Languages!);
        Assert.False(options.IncludeShakespeare);
        Assert.Equal(4, options.InitializationRetryCount);
        Assert.False(options.StopOnInitializationFailure);
        Assert.Equal("it", options.DefaultLanguage);
        Assert.Equal(50, options.MaxPageSize);
        Assert.Equal("Test/1.0", options.WikidataUserAgent);
        Assert.Contains("en, it",
            provider.GetRequiredService<IconclassSeeder>().Describe());
    }

    [Fact]
    public void AddIconclassServices_Configuration_BlankValuesNull()
    {
        ServiceCollection services = CreateServices();
        IConfiguration config = BuildConfiguration(new()
        {
            ["ConnectionStrings:Iconclass"] = CS,
            ["Iconclass:DataDirectory"] = "",
            ["Iconclass:WikidataUserAgent"] = ""
        });

        services.AddIconclassServices(config);

        using ServiceProvider provider = services.BuildServiceProvider();
        IconclassServicesOptions options =
            provider.GetRequiredService<IconclassServicesOptions>();
        Assert.Null(options.DataDirectory);
        Assert.Null(options.WikidataUserAgent);
    }

    [Fact]
    public void Controller_RequiresDataReady_ExceptStatus()
    {
        Assert.NotNull(typeof(IconclassController)
            .GetCustomAttribute<RequireDataReadyAttribute<IconclassStatus>>());
        Assert.NotNull(typeof(IconclassController)
            .GetMethod(nameof(IconclassController.GetStatus))!
            .GetCustomAttribute<AllowWhenDataNotReadyAttribute>());
    }

    [Fact]
    public void Controller_GetStatus_Snapshot()
    {
        IconclassStatus status = new();
        status.Set(DataServiceState.Unavailable, "no files");
        IconclassController controller = new(
            new IconclassService(new PgSqlIconclassRepository(CS),
                new IconclassServiceOptions()),
            status);

        OkObjectResult ok = Assert.IsType<OkObjectResult>(
            controller.GetStatus().Result);

        DataServiceStatusModel model =
            Assert.IsType<DataServiceStatusModel>(ok.Value);
        Assert.Equal("Iconclass", model.Name);
        Assert.Equal(DataServiceState.Unavailable, model.State);
        Assert.Equal("no files", model.Message);
    }
}
