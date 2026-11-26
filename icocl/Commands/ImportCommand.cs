using Iconclass.Cli.Services;
using Iconclass.Import;
using Iconclass.PgSql;
using Microsoft.Extensions.Logging;
using Serilog;
using Spectre.Console;
using Spectre.Console.Cli;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;

namespace Iconclass.Cli.Commands;

/// <summary>
/// Imports the Iconclass data files into a PostgreSQL database.
/// </summary>
internal sealed class ImportCommand : AsyncCommand<ImportCommandSettings>
{
    private static void ShowSettings(ImportCommandSettings settings)
    {
        AnsiConsole.MarkupLine("[red]IMPORT ICONCLASS[/]");
        AnsiConsole.MarkupLine(
            $"Input: [cyan]{Markup.Escape(settings.InputDirectory)}[/]");
        AnsiConsole.MarkupLine(
            $"Database: [cyan]{Markup.Escape(settings.Database)}[/]");
        AnsiConsole.MarkupLine("Languages: [cyan]" +
            (settings.Languages.Count == 0
                ? "all"
                : Markup.Escape(string.Join(", ", settings.Languages))) +
            "[/]");
        AnsiConsole.MarkupLine(
            $"Shakespeare: [cyan]{!settings.NoShakespeare}[/]");
        AnsiConsole.WriteLine();
    }

    /// <summary>
    /// Executes the command.
    /// </summary>
    public override async Task<int> ExecuteAsync(CommandContext context,
        ImportCommandSettings settings, CancellationToken cancellationToken)
    {
        ShowSettings(settings);

        if (!IconclassDataReader.IsSourceDirectory(settings.InputDirectory))
        {
            AnsiConsole.MarkupLine("[red]Iconclass data files not found in " +
                $"{Markup.Escape(settings.InputDirectory)}[/]");
            return 1;
        }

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

        await using PgSqlIconclassRepository repository = new(
            ConfigurationService.GetConnectionString(settings.Database),
            factory.CreateLogger<PgSqlIconclassRepository>());

        IconclassImporter importer = new(repository, factory);
        await importer.ImportAsync(settings.InputDirectory,
            new IconclassImportOptions
            {
                Languages = settings.Languages,
                IncludeShakespeare = !settings.NoShakespeare
            }, cancellationToken);

        AnsiConsole.MarkupLine("[green]Import completed.[/]");
        return 0;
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
    public List<string> Languages { get; set; } = [];

    /// <summary>
    /// True to skip the Shakespeare text-only notations.
    /// </summary>
    [CommandOption("--no-shakespeare")]
    [Description("Do not import the text-only Shakespeare scene notations")]
    [DefaultValue(false)]
    public bool NoShakespeare { get; set; }
}
