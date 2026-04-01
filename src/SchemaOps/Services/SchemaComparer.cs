using System.Text;
using SchemaOps.Models;

namespace SchemaOps.Services;

public class SchemaDifference
{
    public List<TableSchema> TablesOnlyInSource { get; set; } = new();
    public List<TableSchema> TablesOnlyInTarget { get; set; } = new();
    public List<TableColumnDifference> ColumnDifferences { get; set; } = new();
}

public class TableColumnDifference
{
    public string TableName { get; set; } = string.Empty;
    public List<ColumnDefinition> ColumnsOnlyInSource { get; set; } = new();
    public List<ColumnDefinition> ColumnsOnlyInTarget { get; set; } = new();
    public List<ColumnTypeDifference> TypeDifferences { get; set; } = new();
}

public class ColumnTypeDifference
{
    public string ColumnName { get; set; } = string.Empty;
    public string SourceType { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public bool NullabilityDiffers { get; set; }
    public bool SourceNullable { get; set; }
    public bool TargetNullable { get; set; }
}

public class SchemaComparer
{
    public SchemaDifference CompareSchemas(List<TableSchema> source, List<TableSchema> target)
    {
        var diff = new SchemaDifference();

        var sourceNames = source.Select(t => t.TableName.ToLower()).ToHashSet();
        var targetNames = target.Select(t => t.TableName.ToLower()).ToHashSet();

        // Tables only in source
        diff.TablesOnlyInSource = source
            .Where(t => !targetNames.Contains(t.TableName.ToLower()))
            .ToList();

        // Tables only in target
        diff.TablesOnlyInTarget = target
            .Where(t => !sourceNames.Contains(t.TableName.ToLower()))
            .ToList();

        // Compare columns in shared tables
        var sharedTableNames = sourceNames.Intersect(targetNames);
        foreach (var tableName in sharedTableNames)
        {
            var sourceTable = source.First(t => t.TableName.ToLower() == tableName);
            var targetTable = target.First(t => t.TableName.ToLower() == tableName);

            var colDiff = CompareColumns(sourceTable, targetTable);
            if (colDiff.ColumnsOnlyInSource.Count > 0 ||
                colDiff.ColumnsOnlyInTarget.Count > 0 ||
                colDiff.TypeDifferences.Count > 0)
            {
                diff.ColumnDifferences.Add(colDiff);
            }
        }

        return diff;
    }

    private TableColumnDifference CompareColumns(TableSchema source, TableSchema target)
    {
        var diff = new TableColumnDifference { TableName = source.TableName };

        var sourceColNames = source.Columns.Select(c => c.Name.ToLower()).ToHashSet();
        var targetColNames = target.Columns.Select(c => c.Name.ToLower()).ToHashSet();

        diff.ColumnsOnlyInSource = source.Columns
            .Where(c => !targetColNames.Contains(c.Name.ToLower()))
            .ToList();

        diff.ColumnsOnlyInTarget = target.Columns
            .Where(c => !sourceColNames.Contains(c.Name.ToLower()))
            .ToList();

        // Compare shared columns
        var sharedColNames = sourceColNames.Intersect(targetColNames);
        foreach (var colName in sharedColNames)
        {
            var sourceCol = source.Columns.First(c => c.Name.ToLower() == colName);
            var targetCol = target.Columns.First(c => c.Name.ToLower() == colName);

            bool typeDiffers = !string.Equals(sourceCol.DataType, targetCol.DataType, StringComparison.OrdinalIgnoreCase);
            bool nullDiffers = sourceCol.IsNullable != targetCol.IsNullable;

            if (typeDiffers || nullDiffers)
            {
                diff.TypeDifferences.Add(new ColumnTypeDifference
                {
                    ColumnName = colName,
                    SourceType = sourceCol.DataType,
                    TargetType = targetCol.DataType,
                    NullabilityDiffers = nullDiffers,
                    SourceNullable = sourceCol.IsNullable,
                    TargetNullable = targetCol.IsNullable
                });
            }
        }

        return diff;
    }

    public string GenerateAlterStatements(SchemaDifference diff, string dialect)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"-- Schema reconciliation script ({dialect})");
        sb.AppendLine($"-- Generated: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC");
        sb.AppendLine();

        var generator = new SqlGenerator();

        // Create tables only in target (they need to be added to source)
        foreach (var table in diff.TablesOnlyInTarget)
        {
            sb.AppendLine($"-- Add missing table: {table.TableName}");
            sb.AppendLine(generator.GenerateCreateTable(table, dialect));
            sb.AppendLine();
        }

        // Drop tables only in source (they don't exist in target)
        foreach (var table in diff.TablesOnlyInSource)
        {
            sb.AppendLine($"-- Remove extra table: {table.TableName}");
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

        // Alter columns
        foreach (var tableDiff in diff.ColumnDifferences)
        {
            // Add missing columns
            foreach (var col in tableDiff.ColumnsOnlyInTarget)
            {
                sb.AppendLine($"-- Add missing column: {tableDiff.TableName}.{col.Name}");
                if (dialect.ToLower() == "tsql")
                {
                    var nullable = col.IsNullable ? "NULL" : "NOT NULL";
                    sb.AppendLine($"ALTER TABLE [dbo].[{tableDiff.TableName}] ADD [{col.Name}] {col.DataType} {nullable};");
                }
                else
                {
                    var nullable = col.IsNullable ? "NULL" : "NOT NULL";
                    sb.AppendLine($"ALTER TABLE `{tableDiff.TableName}` ADD COLUMN `{col.Name}` {col.DataType} {nullable};");
                }
            }

            // Remove extra columns
            foreach (var col in tableDiff.ColumnsOnlyInSource)
            {
                sb.AppendLine($"-- Remove extra column: {tableDiff.TableName}.{col.Name}");
                if (dialect.ToLower() == "tsql")
                {
                    sb.AppendLine($"ALTER TABLE [dbo].[{tableDiff.TableName}] DROP COLUMN [{col.Name}];");
                }
                else
                {
                    sb.AppendLine($"ALTER TABLE `{tableDiff.TableName}` DROP COLUMN `{col.Name}`;");
                }
            }

            // Alter type differences
            foreach (var typeDiff in tableDiff.TypeDifferences)
            {
                sb.AppendLine($"-- Alter column type: {tableDiff.TableName}.{typeDiff.ColumnName} ({typeDiff.SourceType} -> {typeDiff.TargetType})");
                if (dialect.ToLower() == "tsql")
                {
                    var nullable = typeDiff.TargetNullable ? "NULL" : "NOT NULL";
                    sb.AppendLine($"ALTER TABLE [dbo].[{tableDiff.TableName}] ALTER COLUMN [{typeDiff.ColumnName}] {typeDiff.TargetType} {nullable};");
                }
                else
                {
                    var nullable = typeDiff.TargetNullable ? "NULL" : "NOT NULL";
                    sb.AppendLine($"ALTER TABLE `{tableDiff.TableName}` MODIFY COLUMN `{typeDiff.ColumnName}` {typeDiff.TargetType} {nullable};");
                }
            }

            sb.AppendLine();
        }

        return sb.ToString();
    }

    public string FormatDiffReport(SchemaDifference diff)
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== Schema Comparison Report ===");
        sb.AppendLine();

        if (diff.TablesOnlyInSource.Count == 0 &&
            diff.TablesOnlyInTarget.Count == 0 &&
            diff.ColumnDifferences.Count == 0)
        {
            sb.AppendLine("Schemas are identical. No differences found.");
            return sb.ToString();
        }

        if (diff.TablesOnlyInSource.Count > 0)
        {
            sb.AppendLine("Tables only in SOURCE:");
            foreach (var t in diff.TablesOnlyInSource)
                sb.AppendLine($"  + {t.TableName} ({t.Columns.Count} columns)");
            sb.AppendLine();
        }

        if (diff.TablesOnlyInTarget.Count > 0)
        {
            sb.AppendLine("Tables only in TARGET:");
            foreach (var t in diff.TablesOnlyInTarget)
                sb.AppendLine($"  + {t.TableName} ({t.Columns.Count} columns)");
            sb.AppendLine();
        }

        if (diff.ColumnDifferences.Count > 0)
        {
            sb.AppendLine("Column differences in shared tables:");
            foreach (var td in diff.ColumnDifferences)
            {
                sb.AppendLine($"  Table: {td.TableName}");
                foreach (var c in td.ColumnsOnlyInSource)
                    sb.AppendLine($"    - Column only in source: {c.Name} ({c.DataType})");
                foreach (var c in td.ColumnsOnlyInTarget)
                    sb.AppendLine($"    - Column only in target: {c.Name} ({c.DataType})");
                foreach (var c in td.TypeDifferences)
                {
                    sb.AppendLine($"    - Type mismatch: {c.ColumnName} (source: {c.SourceType}, target: {c.TargetType})");
                    if (c.NullabilityDiffers)
                        sb.AppendLine($"      Nullability: source={c.SourceNullable}, target={c.TargetNullable}");
                }
            }
        }

        return sb.ToString();
    }
}
