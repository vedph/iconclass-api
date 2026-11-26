using Iconclass.Core;
using System;
using System.Collections.Generic;

namespace Iconclass.Api.Controllers;

/// <summary>
/// Options for the Iconclass API services, as configured via
/// <see cref="IconclassServiceExtensions.AddIconclassServices"/>.
/// </summary>
public class IconclassServicesOptions
{
    /// <summary>
    /// The PostgreSQL connection string, including the database name
    /// (e.g. <c>Host=localhost;Username=postgres;Password=postgres;
    /// Database=iconclass</c>). Required unless a
    /// <see cref="RepositoryFactory"/> is set.
    /// </summary>
    public string? ConnectionString { get; set; }

    /// <summary>
    /// An optional factory for a custom repository, replacing the default
    /// PostgreSQL one.
    /// </summary>
    public Func<IServiceProvider, IIconclassRepository>? RepositoryFactory
    {
        get; set;
    }

    /// <summary>
    /// True to check the database on startup, and seed it from
    /// <see cref="DataDirectory"/> when it is missing or incomplete
    /// (default: true). When false, the database is assumed to be ready.
    /// </summary>
    public bool EnableAutoInitialization { get; set; } = true;

    /// <summary>
    /// The directory with the Iconclass data files to seed the database
    /// from, i.e. a local copy of <c>https://github.com/iconclass/data</c>.
    /// When null or not containing data files, no seeding occurs.
    /// </summary>
    public string? DataDirectory { get; set; }

    /// <summary>
    /// The languages to import when seeding (BCP 47 or folder codes); null
    /// or empty for all. English is always imported.
    /// </summary>
    public IList<string>? Languages { get; set; }

    /// <summary>
    /// True to import the text-only Shakespeare scene notations when
    /// seeding (default: true).
    /// </summary>
    public bool IncludeShakespeare { get; set; } = true;

    /// <summary>
    /// The delay in seconds before initialization starts (default: 0),
    /// e.g. to let a database container start.
    /// </summary>
    public int InitializationDelaySeconds { get; set; }

    /// <summary>
    /// The number of attempts to connect to the database on startup
    /// (default: 10).
    /// </summary>
    public int InitializationRetryCount { get; set; } = 10;

    /// <summary>
    /// The delay in seconds between connection attempts (default: 3).
    /// </summary>
    public int InitializationRetryDelaySeconds { get; set; } = 3;

    /// <summary>
    /// True to stop the application when initialization fails (default:
    /// true).
    /// </summary>
    public bool StopOnInitializationFailure { get; set; } = true;

    /// <summary>
    /// The default language (default: <c>en</c>).
    /// </summary>
    public string DefaultLanguage { get; set; } = "en";

    /// <summary>
    /// The fallback language for missing texts (default: <c>en</c>); null
    /// to disable.
    /// </summary>
    public string? FallbackLanguage { get; set; } = "en";

    /// <summary>
    /// The maximum page size for lookups (default: 100).
    /// </summary>
    public int MaxPageSize { get; set; } = 100;

    /// <summary>
    /// The maximum number of thesaurus keywords searched when a lookup is
    /// extended via keyword references (default: 10).
    /// </summary>
    public int MaxExpandedTerms { get; set; } = 10;

    /// <summary>
    /// True to allow clients to request Wikidata labels (parameter
    /// <c>wikidata</c>), fetched from the Wikidata API (default: true).
    /// When false, the parameter is ignored.
    /// </summary>
    public bool EnableWikidata { get; set; } = true;

    /// <summary>
    /// The user agent for Wikidata requests, or null for the default.
    /// Wikimedia asks automated clients to use a descriptive user agent.
    /// </summary>
    public string? WikidataUserAgent { get; set; }
}
