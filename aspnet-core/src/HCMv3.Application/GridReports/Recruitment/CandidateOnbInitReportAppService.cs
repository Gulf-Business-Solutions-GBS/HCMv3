using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Linq.Extensions;
using HCMv3.Authorization;
using HCMv3.Dto;
using HCMv3.GridReports.Exporting;
using HCMv3.GridReports.Recruitment.Dto;
using HCMv3.SystemSecurity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.GridReports.Recruitment;

/// <summary>
/// Candidate Onboarding Init analysis grid report -- port of legacy <c>uscRptCandidateOnbInit.ascx.cs</c>.
/// Its <c>Table1()</c> is byte-for-byte identical to <c>uscRptVacancyStatus.ascx.cs</c>'s, so this service
/// delegates to the SAME <see cref="VacancyStatusReportQueryHelper"/> as
/// <see cref="VacancyStatusReportAppService"/> -- see <see cref="Dto.VacancyStatusReportRowDto"/> remarks.
/// Kept as a separate app service/permission/route because it is a separate legacy screen.
///
/// NOT PORTED -- DevExpress/WebForms UI plumbing with no data meaning: the drill-up/drill-down session
/// stack, the ColumnChooser JSON persistence and the callback-panel state machine. The applicant drill-down
/// itself (legacy <c>Table2</c>, opened by double-clicking a vacancy row) is <see cref="GetVacancyApplicants"/>.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_Reports_Analysis_CandidateOnbInit)]
public class CandidateOnbInitReportAppService : GridReportAppServiceBase, ICandidateOnbInitReportAppService
{
    private readonly VacancyStatusReportQueryHelper _queryHelper;

    public CandidateOnbInitReportAppService(VacancyStatusReportQueryHelper queryHelper)
    {
        _queryHelper = queryHelper;
    }

    protected override string LegacyScreenName => "uscRptVacancyStatus";

    protected override string ScreenCaption => "Candidate Onboarding Init";

    [HttpPost]
    public async Task<PagedResultDto<VacancyStatusReportRowDto>> GetCandidateOnbInitReport(GetVacancyStatusReportInput input)
    {
        input.Normalize();

        var baseQuery = _queryHelper.BuildBaseQuery(input.VacancyId, input.VacancyStatus, UseArabicNames);

        var totalCount = await baseQuery.CountAsync();

        var source = await baseQuery
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        var rows = source.Select(ToRow).ToList();
        await _queryHelper.StampAsync(rows, source, UseArabicNames);

        await WriteExecutionLogAsync(ExecutionLogAction.VIEW, BuildParameterString(input), totalCount);

        return new PagedResultDto<VacancyStatusReportRowDto>(totalCount, rows);
    }

    [HttpPost]
    public async Task<FileDto> GetCandidateOnbInitReportToExcel(GetVacancyStatusReportInput input)
    {
        input.Normalize();

        var baseQuery = _queryHelper.BuildBaseQuery(input.VacancyId, input.VacancyStatus, UseArabicNames);

        var source = await baseQuery
            .OrderBy(input.Sorting)
            .ToListAsync();

        var rows = source.Select(ToRow).ToList();
        await _queryHelper.StampAsync(rows, source, UseArabicNames);

        return await ExportToFileAsync(
            "CandidateOnbInit.xlsx",
            rows,
            GetExportColumns(),
            BuildParameterString(input));
    }

    /// <summary>The drill-down under a vacancy row: its applications and applicants (legacy <c>Table2</c>).</summary>
    [HttpPost]
    public async Task<ListResultDto<VacancyApplicantRowDto>> GetVacancyApplicants(GetVacancyApplicantsInput input)
    {
        return new ListResultDto<VacancyApplicantRowDto>(
            await _queryHelper.GetApplicantsAsync(input.VacancyId, UseArabicNames));
    }

    private static VacancyStatusReportRowDto ToRow(VacancyStatusReportQueryHelper.VacancyRow source)
    {
        return new VacancyStatusReportRowDto
        {
            Id = source.VacancyId,
            VacancyId = source.VacancyId,
            Code = source.Code,
            VacancyName = source.VacancyName,
            PublishOn = source.PublishOn,
            ClosedOn = source.ClosedOn
        };
    }

    private static IReadOnlyList<GridReportColumn<VacancyStatusReportRowDto>> GetExportColumns()
    {
        var columns = new List<GridReportColumn<VacancyStatusReportRowDto>>
        {
            new("Code", r => r.Code),
            new("VacancyId", r => r.VacancyId),
            new("VacancyName", r => r.VacancyName),
            new("Company", r => r.Company),
            new("Department", r => r.Department),
            new("PublishOn", r => r.PublishOn),
            new("ClosedOn", r => r.ClosedOn)
        };

        foreach (var status in HCMv3.Recruitment.AppStatusOrder.Display)
        {
            var s = status;
            columns.Add(new GridReportColumn<VacancyStatusReportRowDto>(
                "AppStatus_" + s,
                r => r.StatusCounts.FirstOrDefault(c => c.Status == s)?.Count ?? 0));
        }

        return columns;
    }
}
