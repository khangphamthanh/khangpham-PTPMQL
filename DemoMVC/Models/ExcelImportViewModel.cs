namespace DemoMVC.Models;

public sealed class ExcelImportViewModel
{
    public string Table { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public int RowCount { get; set; }
    public string[] Columns { get; set; } = [];
    public ExcelImportResult? Result { get; set; }
    public string? Error { get; set; }
}

public sealed class ExcelImportResult
{
    public int Succeeded { get; set; }
    public List<string> Errors { get; set; } = [];
}
