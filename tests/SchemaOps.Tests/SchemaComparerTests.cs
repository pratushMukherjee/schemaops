using FluentAssertions;
using SchemaOps.Models;
using SchemaOps.Services;
using Xunit;

namespace SchemaOps.Tests;

public class SchemaComparerTests
{
    private readonly SchemaComparer _comparer = new();

    [Fact]
    public void CompareSchemas_IdenticalSchemas_NoDifferences()
    {
        // Arrange
        var schema = new List<TableSchema>
        {
            new()
            {
                TableName = "employees",
                SchemaName = "dbo",
                Columns = new List<ColumnDefinition>
                {
                    new() { Name = "id", DataType = "INT", IsNullable = false },
                    new() { Name = "name", DataType = "NVARCHAR(100)", IsNullable = false }
                },
                PrimaryKeys = new List<string> { "id" },
                ForeignKeys = new List<ForeignKey>(),
                Indexes = new List<string>()
            }
        };

        // Deep copy for target
        var target = new List<TableSchema>
        {
            new()
            {
                TableName = "employees",
                SchemaName = "dbo",
                Columns = new List<ColumnDefinition>
                {
                    new() { Name = "id", DataType = "INT", IsNullable = false },
                    new() { Name = "name", DataType = "NVARCHAR(100)", IsNullable = false }
                },
                PrimaryKeys = new List<string> { "id" },
                ForeignKeys = new List<ForeignKey>(),
                Indexes = new List<string>()
            }
        };

        // Act
        var diff = _comparer.CompareSchemas(schema, target);

        // Assert
        diff.TablesOnlyInSource.Should().BeEmpty();
        diff.TablesOnlyInTarget.Should().BeEmpty();
        diff.ColumnDifferences.Should().BeEmpty();
    }

    [Fact]
    public void CompareSchemas_MissingTable_DetectsAddition()
    {
        // Arrange
        var source = new List<TableSchema>
        {
            new()
            {
                TableName = "employees",
                SchemaName = "dbo",
                Columns = new List<ColumnDefinition>
                {
                    new() { Name = "id", DataType = "INT", IsNullable = false }
                },
                PrimaryKeys = new List<string> { "id" },
                ForeignKeys = new List<ForeignKey>(),
                Indexes = new List<string>()
            }
        };

        var target = new List<TableSchema>
        {
            new()
            {
                TableName = "employees",
                SchemaName = "dbo",
                Columns = new List<ColumnDefinition>
                {
                    new() { Name = "id", DataType = "INT", IsNullable = false }
                },
                PrimaryKeys = new List<string> { "id" },
                ForeignKeys = new List<ForeignKey>(),
                Indexes = new List<string>()
            },
            new()
            {
                TableName = "departments",
                SchemaName = "dbo",
                Columns = new List<ColumnDefinition>
                {
                    new() { Name = "id", DataType = "INT", IsNullable = false },
                    new() { Name = "name", DataType = "NVARCHAR(100)", IsNullable = false }
                },
                PrimaryKeys = new List<string> { "id" },
                ForeignKeys = new List<ForeignKey>(),
                Indexes = new List<string>()
            }
        };

        // Act
        var diff = _comparer.CompareSchemas(source, target);

        // Assert
        diff.TablesOnlyInSource.Should().BeEmpty();
        diff.TablesOnlyInTarget.Should().HaveCount(1);
        diff.TablesOnlyInTarget[0].TableName.Should().Be("departments");
    }

    [Fact]
    public void CompareSchemas_DifferentColumns_DetectsChanges()
    {
        // Arrange
        var source = new List<TableSchema>
        {
            new()
            {
                TableName = "employees",
                SchemaName = "dbo",
                Columns = new List<ColumnDefinition>
                {
                    new() { Name = "id", DataType = "INT", IsNullable = false },
                    new() { Name = "first_name", DataType = "NVARCHAR(100)", IsNullable = false },
                    new() { Name = "last_name", DataType = "NVARCHAR(100)", IsNullable = false },
                    new() { Name = "salary", DataType = "DECIMAL(10,2)", IsNullable = false }
                },
                PrimaryKeys = new List<string> { "id" },
                ForeignKeys = new List<ForeignKey>(),
                Indexes = new List<string>()
            }
        };

        var target = new List<TableSchema>
        {
            new()
            {
                TableName = "employees",
                SchemaName = "dbo",
                Columns = new List<ColumnDefinition>
                {
                    new() { Name = "id", DataType = "INT", IsNullable = false },
                    new() { Name = "full_name", DataType = "NVARCHAR(200)", IsNullable = false },
                    new() { Name = "salary", DataType = "DECIMAL(12,2)", IsNullable = false }
                },
                PrimaryKeys = new List<string> { "id" },
                ForeignKeys = new List<ForeignKey>(),
                Indexes = new List<string>()
            }
        };

        // Act
        var diff = _comparer.CompareSchemas(source, target);

        // Assert
        diff.ColumnDifferences.Should().HaveCount(1);
        var tableDiff = diff.ColumnDifferences[0];
        tableDiff.TableName.Should().Be("employees");

        // first_name and last_name are only in source
        tableDiff.ColumnsOnlyInSource.Should().Contain(c => c.Name == "first_name");
        tableDiff.ColumnsOnlyInSource.Should().Contain(c => c.Name == "last_name");

        // full_name is only in target
        tableDiff.ColumnsOnlyInTarget.Should().Contain(c => c.Name == "full_name");

        // salary has different type
        tableDiff.TypeDifferences.Should().Contain(d => d.ColumnName == "salary");
        var salaryDiff = tableDiff.TypeDifferences.First(d => d.ColumnName == "salary");
        salaryDiff.SourceType.Should().Be("DECIMAL(10,2)");
        salaryDiff.TargetType.Should().Be("DECIMAL(12,2)");
    }
}
