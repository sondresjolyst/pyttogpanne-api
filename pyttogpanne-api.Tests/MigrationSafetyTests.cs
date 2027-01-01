using System.Reflection;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using pyttogpanne_api.Models;
using Xunit;

namespace pyttogpanne_api.Tests;

public class MigrationSafetyTests
{
    // Every migration that shipped before deploys kept the old pod running. A migration not listed here
    // is checked, even when a late branch gives it an older timestamp.
    private static readonly HashSet<string> MigrationsBeforeRollingUpdates =
    [
        "20260918165549_InitialCreate",
        "20260918213154_RecipePhotos",
        "20260918213855_GearPhotos",
        "20260919071648_AdvertisingDisclosure",
        "20261015180307_MoveLegalPagesToAppKit",
        "20261020141942_LegalPageRevisions",
        "20261219172043_AboutPage",
        "20261228104411_AddCompanyCountry",
    ];

    // During a deploy the old pod still serves on the new schema, so a change it cannot read or write
    // breaks it. Such a change goes in two releases: expand first, then contract or backfill once no
    // running pod needs the old shape. Only that contract or backfill migration belongs here.
    private static readonly HashSet<string> AllowedContractMigrations =
    [
        // Deletes repeated renditions and swaps the image index for a unique one led by the same column.
        // The previous release catches a failed rendition write and serves a stand-in rendition or the original.
        "20270101091749_UniqueContentImageVariantWidth",
    ];

    private static List<(string Id, Migration Migration)> Migrations() =>
        typeof(ApplicationDbContext).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(Migration)) && !t.IsAbstract)
            .Select(t => (Id: t.GetCustomAttribute<MigrationAttribute>()?.Id, Type: t))
            .Where(m => m.Id is not null)
            .Select(m => (m.Id!, (Migration)Activator.CreateInstance(m.Type)!))
            .ToList();

    [Fact]
    public void Scan_FindsEveryMigrationBeforeRollingUpdates()
    {
        var ids = Migrations().Select(m => m.Id).ToHashSet();

        Assert.NotEmpty(MigrationsBeforeRollingUpdates);
        Assert.Subset(ids, MigrationsBeforeRollingUpdates);
    }

    [Fact]
    public void NewMigrations_KeepTheSchemaUsableForThePreviousRelease()
    {
        var offending = Migrations()
            .Where(m => !MigrationsBeforeRollingUpdates.Contains(m.Id) && !AllowedContractMigrations.Contains(m.Id))
            .SelectMany(m => m.Migration.UpOperations.Where(Breaks).Select(op => $"{m.Id}: {op.GetType().Name}"))
            .ToList();

        Assert.Empty(offending);
    }

    public static TheoryData<string, MigrationOperation, bool> Cases() => new()
    {
        { "drop table", new DropTableOperation { Name = "T" }, true },
        { "drop column", new DropColumnOperation { Name = "C", Table = "T" }, true },
        { "drop index", new DropIndexOperation { Name = "IX", Table = "T" }, true },
        { "drop primary key", new DropPrimaryKeyOperation { Name = "PK", Table = "T" }, true },
        { "drop unique constraint", new DropUniqueConstraintOperation { Name = "AK", Table = "T" }, true },
        { "rename table", new RenameTableOperation { Name = "T", NewName = "U" }, true },
        { "rename column", new RenameColumnOperation { Name = "C", Table = "T", NewName = "D" }, true },
        { "rename index", new RenameIndexOperation { Name = "IX", Table = "T", NewName = "IX2" }, true },
        { "add check constraint", new AddCheckConstraintOperation { Name = "CK", Table = "T", Sql = "x > 0" }, true },
        { "sql", new SqlOperation { Sql = "UPDATE t SET x = 1" }, true },
        { "not null add without default", new AddColumnOperation { Name = "C", Table = "T", ClrType = typeof(string), IsNullable = false }, true },
        { "not null add with default", new AddColumnOperation { Name = "C", Table = "T", ClrType = typeof(string), IsNullable = false, DefaultValue = "" }, false },
        { "nullable add", new AddColumnOperation { Name = "C", Table = "T", ClrType = typeof(string), IsNullable = true }, false },
        { "alter to not null", Alter(old => old.IsNullable = true, alter => alter.IsNullable = false), true },
        { "alter removes default", Alter(old => old.DefaultValue = "", _ => { }), true },
        { "alter removes default sql", Alter(old => old.DefaultValueSql = "now()", _ => { }), true },
        { "alter changes column type", Alter(old => old.ColumnType = "text", alter => alter.ColumnType = "integer"), true },
        { "alter changes clr type", Alter(_ => { }, alter => alter.ClrType = typeof(int)), true },
        { "alter shrinks max length", Alter(old => old.MaxLength = 200, alter => alter.MaxLength = 100), true },
        { "alter grows max length", Alter(old => old.MaxLength = 100, alter => alter.MaxLength = 200), false },
        { "alter sets a column type the old column left unset", Alter(_ => { }, alter => alter.ColumnType = "text"), false },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Breaks_FlagsOnlyChangesThePreviousReleaseCannotRunOn(string name, MigrationOperation operation, bool expected)
    {
        Assert.True(expected == Breaks(operation), name);
    }

    private static AlterColumnOperation Alter(Action<ColumnOperation> old, Action<AlterColumnOperation> alter)
    {
        var oldColumn = new AddColumnOperation { Name = "C", Table = "T", ClrType = typeof(string), IsNullable = false };
        old(oldColumn);
        var operation = new AlterColumnOperation
        {
            Name = "C",
            Table = "T",
            ClrType = typeof(string),
            IsNullable = oldColumn.IsNullable,
            OldColumn = oldColumn,
        };
        alter(operation);
        return operation;
    }

    private static bool Breaks(MigrationOperation operation) => operation switch
    {
        DropTableOperation or DropColumnOperation or RenameTableOperation or RenameColumnOperation
            or RenameIndexOperation or DropIndexOperation or DropPrimaryKeyOperation
            or DropUniqueConstraintOperation or AddCheckConstraintOperation or SqlOperation => true,
        AddColumnOperation add => !add.IsNullable && add.DefaultValue is null && add.DefaultValueSql is null && add.ComputedColumnSql is null,
        AlterColumnOperation alter => Narrows(alter, alter.OldColumn),
        _ => false
    };

    private static bool Narrows(AlterColumnOperation alter, ColumnOperation old) =>
        (old.IsNullable && !alter.IsNullable)
        || (!alter.IsNullable && old.DefaultValue is not null && alter.DefaultValue is null)
        || (!alter.IsNullable && old.DefaultValueSql is not null && alter.DefaultValueSql is null)
        || (old.ClrType is not null && alter.ClrType is not null && alter.ClrType != old.ClrType)
        || (old.ColumnType is not null && alter.ColumnType is not null && alter.ColumnType != old.ColumnType)
        || (alter.MaxLength is { } max && (old.MaxLength is not { } oldMax || max < oldMax));
}
