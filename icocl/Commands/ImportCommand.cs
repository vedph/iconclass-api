using Fusi.Api.DataServices;
using Iconclass.Cli.Services;
using Iconclass.Import;
using Iconclass.PgSql;
using Microsoft.Extensions.Logging;
using Serilog;
using Spectre.Console;
using Spectre.Console.Cli;
using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;

namespace Iconclass.Cli.Commands;

/// <summary>
/// The outcome of an import.
/// </summary>
internal enum ImportOutcome
{
    /// <summary>
    /// The data were already ready, and import was not forced.
    /// </summary>
    Skipped,

    /// <summary>
    /// The data were imported.
    /// </summary>
    Seeded,

    /// <summary>
    /// Import was not possible (e.g. data files not found).
    /// </summary>
    Unavailable
}

/// <summary>
/// Imports the Iconclass data files into a PostgreSQL database, using the
/// same seeder used by the API on startup (<see cref="IconclassSeeder"/>).
/// A ready database is left untouched unless <c>--force</c> is specified.
/// </summary>
internal sealed class ImportCommand : AsyncCommand<ImportCommandSettings>
{
    /// <summary>
    /// Runs the import with the specified seeder.
    /// </summary>
    /// <param name="seeder">The seeder.</param>
    /// <param name="force">True to import even when the data are ready.
    /// </param>
    /// <param name="logger">The logger.</param>
    /// <param name="cancel">The cancellation token.</param>
    /// <returns>The outcome, with the final readiness when available.
    /// </returns>
    /// <exception cref="InvalidOperationException">imported data not ready
    /// </exception>
    public static async Task<(ImportOutcome Outcome, DataReadiness? Readiness)>
        RunAsync(IDataSeeder seeder, bool force,
        Microsoft.Extensions.Logging.ILogger logger,
        CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(seeder);
        ArgumentNullException.ThrowIfNull(logger);

        logger.LogInformation("Iconclass import into {Target}",
            seeder.Describe());

        string? unavailable = seeder.GetSeedingUnavailableReason();
        if (unavailable != null)
        {
            logger.LogError("Iconclass import not possible: {Reason}",
                unavailable);
            return (ImportOutcome.Unavailable, null);
        }

        if (!force)
        {
            DataReadiness current = await seeder.CheckAsync(cancel);
            if (current.IsReady)
            {
                logger.LogInformation("Iconclass data already ready: import " +
                    "skipped");
                return (ImportOutcome.Skipped, current);
            }
            logger.LogInformation("Iconclass data not ready: {Message}",
                current.Message);
        }

        DataReadiness seeded = await seeder.SeedAsync(cancel);
        if (!seeded.IsReady)
        {
            throw new InvalidOperationException(
                "Iconclass import completed, but data are not ready: " +
                seeded.Message);
        }
        return (ImportOutcome.Seeded, seeded);
    }

    private static void ShowSettings(ImportCommandSettings settings)
    {
        AnsiConsole.MarkupLine("[red]IMPORT ICONCLASS[/]");
        AnsiConsole.MarkupLine(
            $"Input: [cyan]{Markup.Escape(settings.InputDirectory)}[/]");
        AnsiConsole.MarkupLine(
            $"Database: [cyan]{Markup.Escape(settings.Database)}[/]");
        AnsiConsole.MarkupLine("Languages: [cyan]" +
            (settings.Languages.Length == 0
                ? "all"
                : Markup.Escape(string.Join(", ", settings.Languages))) +
            "[/]");
        AnsiConsole.MarkupLine(
            $"Shakespeare: [cyan]{!settings.NoShakespeare}[/]");
        AnsiConsole.MarkupLine($"Force: [cyan]{settings.Force}[/]");
        AnsiConsole.WriteLine();
    }

    /// <summary>
    /// Executes the command.
    /// </summary>
    public override async Task<int> ExecuteAsync(CommandContext context,
        ImportCommandSettings settings, CancellationToken cancellationToken)
    {
        ShowSettings(settings);

        // log to Serilog (file) and to the console
        using ILoggerFactory factory = LoggerFactory.Create(builder =>
        {
            builder.AddSerilog(Log.Logger, dispose: false);
            builder.AddSimpleConsole(o =>
            {
                o.SingleLine = true;
                o.TimestampFormat = "HH:mm:ss ";
            });
        });

        string cs = ConfigurationService.GetConnectionString(settings.Database);
        await using PgSqlIconclassRepository repository = new(cs,
            factory.CreateLogger<PgSqlIconclassRepository>());

        IconclassSeeder seeder = new(repository, settings.InputDirectory,
            new IconclassImportOptions
            {
                Languages = settings.Languages,
                IncludeShakespeare = !settings.NoShakespeare
            },
            "PostgreSQL " + ConnectionStringRedactor.Redact(cs), factory);

        (ImportOutcome outcome, _) = await RunAsync(seeder, settings.Force,
            factory.CreateLogger<ImportCommand>(), cancellationToken);

        switch (outcome)
        {
            case ImportOutcome.Skipped:
                AnsiConsole.MarkupLine("[yellow]Iconclass data already " +
                    "ready: nothing imported. Use --force to reimport.[/]");
                return 0;
            case ImportOutcome.Unavailable:
                AnsiConsole.MarkupLine("[red]Iconclass data files not found " +
                    $"in {Markup.Escape(settings.InputDirectory)}[/]");
                return 1;
            default:
                AnsiConsole.MarkupLine("[green]Import completed.[/]");
                return 0;
        }
    }
}

/// <summary>
/// Settings for <see cref="ImportCommand"/>.
/// </summary>
internal sealed class ImportCommandSettings : DatabaseCommandSettings
{
    /// <summary>
    /// The input directory, i.e. the root of a local copy of the
    /// <c>iconclass/data</c> repository.
    /// </summary>
    [CommandArgument(0, "<INPUT_PATH>")]
    [Description("The Iconclass data directory (local copy of " +
        "https://github.com/iconclass/data)")]
    public string InputDirectory { get; set; } = "";

    /// <summary>
    /// The languages to import; all when empty.
    /// </summary>
    [CommandOption("-l|--language <LANGUAGE>")]
    [Description("The language(s) to import (BCP 47 or folder code; " +
        "repeatable). Default: all. English is always imported.")]
    public string[] Languages { get; set; } = [];

    /// <summary>
    /// True to skip the Shakespeare text-only notations.
    /// </summary>
    [CommandOption("--no-shakespeare")]
    [Description("Do not import the text-only Shakespeare scene notations")]
    [DefaultValue(false)]
    public bool NoShakespeare { get; set; }

    /// <summary>
    /// True to reimport even when the data are ready.
    /// </summary>
    [CommandOption("-f|--force")]
    [Description("Recreate and reimport the database even when it is ready")]
    [DefaultValue(false)]
    public bool Force { get; set; }
}
