namespace SchemaOps.Models;

public class Migration
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string UpSql { get; set; } = string.Empty;
    public string DownSql { get; set; } = string.Empty;
    public string Dialect { get; set; } = "tsql";
    public DateTime AppliedAt { get; set; }
    public string Status { get; set; } = "pending";
}
