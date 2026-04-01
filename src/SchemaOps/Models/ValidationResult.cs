namespace SchemaOps.Models;

public class ValidationResult
{
    public bool IsValid { get; set; }
    public List<ValidationError> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public string OriginalSql { get; set; } = string.Empty;
}

public class ValidationError
{
    public int Line { get; set; }
    public string Message { get; set; } = string.Empty;
    public string Severity { get; set; } = "error";
}
