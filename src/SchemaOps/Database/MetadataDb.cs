using Microsoft.Data.Sqlite;
using SchemaOps.Models;

namespace SchemaOps.Database;

public class MetadataDb : IDisposable
{
    private readonly SqliteConnection _connection;

    public MetadataDb(string dbPath = "schemaops_meta.db")
    {
        _connection = new SqliteConnection($"Data Source={dbPath}");
        _connection.Open();
        EnsureSchema();
    }

    private void EnsureSchema()
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = @"
            CREATE TABLE IF NOT EXISTS migrations (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                name TEXT NOT NULL,
                version TEXT NOT NULL UNIQUE,
                up_sql TEXT NOT NULL,
                down_sql TEXT NOT NULL,
                dialect TEXT NOT NULL DEFAULT 'tsql',
                applied_at DATETIME,
                status TEXT NOT NULL DEFAULT 'pending'
            );";
        cmd.ExecuteNonQuery();
    }

    public void InsertMigration(Migration migration)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO migrations (name, version, up_sql, down_sql, dialect, applied_at, status)
            VALUES (@name, @version, @upSql, @downSql, @dialect, @appliedAt, @status);";
        cmd.Parameters.AddWithValue("@name", migration.Name);
        cmd.Parameters.AddWithValue("@version", migration.Version);
        cmd.Parameters.AddWithValue("@upSql", migration.UpSql);
        cmd.Parameters.AddWithValue("@downSql", migration.DownSql);
        cmd.Parameters.AddWithValue("@dialect", migration.Dialect);
        cmd.Parameters.AddWithValue("@appliedAt", migration.AppliedAt == default ? (object)DBNull.Value : migration.AppliedAt.ToString("o"));
        cmd.Parameters.AddWithValue("@status", migration.Status);
        cmd.ExecuteNonQuery();

        using var idCmd = _connection.CreateCommand();
        idCmd.CommandText = "SELECT last_insert_rowid();";
        migration.Id = Convert.ToInt32(idCmd.ExecuteScalar());
    }

    public void UpdateMigrationStatus(string version, string status)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = @"
            UPDATE migrations
            SET status = @status, applied_at = @appliedAt
            WHERE version = @version;";
        cmd.Parameters.AddWithValue("@status", status);
        cmd.Parameters.AddWithValue("@appliedAt", status == "applied" ? DateTime.UtcNow.ToString("o") : (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@version", version);
        cmd.ExecuteNonQuery();
    }

    public List<Migration> GetAllMigrations()
    {
        var migrations = new List<Migration>();
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "SELECT id, name, version, up_sql, down_sql, dialect, applied_at, status FROM migrations ORDER BY version;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            migrations.Add(ReadMigration(reader));
        }
        return migrations;
    }

    public List<Migration> GetPendingMigrations()
    {
        var migrations = new List<Migration>();
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "SELECT id, name, version, up_sql, down_sql, dialect, applied_at, status FROM migrations WHERE status = 'pending' ORDER BY version;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            migrations.Add(ReadMigration(reader));
        }
        return migrations;
    }

    public Migration? GetMigrationByVersion(string version)
    {
        using var cmd = _connection.CreateCommand();
        cmd.CommandText = "SELECT id, name, version, up_sql, down_sql, dialect, applied_at, status FROM migrations WHERE version = @version;";
        cmd.Parameters.AddWithValue("@version", version);
        using var reader = cmd.ExecuteReader();
        if (reader.Read())
        {
            return ReadMigration(reader);
        }
        return null;
    }

    private static Migration ReadMigration(SqliteDataReader reader)
    {
        return new Migration
        {
            Id = reader.GetInt32(0),
            Name = reader.GetString(1),
            Version = reader.GetString(2),
            UpSql = reader.GetString(3),
            DownSql = reader.GetString(4),
            Dialect = reader.GetString(5),
            AppliedAt = reader.IsDBNull(6) ? default : DateTime.Parse(reader.GetString(6)),
            Status = reader.GetString(7)
        };
    }

    public void Dispose()
    {
        _connection?.Dispose();
    }
}
