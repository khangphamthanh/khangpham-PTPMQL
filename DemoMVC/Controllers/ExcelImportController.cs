using System.Security.Cryptography;
using DocumentFormat.OpenXml.Packaging;
using DemoMVC.Models;
using DemoMVC.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace DemoMVC.Controllers;

public sealed class ExcelImportController(
    ExcelImportService importService,
    IMemoryCache cache,
    UserManager<ApplicationUser> userManager) : Controller
{
    private static readonly TimeSpan UploadLifetime = TimeSpan.FromMinutes(20);
    private const long MaxUploadBytes = 10 * 1024 * 1024;

    public IActionResult Index()
    {
        return View(new ExcelImportViewModel());
    }

    [HttpGet]
    public IActionResult Template(string table)
    {
        try
        {
            var stream = importService.CreateTemplate(table);
            return File(stream,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"{table}-template.xlsx");
        }
        catch (ExcelImportFormatException exception)
        {
            return BadRequest(new { success = false, message = exception.Message });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxUploadBytes)]
    public async Task<IActionResult> Preview(string table, IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0 || file.Length > MaxUploadBytes ||
            !string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return View("Index", new ExcelImportViewModel
            {
                Table = table,
                Error = "Choose a non-empty .xlsx file smaller than 10 MB."
            });
        }

        try
        {
            await using var stream = new MemoryStream();
            await file.CopyToAsync(stream, cancellationToken);
            stream.Position = 0;
            var rows = importService.ReadRows(stream, table);
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var cacheKey = GetCacheKey(token);
            var payload = new PendingExcelImport(
                userManager.GetUserId(User) ?? throw new InvalidOperationException("Authenticated user id is missing."),
                table,
                stream.ToArray());
            cache.Set(cacheKey, payload, UploadLifetime);

            return View("Confirm", new ExcelImportViewModel
            {
                Table = table,
                Token = token,
                RowCount = rows.Count,
                Columns = rows.Count == 0 ? [] : rows[0].Values.Keys.ToArray()
            });
        }
        catch (ExcelImportFormatException exception)
        {
            return View("Index", new ExcelImportViewModel { Table = table, Error = exception.Message });
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or OpenXmlPackageException)
        {
            return View("Index", new ExcelImportViewModel
            {
                Table = table,
                Error = "The uploaded file is not a readable Excel workbook."
            });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(string token, string mode, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token) || !cache.TryGetValue(GetCacheKey(token), out PendingExcelImport? pending) ||
            pending is null || pending.UserId != userManager.GetUserId(User))
        {
            return View("Index", new ExcelImportViewModel
            {
                Error = "This upload has expired or does not belong to the current user. Upload it again."
            });
        }

        if (mode is not ("overwrite" or "append"))
        {
            return BadRequest(new { success = false, message = "Choose overwrite or append." });
        }

        cache.Remove(GetCacheKey(token));
        try
        {
            await using var stream = new MemoryStream(pending.Content, writable: false);
            var rows = importService.ReadRows(stream, pending.Table);
            var result = await importService.ApplyAsync(
                pending.Table,
                rows,
                mode == "overwrite",
                cancellationToken);
            return View("Index", new ExcelImportViewModel
            {
                Table = pending.Table,
                Result = result
            });
        }
        catch (ExcelImportFormatException exception)
        {
            return View("Index", new ExcelImportViewModel { Table = pending.Table, Error = exception.Message });
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or OpenXmlPackageException)
        {
            return View("Index", new ExcelImportViewModel
            {
                Table = pending.Table,
                Error = "The uploaded file is not a readable Excel workbook."
            });
        }
    }

    private static string GetCacheKey(string token) => $"excel-import:{token}";

    private sealed record PendingExcelImport(string UserId, string Table, byte[] Content);
}
