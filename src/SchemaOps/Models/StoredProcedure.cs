namespace SchemaOps.Models;

public class StoredProcedure
{
    public string Name { get; set; } = string.Empty;
    public string Dialect { get; set; } = "tsql";
    public string Operation { get; set; } = "select";
    public string TableName { get; set; } = string.Empty;
    public List<ProcParameter> Parameters { get; set; } = new();
    public string GeneratedSql { get; set; } = string.Empty;
}

public class ProcParameter
{
    public string Name { get; set; } = string.Empty;
    public string DataType { get; set; } = string.Empty;
    public string Direction { get; set; } = "IN";
}
