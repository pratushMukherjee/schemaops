using System.Text.RegularExpressions;
using SchemaOps.Models;

namespace SchemaOps.Services;

public class SqlValidator
{
    public ValidationResult ValidateScript(string sql, string dialect = "tsql")
    {
        var result = new ValidationResult
        {
            OriginalSql = sql,
            IsValid = true
        };

        if (string.IsNullOrWhiteSpace(sql))
        {
            result.IsValid = false;
            result.Errors.Add(new ValidationError
            {
                Line = 0,
                Message = "SQL script is empty",
                Severity = "error"
            });
            return result;
        }

        var lines = sql.Split('\n');

        CheckBalancedParentheses(sql, lines, result);
        CheckDangerousPatterns(sql, lines, result);
        CheckKeywordUsage(sql, lines, result);
        CheckMissingSemicolons(sql, lines, dialect, result);

        result.IsValid = !result.Errors.Any(e => e.Severity == "error");
        return result;
    }

    private void CheckBalancedParentheses(string sql, string[] lines, ValidationResult result)
    {
        int depth = 0;
        bool inSingleQuote = false;
        bool inLineComment = false;

        for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
        {
            var line = lines[lineIdx];
            inLineComment = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                // Handle line comments
                if (!inSingleQuote && i + 1 < line.Length && c == '-' && line[i + 1] == '-')
                {
                    inLineComment = true;
                    break;
                }

                if (inLineComment)
                    continue;

                // Handle string literals
                if (c == '\'')
                {
                    inSingleQuote = !inSingleQuote;
                    continue;
                }

                if (inSingleQuote)
                    continue;

                if (c == '(')
                    depth++;
                else if (c == ')')
                {
                    depth--;
                    if (depth < 0)
                    {
                        result.Errors.Add(new ValidationError
                        {
                            Line = lineIdx + 1,
                            Message = "Unbalanced parentheses: unexpected closing parenthesis",
                            Severity = "error"
                        });
                        return;
                    }
                }
            }
        }

        if (depth != 0)
        {
            result.Errors.Add(new ValidationError
            {
                Line = lines.Length,
                Message = $"Unbalanced parentheses: {Math.Abs(depth)} unclosed opening parenthesis(es)",
                Severity = "error"
            });
        }
    }

    private void CheckDangerousPatterns(string sql, string[] lines, ValidationResult result)
    {
        // Strip comments for analysis
        var strippedSql = StripComments(sql);

        // Check DELETE without WHERE
        if (Regex.IsMatch(strippedSql, @"\bDELETE\s+FROM\s+\S+\s*;", RegexOptions.IgnoreCase) ||
            (Regex.IsMatch(strippedSql, @"\bDELETE\s+FROM\b", RegexOptions.IgnoreCase) &&
             !Regex.IsMatch(strippedSql, @"\bDELETE\s+FROM\s+\S+\s+WHERE\b", RegexOptions.IgnoreCase)))
        {
            var lineNum = FindLineNumber(lines, "DELETE");
            result.Warnings.Add($"Line {lineNum}: DELETE statement without WHERE clause detected. This will delete all rows.");
        }

        // Check DROP TABLE without IF EXISTS
        var dropMatch = Regex.Match(strippedSql, @"\bDROP\s+TABLE\s+(?!IF\b)", RegexOptions.IgnoreCase);
        if (dropMatch.Success)
        {
            var lineNum = FindLineNumber(lines, "DROP TABLE");
            result.Warnings.Add($"Line {lineNum}: DROP TABLE without IF EXISTS. Consider adding IF EXISTS for safety.");
        }

        // Check UPDATE without WHERE
        if (Regex.IsMatch(strippedSql, @"\bUPDATE\s+\S+\s+SET\b", RegexOptions.IgnoreCase) &&
            !Regex.IsMatch(strippedSql, @"\bUPDATE\s+\S+\s+SET\b.*\bWHERE\b", RegexOptions.IgnoreCase | RegexOptions.Singleline))
        {
            var lineNum = FindLineNumber(lines, "UPDATE");
            result.Warnings.Add($"Line {lineNum}: UPDATE statement without WHERE clause detected. This will update all rows.");
        }

        // Check TRUNCATE TABLE
        if (Regex.IsMatch(strippedSql, @"\bTRUNCATE\s+TABLE\b", RegexOptions.IgnoreCase))
        {
            var lineNum = FindLineNumber(lines, "TRUNCATE");
            result.Warnings.Add($"Line {lineNum}: TRUNCATE TABLE detected. This will remove all rows and cannot be rolled back.");
        }
    }

    private void CheckKeywordUsage(string sql, string[] lines, ValidationResult result)
    {
        var strippedSql = StripComments(sql);

        // SELECT requires FROM (unless it's SELECT @@IDENTITY, SELECT SCOPE_IDENTITY, SELECT LAST_INSERT_ID, or a simple expression)
        var selectMatches = Regex.Matches(strippedSql, @"\bSELECT\b", RegexOptions.IgnoreCase);
        foreach (Match match in selectMatches)
        {
            // Get the text after SELECT until the next statement or end
            var afterSelect = strippedSql.Substring(match.Index);
            var nextStatement = Regex.Match(afterSelect, @";\s*\b(SELECT|INSERT|UPDATE|DELETE|CREATE|ALTER|DROP)\b", RegexOptions.IgnoreCase);
            var selectBlock = nextStatement.Success
                ? afterSelect.Substring(0, nextStatement.Index + 1)
                : afterSelect;

            // Skip if it's a simple expression select (no table needed)
            if (Regex.IsMatch(selectBlock, @"\bSELECT\s+(SCOPE_IDENTITY|LAST_INSERT_ID|@@IDENTITY|@@ROWCOUNT)\b", RegexOptions.IgnoreCase))
                continue;

            // Skip if it's a subquery-style select
            if (Regex.IsMatch(selectBlock, @"\bSELECT\s+\d+\s*;", RegexOptions.IgnoreCase))
                continue;

            // Check for FROM
            if (!Regex.IsMatch(selectBlock, @"\bFROM\b", RegexOptions.IgnoreCase))
            {
                // Only flag if it looks like a table query (has column names but no FROM)
                if (Regex.IsMatch(selectBlock, @"\bSELECT\s+[\w\[\]`\.\*,\s]+\bFROM\b", RegexOptions.IgnoreCase) == false &&
                    Regex.IsMatch(selectBlock, @"\bSELECT\s+\*\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline))
                {
                    var lineNum = FindLineNumber(lines, "SELECT");
                    result.Warnings.Add($"Line {lineNum}: SELECT * without FROM clause.");
                }
            }
        }

        // INSERT requires INTO
        if (Regex.IsMatch(strippedSql, @"\bINSERT\b", RegexOptions.IgnoreCase) &&
            !Regex.IsMatch(strippedSql, @"\bINSERT\s+INTO\b", RegexOptions.IgnoreCase))
        {
            var lineNum = FindLineNumber(lines, "INSERT");
            result.Errors.Add(new ValidationError
            {
                Line = lineNum,
                Message = "INSERT statement missing INTO keyword",
                Severity = "error"
            });
        }
    }

    private void CheckMissingSemicolons(string sql, string[] lines, string dialect, ValidationResult result)
    {
        var strippedSql = StripComments(sql).Trim();
        if (string.IsNullOrWhiteSpace(strippedSql))
            return;

        // For T-SQL, GO is an acceptable terminator
        if (dialect.ToLower() == "tsql")
        {
            if (!strippedSql.EndsWith(";") && !strippedSql.EndsWith("GO", StringComparison.OrdinalIgnoreCase))
            {
                result.Warnings.Add($"Line {lines.Length}: Script does not end with a semicolon or GO statement.");
            }
        }
        else
        {
            if (!strippedSql.EndsWith(";"))
            {
                result.Warnings.Add($"Line {lines.Length}: Script does not end with a semicolon.");
            }
        }
    }

    private string StripComments(string sql)
    {
        // Remove line comments
        var result = Regex.Replace(sql, @"--.*$", "", RegexOptions.Multiline);
        // Remove block comments
        result = Regex.Replace(result, @"/\*.*?\*/", "", RegexOptions.Singleline);
        return result;
    }

    private int FindLineNumber(string[] lines, string keyword)
    {
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Contains(keyword, StringComparison.OrdinalIgnoreCase))
                return i + 1;
        }
        return 1;
    }
}
