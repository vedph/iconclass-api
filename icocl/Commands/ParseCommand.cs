using Iconclass.Cli.Services;
using Iconclass.Core;
using Iconclass.PgSql;
using Spectre.Console;
using Spectre.Console.Cli;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;

namespace Iconclass.Cli.Commands;

/// <summary>
/// Parses an Iconclass identifier, showing its segments.
/// </summary>
internal sealed class ParseCommand : AsyncCommand<ParseCommandSettings>
{
    /// <summary>
    /// Executes the command.
    /// </summary>
    public override async Task<int> ExecuteAsync(CommandContext context,
        ParseCommandSettings settings, CancellationToken cancellationToken)
    {
        await using PgSqlIconclassRepository repository = new(
            ConfigurationService.GetConnectionString(settings.Database));
        using WikidataLabelProvider wikidata = new();
        IconclassService service = new(repository, null, wikidata);

        IcoParseResult result = await service.ParseAsync(settings.Id,
            settings.Language, settings.Wikidata, cancellationToken);

        if (result.Error != null)
        {
            AnsiConsole.MarkupLine($"[red]{Markup.Escape(result.Error)}[/]");
            return 1;
        }

        foreach (IcoParsedNotation notation in result.Notations)
        {
            AnsiConsole.MarkupLine(
                $"[yellow]{Markup.Escape(notation.Notation)}[/] " +
                $"({Markup.Escape(IcoNotationSyntax.Format(notation.Notation))})");
            if (notation.Error != null)
            {
                AnsiConsole.MarkupLine(
                    $"[red]{Markup.Escape(notation.Error)}[/]");
            }

            Table table = new();
            table.AddColumns("#", "Type", "Notation", "Step", "Code", "Text");
            int n = 0;
            foreach (IcoSegment s in notation.Segments)
            {
                table.AddRow(
                    (++n).ToString(System.Globalization.CultureInfo
                        .InvariantCulture),
                    s.Type + (s.IsVariant ? " (variant)" : "") +
                        (s.IsFreeValue ? " (free)" : ""),
                    Markup.Escape(s.Notation),
                    Markup.Escape(s.Step ?? ""),
                    Markup.Escape(s.Code),
                    Markup.Escape((s.Text ?? "") +
                        (s.TextLanguage != result.Language &&
                         s.TextLanguage != null
                            ? $" [{s.TextLanguage}]" : "")));
            }
            AnsiConsole.Write(table);

            if (notation.IsValid)
            {
                AnsiConsole.MarkupLine(
                    $"[green]{Markup.Escape(notation.Text ?? "")}[/]");
                AnsiConsole.MarkupLine(
                    $"Key code: [cyan]{notation.KeyCode ?? "-"}[/], " +
                    $"has children: [cyan]{notation.HasChildren}[/]");
            }
            AnsiConsole.WriteLine();
        }

        return result.IsValid ? 0 : 1;
    }
}

/// <summary>
/// Settings for <see cref="ParseCommand"/>.
/// </summary>
internal sealed class ParseCommandSettings : DatabaseCommandSettings
{
    /// <summary>
    /// The identifier to parse.
    /// </summary>
    [CommandArgument(0, "<ID>")]
    [Description("The Iconclass identifier to parse")]
    public string Id { get; set; } = "";

    /// <summary>
    /// The language.
    /// </summary>
    [CommandOption("-l|--language <LANGUAGE>")]
    [Description("The language for texts")]
    [DefaultValue("en")]
    public string Language { get; set; } = "en";

    /// <summary>
    /// True to resolve Wikidata labels.
    /// </summary>
    [CommandOption("-w|--wikidata")]
    [Description("Show Wikidata labels for (wd:Q...) values")]
    [DefaultValue(false)]
    public bool Wikidata { get; set; }
}
