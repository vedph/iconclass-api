using Fusi.Cli.Config;
using Microsoft.Extensions.Configuration;
using System;
using System.Globalization;

namespace Iconclass.Cli.Services;

internal static class ConfigurationService
{
    private static IConfiguration? _configuration;

    public static IConfiguration Configuration
    {
        get
        {
            _configuration ??= new ConfigurationBuilder()
                .AddCliDefaults()
                .Build();
            return _configuration;
        }
    }

    /// <summary>
    /// Gets the connection string for the specified database, from the
    /// <c>Default</c> connection string template (with <c>{0}</c> as the
    /// database name placeholder).
    /// </summary>
    /// <param name="database">The database name.</param>
    /// <returns>Connection string.</returns>
    /// <exception cref="InvalidOperationException">no template</exception>
    public static string GetConnectionString(string database)
    {
        string template = Configuration.GetConnectionString("Default") ??
            throw new InvalidOperationException(
                "No connection string named 'Default' found");
        return string.Format(CultureInfo.InvariantCulture, template,
            database);
    }
}
