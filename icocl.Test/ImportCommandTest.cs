using Fusi.Api.DataServices;
using Iconclass.Cli.Commands;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Iconclass.Cli.Test;

public sealed class ImportCommandTest
{
    private sealed class FakeSeeder : IDataSeeder
    {
        public bool Ready { get; set; }
        public bool SeedResultReady { get; set; } = true;
        public string? Unavailable { get; set; }
        public int SeedCount { get; private set; }

        public string Describe() => "fake";

        public Task<DataReadiness> CheckAsync(CancellationToken cancel = default)
            => Task.FromResult(Ready
                ? DataReadiness.Ready("ok")
                : DataReadiness.NotReady("missing"));

        public string? GetSeedingUnavailableReason() => Unavailable;

        public Task<DataReadiness> SeedAsync(CancellationToken cancel = default)
        {
            SeedCount++;
            return Task.FromResult(SeedResultReady
                ? DataReadiness.Ready("seeded")
                : DataReadiness.NotReady("empty"));
        }
    }

    [Fact]
    public async Task RunAsync_NotReady_Seeds()
    {
        FakeSeeder seeder = new();

        (ImportOutcome outcome, _) = await ImportCommand.RunAsync(seeder,
            false, NullLogger.Instance, TestContext.Current.CancellationToken);

        Assert.Equal(ImportOutcome.Seeded, outcome);
        Assert.Equal(1, seeder.SeedCount);
    }

    [Fact]
    public async Task RunAsync_Ready_Skipped()
    {
        FakeSeeder seeder = new() { Ready = true };

        (ImportOutcome outcome, _) = await ImportCommand.RunAsync(seeder,
            false, NullLogger.Instance, TestContext.Current.CancellationToken);

        Assert.Equal(ImportOutcome.Skipped, outcome);
        Assert.Equal(0, seeder.SeedCount);
    }

    [Fact]
    public async Task RunAsync_ReadyForced_Seeds()
    {
        FakeSeeder seeder = new() { Ready = true };

        (ImportOutcome outcome, _) = await ImportCommand.RunAsync(seeder,
            true, NullLogger.Instance, TestContext.Current.CancellationToken);

        Assert.Equal(ImportOutcome.Seeded, outcome);
    }

    [Fact]
    public async Task RunAsync_Unavailable_NotSeeded()
    {
        FakeSeeder seeder = new() { Unavailable = "no files" };

        (ImportOutcome outcome, _) = await ImportCommand.RunAsync(seeder,
            true, NullLogger.Instance, TestContext.Current.CancellationToken);

        Assert.Equal(ImportOutcome.Unavailable, outcome);
        Assert.Equal(0, seeder.SeedCount);
    }

    [Fact]
    public async Task RunAsync_SeededNotReady_Throws()
    {
        FakeSeeder seeder = new() { SeedResultReady = false };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ImportCommand.RunAsync(seeder, false, NullLogger.Instance,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Settings_Defaults()
    {
        ImportCommandSettings settings = new();

        Assert.Equal("iconclass", settings.Database);
        Assert.Empty(settings.Languages);
        Assert.False(settings.NoShakespeare);
        Assert.False(settings.Force);
    }
}
