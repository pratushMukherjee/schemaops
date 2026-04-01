using System.Text;
using SchemaOps.Models;

namespace SchemaOps.Services;

public class SqlGenerator
{
    public string GenerateCreateTable(TableSchema table, string dialect)
    {
        return dialect.ToLower() switch
        {
            "tsql" => GenerateCreateTableTsql(table),
            "mysql" => GenerateCreateTableMysql(table),
            _ => throw new ArgumentException($"Unsupported dialect: {dialect}")
        };
    }

    public string GenerateStoredProcedure(StoredProcedure proc)
    {
        return proc.Dialect.ToLower() switch
        {
            "tsql" => GenerateStoredProcTsql(proc),
            "mysql" => GenerateStoredProcMysql(proc),
            _ => throw new ArgumentException($"Unsupported dialect: {proc.Dialect}")
        };
    }

    public StoredProcedure GenerateInsertProc(string tableName, List<ColumnDefinition> columns, string dialect, string schemaName = "dbo")
    {
        var proc = new StoredProcedure
        {
            Name = dialect.ToLower() == "tsql"
                ? $"usp_Insert{PascalCase(tableName)}"
                : $"usp_insert_{tableName.ToLower()}",
            Dialect = dialect,
            Operation = "insert",
            TableName = tableName,
            Parameters = columns
                .Where(c => !c.IsIdentity)
                .Select(c => new ProcParameter
                {
                    Name = c.Name,
                    DataType = c.DataType,
                    Direction = "IN"
                })
                .ToList()
        };
        proc.GeneratedSql = GenerateStoredProcedure(proc);
        return proc;
    }

    public StoredProcedure GenerateSelectProc(string tableName, List<ColumnDefinition> columns, string dialect, string schemaName = "dbo")
    {
        var pkColumns = columns.Where(c => c.IsPrimaryKey).ToList();
        var proc = new StoredProcedure
        {
            Name = dialect.ToLower() == "tsql"
                ? $"usp_Get{PascalCase(tableName)}ById"
                : $"usp_get_{tableName.ToLower()}_by_id",
            Dialect = dialect,
            Operation = "select",
            TableName = tableName,
            Parameters = pkColumns
                .Select(c => new ProcParameter
                {
                    Name = c.Name,
                    DataType = c.DataType,
                    Direction = "IN"
                })
                .ToList()
        };
        proc.GeneratedSql = GenerateStoredProcedure(proc);
        return proc;
    }

    public StoredProcedure GenerateUpdateProc(string tableName, List<ColumnDefinition> columns, string dialect, string schemaName = "dbo")
    {
        var proc = new StoredProcedure
        {
            Name = dialect.ToLower() == "tsql"
                ? $"usp_Update{PascalCase(tableName)}"
                : $"usp_update_{tableName.ToLower()}",
            Dialect = dialect,
            Operation = "update",
            TableName = tableName,
            Parameters = columns
                .Where(c => !c.IsIdentity)
                .Select(c => new ProcParameter
                {
                    Name = c.Name,
                    DataType = c.DataType,
                    Direction = "IN"
                })
                .ToList()
        };

        // Add the PK parameter for the WHERE clause
        var pk = columns.FirstOrDefault(c => c.IsPrimaryKey);
        if (pk != null && !proc.Parameters.Any(p => p.Name == pk.Name))
        {
            proc.Parameters.Insert(0, new ProcParameter
            {
                Name = pk.Name,
                DataType = pk.DataType,
                Direction = "IN"
            });
        }

        proc.GeneratedSql = GenerateStoredProcedure(proc);
        return proc;
    }

    public StoredProcedure GenerateDeleteProc(string tableName, List<ColumnDefinition> columns, string dialect, string schemaName = "dbo")
    {
        var pkColumns = columns.Where(c => c.IsPrimaryKey).ToList();
        var proc = new StoredProcedure
        {
            Name = dialect.ToLower() == "tsql"
                ? $"usp_Delete{PascalCase(tableName)}"
                : $"usp_delete_{tableName.ToLower()}",
            Dialect = dialect,
            Operation = "delete",
            TableName = tableName,
            Parameters = pkColumns
                .Select(c => new ProcParameter
                {
                    Name = c.Name,
                    DataType = c.DataType,
                    Direction = "IN"
                })
                .ToList()
        };
        proc.GeneratedSql = GenerateStoredProcedure(proc);
        return proc;
    }

    private string GenerateCreateTableTsql(TableSchema table)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"CREATE TABLE [{table.SchemaName}].[{table.TableName}] (");

        var columnLines = new List<string>();
        foreach (var col in table.Columns)
        {
            var line = $"    [{col.Name}] {col.DataType}";
            if (col.IsIdentity)
                line += " IDENTITY(1,1)";
            line += col.IsNullable ? " NULL" : " NOT NULL";
            if (col.DefaultValue != null)
                line += $" DEFAULT {col.DefaultValue}";
            columnLines.Add(line);
        }

        // Primary key constraint
        if (table.PrimaryKeys.Count > 0)
        {
            var pkCols = string.Join("], [", table.PrimaryKeys);
            columnLines.Add($"    CONSTRAINT [PK_{table.TableName}] PRIMARY KEY CLUSTERED ([{pkCols}])");
        }

        // Foreign key constraints
        foreach (var fk in table.ForeignKeys)
        {
            columnLines.Add($"    CONSTRAINT [FK_{table.TableName}_{fk.ColumnName}] FOREIGN KEY ([{fk.ColumnName}]) REFERENCES [{table.SchemaName}].[{fk.ReferencesTable}] ([{fk.ReferencesColumn}])");
        }

        sb.AppendLine(string.Join(",\n", columnLines));
        sb.AppendLine(");");

        // Indexes
        foreach (var idx in table.Indexes)
        {
            sb.AppendLine($"CREATE INDEX [IX_{table.TableName}_{idx}] ON [{table.SchemaName}].[{table.TableName}] ([{idx}]);");
        }

        return sb.ToString();
    }

    private string GenerateCreateTableMysql(TableSchema table)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"CREATE TABLE `{table.TableName}` (");

        var columnLines = new List<string>();
        foreach (var col in table.Columns)
        {
            var dataType = ConvertToMysqlType(col.DataType);
            var line = $"    `{col.Name}` {dataType}";
            if (col.IsIdentity)
                line += " AUTO_INCREMENT";
            line += col.IsNullable ? " NULL" : " NOT NULL";
            if (col.DefaultValue != null)
                line += $" DEFAULT {col.DefaultValue}";
            columnLines.Add(line);
        }

        // Primary key
        if (table.PrimaryKeys.Count > 0)
        {
            var pkCols = string.Join("`, `", table.PrimaryKeys);
            columnLines.Add($"    PRIMARY KEY (`{pkCols}`)");
        }

        // Foreign keys
        foreach (var fk in table.ForeignKeys)
        {
            columnLines.Add($"    CONSTRAINT `fk_{table.TableName}_{fk.ColumnName}` FOREIGN KEY (`{fk.ColumnName}`) REFERENCES `{fk.ReferencesTable}` (`{fk.ReferencesColumn}`)");
        }

        // Indexes
        foreach (var idx in table.Indexes)
        {
            columnLines.Add($"    INDEX `ix_{table.TableName}_{idx}` (`{idx}`)");
        }

        sb.AppendLine(string.Join(",\n", columnLines));
        sb.AppendLine(") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;");

        return sb.ToString();
    }

    private string GenerateStoredProcTsql(StoredProcedure proc)
    {
        var sb = new StringBuilder();
        var schemaName = "dbo";
        sb.AppendLine($"CREATE PROCEDURE [{schemaName}].[{proc.Name}]");

        // Parameters
        if (proc.Parameters.Count > 0)
        {
            var paramLines = proc.Parameters.Select(p => $"    @{p.Name} {p.DataType}");
            sb.AppendLine(string.Join(",\n", paramLines));
        }

        sb.AppendLine("AS");
        sb.AppendLine("BEGIN");
        sb.AppendLine("    SET NOCOUNT ON;");

        switch (proc.Operation.ToLower())
        {
            case "insert":
                GenerateTsqlInsertBody(sb, proc);
                break;
            case "select":
                GenerateTsqlSelectBody(sb, proc);
                break;
            case "update":
                GenerateTsqlUpdateBody(sb, proc);
                break;
            case "delete":
                GenerateTsqlDeleteBody(sb, proc);
                break;
        }

        sb.AppendLine("END;");
        sb.AppendLine("GO");

        return sb.ToString();
    }

    private void GenerateTsqlInsertBody(StringBuilder sb, StoredProcedure proc)
    {
        var columns = proc.Parameters.Select(p => $"[{p.Name}]");
        var values = proc.Parameters.Select(p => $"@{p.Name}");
        sb.AppendLine($"    INSERT INTO [dbo].[{proc.TableName}] ({string.Join(", ", columns)})");
        sb.AppendLine($"    VALUES ({string.Join(", ", values)});");
        sb.AppendLine("    SELECT SCOPE_IDENTITY() AS NewId;");
    }

    private void GenerateTsqlSelectBody(StringBuilder sb, StoredProcedure proc)
    {
        sb.AppendLine($"    SELECT *");
        sb.AppendLine($"    FROM [dbo].[{proc.TableName}]");
        if (proc.Parameters.Count > 0)
        {
            var conditions = proc.Parameters.Select(p => $"[{p.Name}] = @{p.Name}");
            sb.AppendLine($"    WHERE {string.Join(" AND ", conditions)};");
        }
    }

    private void GenerateTsqlUpdateBody(StringBuilder sb, StoredProcedure proc)
    {
        var pkParam = proc.Parameters.FirstOrDefault();
        var setCols = proc.Parameters.Skip(1).Select(p => $"[{p.Name}] = @{p.Name}");
        sb.AppendLine($"    UPDATE [dbo].[{proc.TableName}]");
        sb.AppendLine($"    SET {string.Join(", ", setCols)}");
        if (pkParam != null)
        {
            sb.AppendLine($"    WHERE [{pkParam.Name}] = @{pkParam.Name};");
        }
    }

    private void GenerateTsqlDeleteBody(StringBuilder sb, StoredProcedure proc)
    {
        sb.AppendLine($"    DELETE FROM [dbo].[{proc.TableName}]");
        if (proc.Parameters.Count > 0)
        {
            var conditions = proc.Parameters.Select(p => $"[{p.Name}] = @{p.Name}");
            sb.AppendLine($"    WHERE {string.Join(" AND ", conditions)};");
        }
    }

    private string GenerateStoredProcMysql(StoredProcedure proc)
    {
        var sb = new StringBuilder();
        sb.AppendLine("DELIMITER //");
        sb.Append($"CREATE PROCEDURE `{proc.Name}` (");

        // Parameters
        if (proc.Parameters.Count > 0)
        {
            sb.AppendLine();
            var paramLines = proc.Parameters.Select(p =>
            {
                var mysqlType = ConvertToMysqlType(p.DataType);
                return $"    {p.Direction} p_{p.Name} {mysqlType}";
            });
            sb.AppendLine(string.Join(",\n", paramLines));
        }

        sb.AppendLine(")");
        sb.AppendLine("BEGIN");

        switch (proc.Operation.ToLower())
        {
            case "insert":
                GenerateMysqlInsertBody(sb, proc);
                break;
            case "select":
                GenerateMysqlSelectBody(sb, proc);
                break;
            case "update":
                GenerateMysqlUpdateBody(sb, proc);
                break;
            case "delete":
                GenerateMysqlDeleteBody(sb, proc);
                break;
        }

        sb.AppendLine("END //");
        sb.AppendLine("DELIMITER ;");

        return sb.ToString();
    }

    private void GenerateMysqlInsertBody(StringBuilder sb, StoredProcedure proc)
    {
        var columns = proc.Parameters.Select(p => $"`{p.Name}`");
        var values = proc.Parameters.Select(p => $"p_{p.Name}");
        sb.AppendLine($"    INSERT INTO `{proc.TableName}` ({string.Join(", ", columns)})");
        sb.AppendLine($"    VALUES ({string.Join(", ", values)});");
        sb.AppendLine("    SELECT LAST_INSERT_ID() AS NewId;");
    }

    private void GenerateMysqlSelectBody(StringBuilder sb, StoredProcedure proc)
    {
        sb.AppendLine($"    SELECT *");
        sb.AppendLine($"    FROM `{proc.TableName}`");
        if (proc.Parameters.Count > 0)
        {
            var conditions = proc.Parameters.Select(p => $"`{p.Name}` = p_{p.Name}");
            sb.AppendLine($"    WHERE {string.Join(" AND ", conditions)};");
        }
    }

    private void GenerateMysqlUpdateBody(StringBuilder sb, StoredProcedure proc)
    {
        var pkParam = proc.Parameters.FirstOrDefault();
        var setCols = proc.Parameters.Skip(1).Select(p => $"`{p.Name}` = p_{p.Name}");
        sb.AppendLine($"    UPDATE `{proc.TableName}`");
        sb.AppendLine($"    SET {string.Join(", ", setCols)}");
        if (pkParam != null)
        {
            sb.AppendLine($"    WHERE `{pkParam.Name}` = p_{pkParam.Name};");
        }
    }

    private void GenerateMysqlDeleteBody(StringBuilder sb, StoredProcedure proc)
    {
        sb.AppendLine($"    DELETE FROM `{proc.TableName}`");
        if (proc.Parameters.Count > 0)
        {
            var conditions = proc.Parameters.Select(p => $"`{p.Name}` = p_{p.Name}");
            sb.AppendLine($"    WHERE {string.Join(" AND ", conditions)};");
        }
    }

    private static string ConvertToMysqlType(string tsqlType)
    {
        var upper = tsqlType.ToUpper();
        if (upper.StartsWith("NVARCHAR"))
            return upper.Replace("NVARCHAR", "VARCHAR");
        if (upper == "BIT")
            return "TINYINT(1)";
        if (upper == "DATETIME")
            return "DATETIME";
        return tsqlType;
    }

    private static string PascalCase(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        var parts = input.Split('_');
        return string.Join("", parts.Select(p =>
            char.ToUpper(p[0]) + p.Substring(1).ToLower()));
    }
}
