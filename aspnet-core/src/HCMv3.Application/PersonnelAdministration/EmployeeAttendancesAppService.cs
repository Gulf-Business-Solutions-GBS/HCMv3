using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Entities;
using Abp.Domain.Repositories;
using Abp.Extensions;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;
using HCMv3.PersonnelAdministration.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using HCMv3.Workflow.Services;
using HCMv3.PersonnelAdministration.Workflow;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="EmployeeAttendance"/> (ported from legacy XAF EmployeeAttendance business
/// object). Serves both the Attendance tab of an employee's record and the Personnel Administration "Attendance"
/// list.
///
/// <para>
/// Every legacy save rule lives in <see cref="IEmployeeAttendanceCalculationService"/>: the per-unit validation and
/// normalization and the duplicate check (<c>PerformValidation</c>), <c>TotalAttendDays</c> for the Period and
/// Hours units (derived from hours through the employee's duty / roster), and the accrual into the attendance
/// type's linked <see cref="EmployeeAbsenceQuota"/> (<c>UpdateAttendanceQuota</c> / <c>OnDeleting</c>). As with
/// leave, only an EFFECTIVE row (entered by HR, or approved) moves the quota; a row awaiting approval is accrued by
/// the workflow handler when it is approved.
/// </para>
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeAttendances)]
public class EmployeeAttendancesAppService : HCMv3AppServiceBase, IEmployeeAttendancesAppService
{
    private readonly IRepository<EmployeeAttendance> _repository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IAdminTransactionSubmitter _transactionSubmitter;
    private readonly IEmployeeAttendanceCalculationService _attendanceCalculationService;

    public EmployeeAttendancesAppService(
        IRepository<EmployeeAttendance> repository,
        IRepository<Employee> employeeRepository,
        IEmployeeAttendanceCalculationService attendanceCalculationService,
        IAdminTransactionSubmitter transactionSubmitter)
    {
        _repository = repository;
        _employeeRepository = employeeRepository;
        _transactionSubmitter = transactionSubmitter;
        _attendanceCalculationService = attendanceCalculationService;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeAttendanceDto>> GetAll(GetAllEmployeeAttendancesInput input)
    {
        input.Normalize();

        var filter = input.Filter?.Trim();

        var query = _repository.GetAll()
            .Include(a => a.Employee)
            .Include(a => a.AttendanceType)
            .WhereIf(input.EmployeeId.HasValue, a => a.EmployeeId == input.EmployeeId.Value)
            .WhereIf(!filter.IsNullOrWhiteSpace(), a =>
                a.Employee.Code.Contains(filter) ||
                a.Employee.FullNameEn.Contains(filter) ||
                a.Employee.FullNameAr.Contains(filter) ||
                a.AttendanceType.NameEn.Contains(filter) ||
                a.AttendanceType.NameAr.Contains(filter) ||
                a.Comments.Contains(filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeAttendanceDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeAttendanceForEditOutput> GetEmployeeAttendanceForEdit(EntityDto input)
    {
        var entity = await _repository.GetAll()
            .Include(a => a.Employee)
            .FirstOrDefaultAsync(a => a.Id == input.Id)
            ?? throw new EntityNotFoundException(typeof(EmployeeAttendance), input.Id);

        return new GetEmployeeAttendanceForEditOutput
        {
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            EmployeeAttendance = new CreateOrEditEmployeeAttendanceDto
            {
                Id = entity.Id,
                EmployeeId = entity.EmployeeId,
                AttendanceTypeId = entity.AttendanceTypeId,
                AttendanceUnit = entity.AttendanceUnit,
                StartDate = entity.StartDate,
                EndDate = entity.EndDate,
                StartTime = entity.StartTime,
                EndTime = entity.EndTime,
                AttendanceHours = entity.AttendanceHours,
                TotalAttendDays = entity.TotalAttendDays,
                Comments = entity.Comments
            }
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeAttendanceDto input)
    {
        if (input.Id.HasValue)
        {
            await UpdateAsync(input);
        }
        else
        {
            await CreateAsync(input);
        }
    }

    /// <summary>
    /// The attendance as it would be saved, worked out without saving: the legacy per-unit rules (Day and Hours
    /// put End Date on Start Date) and the Hours / Total Attend Days calculation. Lets the form show the
    /// calculated fields as they are typed, as the legacy screen did after each change. A rule the entry breaks
    /// comes back in <see cref="EmployeeAttendanceCalculationDto.Error"/> rather than as an error dialog.
    /// </summary>
    [HttpPost]
    [Abp.Runtime.Validation.DisableValidation] // Runs on a half-filled form; the save-time [Range] rules do not apply.
    public async Task<EmployeeAttendanceCalculationDto> CalculateEmployeeAttendance(CreateOrEditEmployeeAttendanceDto input)
    {
        var entity = MapToEntity(input, new EmployeeAttendance());
        entity.Id = input.Id ?? 0;
        entity.TenantId = AbpSession.TenantId ?? 0;

        string error = null;
        if (entity.EmployeeId > 0 && entity.AttendanceTypeId > 0 && entity.StartDate != default)
        {
            try
            {
                await _attendanceCalculationService.ValidateAndNormalizeAsync(entity);
                await _attendanceCalculationService.ApplyTotalAttendDaysAsync(entity);
            }
            catch (UserFriendlyException ex)
            {
                error = ex.Details.IsNullOrWhiteSpace() ? ex.Message : ex.Message + "\n" + ex.Details;
            }
        }

        return new EmployeeAttendanceCalculationDto
        {
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            AttendanceHours = entity.AttendanceHours,
            TotalAttendDays = entity.TotalAttendDays,
            Error = error
        };
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeAttendances_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeAttendanceDto input)
    {
        var entity = MapToEntity(input, new EmployeeAttendance());
        entity.TenantId = AbpSession.TenantId ?? 0;

        // Legacy OnSaving order (lines 177-178): PerformValidation, then UpdateAttendanceQuota.
        await _attendanceCalculationService.ValidateAndNormalizeAsync(entity);
        await _attendanceCalculationService.ApplyTotalAttendDaysAsync(entity);

        // Routed for approval when the catalog says so, and simply filed when it does not -- the same
        // question the self-service form asks, so the answer no longer depends on which screen was used.
        // recordDirectly is refused unless the type permits a bypass AND the user holds the permission.
        await _transactionSubmitter.CreateAndSubmitAsync(
            _repository,
            entity,
            AttendanceWorkflowTransactionHandler.AttendanceRequestType,
            "ATT",
            entity.AttendanceTypeId,
            input.RecordDirectly);

        // Legacy lines 411-436. A new row has nothing to give back (legacy Oid == -1, line 385).
        if (IsEffective(entity))
        {
            await _attendanceCalculationService.AccrueAttendanceQuotaAsync(entity);
        }
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeAttendances_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeAttendanceDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);

        // Legacy OnLoaded (lines 155-163): what the quota currently carries for this row.
        var previous = AttendanceQuotaSnapshot.Of(entity);
        var wasEffective = IsEffective(entity);

        MapToEntity(input, entity);

        await _attendanceCalculationService.ValidateAndNormalizeAsync(entity);
        await _attendanceCalculationService.ApplyTotalAttendDaysAsync(entity);
        await _repository.UpdateAsync(entity);

        // Legacy lines 383-436: give back what the row accrued before, then accrue what it accrues now.
        if (wasEffective)
        {
            await _attendanceCalculationService.ReleaseAttendanceQuotaAsync(previous);
        }

        if (IsEffective(entity))
        {
            await _attendanceCalculationService.AccrueAttendanceQuotaAsync(entity);
        }
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeAttendances_Delete)]
    public async Task Delete(EntityDto input)
    {
        var entity = await _repository.FirstOrDefaultAsync(input.Id);
        if (entity == null)
        {
            return;
        }

        // Legacy OnDeleting (lines 309-343): the accrued days come off the quota.
        if (IsEffective(entity))
        {
            await _attendanceCalculationService.ReleaseAttendanceQuotaAsync(AttendanceQuotaSnapshot.Of(entity));
        }

        await _repository.DeleteAsync(entity);
    }

    /// <summary>
    /// Employees for the dropdown of the Personnel Administration "Attendance" list, where the employee is chosen
    /// in the dialog rather than given by the employee record.
    /// </summary>
    [HttpPost]
    public async Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeAttendanceEmployeesInput input)
    {
        var filter = input?.Filter?.Trim();

        var items = await _employeeRepository.GetAll()
            .WhereIf(!filter.IsNullOrWhiteSpace(), e =>
                e.Code.Contains(filter) ||
                e.FullNameEn.Contains(filter) ||
                e.FullNameAr.Contains(filter))
            .OrderBy(e => e.Code.Length)
            .ThenBy(e => e.Code)
            .Select(e => new SimpleLookupDto
            {
                Id = e.Id,
                Code = e.Code,
                NameEn = e.FullNameEn,
                NameAr = e.FullNameAr
            })
            .ToListAsync();

        return new ListResultDto<SimpleLookupDto>(items);
    }

    /// <summary>
    /// Whether the row counts today: entered by HR (no workflow status) or approved -- the same test the leave
    /// screen uses. A Draft, Open or Rejected row has accrued nothing.
    /// </summary>
    private static bool IsEffective(EmployeeAttendance entity)
    {
        return entity.WorkflowStatus is null
               or HCMv3.Workflow.RequestStatus.Approved
               or HCMv3.Workflow.RequestStatus.Closed;
    }

    private static EmployeeAttendance MapToEntity(CreateOrEditEmployeeAttendanceDto input, EmployeeAttendance entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.AttendanceTypeId = input.AttendanceTypeId;
        entity.AttendanceUnit = input.AttendanceUnit;
        entity.StartDate = input.StartDate.Date;
        entity.EndDate = input.EndDate.Date;
        entity.StartTime = input.StartTime;
        entity.EndTime = input.EndTime;
        entity.AttendanceHours = input.AttendanceHours;

        // Legacy lines 368-371: for the Day unit the days are typed in and kept. Period and Hours are recalculated
        // from the dates / hours by ApplyTotalAttendDaysAsync, overwriting this.
        entity.TotalAttendDays = input.TotalAttendDays;

        entity.Comments = input.Comments;
        return entity;
    }

    private static EmployeeAttendanceDto ToDto(EmployeeAttendance entity)
    {
        return new EmployeeAttendanceDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            AttendanceTypeId = entity.AttendanceTypeId,
            AttendanceTypeName = entity.AttendanceType?.NameEn,
            AttendanceUnit = entity.AttendanceUnit,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            StartTime = entity.StartTime,
            EndTime = entity.EndTime,
            AttendanceHours = entity.AttendanceHours,
            TotalAttendDays = entity.TotalAttendDays,
            Comments = entity.Comments
        };
    }
}
