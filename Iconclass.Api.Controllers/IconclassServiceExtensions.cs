using Fusi.Api.DataServices;
using Iconclass.Core;
using Iconclass.Import;
using Iconclass.PgSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;

namespace Iconclass.Api.Controllers;

/// <summary>
/// Extension methods for adding the Iconclass API to an ASP.NET Core
/// application.
/// </summary>
public static class IconclassServiceExtensions
{
    /// <summary>
    /// The name of the configuration section with Iconclass options, and of
    /// the Iconclass connection string (<c>ConnectionStrings:Iconclass</c>).
    /// </summary>
    public const string SECTION_NAME = "Iconclass";

    /// <summary>
    /// Adds the Iconclass services and controllers: the repository (PostgreSQL
    /// by default), the parsing/building service, the Wikidata label
    /// provider (if enabled), the seeder (<see cref="IconclassSeeder"/>), the
    /// status (<see cref="IconclassStatus"/>), the health check
    /// (<c>iconclass</c>), and, if enabled, the background service which
    /// seeds the database from the data files when it is missing or
    /// incomplete. The host starts serving at once; Iconclass endpoints
    /// return 503 until the data are ready. Calling this method more than
    /// once has no further effect.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configure">The options configuration.</param>
    /// <returns>The services, for chaining.</returns>
    /// <example>
    /// <code>
    /// builder.Services.AddIconclassServices(options =>
    /// {
    ///     options.ConnectionString =
    ///         builder.Configuration.GetConnectionString("Iconclass");
    ///     options.DataDirectory = "/data/iconclass";
    /// });
    ///
    /// // or, from configuration (section Iconclass, ConnectionStrings:Iconclass)
    /// builder.Services.AddIconclassServices(builder.Configuration);
    /// </code>
    /// </example>
    /// <exception cref="ArgumentNullException">services or configure
    /// </exception>
    /// <exception cref="InvalidOperationException">invalid options (e.g. no
    /// connection string)</exception>
    public static IServiceCollection AddIconclassServices(
        this IServiceCollection services,
        Action<IconclassServicesOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        IconclassServicesOptions options = new();
        configure(options);
        options.Validate();

        // idempotent
        if (services.Any(d => d.ServiceType == typeof(IconclassStatus)))
            return services;

        services.TryAddSingleton(options);

        // repository
        string store;
        if (options.RepositoryFactory != null)
        {
            store = "custom repository";
            services.TryAddSingleton(options.RepositoryFactory);
        }
        else
        {
            store = "PostgreSQL " +
                ConnectionStringRedactor.Redact(options.ConnectionString);
            services.TryAddSingleton<IIconclassRepository>(sp =>
                new PgSqlIconclassRepository(options.ConnectionString!,
                    sp.GetRequiredService<ILoggerFactory>()
                      .CreateLogger<PgSqlIconclassRepository>()));
        }

        // Wikidata label provider (a singleton with its own HTTP client)
        if (options.EnableWikidata)
        {
            services.TryAddSingleton<IWikidataLabelProvider>(_ =>
                new WikidataLabelProvider(userAgent: options.WikidataUserAgent));
        }

        // service
        services.TryAddSingleton(sp => new IconclassService(
            sp.GetRequiredService<IIconclassRepository>(),
            new IconclassServiceOptions
            {
                DefaultLanguage = options.DefaultLanguage,
                FallbackLanguage = options.FallbackLanguage,
                MaxPageSize = options.MaxPageSize,
                MaxExpandedTerms = options.MaxExpandedTerms
            },
            sp.GetService<IWikidataLabelProvider>()));

        // seeder, status, health check, initialization
        IconclassImportOptions importOptions = new()
        {
            Languages = options.Languages,
            IncludeShakespeare = options.IncludeShakespeare
        };
        services.AddDataService<IconclassStatus, IconclassSeeder>(options,
            sp => new IconclassSeeder(
                sp.GetRequiredService<IIconclassRepository>(),
                options.DataDirectory, importOptions, store,
                sp.GetRequiredService<ILoggerFactory>()));

        // controllers from this assembly
        services.AddControllers()
            .AddApplicationPart(typeof(IconclassController).Assembly);

        return services;
    }

    /// <summary>
    /// Adds the Iconclass services and controllers, reading options from
    /// the <c>Iconclass</c> configuration section, and the connection string
    /// from <c>ConnectionStrings:Iconclass</c> when the section has no
    /// <c>ConnectionString</c>. See <see cref="AddIconclassServices(
    /// IServiceCollection, Action{IconclassServicesOptions})"/>.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configuration">The configuration root.</param>
    /// <param name="configure">Optional action to further configure options
    /// after binding them.</param>
    /// <returns>The services, for chaining.</returns>
    /// <exception cref="ArgumentNullException">services or configuration
    /// </exception>
    public static IServiceCollection AddIconclassServices(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<IconclassServicesOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        return services.AddIconclassServices(options =>
        {
            configuration.GetSection(SECTION_NAME).Bind(options);
            if (string.IsNullOrWhiteSpace(options.ConnectionString))
            {
                options.ConnectionString =
                    configuration.GetConnectionString(SECTION_NAME);
            }
            if (string.IsNullOrWhiteSpace(options.DataDirectory))
                options.DataDirectory = null;
            if (string.IsNullOrWhiteSpace(options.WikidataUserAgent))
                options.WikidataUserAgent = null;
            configure?.Invoke(options);
        });
    }
}
