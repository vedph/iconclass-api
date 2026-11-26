using Iconclass.Core;
using Iconclass.Import;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Iconclass.Api.Controllers;

/// <summary>
/// Background service initializing the Iconclass database on startup: when
/// the database is missing or incomplete, and data files are available, it
/// creates and seeds it. All the steps are logged, so that they can be
/// inspected in the console output (e.g. in Docker logs). While this runs,
/// the API endpoints return 503.
/// </summary>
public sealed class IconclassInitializationService : BackgroundService
{
    private readonly IIconclassRepository _repository;
    private readonly IconclassServicesOptions _options;
    private readonly IconclassStatus _status;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<IconclassInitializationService> _logger;
    private readonly IHostApplicationLifetime _lifetime;

    /// <summary>
    /// Initializes a new instance of the
    /// <see cref="IconclassInitializationService"/> class.
    /// </summary>
    /// <param name="repository">The repository.</param>
    /// <param name="options">The options.</param>
    /// <param name="status">The shared status.</param>
    /// <param name="loggerFactory">The logger factory.</param>
    /// <param name="lifetime">The application lifetime.</param>
    public IconclassInitializationService(IIconclassRepository repository,
        IconclassServicesOptions options, IconclassStatus status,
        ILoggerFactory loggerFactory, IHostApplicationLifetime lifetime)
    {
        _repository = repository ??
            throw new ArgumentNullException(nameof(repository));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _status = status ?? throw new ArgumentNullException(nameof(status));
        _loggerFactory = loggerFactory ??
            throw new ArgumentNullException(nameof(loggerFactory));
        _logger = loggerFactory.CreateLogger<IconclassInitializationService>();
        _lifetime = lifetime ?? throw new ArgumentNullException(nameof(lifetime));
    }

    private static bool IsTransient(Exception ex) =>
        ex is NpgsqlException { IsTransient: true } or SocketException or
        TimeoutException ||
        (ex.InnerException != null && IsTransient(ex.InnerException));

    private async Task<bool> CheckReadyWithRetriesAsync(CancellationToken stop)
    {
        int attempts = Math.Max(1, _options.InitializationRetryCount);
        for (int i = 1; ; i++)
        {
            try
            {
                return await _repository.IsReadyAsync(stop);
            }
            catch (Exception ex) when (IsTransient(ex) && i < attempts)
            {
                _logger.LogWarning("Iconclass: database not reachable " +
                    "(attempt {Attempt}/{Attempts}): {Error}. Retrying in " +
                    "{Delay}s...", i, attempts, ex.Message,
                    _options.InitializationRetryDelaySeconds);
                await Task.Delay(TimeSpan.FromSeconds(
                    _options.InitializationRetryDelaySeconds), stop);
            }
        }
    }

    private static string FormatMetadata(
        IReadOnlyDictionary<string, string> metadata) =>
        string.Join(", ", metadata.Select(p => $"{p.Key}={p.Value}"));

    /// <summary>
    /// Executes the initialization.
    /// </summary>
    /// <param name="stoppingToken">The cancellation token.</param>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            _logger.LogInformation("Iconclass: initialization started");

            if (_options.InitializationDelaySeconds > 0)
            {
                _logger.LogInformation("Iconclass: waiting {Delay}s before " +
                    "initialization...", _options.InitializationDelaySeconds);
                await Task.Delay(TimeSpan.FromSeconds(
                    _options.InitializationDelaySeconds), stoppingToken);
            }

            _logger.LogInformation("Iconclass: checking database...");
            if (await CheckReadyWithRetriesAsync(stoppingToken))
            {
                IReadOnlyDictionary<string, string> meta =
                    await _repository.GetMetadataAsync(stoppingToken);
                _logger.LogInformation("Iconclass: database ready ({Meta})",
                    FormatMetadata(meta));
                _status.Set(IconclassState.Ready, "Database ready", meta);
                return;
            }

            // not ready: seed if data files are available
            if (!IconclassDataReader.IsSourceDirectory(_options.DataDirectory))
            {
                string message = "Database not found or incomplete, and no " +
                    "Iconclass data files found in data directory " +
                    $"'{_options.DataDirectory}': endpoints will return 503. " +
                    "Provide the data files (a copy of " +
                    "https://github.com/iconclass/data) and restart, or " +
                    "import them with the icocl tool.";
                _logger.LogWarning("Iconclass: {Message}", message);
                _status.Set(IconclassState.Unavailable, message);
                return;
            }

            _logger.LogInformation("Iconclass: database not found or " +
                "incomplete: seeding from {Directory} (languages: {Languages})",
                _options.DataDirectory,
                _options.Languages?.Count > 0
                    ? string.Join(", ", _options.Languages) : "all");
            _status.Set(IconclassState.Seeding,
                $"Seeding from {_options.DataDirectory}");

            Stopwatch stopwatch = Stopwatch.StartNew();
            IconclassImporter importer = new(_repository, _loggerFactory);
            await importer.ImportAsync(_options.DataDirectory!,
                new IconclassImportOptions
                {
                    Languages = _options.Languages,
                    IncludeShakespeare = _options.IncludeShakespeare
                }, stoppingToken);

            IReadOnlyDictionary<string, string> metadata =
                await _repository.GetMetadataAsync(stoppingToken);
            _logger.LogInformation("Iconclass: seeding completed in " +
                "{Elapsed}; database ready ({Meta})", stopwatch.Elapsed,
                FormatMetadata(metadata));
            _status.Set(IconclassState.Ready, "Database seeded", metadata);
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Iconclass: initialization cancelled");
            _status.Set(IconclassState.Failed, "Initialization cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Iconclass: initialization failed");
            _status.Set(IconclassState.Failed,
                $"Initialization failed: {ex.Message}");
            if (_options.StopOnInitializationFailure)
            {
                _logger.LogCritical("Iconclass: stopping the application");
                _lifetime.StopApplication();
            }
        }
    }
}
