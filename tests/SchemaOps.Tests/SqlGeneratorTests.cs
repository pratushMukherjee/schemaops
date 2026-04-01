using FluentAssertions;
using SchemaOps.Models;
using SchemaOps.Services;
using Xunit;

namespace SchemaOps.Tests;

public class SqlGeneratorTests
{
    private readonly SqlGenerator _generator = new();

    private TableSchema CreateSampleTable()
    {
        return new TableSchema
        {
            TableName = "employees",
            SchemaName = "dbo",
            Columns = new List<ColumnDefinition>
            {
                new() { Name = "id", DataType = "INT", IsNullable = false, IsIdentity = true, IsPrimaryKey = true },
                new() { Name = "employee_id", DataType = "VARCHAR(50)", IsNullable = false },
                new() { Name = "first_name", DataType = "NVARCHAR(100)", IsNullable = false },
                new() { Name = "last_name", DataType = "NVARCHAR(100)", IsNullable = false },
                new() { Name = "email", DataType = "NVARCHAR(255)", IsNullable = false },
                new() { Name = "salary", DataType = "DECIMAL(10,2)", IsNullable = false },
                new() { Name = "hire_date", DataType = "DATE", IsNullable = false }
            },
            PrimaryKeys = new List<string> { "id" },
            ForeignKeys = new List<ForeignKey>(),
            Indexes = new List<string> { "email" }
        };
    }

    [Fact]
    public void GenerateCreateTable_TsqlDialect_ProducesValidDdl()
    {
        // Arrange
        var table = CreateSampleTable();

        // Act
        var sql = _generator.GenerateCreateTable(table, "tsql");

        // Assert
        sql.Should().Contain("CREATE TABLE [dbo].[employees]");
        sql.Should().Contain("[id] INT IDENTITY(1,1) NOT NULL");
        sql.Should().Contain("[employee_id] VARCHAR(50) NOT NULL");
        sql.Should().Contain("[salary] DECIMAL(10,2) NOT NULL");
        sql.Should().Contain("CONSTRAINT [PK_employees] PRIMARY KEY CLUSTERED ([id])");
        sql.Should().Contain("CREATE INDEX [IX_employees_email]");
    }

    [Fact]
    public void GenerateCreateTable_MysqlDialect_ProducesValidDdl()
    {
        // Arrange
        var table = CreateSampleTable();

        // Act
        var sql = _generator.GenerateCreateTable(table, "mysql");

        // Assert
        sql.Should().Contain("CREATE TABLE `employees`");
        sql.Should().Contain("`id` INT AUTO_INCREMENT NOT NULL");
        sql.Should().Contain("`employee_id` VARCHAR(50) NOT NULL");
        sql.Should().Contain("`salary` DECIMAL(10,2) NOT NULL");
        sql.Should().Contain("PRIMARY KEY (`id`)");
        sql.Should().Contain("ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");
        sql.Should().Contain("INDEX `ix_employees_email`");
    }

    [Fact]
    public void GenerateStoredProcedure_TsqlInsert_ProducesValidProc()
    {
        // Arrange
        var table = CreateSampleTable();

        // Act
        var proc = _generator.GenerateInsertProc(table.TableName, table.Columns, "tsql", table.SchemaName);

        // Assert
        proc.GeneratedSql.Should().Contain("CREATE PROCEDURE [dbo].[usp_InsertEmployees]");
        proc.GeneratedSql.Should().Contain("SET NOCOUNT ON;");
        proc.GeneratedSql.Should().Contain("@employee_id VARCHAR(50)");
        proc.GeneratedSql.Should().Contain("@first_name NVARCHAR(100)");
        proc.GeneratedSql.Should().Contain("@salary DECIMAL(10,2)");
        proc.GeneratedSql.Should().Contain("INSERT INTO [dbo].[employees]");
        proc.GeneratedSql.Should().Contain("SCOPE_IDENTITY()");
        proc.GeneratedSql.Should().Contain("GO");
        // Identity column should NOT be a parameter
        proc.GeneratedSql.Should().NotContain("@id INT");
    }

    [Fact]
    public void GenerateStoredProcedure_MysqlInsert_ProducesValidProc()
    {
        // Arrange
        var table = CreateSampleTable();

        // Act
        var proc = _generator.GenerateInsertProc(table.TableName, table.Columns, "mysql", table.SchemaName);

        // Assert
        proc.GeneratedSql.Should().Contain("DELIMITER //");
        proc.GeneratedSql.Should().Contain("CREATE PROCEDURE `usp_insert_employees`");
        proc.GeneratedSql.Should().Contain("IN p_employee_id VARCHAR(50)");
        proc.GeneratedSql.Should().Contain("IN p_first_name VARCHAR(100)");
        proc.GeneratedSql.Should().Contain("IN p_salary DECIMAL(10,2)");
        proc.GeneratedSql.Should().Contain("INSERT INTO `employees`");
        proc.GeneratedSql.Should().Contain("LAST_INSERT_ID()");
        proc.GeneratedSql.Should().Contain("DELIMITER ;");
    }
}
