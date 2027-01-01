using System.Data;
using Microsoft.EntityFrameworkCore;
using pyttogpanne_api.Models;
using pyttogpanne_api.Models.Admin;
using pyttogpanne_api.Models.Recipes;

namespace pyttogpanne_api.Infrastructure
{
    /// <summary>Seeds the settings row and the categories a recipe is filed under. Existing rows are left alone.</summary>
    public static class SeedData
    {
        private const string NpgsqlProvider = "Npgsql.EntityFrameworkCore.PostgreSQL";
        internal const long SeedLockKey = 0x5059_5454_5345_4544;

        private static readonly (string Key, int SortOrder, string Name)[] Categories =
        [
            ("frokost", 10, "Frokost"),
            ("lunsj", 20, "Lunsj"),
            ("middag", 30, "Middag"),
            ("dessert", 40, "Dessert"),
            ("snacks", 50, "Snacks"),
            ("fisk", 60, "Fisk"),
            ("kjott", 70, "Kjøtt"),
            ("vegetar", 80, "Vegetar"),
            ("bakst", 90, "Bakst")
        ];

        /// <summary>
        /// Seeds the settings row and the recipe categories under a PostgreSQL advisory lock, so replicas
        /// that start together take turns instead of one failing on a duplicate key.
        /// </summary>
        public static async Task EnsureAsync(ApplicationDbContext db, CancellationToken cancellationToken = default)
        {
            if (db.Database.ProviderName != NpgsqlProvider)
            {
                await EnsureRowsAsync(db, cancellationToken);
                return;
            }

            await db.Database.CreateExecutionStrategy().ExecuteAsync(async ct =>
            {
                db.ChangeTracker.Clear();
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
                await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({SeedLockKey})", ct);
                await EnsureRowsAsync(db, ct);
                await transaction.CommitAsync(ct);
            }, cancellationToken);
        }

        private static async Task EnsureRowsAsync(ApplicationDbContext db, CancellationToken ct)
        {
            if (await db.AppSettings.FindAsync([1], ct) == null)
            {
                db.AppSettings.Add(new AppSettings());
                await db.SaveChangesAsync(ct);
            }

            await EnsureRecipeCategoriesAsync(db, ct);
        }

        internal static async Task EnsureRecipeCategoriesAsync(ApplicationDbContext db, CancellationToken ct = default)
        {
            var existing = await db.RecipeCategories.Select(c => c.Key).ToListAsync(ct);
            var missing = Categories.Where(c => !existing.Contains(c.Key)).ToList();
            if (missing.Count == 0) return;

            foreach (var (key, sortOrder, name) in missing)
            {
                db.RecipeCategories.Add(new RecipeCategory
                {
                    Key = key,
                    Name = name,
                    SortOrder = sortOrder
                });
            }

            await db.SaveChangesAsync(ct);
        }

    }
}
