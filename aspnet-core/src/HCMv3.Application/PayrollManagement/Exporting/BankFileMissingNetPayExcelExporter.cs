using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Abp.Timing;
using HCMv3.DataExporting.Excel.MiniExcel;
using HCMv3.Dto;
using HCMv3.PayrollManagement.Dto;
using HCMv3.Storage;
using MiniExcelLibs;

namespace HCMv3.PayrollManagement.Exporting;

public interface IBankFileMissingNetPayExcelExporter
{
    Task<FileDto> ExportToFile(List<BankFileMissingNetPayDto> registers);
}

/// <summary>
/// Legacy <c>uscBankFile.btnExportNetPayWarning_Click</c> and <c>CreateMissingNetPayWorkbook</c>: the registers the
/// popup lists, in its four columns, on a sheet named "Missing Net Pay".
/// </summary>
public class BankFileMissingNetPayExcelExporter : MiniExcelExcelExporterBase, IBankFileMissingNetPayExcelExporter
{
    private const string SheetName = "Missing Net Pay";

    private readonly ITempFileCacheManager _tempFileCacheManager;

    public BankFileMissingNetPayExcelExporter(ITempFileCacheManager tempFileCacheManager)
        : base(tempFileCacheManager)
    {
        _tempFileCacheManager = tempFileCacheManager;
    }

    public Task<FileDto> ExportToFile(List<BankFileMissingNetPayDto> registers)
    {
        var items = registers.Select(r => new Dictionary<string, object>
        {
            { L("EmployeeCode"), r.EmployeeCode },
            { L("EmployeeName"), r.EmployeeName },
            { L("ForPeriod"), r.ForPeriodText },
            { L("BankFileRegisterType"), L(r.IsRetro ? "Retro" : "Main") }
        }).ToList();

        return CreateExcelPackageAsync(
            "BankFileMissingNetPay_" + Clock.Now.ToString("yyyyMMdd_HHmmss") + ".xlsx", items);
    }

    protected override async Task SaveAsync(List<Dictionary<string, object>> items, FileDto file)
    {
        using var stream = new MemoryStream();
        await stream.SaveAsAsync(items, sheetName: SheetName);
        _tempFileCacheManager.SetFile(file.FileToken, stream.ToArray());
    }
}
