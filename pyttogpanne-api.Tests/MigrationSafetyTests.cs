using System.Reflection;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using pyttogpanne_api.Models;
using Xunit;

namespace pyttogpanne_api.Tests;

public class MigrationSafetyTests
{
    private const string NewestBeforeRollingUpdates = "20261228104411_AddCompanyCountry";

    // During a deploy the old pod still serves on the new schema, so a drop or rename breaks it.
    // Remove a column or table in two releases: stop using it in one, drop it in the next, and list
    // that second migration here.
    private static readonly HashSet<string> AllowedContractMigrations = [];

    [Fact]
    public void NewMigrations_NeitherDropNorRenameTablesOrColumns()
    {
        var offending = typeof(ApplicationDbContext).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(Migration)) && !t.IsAbstract)
            .Select(t => (Type: t, Id: t.GetCustomAttribute<MigrationAttribute>()?.Id))
            .Where(m => m.Id is not null
                && string.CompareOrdinal(m.Id, NewestBeforeRollingUpdates) > 0
                && !AllowedContractMigrations.Contains(m.Id))
            .SelectMany(m => ((Migration)Activator.CreateInstance(m.Type)!).UpOperations
                .Where(op => op is DropTableOperation or DropColumnOperation or RenameTableOperation or RenameColumnOperation)
                .Select(op => $"{m.Id}: {op.GetType().Name}"))
            .ToList();

        Assert.Empty(offending);
    }
}
