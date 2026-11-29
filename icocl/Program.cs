using Serilog;
using Serilog.Events;
using Spectre.Console.Cli;
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Fusi.Cli.Logging;
using Iconclass.Cli.Commands;

namespace Iconclass.Cli;

/// <summary>
/// Main program.
/// </summary>
public static class Program
{
#if DEBUG
    private static void DeleteLogs()
    {
        foreach (var path in Directory.EnumerateFiles(
            AppDomain.CurrentDomain.BaseDirectory, "icocl-log*.txt"))
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.ToString());
            }
        }
    }
#endif

    // setting the cursor throws when the output is redirected (e.g. piped
    // or in a container)
    private static void SetCursorVisible()
    {
        if (Console.IsOutputRedirected) return;
        try
        {
            Console.CursorVisible = true;
        }
        catch (IOException)
        {
            // no console
        }
    }

    /// <summary>
    /// Entry point.
    /// </summary>
    /// <param name="args">The arguments.</param>
    public static async Task<int> Main(string[] args)
    {
        LogService? logService = null;

        try
        {
#if DEBUG
            DeleteLogs();
#endif
            Console.OutputEncoding = Encoding.UTF8;

            // create and configure the LogService instance from the reusable library.
            LogServiceOptions options = new()
            {
                FilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                    "icocl-log.txt"),
                OutputTemplate = "{Timestamp:yyyy-MM-dd HH:mm:ss} " +
                    "[{Level:u3}] {SourceContext} - {Message:lj}{NewLine}{Exception}",
                FileRollingInterval = RollingInterval.Day,
                RetainedFileCountLimit = 7,
#if DEBUG
                MinimumLevel = LogEventLevel.Debug
#else
                MinimumLevel = LogEventLevel.Information
#endif
            };

            logService = new LogService(options);

            Stopwatch stopwatch = new();
            stopwatch.Start();

            CommandApp app = new();
            app.Configure(config =>
            {
                config.SetApplicationName("icocl");
                config.AddCommand<ImportCommand>("import")
                      .WithDescription("Import Iconclass data from repository files");
                config.AddCommand<ParseCommand>("parse")
                      .WithDescription("Parse an Iconclass identifier");
                config.AddCommand<LookupCommand>("lookup")
                      .WithDescription("Look up notations or keys to build an identifier");
                config.AddCommand<InfoCommand>("info")
                      .WithDescription("Show the state of an Iconclass database");
            });

            int result = await app.RunAsync(args);

            Console.ResetColor();
            SetCursorVisible();
            Console.WriteLine();
            Console.WriteLine();

            stopwatch.Stop();
            Console.WriteLine("\nTime: {0}h{1}'{2}\"",
                    stopwatch.Elapsed.Hours,
                    stopwatch.Elapsed.Minutes,
                    stopwatch.Elapsed.Seconds);

            return result;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.ToString());
            SetCursorVisible();
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine(ex.ToString());
            Console.ResetColor();
            return 2;
        }
        finally
        {
            // dispose the LogService (flushes Serilog and disables SelfLog if enabled)
            try
            {
                logService?.Dispose();
            }
            catch
            {
                // swallow to avoid masking exceptions on shutdown
            }
        }
    }
}
