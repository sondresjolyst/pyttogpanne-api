using Microsoft.EntityFrameworkCore;
using pyttogpanne_api.Infrastructure;
using Xunit;

namespace pyttogpanne_api.Tests;

[Collection("postgres")]
public class SeedConcurrencyTests(PostgresDatabase postgres)
{
    [Fact]
    public async Task Ensure_ReplicasStartingTogetherOnAnEmptyDatabase_AllSucceedAndSeedOnce()
    {
        await using var first = await postgres.NewContextAsync();
        var replicas = Enumerable.Range(0, 8).Select(_ => postgres.NewContextOn(first)).ToList();
        using var start = new Barrier(replicas.Count);

        try
        {
            await Task.WhenAll(replicas.Select(db => Task.Run(async () =>
            {
                start.SignalAndWait(TestContext.Current.CancellationToken);
                await SeedData.EnsureAsync(db, TestContext.Current.CancellationToken);
            })));
        }
        finally
        {
            foreach (var db in replicas)
                await db.DisposeAsync();
        }

        Assert.Equal(1, await first.AppSettings.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(9, await first.RecipeCategories.CountAsync(TestContext.Current.CancellationToken));
    }
}
