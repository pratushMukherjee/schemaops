namespace SchemaOps.Models;

public class TableSchema
{
    public string TableName { get; set; } = string.Empty;
    public string SchemaName { get; set; } = "dbo";
    public List<ColumnDefinition> Columns { get; set; } = new();
    public List<string> PrimaryKeys { get; set; } = new();
    public List<ForeignKey> ForeignKeys { get; set; } = new();
    public List<string> Indexes { get; set; } = new();
}
