using System.ComponentModel.DataAnnotations;
using System.Data.Common;
using ClosedXML.Excel;
using DemoMVC.Data;
using DemoMVC.Models;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Services;

public sealed record ExcelDataRow(int Number, IReadOnlyDictionary<string, string> Values);

public sealed class ExcelImportFormatException(string message) : Exception(message);

public sealed class ExcelImportService(ApplicationDbContext context)
{
    private static readonly IReadOnlyDictionary<string, string[]> TableColumns =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Students"] = ["StudentId", "FullName", "Address", "University", "EntryYear", "DepartmentId", "DisciplineId", "FormId"],
            ["Departments"] = ["DepartmentId", "DepartmentName"],
            ["Disciplines"] = ["DisciplineId", "DisciplineName"],
            ["FormOfTrainings"] = ["FormId", "FormName"]
        };

    public IReadOnlyCollection<string> Tables => TableColumns.Keys.ToArray();

    public MemoryStream CreateTemplate(string table)
    {
        var columns = GetColumns(table);
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(table);
        for (var index = 0; index < columns.Length; index++)
        {
            sheet.Cell(1, index + 1).Value = columns[index];
        }

        sheet.Row(1).Style.Font.Bold = true;
        sheet.Columns().AdjustToContents();
        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        return stream;
    }

    public IReadOnlyList<ExcelDataRow> ReadRows(Stream file, string table)
    {
        var columns = GetColumns(table);
        using var workbook = new XLWorkbook(file);
        var sheet = workbook.Worksheets.FirstOrDefault()
            ?? throw new ExcelImportFormatException("The workbook has no worksheet.");
        var headerRow = sheet.FirstRowUsed()
            ?? throw new ExcelImportFormatException("The worksheet is empty.");
        var headerCells = headerRow.CellsUsed().ToArray();
        var headerNames = headerCells.Select(cell => cell.GetString().Trim()).ToArray();
        if (headerNames.Distinct(StringComparer.OrdinalIgnoreCase).Count() != headerNames.Length)
        {
            throw new ExcelImportFormatException("Column names must be unique.");
        }

        var headers = headerCells.ToDictionary(
            cell => cell.GetString().Trim(),
            cell => cell.Address.ColumnNumber,
            StringComparer.OrdinalIgnoreCase);
        var missing = columns.Where(column => !headers.ContainsKey(column)).ToArray();
        if (missing.Length != 0)
        {
            throw new ExcelImportFormatException($"Missing required columns: {string.Join(", ", missing)}.");
        }

        var unknown = headers.Keys.Except(columns, StringComparer.OrdinalIgnoreCase).ToArray();
        if (unknown.Length != 0)
        {
            throw new ExcelImportFormatException($"Unknown columns are not allowed: {string.Join(", ", unknown)}.");
        }

        var rows = new List<ExcelDataRow>();
        foreach (var row in sheet.RowsUsed().Where(row => row.RowNumber() > headerRow.RowNumber()))
        {
            var values = columns.ToDictionary(
                column => column,
                column => row.Cell(headers[column]).GetFormattedString().Trim(),
                StringComparer.OrdinalIgnoreCase);
            if (values.Values.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            rows.Add(new ExcelDataRow(row.RowNumber(), values));
        }

        return rows;
    }

    public async Task<ExcelImportResult> ApplyAsync(
        string table,
        IReadOnlyList<ExcelDataRow> rows,
        bool overwrite,
        CancellationToken cancellationToken)
    {
        var columns = GetColumns(table);
        var result = new ExcelImportResult();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            if (overwrite)
            {
                await DeleteTableAsync(table, cancellationToken);
            }

            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows)
            {
                var key = row.Values[columns[0]];
                if (string.IsNullOrWhiteSpace(key))
                {
                    result.Errors.Add($"Row {row.Number}: {columns[0]} is required.");
                    continue;
                }

                if (!seenKeys.Add(key))
                {
                    result.Errors.Add($"Row {row.Number}: duplicate key '{key}' in this file.");
                    continue;
                }

                var entity = await BuildEntityAsync(table, row, result, cancellationToken);
                if (entity is null)
                {
                    continue;
                }

                var validationErrors = new List<ValidationResult>();
                if (!Validator.TryValidateObject(entity, new ValidationContext(entity), validationErrors, true))
                {
                    result.Errors.Add($"Row {row.Number}: {string.Join("; ", validationErrors.Select(error => error.ErrorMessage))}");
                    continue;
                }

                if (!overwrite && await KeyExistsAsync(table, key, cancellationToken))
                {
                    result.Errors.Add($"Row {row.Number}: key '{key}' already exists.");
                    continue;
                }

                context.Add(entity);
                try
                {
                    await context.SaveChangesAsync(cancellationToken);
                    result.Succeeded++;
                }
                catch (DbUpdateException)
                {
                    context.Entry(entity).State = EntityState.Detached;
                    await transaction.RollbackAsync(cancellationToken);
                    result.Succeeded = 0;
                    result.Errors.Add($"Row {row.Number}: database rejected the row; the import was rolled back (duplicate key or invalid relationship).");
                    return result;
                }
            }

            if (rows.Count > 0 && result.Succeeded == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                result.Errors.Insert(0, "No rows were imported; the original table contents were preserved.");
                return result;
            }

            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (Exception exception) when (exception is DbUpdateException or DbException)
        {
            await transaction.RollbackAsync(cancellationToken);
            result.Succeeded = 0;
            result.Errors.Insert(0, $"The database rejected the overwrite of {table}; check existing relationships and database availability.");
            return result;
        }
    }

    private static string[] GetColumns(string table) =>
        TableColumns.TryGetValue(table, out var columns)
            ? columns
            : throw new ExcelImportFormatException("Unsupported business table.");

    private async Task<object?> BuildEntityAsync(
        string table,
        ExcelDataRow row,
        ExcelImportResult result,
        CancellationToken cancellationToken)
    {
        string Value(string name) => row.Values.TryGetValue(name, out var value) ? value : string.Empty;

        switch (table)
        {
            case "Students":
                if (!int.TryParse(Value("EntryYear"), out var entryYear))
                {
                    AddRowError(row, "EntryYear must be a whole number.");
                    return null;
                }

                var departmentId = Value("DepartmentId");
                var disciplineId = Value("DisciplineId");
                var formId = Value("FormId");
                if (string.IsNullOrWhiteSpace(Value("Address")) ||
                    string.IsNullOrWhiteSpace(Value("University")))
                {
                    AddRowError(row, "Address and University are required.");
                    return null;
                }

                if (!await context.Departments.AnyAsync(entity => entity.DepartmentId == departmentId, cancellationToken) ||
                    !await context.Disciplines.AnyAsync(entity => entity.DisciplineId == disciplineId, cancellationToken) ||
                    !await context.FormOfTrainings.AnyAsync(entity => entity.FormId == formId, cancellationToken))
                {
                    AddRowError(row, "DepartmentId, DisciplineId and FormId must reference existing lookup records.");
                    return null;
                }

                return new Student
                {
                    StudentId = Value("StudentId"),
                    FullName = Value("FullName"),
                    Address = Value("Address"),
                    University = Value("University"),
                    EntryYear = entryYear,
                    DepartmentId = departmentId,
                    DisciplineId = disciplineId,
                    FormId = formId
                };
            case "Departments":
                if (string.IsNullOrWhiteSpace(Value("DepartmentName")))
                {
                    AddRowError(row, "DepartmentName is required.");
                    return null;
                }

                return new Department { DepartmentId = Value("DepartmentId"), DepartmentName = Value("DepartmentName") };
            case "Disciplines":
                if (string.IsNullOrWhiteSpace(Value("DisciplineName")))
                {
                    AddRowError(row, "DisciplineName is required.");
                    return null;
                }

                return new Discipline { DisciplineId = Value("DisciplineId"), DisciplineName = Value("DisciplineName") };
            case "FormOfTrainings":
                if (string.IsNullOrWhiteSpace(Value("FormName")))
                {
                    AddRowError(row, "FormName is required.");
                    return null;
                }

                return new FormOfTraining { FormId = Value("FormId"), FormName = Value("FormName") };
            default:
                throw new ExcelImportFormatException("Unsupported business table.");
        }

        void AddRowError(ExcelDataRow source, string message) =>
            result.Errors.Add($"Row {source.Number}: {message}");
    }

    private async Task<bool> KeyExistsAsync(string table, string key, CancellationToken cancellationToken) =>
        table switch
        {
            "Students" => await context.Students.AnyAsync(entity => entity.StudentId == key, cancellationToken),
            "Departments" => await context.Departments.AnyAsync(entity => entity.DepartmentId == key, cancellationToken),
            "Disciplines" => await context.Disciplines.AnyAsync(entity => entity.DisciplineId == key, cancellationToken),
            "FormOfTrainings" => await context.FormOfTrainings.AnyAsync(entity => entity.FormId == key, cancellationToken),
            _ => throw new ExcelImportFormatException("Unsupported business table.")
        };

    private async Task DeleteTableAsync(string table, CancellationToken cancellationToken)
    {
        switch (table)
        {
            case "Students":
                await context.Students.ExecuteDeleteAsync(cancellationToken);
                break;
            case "Departments":
                await context.Departments.ExecuteDeleteAsync(cancellationToken);
                break;
            case "Disciplines":
                await context.Disciplines.ExecuteDeleteAsync(cancellationToken);
                break;
            case "FormOfTrainings":
                await context.FormOfTrainings.ExecuteDeleteAsync(cancellationToken);
                break;
            default:
                throw new ExcelImportFormatException("Unsupported business table.");
        }
    }
}
