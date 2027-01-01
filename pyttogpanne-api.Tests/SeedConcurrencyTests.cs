using Microsoft.EntityFrameworkCore;
using pyttogpanne_api.Infrastructure;
using Xunit;

namespace pyttogpanne_api.Tests;

[Collection("postgres")]
public class SeedConcurrencyTests(PostgresDatabase postgres)
{
    [Fact]
    public async Task Ensure_WaitsWhileAnotherReplicaHoldsTheSeedLock()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var check = await postgres.NewContextAsync();
        await using var holder = postgres.NewContextOn(check);
        await using var seeder = postgres.NewContextOn(check);

        await using var held = await holder.Database.BeginTransactionAsync(ct);
        await holder.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({SeedData.SeedLockKey})", ct);

        var seed = SeedData.EnsureAsync(seeder, ct);
        await Task.Delay(500, ct);
        Assert.False(seed.IsCompleted);

        await held.CommitAsync(ct);
        await seed.WaitAsync(TimeSpan.FromSeconds(10), ct);

        Assert.Equal(1, await check.AppSettings.CountAsync(ct));
        Assert.Equal(9, await check.RecipeCategories.CountAsync(ct));
    }

    [Fact]
    public async Task Ensure_ReplicasStartingTogetherOnAnUnseededDatabase_AllSucceedAndSeedOnce()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var first = await postgres.NewContextAsync();
        var replicas = Enumerable.Range(0, 8).Select(_ => postgres.NewContextOn(first)).ToList();
        using var start = new Barrier(replicas.Count);

        try
        {
            await Task.WhenAll(replicas.Select(db => Task.Run(async () =>
            {
                start.SignalAndWait(ct);
                await SeedData.EnsureAsync(db, ct);
            }, ct)));
        }
        finally
        {
            foreach (var db in replicas)
                await db.DisposeAsync();
        }

        Assert.Equal(1, await first.AppSettings.CountAsync(ct));
        Assert.Equal(9, await first.RecipeCategories.CountAsync(ct));
    }
}
