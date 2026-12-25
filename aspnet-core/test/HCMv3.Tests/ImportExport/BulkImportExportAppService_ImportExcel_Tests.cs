using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Abp.UI;
using ClosedXML.Excel;
using HCMv3.ImportExport;
using HCMv3.ImportExport.Dto;
using HCMv3.TimeManagement;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.ImportExport;

/// <summary>
/// Tests for the list screens' "Import Excel" button: <see cref="IBulkImportExportAppService.ImportExcel"/>
/// and <see cref="IBulkImportExportAppService.DownloadImportExcelTemplate"/>, ported from legacy
/// <c>HCM10.Module/Controllers/Import/ImportExcelController</c>.
/// </summary>
// ReSharper disable once InconsistentNaming
public class BulkImportExportAppService_ImportExcel_Tests : AppTestBase
{
    private const int TestTenantId = 1;

    private readonly IBulkImportExportAppService _appService;

    public BulkImportExportAppService_ImportExcel_Tests()
    {
        _appService = Resolve<IBulkImportExportAppService>();
    }

    /// <summary>
    /// The numbers behind the status panel. The test database runs LINQ in memory, so this checks the counts,
    /// not whether SQL Server can translate the query.
    /// </summary>
    [Fact]
    public async Task GetBulkImportStatus_Should_Count_The_Logged_Rows()
    {
        await UsingDbContextAsync(async ctx =>
        {
            foreach (var status in new[] { 0, 0, 1 })
            {
                ctx.BulkUploadLogs.Add(new HCMv3.SystemSecurity.BulkUploadLog
                {
                    TenantId = TestTenantId,
                    Message = "row",
                    Status = status,
                    NoOfEmployee = 3,
                    RunTimeStamp = DateTime.Now,
                    InPeriod = DateTime.Today
                });
            }

            await ctx.SaveChangesAsync();
        });

        var output = await _appService.GetBulkImportStatus();

        output.SummaryAll.ShouldBe(3);
        output.SummarySuccess.ShouldBe(2);
        output.SummaryFailed.ShouldBe(1);
        output.TotalRecords.ShouldBe(3);
    }

    [Fact]
    public async Task ImportExcel_Should_Import_A_List_Named_By_Its_Short_Entity_Name()
    {
        await CreateHolidayCalendarAsync("CAL-APP");

        var output = await _appService.ImportExcel(new ImportExcelInput
        {
            EntityName = "Holiday",
            FileName = "holidays.xlsx",
            FileBase64 = BuildHolidayWorkbook(
                new[] { "APP-1", "National Day", "اليوم الوطني", "CAL-APP" },
                new[] { "APP-2", "Liberation Day", "يوم التحرير", "CAL-APP" })
        });

        output.ModuleName.ShouldBe("Holiday");
        output.TotalRecords.ShouldBe(2);
        output.SuccessfulRecords.ShouldBe(2);
        output.ErrorRecords.ShouldBe(0);
        output.SkippedRecords.ShouldBe(0);
        output.Status.ShouldBe("Data has been imported successfully.");

        await UsingDbContextAsync(async ctx =>
        {
            (await ctx.Holidays.CountAsync(h => h.Code == "APP-1" || h.Code == "APP-2")).ShouldBe(2);
        });
    }

    [Fact]
    public async Task ImportExcel_Should_Leave_Existing_Rows_Alone_When_The_Same_File_Is_Imported_Twice()
    {
        await CreateHolidayCalendarAsync("CAL-TWICE");
        var input = new ImportExcelInput
        {
            EntityName = "Holiday",
            FileBase64 = BuildHolidayWorkbook(new[] { "TWICE-1", "Isra and Miraj", "الإسراء والمعراج", "CAL-TWICE" })
        };

        await _appService.ImportExcel(input);
        var second = await _appService.ImportExcel(input);

        second.SuccessfulRecords.ShouldBe(1);
        second.SkippedRecords.ShouldBe(1);
        second.ErrorRecords.ShouldBe(0);

        await UsingDbContextAsync(async ctx =>
        {
            (await ctx.Holidays.CountAsync(h => h.Code == "TWICE-1")).ShouldBe(1);
        });
    }

    [Fact]
    public async Task ImportExcel_Should_Report_The_Error_Log_As_Status_When_A_Row_Fails()
    {
        await CreateHolidayCalendarAsync("CAL-ERR");

        var output = await _appService.ImportExcel(new ImportExcelInput
        {
            EntityName = "Holiday",
            FileBase64 = BuildHolidayWorkbook(
                new[] { "ERR-1", "Good", "جيد", "CAL-ERR" },
                new[] { "ERR-2", "Bad", "سيئ", "NO-SUCH-CALENDAR" })
        });

        output.TotalRecords.ShouldBe(2);
        output.SuccessfulRecords.ShouldBe(1);
        output.ErrorRecords.ShouldBe(1);
        output.Status.ShouldStartWith("Excel RowNo : 3 - ");
    }

    [Fact]
    public async Task ImportExcel_Should_Accept_The_Full_Type_Name_Too()
    {
        await CreateHolidayCalendarAsync("CAL-FULL");

        var output = await _appService.ImportExcel(new ImportExcelInput
        {
            EntityName = "HCMv3.TimeManagement.Holiday",
            FileBase64 = BuildHolidayWorkbook(new[] { "FULL-1", "One", "واحد", "CAL-FULL" })
        });

        output.SuccessfulRecords.ShouldBe(1);
    }

    [Fact]
    public async Task ImportExcel_Should_Reject_An_Unknown_Entity()
    {
        await Should.ThrowAsync<UserFriendlyException>(() => _appService.ImportExcel(new ImportExcelInput
        {
            EntityName = "NoSuchEntity",
            FileBase64 = BuildHolidayWorkbook(new[] { "X", "X", "X", "X" })
        }));
    }

    [Fact]
    public async Task ImportExcel_Should_Reject_Content_That_Is_Not_Base64()
    {
        var exception = await Should.ThrowAsync<UserFriendlyException>(() => _appService.ImportExcel(new ImportExcelInput
        {
            EntityName = "Holiday",
            FileBase64 = "***not base64***"
        }));

        exception.Message.ShouldBe("Please select a valid Excel file before importing.");
    }

    [Fact]
    public async Task ImportExcel_Should_Reject_A_Column_The_Entity_Does_Not_Have()
    {
        var exception = await Should.ThrowAsync<UserFriendlyException>(() => _appService.ImportExcel(new ImportExcelInput
        {
            EntityName = "Holiday",
            FileBase64 = BuildWorkbook(new[] { "Code", "NotAColumn" }, new[] { "C-1", "x" })
        }));

        exception.Message.ShouldContain("NotAColumn");
    }

    [Fact]
    public async Task DownloadImportExcelTemplate_Should_Return_The_Header_Row_Only()
    {
        var output = await _appService.DownloadImportExcelTemplate(new ImportExcelTemplateInput { EntityName = "Holiday" });

        output.FileName.ShouldBe("Holiday.xlsx");

        using var workbook = new XLWorkbook(new MemoryStream(Convert.FromBase64String(output.Base64Content)));
        var sheet = workbook.Worksheets.First();
        var headers = sheet.Row(1).CellsUsed().Select(c => c.GetString()).ToList();

        headers.ShouldContain("Code");
        headers.ShouldContain("NameEn");
        headers.ShouldContain("HolidayCalendar");
        sheet.LastRowUsed().RowNumber().ShouldBe(1);
    }

    [Fact]
    public async Task DownloadImportExcelTemplate_Should_Reject_An_Unknown_Entity()
    {
        await Should.ThrowAsync<UserFriendlyException>(
            () => _appService.DownloadImportExcelTemplate(new ImportExcelTemplateInput { EntityName = "NoSuchEntity" }));
    }

    private static string BuildHolidayWorkbook(params string[][] rows)
    {
        var all = new[] { new[] { "Code", "NameEn", "NameAr", "HolidayCalendar" } }.Concat(rows).ToArray();
        return BuildWorkbook(all);
    }

    private static string BuildWorkbook(params string[][] rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Sheet1");

        for (var r = 0; r < rows.Length; r++)
        {
            for (var c = 0; c < rows[r].Length; c++)
            {
                sheet.Cell(r + 1, c + 1).SetValue(rows[r][c]);
            }
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return Convert.ToBase64String(stream.ToArray());
    }

    private async Task CreateHolidayCalendarAsync(string code)
    {
        await UsingDbContextAsync(async ctx =>
        {
            ctx.HolidayCalendars.Add(new HolidayCalendar
            {
                TenantId = TestTenantId,
                Code = code,
                NameEn = code,
                NameAr = code
            });

            await ctx.SaveChangesAsync();
        });
    }
}
