using Iconclass.Api.Controllers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Events;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace Iconclass.Api;

/// <summary>
/// The Iconclass API host.
/// </summary>
public static class Program
{
    private static void ConfigureCorsServices(IServiceCollection services,
        IConfiguration config)
    {
        string[] origins = ["http://localhost:4200"];

        IConfigurationSection section = config.GetSection("AllowedOrigins");
        if (section.Exists())
        {
            origins = [.. section.AsEnumerable()
                .Where(p => !string.IsNullOrEmpty(p.Value))
                .Select(p => p.Value!)];
        }

        services.AddCors(o => o.AddPolicy("CorsPolicy", builder =>
        {
            builder.AllowAnyMethod()
                .AllowAnyHeader()
                .AllowCredentials()
                .WithOrigins(origins);
        }));
    }

    private static void ConfigureIconclassServices(IServiceCollection services,
        IConfiguration config)
    {
        IConfigurationSection section = config.GetSection("Iconclass");

        services.AddIconclassServices(options =>
        {
            options.ConnectionString = config.GetConnectionString("Iconclass");
            options.DataDirectory = section.GetValue<string>("DataDirectory");
            options.Languages = section.GetSection("Languages")
                .Get<string[]>();
            options.IncludeShakespeare = section.GetValue(
                "IncludeShakespeare", true);
            options.EnableAutoInitialization = section.GetValue(
                "EnableAutoInitialization", true);
            options.InitializationDelaySeconds = section.GetValue(
                "InitializationDelaySeconds", 0);
            options.InitializationRetryCount = section.GetValue(
                "InitializationRetryCount", 10);
            options.StopOnInitializationFailure = section.GetValue(
                "StopOnInitializationFailure", true);
            options.DefaultLanguage = section.GetValue("DefaultLanguage",
                "en")!;
            options.MaxPageSize = section.GetValue("MaxPageSize", 100);
            options.MaxExpandedTerms = section.GetValue("MaxExpandedTerms",
                10);
            options.EnableWikidata = section.GetValue("EnableWikidata", true);
            options.WikidataUserAgent = section.GetValue<string>(
                "WikidataUserAgent");
        });
    }

    /// <summary>
    /// Entry point.
    /// </summary>
    /// <param name="args">The command line arguments.</param>
    /// <returns>0 if OK, 1 on fatal error.</returns>
    public static async Task<int> Main(string[] args)
    {
        // early console logging, so that startup is always visible (e.g.
        // in Docker logs); it is replaced by the configured one later
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .WriteTo.Console()
            .CreateBootstrapLogger();

        try
        {
            Log.Information("Starting Iconclass API host");
            WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
            IConfiguration config = builder.Configuration;

            builder.Host.UseSerilog((context, services, configuration) =>
                configuration
                    .ReadFrom.Configuration(context.Configuration)
                    .ReadFrom.Services(services)
                    .Enrich.FromLogContext());

            builder.Services.AddOpenApi();
            ConfigureCorsServices(builder.Services, config);
            ConfigureIconclassServices(builder.Services, config);

            WebApplication app = builder.Build();

            app.UseForwardedHeaders(new ForwardedHeadersOptions
            {
                ForwardedHeaders = ForwardedHeaders.XForwardedFor
                    | ForwardedHeaders.XForwardedProto
            });
            app.UseCors("CorsPolicy");

            app.MapOpenApi();
            app.MapScalarApiReference(o => o.WithTitle("Iconclass API"));
            app.MapControllers();

            await app.RunAsync();
            return 0;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Iconclass API host terminated unexpectedly");
            return 1;
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }
}
