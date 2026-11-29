using Fusi.Api.DataServices;
using Iconclass.Cli.Services;
using Iconclass.PgSql;
using Spectre.Console;
using Spectre.Console.Cli;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Iconclass.Cli.Commands;

/// <summary>
/// Shows whether an Iconclass database is ready, and its metadata, without
/// changing it.
/// </summary>
internal sealed class InfoCommand : AsyncCommand<DatabaseCommandSettings>
{
    /// <summary>
    /// Executes the command.
    /// </summary>
    /// <returns>0 if ready, 3 if not.</returns>
    public override async Task<int> ExecuteAsync(CommandContext context,
        DatabaseCommandSettings settings, CancellationToken cancellationToken)
    {
        string cs = ConfigurationService.GetConnectionString(settings.Database);
        await using PgSqlIconclassRepository repository = new(cs);

        AnsiConsole.MarkupLine("[red]ICONCLASS DATABASE INFO[/]");
        AnsiConsole.MarkupLine("Store: [cyan]" +
            Markup.Escape(ConnectionStringRedactor.Redact(cs)) + "[/]");

        bool ready = await repository.IsReadyAsync(cancellationToken);
        AnsiConsole.MarkupLine(ready
            ? "State: [green]Ready[/]"
            : "State: [yellow]Not ready[/] (database not found or " +
              "incomplete)");

        if (ready)
        {
            IReadOnlyDictionary<string, string> metadata =
                await repository.GetMetadataAsync(cancellationToken);
            Table table = new();
            table.AddColumn("name");
            table.AddColumn("value");
            foreach (KeyValuePair<string, string> p in
                metadata.OrderBy(p => p.Key))
            {
                table.AddRow(Markup.Escape(p.Key), Markup.Escape(p.Value));
            }
            AnsiConsole.Write(table);
        }

        return ready ? 0 : 3;
    }
}
