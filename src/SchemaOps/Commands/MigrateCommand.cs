using System.CommandLine;
using System.Text.Json;
using SchemaOps.Models;
using SchemaOps.Services;

namespace SchemaOps.Commands;

public static class MigrateCommand
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static Command Build()
    {
        var migrateCommand = new Command("migrate", "Manage database schema migrations");

        migrateCommand.AddCommand(BuildCreateCommand());
        migrateCommand.AddCommand(BuildUpCommand());
        migrateCommand.AddCommand(BuildDownCommand());
        migrateCommand.AddCommand(BuildStatusCommand());

        return migrateCommand;
    }

    private static Command BuildCreateCommand()
    {
        var nameOption = new Option<string>("--name", "Migration name") { IsRequired = true };
        var dialectOption = new Option<string>("--dialect", () => "tsql", "SQL dialect (tsql or mysql)");
        var schemaOption = new Option<string>("--schema", "Path to schema JSON file") { IsRequired = true };

        var createCommand = new Command("create", "Create a new migration from a schema JSON file")
        {
            nameOption, dialectOption, schemaOption
        };

        createCommand.SetHandler(async (name, dialect, schemaPath) =>
        {
            if (!File.Exists(schemaPath))
            {
                Console.Error.WriteLine($"Error: Schema file not found: {schemaPath}");
                return;
            }

            var json = await File.ReadAllTextAsync(schemaPath);
            var schemaDoc = JsonSerializer.Deserialize<SchemaDocument>(json, JsonOptions);
            if (schemaDoc?.Tables == null || schemaDoc.Tables.Count == 0)
            {
                Console.Error.WriteLine("Error: No tables found in schema file.");
                return;
            }

            using var service = new MigrationService();
            var migration = service.CreateMigration(name, dialect, schemaDoc.Tables);

            Console.WriteLine($"Migration created: {migration.Name}");
            Console.WriteLine($"Version: {migration.Version}");
            Console.WriteLine($"Dialect: {migration.Dialect}");
            Console.WriteLine($"Status: {migration.Status}");
            Console.WriteLine();
            Console.WriteLine("--- UP SQL ---");
            Console.WriteLine(migration.UpSql);
            Console.WriteLine("--- DOWN SQL ---");
            Console.WriteLine(migration.DownSql);
        }, nameOption, dialectOption, schemaOption);

        return createCommand;
    }

    private static Command BuildUpCommand()
    {
        var versionOption = new Option<string?>("--version", "Specific migration version to apply");

        var upCommand = new Command("up", "Apply pending migrations")
        {
            versionOption
        };

        upCommand.SetHandler((version) =>
        {
            using var service = new MigrationService();

            if (version != null)
            {
                var migration = service.ApplyMigration(version);
                if (migration == null)
                {
                    Console.Error.WriteLine($"Error: Migration version {version} not found.");
                    return;
                }
                Console.WriteLine($"Applied migration: {migration.Name} (v{migration.Version})");
                Console.WriteLine(migration.UpSql);
            }
            else
            {
                var pending = service.GetPendingMigrations();
                if (pending.Count == 0)
                {
                    Console.WriteLine("No pending migrations.");
                    return;
                }

                foreach (var m in pending)
                {
                    var applied = service.ApplyMigration(m.Version);
                    Console.WriteLine($"Applied: {applied?.Name} (v{applied?.Version})");
                }
                Console.WriteLine($"Applied {pending.Count} migration(s).");
            }
        }, versionOption);

        return upCommand;
    }

    private static Command BuildDownCommand()
    {
        var versionOption = new Option<string>("--version", "Migration version to rollback") { IsRequired = true };

        var downCommand = new Command("down", "Rollback a specific migration")
        {
            versionOption
        };

        downCommand.SetHandler((version) =>
        {
            using var service = new MigrationService();
            var migration = service.RollbackMigration(version);

            if (migration == null)
            {
                Console.Error.WriteLine($"Error: Migration version {version} not found.");
                return;
            }

            Console.WriteLine($"Rolled back migration: {migration.Name} (v{migration.Version})");
            Console.WriteLine(migration.DownSql);
        }, versionOption);

        return downCommand;
    }

    private static Command BuildStatusCommand()
    {
        var statusCommand = new Command("status", "Show migration status");

        statusCommand.SetHandler(() =>
        {
            using var service = new MigrationService();
            var migrations = service.GetMigrationStatus();

            if (migrations.Count == 0)
            {
                Console.WriteLine("No migrations found.");
                return;
            }

            Console.WriteLine($"{"Version",-10} {"Name",-35} {"Dialect",-8} {"Status",-12} {"Applied At"}");
            Console.WriteLine(new string('-', 90));

            foreach (var m in migrations)
            {
                var appliedAt = m.AppliedAt == default ? "-" : m.AppliedAt.ToString("yyyy-MM-dd HH:mm:ss");
                Console.WriteLine($"{m.Version,-10} {m.Name,-35} {m.Dialect,-8} {m.Status,-12} {appliedAt}");
            }
        });

        return statusCommand;
    }

    private class SchemaDocument
    {
        public List<TableSchema> Tables { get; set; } = new();
    }
}
