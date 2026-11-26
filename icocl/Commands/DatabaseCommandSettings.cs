using Spectre.Console.Cli;
using System.ComponentModel;

namespace Iconclass.Cli.Commands;

/// <summary>
/// Base settings for commands using the Iconclass database.
/// </summary>
internal class DatabaseCommandSettings : CommandSettings
{
    /// <summary>
    /// The database name.
    /// </summary>
    [CommandOption("-d|--database <NAME>")]
    [Description("The PostgreSQL database name")]
    [DefaultValue("iconclass")]
    public string Database { get; set; } = "iconclass";
}
