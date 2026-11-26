using Iconclass.Core;
using Iconclass.PgSql;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;

namespace Iconclass.Api.Controllers;

/// <summary>
/// Extension methods for adding the Iconclass API to an ASP.NET Core
/// application.
/// </summary>
public static class IconclassServiceExtensions
{
    /// <summary>
    /// Adds the Iconclass services and controllers: the repository (PostgreSQL
    /// by default), the parsing/building service, and, if enabled, the
    /// startup initialization which seeds the database from the data files
    /// when it is missing.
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
    ///     options.InitializationDelaySeconds = 5;
    /// });
    /// </code>
    /// </example>
    /// <exception cref="ArgumentNullException">services or configure
    /// </exception>
    /// <exception cref="InvalidOperationException">no connection string
    /// </exception>
    public static IServiceCollection AddIconclassServices(
        this IServiceCollection services,
        Action<IconclassServicesOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        IconclassServicesOptions options = new();
        configure(options);

        if (options.RepositoryFactory == null &&
            string.IsNullOrWhiteSpace(options.ConnectionString))
        {
            throw new InvalidOperationException(
                "Iconclass services require a connection string " +
                "(IconclassServicesOptions.ConnectionString)");
        }

        services.AddSingleton(options);

        // repository
        if (options.RepositoryFactory != null)
        {
            services.AddSingleton(options.RepositoryFactory);
        }
        else
        {
            services.AddSingleton<IIconclassRepository>(sp =>
                new PgSqlIconclassRepository(options.ConnectionString!,
                    sp.GetRequiredService<ILoggerFactory>()
                      .CreateLogger<PgSqlIconclassRepository>()));
        }

        // Wikidata label provider (a singleton with its own HTTP client)
        if (options.EnableWikidata)
        {
            services.AddSingleton<IWikidataLabelProvider>(_ =>
                new WikidataLabelProvider(userAgent: options.WikidataUserAgent));
        }

        // service
        services.AddSingleton(sp => new IconclassService(
            sp.GetRequiredService<IIconclassRepository>(),
            new IconclassServiceOptions
            {
                DefaultLanguage = options.DefaultLanguage,
                FallbackLanguage = options.FallbackLanguage,
                MaxPageSize = options.MaxPageSize,
                MaxExpandedTerms = options.MaxExpandedTerms
            },
            sp.GetService<IWikidataLabelProvider>()));

        // status and initialization
        IconclassStatus status = new();
        if (!options.EnableAutoInitialization)
            status.Set(IconclassState.Ready, "Auto-initialization disabled");
        services.AddSingleton(status);
        if (options.EnableAutoInitialization)
            services.AddHostedService<IconclassInitializationService>();

        // controllers from this assembly
        services.AddControllers()
            .AddApplicationPart(typeof(IconclassController).Assembly);

        return services;
    }
}
