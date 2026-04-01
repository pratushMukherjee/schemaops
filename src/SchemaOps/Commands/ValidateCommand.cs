using System.CommandLine;
using SchemaOps.Services;

namespace SchemaOps.Commands;

public static class ValidateCommand
{
    public static Command Build()
    {
        var fileOption = new Option<string>("--file", "Path to SQL script file") { IsRequired = true };
        var dialectOption = new Option<string>("--dialect", () => "tsql", "SQL dialect (tsql or mysql)");

        var validateCommand = new Command("validate", "Validate a SQL script for common issues")
        {
            fileOption, dialectOption
        };

        validateCommand.SetHandler(async (filePath, dialect) =>
        {
            if (!File.Exists(filePath))
            {
                Console.Error.WriteLine($"Error: File not found: {filePath}");
                return;
            }

            var sql = await File.ReadAllTextAsync(filePath);
            var validator = new SqlValidator();
            var result = validator.ValidateScript(sql, dialect);

            if (result.IsValid)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("VALID: SQL script passed all validation checks.");
                Console.ResetColor();
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("INVALID: SQL script has errors.");
                Console.ResetColor();
            }

            if (result.Errors.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("Errors:");
                foreach (var error in result.Errors)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.Write($"  [{error.Severity.ToUpper()}] ");
                    Console.ResetColor();
                    Console.WriteLine($"Line {error.Line}: {error.Message}");
                }
            }

            if (result.Warnings.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("Warnings:");
                foreach (var warning in result.Warnings)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.Write("  [WARN] ");
                    Console.ResetColor();
                    Console.WriteLine(warning);
                }
            }
        }, fileOption, dialectOption);

        return validateCommand;
    }
}
