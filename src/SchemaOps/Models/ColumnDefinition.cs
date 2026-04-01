namespace SchemaOps.Models;

public class ColumnDefinition
{
    public string Name { get; set; } = string.Empty;
    public string DataType { get; set; } = string.Empty;
    public bool IsNullable { get; set; } = true;
    public string? DefaultValue { get; set; }
    public bool IsIdentity { get; set; }
    public bool IsPrimaryKey { get; set; }
}

public class ForeignKey
{
    public string ColumnName { get; set; } = string.Empty;
    public string ReferencesTable { get; set; } = string.Empty;
    public string ReferencesColumn { get; set; } = string.Empty;
}
