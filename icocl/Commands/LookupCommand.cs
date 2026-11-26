using Fusi.Tools.Data;
using Iconclass.Cli.Services;
using Iconclass.Core;
using Iconclass.PgSql;
using Spectre.Console;
using Spectre.Console.Cli;
using System.ComponentModel;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace Iconclass.Cli.Commands;

/// <summary>
/// Looks up the notations or keys which can be appended to an identifier,
/// like the builder does.
/// </summary>
internal sealed class LookupCommand : AsyncCommand<LookupCommandSettings>
{
    /// <summary>
    /// Executes the command.
    /// </summary>
    public override async Task<int> ExecuteAsync(CommandContext context,
        LookupCommandSettings settings, CancellationToken cancellationToken)
    {
        await using PgSqlIconclassRepository repository = new(
            ConfigurationService.GetConnectionString(settings.Database));
        using WikidataLabelProvider wikidata = new();
        IconclassService service = new(repository, null, wikidata);

        DataPage<IcoLookupEntry>? page = await service.LookupAsync(
            new IcoLookupRequest
            {
                Id = settings.Id,
                Text = settings.Text,
                Type = settings.Keys ? IcoLookupType.Key : IcoLookupType.Notation,
                Language = settings.Language,
                DirectOnly = settings.DirectOnly ? true : null,
                Sort = settings.Relevance
                    ? IcoLookupSort.Relevance : IcoLookupSort.Hierarchy,
                ExpandRefs = settings.Expand,
                ResolveWikidata = settings.Wikidata,
                PageNumber = settings.PageNumber,
                PageSize = settings.PageSize
            }, cancellationToken);

        if (page == null)
        {
            AnsiConsole.MarkupLine("[red]Invalid identifier[/]");
            return 1;
        }

        Table table = new();
        table.AddColumns("Notation", "Type", "Dist", "Score", "Children",
            "Keys", "Text");
        foreach (IcoLookupEntry e in page.Items)
        {
            table.AddRow(Markup.Escape(e.Notation), e.Type.ToString(),
                e.Distance.ToString(CultureInfo.InvariantCulture),
                e.Score?.ToString("0.00", CultureInfo.InvariantCulture) ?? "",
                e.ChildCount.ToString(CultureInfo.InvariantCulture),
                e.HasKeys ? "Y" : "", Markup.Escape(e.Text ?? ""));
        }
        AnsiConsole.Write(table);
        if (page.Items.Count > 0 && page.Items[0].ExpandedTerms != null)
        {
            AnsiConsole.MarkupLine("Expanded via thesaurus to: [cyan]" +
                Markup.Escape(string.Join(", ", page.Items[0].ExpandedTerms!))
                + "[/]");
        }
        AnsiConsole.MarkupLine($"Page [cyan]{page.PageNumber}[/] of " +
            $"[cyan]{page.PageCount}[/] ([cyan]{page.Total}[/] entries)");
        return 0;
    }
}

/// <summary>
/// Settings for <see cref="LookupCommand"/>.
/// </summary>
internal sealed class LookupCommandSettings : DatabaseCommandSettings
{
    /// <summary>
    /// The identifier built up to now.
    /// </summary>
    [CommandArgument(0, "[ID]")]
    [Description("The identifier built up to now (empty for roots/all)")]
    public string? Id { get; set; }

    /// <summary>
    /// The text filter.
    /// </summary>
    [CommandOption("-t|--text <TEXT>")]
    [Description("The portion of label to find")]
    public string? Text { get; set; }

    /// <summary>
    /// True to look up keys.
    /// </summary>
    [CommandOption("-k|--keys")]
    [Description("Look up keys rather than notations")]
    [DefaultValue(false)]
    public bool Keys { get; set; }

    /// <summary>
    /// True for direct children only.
    /// </summary>
    [CommandOption("-c|--children")]
    [Description("Direct children only")]
    [DefaultValue(false)]
    public bool DirectOnly { get; set; }

    /// <summary>
    /// True to sort by relevance.
    /// </summary>
    [CommandOption("-r|--relevance")]
    [Description("Sort by relevance rather than by hierarchy")]
    [DefaultValue(false)]
    public bool Relevance { get; set; }

    /// <summary>
    /// True to extend the search via the keyword thesaurus.
    /// </summary>
    [CommandOption("-x|--expand")]
    [Description("Extend the search via keyword references when nothing " +
        "is found")]
    [DefaultValue(false)]
    public bool Expand { get; set; }

    /// <summary>
    /// True to resolve Wikidata labels.
    /// </summary>
    [CommandOption("-w|--wikidata")]
    [Description("Show Wikidata labels for (wd:Q...) values")]
    [DefaultValue(false)]
    public bool Wikidata { get; set; }

    /// <summary>
    /// The language.
    /// </summary>
    [CommandOption("-l|--language <LANGUAGE>")]
    [Description("The language for texts")]
    [DefaultValue("en")]
    public string Language { get; set; } = "en";

    /// <summary>
    /// The page number.
    /// </summary>
    [CommandOption("-p|--page <NUMBER>")]
    [DefaultValue(1)]
    public int PageNumber { get; set; } = 1;

    /// <summary>
    /// The page size.
    /// </summary>
    [CommandOption("-s|--size <SIZE>")]
    [DefaultValue(20)]
    public int PageSize { get; set; } = 20;
}
