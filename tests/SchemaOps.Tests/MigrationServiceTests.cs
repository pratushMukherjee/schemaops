using FluentAssertions;
using SchemaOps.Database;
using SchemaOps.Models;
using SchemaOps.Services;
using Xunit;

namespace SchemaOps.Tests;

public class MigrationServiceTests : IDisposable
{
    private readonly string _dbPath;
    private readonly MetadataDb _db;

    public MigrationServiceTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"schemaops_test_{Guid.NewGuid():N}.db");
        _db = new MetadataDb(_dbPath);
    }

    [Fact]
    public void CreateMigration_GeneratesValidUpAndDownSql()
    {
        // Arrange
        using var service = new MigrationService(_db);
        var tables = new List<TableSchema>
        {
            new()
            {
                TableName = "employees",
                SchemaName = "dbo",
                Columns = new List<ColumnDefinition>
                {
                    new() { Name = "id", DataType = "INT", IsNullable = false, IsIdentity = true, IsPrimaryKey = true },
                    new() { Name = "first_name", DataType = "NVARCHAR(100)", IsNullable = false },
                    new() { Name = "salary", DataType = "DECIMAL(10,2)", IsNullable = false }
                },
                PrimaryKeys = new List<string> { "id" },
                ForeignKeys = new List<ForeignKey>(),
                Indexes = new List<string> { "first_name" }
            }
        };

        // Act
        var migration = service.CreateMigration("create_employees", "tsql", tables);

        // Assert
        migration.Should().NotBeNull();
        migration.Name.Should().Be("001_create_employees");
        migration.Version.Should().Be("001");
        migration.Status.Should().Be("pending");
        migration.UpSql.Should().Contain("CREATE TABLE");
        migration.UpSql.Should().Contain("[employees]");
        migration.UpSql.Should().Contain("IDENTITY(1,1)");
        migration.DownSql.Should().Contain("DROP TABLE");
    }

    [Fact]
    public void ApplyMigration_UpdatesStatus()
    {
        // Arrange
        using var service = new MigrationService(_db);
        var tables = new List<TableSchema>
        {
            new()
            {
                TableName = "test_table",
                SchemaName = "dbo",
                Columns = new List<ColumnDefinition>
                {
                    new() { Name = "id", DataType = "INT", IsNullable = false, IsIdentity = true, IsPrimaryKey = true }
                },
                PrimaryKeys = new List<string> { "id" },
                ForeignKeys = new List<ForeignKey>(),
                Indexes = new List<string>()
            }
        };

        var migration = service.CreateMigration("test_apply", "tsql", tables);

        // Act
        var applied = service.ApplyMigration(migration.Version);

        // Assert
        applied.Should().NotBeNull();
        applied!.Status.Should().Be("applied");

        // Verify from DB
        var status = service.GetMigrationStatus();
        status.Should().ContainSingle(m => m.Version == migration.Version && m.Status == "applied");
    }

    [Fact]
    public void RollbackMigration_UpdatesStatus()
    {
        // Arrange
        using var service = new MigrationService(_db);
        var tables = new List<TableSchema>
        {
            new()
            {
                TableName = "rollback_table",
                SchemaName = "dbo",
                Columns = new List<ColumnDefinition>
                {
                    new() { Name = "id", DataType = "INT", IsNullable = false, IsIdentity = true, IsPrimaryKey = true }
                },
                PrimaryKeys = new List<string> { "id" },
                ForeignKeys = new List<ForeignKey>(),
                Indexes = new List<string>()
            }
        };

        var migration = service.CreateMigration("test_rollback", "tsql", tables);
        service.ApplyMigration(migration.Version);

        // Act
        var rolledBack = service.RollbackMigration(migration.Version);

        // Assert
        rolledBack.Should().NotBeNull();
        rolledBack!.Status.Should().Be("rolled_back");

        var status = service.GetMigrationStatus();
        status.Should().ContainSingle(m => m.Version == migration.Version && m.Status == "rolled_back");
    }

    [Fact]
    public void GetPendingMigrations_ReturnsOnlyPending()
    {
        // Arrange
        using var service = new MigrationService(_db);
        var tables = new List<TableSchema>
        {
            new()
            {
                TableName = "pending_table",
                SchemaName = "dbo",
                Columns = new List<ColumnDefinition>
                {
                    new() { Name = "id", DataType = "INT", IsNullable = false, IsIdentity = true, IsPrimaryKey = true }
                },
                PrimaryKeys = new List<string> { "id" },
                ForeignKeys = new List<ForeignKey>(),
                Indexes = new List<string>()
            }
        };

        var m1 = service.CreateMigration("migration_one", "tsql", tables);
        var m2 = service.CreateMigration("migration_two", "tsql", tables);
        var m3 = service.CreateMigration("migration_three", "tsql", tables);

        // Apply first migration
        service.ApplyMigration(m1.Version);

        // Act
        var pending = service.GetPendingMigrations();

        // Assert
        pending.Should().HaveCount(2);
        pending.Should().OnlyContain(m => m.Status == "pending");
        pending.Select(m => m.Version).Should().BeEquivalentTo(new[] { m2.Version, m3.Version });
    }

    public void Dispose()
    {
        _db?.Dispose();
        try { File.Delete(_dbPath); } catch { }
    }
}
