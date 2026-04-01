using System.CommandLine;
using System.Text;
using System.Text.Json;
using SchemaOps.Models;
using SchemaOps.Services;

namespace SchemaOps.Commands;

public static class GenerateCommand
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static Command Build()
    {
        var generateCommand = new Command("generate", "Generate SQL DDL and stored procedures");

        generateCommand.AddCommand(BuildTableCommand());
        generateCommand.AddCommand(BuildSprocCommand());
        generateCommand.AddCommand(BuildAllCommand());

        return generateCommand;
    }

    private static Command BuildTableCommand()
    {
        var schemaOption = new Option<string>("--schema", "Path to schema JSON file") { IsRequired = true };
        var dialectOption = new Option<string>("--dialect", () => "tsql", "SQL dialect (tsql or mysql)");
        var outputOption = new Option<string?>("--output", "Output file path (default: stdout)");

        var tableCommand = new Command("table", "Generate CREATE TABLE DDL")
        {
            schemaOption, dialectOption, outputOption
        };

        tableCommand.SetHandler(async (schemaPath, dialect, outputPath) =>
        {
            var tables = await LoadSchema(schemaPath);
            if (tables == null) return;

            var generator = new SqlGenerator();
            var sb = new StringBuilder();

            foreach (var table in tables)
            {
                sb.AppendLine(generator.GenerateCreateTable(table, dialect));
                sb.AppendLine();
            }

            var output = sb.ToString();
            if (outputPath != null)
            {
                await File.WriteAllTextAsync(outputPath, output);
                Console.WriteLine($"DDL written to: {outputPath}");
            }
            else
            {
                Console.Write(output);
            }
        }, schemaOption, dialectOption, outputOption);

        return tableCommand;
    }

    private static Command BuildSprocCommand()
    {
        var tableOption = new Option<string>("--table", "Table name") { IsRequired = true };
        var operationOption = new Option<string>("--operation", "Operation: select, insert, update, delete") { IsRequired = true };
        var dialectOption = new Option<string>("--dialect", () => "tsql", "SQL dialect (tsql or mysql)");
        var schemaOption = new Option<string>("--schema", "Path to schema JSON file") { IsRequired = true };
        var outputOption = new Option<string?>("--output", "Output file path (default: stdout)");

        var sprocCommand = new Command("sproc", "Generate a stored procedure")
        {
            tableOption, operationOption, dialectOption, schemaOption, outputOption
        };

        sprocCommand.SetHandler(async (tableName, operation, dialect, schemaPath, outputPath) =>
        {
            var tables = await LoadSchema(schemaPath);
            if (tables == null) return;

            var table = tables.FirstOrDefault(t =>
                string.Equals(t.TableName, tableName, StringComparison.OrdinalIgnoreCase));
            if (table == null)
            {
                Console.Error.WriteLine($"Error: Table '{tableName}' not found in schema.");
                return;
            }

            var generator = new SqlGenerator();
            StoredProcedure proc = operation.ToLower() switch
            {
                "insert" => generator.GenerateInsertProc(table.TableName, table.Columns, dialect, table.SchemaName),
                "select" => generator.GenerateSelectProc(table.TableName, table.Columns, dialect, table.SchemaName),
                "update" => generator.GenerateUpdateProc(table.TableName, table.Columns, dialect, table.SchemaName),
                "delete" => generator.GenerateDeleteProc(table.TableName, table.Columns, dialect, table.SchemaName),
                _ => throw new ArgumentException($"Unsupported operation: {operation}")
            };

            if (outputPath != null)
            {
                await File.WriteAllTextAsync(outputPath, proc.GeneratedSql);
                Console.WriteLine($"Stored procedure written to: {outputPath}");
            }
            else
            {
                Console.Write(proc.GeneratedSql);
            }
        }, tableOption, operationOption, dialectOption, schemaOption, outputOption);

        return sprocCommand;
    }

    private static Command BuildAllCommand()
    {
        var schemaOption = new Option<string>("--schema", "Path to schema JSON file") { IsRequired = true };
        var dialectOption = new Option<string>("--dialect", () => "tsql", "SQL dialect (tsql or mysql)");
        var outputOption = new Option<string>("--output", "Output directory") { IsRequired = true };

        var allCommand = new Command("all", "Generate all DDL and stored procedures")
        {
            schemaOption, dialectOption, outputOption
        };

        allCommand.SetHandler(async (schemaPath, dialect, outputDir) =>
        {
            var tables = await LoadSchema(schemaPath);
            if (tables == null) return;

            Directory.CreateDirectory(outputDir);
            var tablesDir = Path.Combine(outputDir, "tables");
            var sprocsDir = Path.Combine(outputDir, "stored_procedures");
            Directory.CreateDirectory(tablesDir);
            Directory.CreateDirectory(sprocsDir);

            var generator = new SqlGenerator();

            foreach (var table in tables)
            {
                // Generate CREATE TABLE
                var ddl = generator.GenerateCreateTable(table, dialect);
                var ddlPath = Path.Combine(tablesDir, $"{table.TableName}.sql");
                await File.WriteAllTextAsync(ddlPath, ddl);
                Console.WriteLine($"Table DDL: {ddlPath}");

                // Generate all CRUD stored procedures
                var operations = new[] { "insert", "select", "update", "delete" };
                foreach (var op in operations)
                {
                    StoredProcedure proc = op switch
                    {
                        "insert" => generator.GenerateInsertProc(table.TableName, table.Columns, dialect, table.SchemaName),
                        "select" => generator.GenerateSelectProc(table.TableName, table.Columns, dialect, table.SchemaName),
                        "update" => generator.GenerateUpdateProc(table.TableName, table.Columns, dialect, table.SchemaName),
                        "delete" => generator.GenerateDeleteProc(table.TableName, table.Columns, dialect, table.SchemaName),
                        _ => throw new InvalidOperationException()
                    };

                    var procPath = Path.Combine(sprocsDir, $"{proc.Name}.sql");
                    await File.WriteAllTextAsync(procPath, proc.GeneratedSql);
                    Console.WriteLine($"Stored proc: {procPath}");
                }
            }

            Console.WriteLine($"\nAll artifacts generated in: {outputDir}");
        }, schemaOption, dialectOption, outputOption);

        return allCommand;
    }

    private static async Task<List<TableSchema>?> LoadSchema(string schemaPath)
    {
        if (!File.Exists(schemaPath))
        {
            Console.Error.WriteLine($"Error: Schema file not found: {schemaPath}");
            return null;
        }

        var json = await File.ReadAllTextAsync(schemaPath);
        var doc = JsonSerializer.Deserialize<SchemaDocument>(json, JsonOptions);
        if (doc?.Tables == null || doc.Tables.Count == 0)
        {
            Console.Error.WriteLine("Error: No tables found in schema file.");
            return null;
        }

        return doc.Tables;
    }

    private class SchemaDocument
    {
        public List<TableSchema> Tables { get; set; } = new();
    }
}
