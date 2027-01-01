using Microsoft.EntityFrameworkCore;
using pyttogpanne_api.Infrastructure;
using pyttogpanne_api.Models;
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
        var seederName = $"seed-{Guid.NewGuid():N}";
        await using var seeder = postgres.NewContextOn(check, seederName);

        await using var held = await holder.Database.BeginTransactionAsync(ct);
        await holder.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({SeedData.SeedLockKey})", ct);

        var seed = SeedData.EnsureAsync(seeder, ct);
        await WaitForLockWaitAsync(check, seederName, seed, ct);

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

    private static async Task WaitForLockWaitAsync(ApplicationDbContext db, string applicationName, Task seed, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            Assert.False(seed.IsCompleted, "The seed finished while another connection held the seed lock.");
            var waiting = await db.Database
                .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE application_name = {applicationName} AND wait_event_type = 'Lock'")
                .SingleAsync(ct);
            if (waiting == 1)
                return;
            await Task.Delay(20, ct);
        }
        Assert.Fail("The seed never waited on the seed lock.");
    }
}
