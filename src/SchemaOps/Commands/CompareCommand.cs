using System.CommandLine;
using System.Text.Json;
using SchemaOps.Models;
using SchemaOps.Services;

namespace SchemaOps.Commands;

public static class CompareCommand
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static Command Build()
    {
        var sourceOption = new Option<string>("--source", "Path to source schema JSON file") { IsRequired = true };
        var targetOption = new Option<string>("--target", "Path to target schema JSON file") { IsRequired = true };
        var dialectOption = new Option<string>("--dialect", () => "tsql", "SQL dialect (tsql or mysql)");

        var compareCommand = new Command("compare", "Compare two database schemas")
        {
            sourceOption, targetOption, dialectOption
        };

        compareCommand.SetHandler(async (sourcePath, targetPath, dialect) =>
        {
            var sourceSchema = await LoadSchema(sourcePath);
            var targetSchema = await LoadSchema(targetPath);
            if (sourceSchema == null || targetSchema == null) return;

            var comparer = new SchemaComparer();
            var diff = comparer.CompareSchemas(sourceSchema, targetSchema);

            Console.WriteLine(comparer.FormatDiffReport(diff));

            if (diff.TablesOnlyInSource.Count > 0 ||
                diff.TablesOnlyInTarget.Count > 0 ||
                diff.ColumnDifferences.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("--- ALTER STATEMENTS ---");
                Console.WriteLine(comparer.GenerateAlterStatements(diff, dialect));
            }
        }, sourceOption, targetOption, dialectOption);

        return compareCommand;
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
            Console.Error.WriteLine($"Error: No tables found in schema file: {schemaPath}");
            return null;
        }

        return doc.Tables;
    }

    private class SchemaDocument
    {
        public List<TableSchema> Tables { get; set; } = new();
    }
}
