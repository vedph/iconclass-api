using Fusi.Api.DataServices;
using Iconclass.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Iconclass.Import;

/// <summary>
/// The Iconclass data seeder, shared by the API (for its startup
/// initialization) and by the CLI tool. It imports the Iconclass data files
/// (a local copy of <c>https://github.com/iconclass/data</c>) with
/// <see cref="IconclassImporter"/>, which recreates the store.
/// </summary>
public sealed class IconclassSeeder : IDataSeeder
{
    private readonly IIconclassRepository _repository;
    private readonly string? _dataDirectory;
    private readonly IconclassImportOptions? _importOptions;
    private readonly string _store;
    private readonly ILoggerFactory _loggerFactory;

    /// <summary>
    /// Initializes a new instance of the <see cref="IconclassSeeder"/> class.
    /// </summary>
    /// <param name="repository">The repository.</param>
    /// <param name="dataDirectory">The directory with the Iconclass data
    /// files, or null when not available.</param>
    /// <param name="importOptions">The import options, or null.</param>
    /// <param name="store">The description of the target store for logs,
    /// without secrets.</param>
    /// <param name="loggerFactory">The logger factory, or null.</param>
    /// <exception cref="ArgumentNullException">repository or store</exception>
    public IconclassSeeder(IIconclassRepository repository,
        string? dataDirectory, IconclassImportOptions? importOptions,
        string store, ILoggerFactory? loggerFactory = null)
    {
        _repository = repository ??
            throw new ArgumentNullException(nameof(repository));
        _dataDirectory = string.IsNullOrWhiteSpace(dataDirectory)
            ? null : dataDirectory;
        _importOptions = importOptions;
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _loggerFactory = loggerFactory ?? NullLoggerFactory.Instance;
    }

    private string DescribeLanguages() =>
        _importOptions?.Languages?.Count > 0
            ? string.Join(", ", _importOptions.Languages)
            : "all";

    /// <summary>
    /// Describes the target store and the seed source.
    /// </summary>
    /// <returns>Description.</returns>
    public string Describe() =>
        $"{_store}; source: {_dataDirectory ?? "(no data directory)"} " +
        $"(languages: {DescribeLanguages()})";

    /// <summary>
    /// Checks whether the data are ready, i.e. the database exists and its
    /// import completed.
    /// </summary>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>Result, with the database metadata when ready.</returns>
    public async Task<DataReadiness> CheckAsync(
        CancellationToken cancel = default)
    {
        if (!await _repository.IsReadyAsync(cancel).ConfigureAwait(false))
        {
            return DataReadiness.NotReady("database not found or incomplete " +
                "(import not completed)");
        }

        IReadOnlyDictionary<string, string> metadata =
            await _repository.GetMetadataAsync(cancel).ConfigureAwait(false);
        return DataReadiness.Ready("Database ready", metadata);
    }

    /// <summary>
    /// Gets the reason why seeding is not possible, i.e. no Iconclass data
    /// files in the data directory, or null when seeding is possible.
    /// </summary>
    /// <returns>Reason or null.</returns>
    public string? GetSeedingUnavailableReason() =>
        IconclassDataReader.IsSourceDirectory(_dataDirectory)
            ? null
            : "no Iconclass data files found in data directory " +
              $"'{_dataDirectory}'. Provide the data files (a copy of " +
              "https://github.com/iconclass/data) and restart, or import " +
              "them with the icocl tool";

    /// <summary>
    /// Imports the data files, recreating the store.
    /// </summary>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The readiness of the data after seeding.</returns>
    /// <exception cref="InvalidOperationException">no data directory
    /// </exception>
    public async Task<DataReadiness> SeedAsync(
        CancellationToken cancel = default)
    {
        if (_dataDirectory == null)
        {
            throw new InvalidOperationException(
                "No Iconclass data directory configured");
        }

        IconclassImporter importer = new(_repository, _loggerFactory);
        await importer.ImportAsync(_dataDirectory, _importOptions, cancel)
            .ConfigureAwait(false);
        return await CheckAsync(cancel).ConfigureAwait(false);
    }
}
