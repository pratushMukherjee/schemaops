using System.Text;
using SchemaOps.Database;
using SchemaOps.Models;

namespace SchemaOps.Services;

public class MigrationService : IDisposable
{
    private readonly MetadataDb _db;
    private readonly SqlGenerator _generator;

    public MigrationService(string dbPath = "schemaops_meta.db")
    {
        _db = new MetadataDb(dbPath);
        _generator = new SqlGenerator();
    }

    public MigrationService(MetadataDb db)
    {
        _db = db;
        _generator = new SqlGenerator();
    }

    public Migration CreateMigration(string name, string dialect, List<TableSchema> tableSchemas)
    {
        var existingMigrations = _db.GetAllMigrations();
        var nextVersion = (existingMigrations.Count + 1).ToString("D3");
        var migrationName = $"{nextVersion}_{name}";

        var upSql = GenerateUpSql(tableSchemas, dialect);
        var downSql = GenerateDownSql(tableSchemas, dialect);

        var migration = new Migration
        {
            Name = migrationName,
            Version = nextVersion,
            UpSql = upSql,
            DownSql = downSql,
            Dialect = dialect,
            Status = "pending"
        };

        _db.InsertMigration(migration);
        return migration;
    }

    public Migration? ApplyMigration(string version)
    {
        var migration = _db.GetMigrationByVersion(version);
        if (migration == null)
            return null;

        if (migration.Status == "applied")
            return migration;

        _db.UpdateMigrationStatus(version, "applied");
        migration.Status = "applied";
        migration.AppliedAt = DateTime.UtcNow;
        return migration;
    }

    public Migration? RollbackMigration(string version)
    {
        var migration = _db.GetMigrationByVersion(version);
        if (migration == null)
            return null;

        _db.UpdateMigrationStatus(version, "rolled_back");
        migration.Status = "rolled_back";
        return migration;
    }

    public List<Migration> GetMigrationStatus()
    {
        return _db.GetAllMigrations();
    }

    public List<Migration> GetPendingMigrations()
    {
        return _db.GetPendingMigrations();
    }

    private string GenerateUpSql(List<TableSchema> schemas, string dialect)
    {
        var sb = new StringBuilder();
        sb.AppendLine("-- Migration UP script");
        sb.AppendLine($"-- Generated: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC");
        sb.AppendLine($"-- Dialect: {dialect}");
        sb.AppendLine();

        foreach (var table in schemas)
        {
            sb.AppendLine(_generator.GenerateCreateTable(table, dialect));
            sb.AppendLine();
        }

        return sb.ToString();
    }

    private string GenerateDownSql(List<TableSchema> schemas, string dialect)
    {
        var sb = new StringBuilder();
        sb.AppendLine("-- Migration DOWN script");
        sb.AppendLine($"-- Generated: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC");
        sb.AppendLine($"-- Dialect: {dialect}");
        sb.AppendLine();

        // Drop in reverse order to handle FK dependencies
        foreach (var table in schemas.AsEnumerable().Reverse())
        {
            if (dialect.ToLower() == "tsql")
            {
                sb.AppendLine($"IF OBJECT_ID('[{table.SchemaName}].[{table.TableName}]', 'U') IS NOT NULL");
                sb.AppendLine($"    DROP TABLE [{table.SchemaName}].[{table.TableName}];");
            }
            else
            {
                sb.AppendLine($"DROP TABLE IF EXISTS `{table.TableName}`;");
            }
            sb.AppendLine();
        }

        return sb.ToString();
    }

    public void Dispose()
    {
        _db?.Dispose();
    }
}
