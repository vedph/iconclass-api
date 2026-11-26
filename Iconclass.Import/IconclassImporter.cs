using Iconclass.Core;
using Iconclass.Core.Data;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace Iconclass.Import;

/// <summary>
/// Imports the Iconclass data files into a repository. This is shared by
/// the CLI tool and by the API, which uses it to seed its database.
/// </summary>
public sealed class IconclassImporter
{
    private readonly IIconclassRepository _repository;
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="IconclassImporter"/>
    /// class.
    /// </summary>
    /// <param name="repository">The target repository.</param>
    /// <param name="loggerFactory">The logger factory, or null.</param>
    /// <exception cref="ArgumentNullException">repository</exception>
    public IconclassImporter(IIconclassRepository repository,
        ILoggerFactory? loggerFactory = null)
    {
        _repository = repository ??
            throw new ArgumentNullException(nameof(repository));
        _loggerFactory = loggerFactory ?? NullLoggerFactory.Instance;
        _logger = _loggerFactory.CreateLogger<IconclassImporter>();
    }

    /// <summary>
    /// Imports the data files from the specified directory, creating the
    /// target store. If the store exists, it is recreated.
    /// </summary>
    /// <param name="directory">The directory with the data files, i.e. the
    /// root of a local copy of the <c>iconclass/data</c> repository.</param>
    /// <param name="options">The import options, or null.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The imported data set.</returns>
    /// <exception cref="ArgumentNullException">directory</exception>
    public async Task<IconclassDataSet> ImportAsync(string directory,
        IconclassImportOptions? options = null,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(directory);

        Stopwatch stopwatch = Stopwatch.StartNew();
        _logger.LogInformation("Iconclass import started from {Directory}",
            directory);

        // read and build the full data set in memory
        IconclassDataReader reader = new(options,
            _loggerFactory.CreateLogger<IconclassDataReader>());
        IconclassDataSet data = reader.Read(directory);
        _logger.LogInformation("Data files read in {Elapsed}",
            stopwatch.Elapsed);
        cancel.ThrowIfCancellationRequested();

        // (re)create the store and write the data set
        _logger.LogInformation("Creating store...");
        await _repository.CreateAsync(true, cancel);

        await _repository.WriteAsync(data, new LoggerProgress(_logger),
            cancel);

        _logger.LogInformation("Iconclass import completed in {Elapsed}",
            stopwatch.Elapsed);
        return data;
    }

    // synchronous progress reporter (Progress<T> posts asynchronously,
    // which would scramble the order of log messages)
    private sealed class LoggerProgress(ILogger logger) : IProgress<string>
    {
        public void Report(string value) =>
            logger.LogInformation("{Message}", value);
    }
}
