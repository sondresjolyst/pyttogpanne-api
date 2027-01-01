using System.Reflection;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using pyttogpanne_api.Models;
using Xunit;

namespace pyttogpanne_api.Tests;

public class MigrationSafetyTests
{
    private const string NewestBeforeRollingUpdates = "20261228104411_AddCompanyCountry";

    // During a deploy the old pod still serves on the new schema, so a change it cannot read or write
    // breaks it. Such a change goes in two releases: expand first, then contract or backfill once no
    // running pod needs the old shape. Only that contract or backfill migration belongs here.
    private static readonly HashSet<string> AllowedContractMigrations = [];

    private static List<(string Id, Migration Migration)> Migrations() =>
        typeof(ApplicationDbContext).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(Migration)) && !t.IsAbstract)
            .Select(t => (Id: t.GetCustomAttribute<MigrationAttribute>()?.Id, Type: t))
            .Where(m => m.Id is not null)
            .Select(m => (m.Id!, (Migration)Activator.CreateInstance(m.Type)!))
            .ToList();

    [Fact]
    public void Scan_FindsTheBaselineMigration()
    {
        var ids = Migrations().Select(m => m.Id).ToList();

        Assert.NotEmpty(ids);
        Assert.Contains(NewestBeforeRollingUpdates, ids);
    }

    [Fact]
    public void NewMigrations_KeepTheSchemaUsableForThePreviousRelease()
    {
        var offending = Migrations()
            .Where(m => string.CompareOrdinal(m.Id, NewestBeforeRollingUpdates) > 0 && !AllowedContractMigrations.Contains(m.Id))
            .SelectMany(m => m.Migration.UpOperations.Where(Breaks).Select(op => $"{m.Id}: {op.GetType().Name}"))
            .ToList();

        Assert.Empty(offending);
    }

    private static bool Breaks(MigrationOperation operation) => operation switch
    {
        DropTableOperation or DropColumnOperation or RenameTableOperation or RenameColumnOperation
            or RenameIndexOperation or DropIndexOperation or DropPrimaryKeyOperation
            or DropUniqueConstraintOperation or AddCheckConstraintOperation or SqlOperation => true,
        AddColumnOperation add => !add.IsNullable && add.DefaultValue is null && add.DefaultValueSql is null && add.ComputedColumnSql is null,
        AlterColumnOperation alter => (alter.OldColumn.IsNullable && !alter.IsNullable)
            || alter.ClrType != alter.OldColumn.ClrType
            || alter.ColumnType != alter.OldColumn.ColumnType
            || (alter.MaxLength is { } max && (alter.OldColumn.MaxLength is not { } oldMax || max < oldMax)),
        _ => false
    };
}
