using FluentAssertions;
using SchemaOps.Services;
using Xunit;

namespace SchemaOps.Tests;

public class SqlValidatorTests
{
    private readonly SqlValidator _validator = new();

    [Fact]
    public void ValidateScript_ValidSelect_ReturnsValid()
    {
        // Arrange
        var sql = @"
            SELECT e.first_name, e.last_name, d.name AS department
            FROM employees e
            INNER JOIN departments d ON e.department_id = d.id
            WHERE e.is_active = 1;
        ";

        // Act
        var result = _validator.ValidateScript(sql, "tsql");

        // Assert
        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void ValidateScript_UnbalancedParentheses_ReturnsError()
    {
        // Arrange
        var sql = @"
            SELECT *
            FROM employees
            WHERE (department_id = 1 AND (salary > 50000);
        ";

        // Act
        var result = _validator.ValidateScript(sql, "tsql");

        // Assert
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Message.Contains("Unbalanced parentheses"));
    }

    [Fact]
    public void ValidateScript_DeleteWithoutWhere_ReturnsWarning()
    {
        // Arrange
        var sql = "DELETE FROM employees;";

        // Act
        var result = _validator.ValidateScript(sql, "tsql");

        // Assert
        result.IsValid.Should().BeTrue();
        result.Warnings.Should().Contain(w => w.Contains("DELETE") && w.Contains("without WHERE"));
    }
}
