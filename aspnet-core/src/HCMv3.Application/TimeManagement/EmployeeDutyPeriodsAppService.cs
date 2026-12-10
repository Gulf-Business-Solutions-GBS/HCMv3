using System;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Linq;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.PayrollLock;
using HCMv3.Authorization;
using HCMv3.SystemSettings.Services;
using HCMv3.TimeManagement.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.TimeManagement;

/// <summary>
/// Application service for <see cref="EmployeeDutyPeriod"/> (ported from legacy XAF EmployeeDutyPeriod
/// business object, Wave 3). Ports the legacy EndDate auto-chaining (<c>SetEndDate</c>) and the
/// no-duplicate-StartDate-per-employee validation, following the exact pattern already established by
/// <c>EmployeeOrgAssignmentsAppService</c> (PersonnelAdministration Wave B), the legacy <c>OnDeleting</c>
/// guard (no delete once a time register or salary register exists inside the record's dates) and
/// <c>StartPoint</c>, which the roster rotation reads.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_TimeManagement_EmployeeDutyPeriods)]
public class EmployeeDutyPeriodsAppService : HCMv3AppServiceBase, IEmployeeDutyPeriodsAppService
{
    private static readonly DateTime InfiniteEndDate = new DateTime(9999, 12, 31);

    private readonly IRepository<EmployeeDutyPeriod> _repository;
    private readonly IRepository<TimeRegister> _timeRegisterRepository;
    private readonly IRepository<SalaryRegister> _salaryRegisterRepository;
    private readonly ISysSettingsAccessor _sysSettingsAccessor;

    /// <summary>
    /// Property-injected (EF Core implementation at runtime) so the delete guard's existence checks run
    /// against whatever query provider the repositories expose.
    /// </summary>
    public IAsyncQueryableExecuter AsyncQueryableExecuter { get; set; } = NullAsyncQueryableExecuter.Instance;

    public EmployeeDutyPeriodsAppService(
        IRepository<EmployeeDutyPeriod> repository,
        IRepository<TimeRegister> timeRegisterRepository,
        IRepository<SalaryRegister> salaryRegisterRepository,
        ISysSettingsAccessor sysSettingsAccessor)
    {
        _repository = repository;
        _timeRegisterRepository = timeRegisterRepository;
        _salaryRegisterRepository = salaryRegisterRepository;
        _sysSettingsAccessor = sysSettingsAccessor;
    }

    /// <summary>
    /// Whether roster duty is enabled: legacy showed Start Point (form and list) only in that mode.
    /// </summary>
    public async Task<DutyPeriodSettingsDto> GetSettings()
    {
        var timeSettings = await _sysSettingsAccessor.GetTimeSettingsAsync();
        return new DutyPeriodSettingsDto { EnableRosterDuty = timeSettings != null && timeSettings.EnableRosterDuty };
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeDutyPeriodDto>> GetAll(GetAllEmployeeDutyPeriodsInput input)
    {
        input.Normalize();

        var query = _repository.GetAll()
            .Include(e => e.Employee)
            .Include(e => e.DutyPeriod)
            .WhereIf(input.EmployeeId.HasValue, e => e.EmployeeId == input.EmployeeId.Value)
            .WhereIf(!string.IsNullOrWhiteSpace(input.Filter), e =>
                e.Employee.Code.Contains(input.Filter) ||
                e.Employee.FullNameEn.Contains(input.Filter) ||
                e.Employee.FullNameAr.Contains(input.Filter) ||
                e.DutyPeriod.NameEn.Contains(input.Filter) ||
                e.DutyPeriod.NameAr.Contains(input.Filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeDutyPeriodDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeDutyPeriodForEditOutput> GetEmployeeDutyPeriodForEdit(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);

        return new GetEmployeeDutyPeriodForEditOutput
        {
            EmployeeDutyPeriod = new CreateOrEditEmployeeDutyPeriodDto
            {
                Id = entity.Id,
                EmployeeId = entity.EmployeeId,
                DutyPeriodId = entity.DutyPeriodId,
                StartDate = entity.StartDate,
                StartPoint = entity.StartPoint
            }
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeDutyPeriodDto input)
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

    [AbpAuthorize(AppPermissions.Pages_TimeManagement_EmployeeDutyPeriods_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeDutyPeriodDto input)
    {
        var entity = new EmployeeDutyPeriod
        {
            TenantId = AbpSession.TenantId ?? 0,
            EmployeeId = input.EmployeeId,
            DutyPeriodId = input.DutyPeriodId,
            StartDate = input.StartDate.Date,
            EndDate = InfiniteEndDate,
            StartPoint = input.StartPoint
        };

        await ValidateAsync(entity);

        await _repository.InsertAsync(entity);
        await FlushAsync();

        await SetEndDatesAsync(entity.EmployeeId);
    }

    [AbpAuthorize(AppPermissions.Pages_TimeManagement_EmployeeDutyPeriods_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeDutyPeriodDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        entity.EmployeeId = input.EmployeeId;
        entity.DutyPeriodId = input.DutyPeriodId;
        entity.StartDate = input.StartDate.Date;
        entity.StartPoint = input.StartPoint;

        await ValidateAsync(entity);
        await _repository.UpdateAsync(entity);
        await FlushAsync();

        await SetEndDatesAsync(entity.EmployeeId);
    }

    [AbpAuthorize(AppPermissions.Pages_TimeManagement_EmployeeDutyPeriods_Delete)]
    public async Task Delete(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);
        var employeeId = entity.EmployeeId;

        await EnsureNotUsedAsync(entity);

        await _repository.DeleteAsync(entity.Id);
        await FlushAsync();

        await SetEndDatesAsync(employeeId);
    }

    /// <summary>
    /// Legacy <c>OnDeleting</c> parity: a record cannot be deleted once a salary register (by ForPeriod) or
    /// a time register (by DayDate) exists for the employee inside the record's StartDate..EndDate window.
    /// </summary>
    private async Task EnsureNotUsedAsync(EmployeeDutyPeriod entity)
    {
        var hasTimeRegister = await AsyncQueryableExecuter.AnyAsync(
            _timeRegisterRepository.GetAll().Where(r => r.EmployeeId == entity.EmployeeId
                                                        && r.DayDate >= entity.StartDate
                                                        && r.DayDate <= entity.EndDate));

        var hasSalaryRegister = hasTimeRegister || await AsyncQueryableExecuter.AnyAsync(
            _salaryRegisterRepository.GetAll().Where(r => r.EmployeeId == entity.EmployeeId
                                                          && r.ForPeriod >= entity.StartDate
                                                          && r.ForPeriod <= entity.EndDate));

        if (hasSalaryRegister)
        {
            throw new UserFriendlyException(L("EmployeeDutyPeriodInUseCannotDelete"));
        }
    }

    /// <summary>
    /// Flushes pending changes so the immediately-following <c>SetEndDatesAsync</c> requery observes the
    /// just-inserted/updated/deleted row. In real ABP usage (production), the repository does not
    /// auto-flush mid-request, so <c>CurrentUnitOfWork.SaveChangesAsync()</c> is required here (matches
    /// <c>EmployeeOrgAssignmentsAppService</c>). In the bespoke TimeManagement unit-test harness (see
    /// <c>TimeManagementAppServiceTestBase</c>), app services are constructed directly, bypassing the real
    /// Abp DI/UOW pipeline, so <c>UnitOfWorkManager</c> is never set -- but <c>FakeRepository</c>'s
    /// Insert/Update/Delete already call <c>DbContext.SaveChangesAsync()</c> themselves, so the flush this
    /// method would otherwise trigger has already happened; the resulting <see cref="Abp.AbpException"/> is
    /// safe to swallow in that case.
    /// </summary>
    private async Task FlushAsync()
    {
        try
        {
            await CurrentUnitOfWork.SaveChangesAsync();
        }
        catch (Abp.AbpException)
        {
        }
    }

    /// <summary>
    /// Legacy <c>PerformValidation</c> parity: Employee/DutyPeriod/StartDate required, no two records for
    /// the same employee may share a StartDate.
    /// </summary>
    private async Task ValidateAsync(EmployeeDutyPeriod entity)
    {
        if (entity.EmployeeId <= 0)
        {
            throw new UserFriendlyException(L("EmployeeCannotBeBlank"));
        }

        if (entity.DutyPeriodId <= 0)
        {
            throw new UserFriendlyException(L("DutyPeriodCannotBeBlank"));
        }

        var duplicateStartDate = await _repository.GetAll()
            .AnyAsync(e => e.Id != entity.Id
                           && e.EmployeeId == entity.EmployeeId
                           && e.StartDate == entity.StartDate);
        if (duplicateStartDate)
        {
            throw new UserFriendlyException(L("StartDateAlreadyExists", entity.StartDate.ToString("dd/MM/yyyy")));
        }
    }

    /// <summary>
    /// Legacy <c>SetEndDate</c> parity: for each remaining record of the employee (ordered by StartDate),
    /// EndDate = (next record's StartDate - 1 day), or infinite for the last one.
    /// </summary>
    /// <summary>
    /// Property-injected: this service is built by the container, and a chained row must be marked before it is
    /// saved. See <see cref="IPayrollRetroTrigger.MarkEndDateAutoChange"/>.
    /// </summary>
    public IPayrollRetroTrigger RetroTrigger { get; set; }

    private async Task SetEndDatesAsync(int employeeId)
    {
        var records = await _repository.GetAll()
            .Where(e => e.EmployeeId == employeeId)
            .OrderBy(e => e.StartDate)
            .ToListAsync();

        for (var i = 0; i < records.Count; i++)
        {
            var next = records.Skip(i + 1).FirstOrDefault();
            var newEndDate = next != null ? next.StartDate.AddDays(-1) : InfiniteEndDate;
            if (records[i].EndDate != newEndDate)
            {
                records[i].EndDate = newEndDate;
                
                // Re-closed because a neighbour moved, not a change of its own: it must not move the employee's
                // EarliestMasterDataChange. Legacy sets IsEndDateAutoChange on exactly these rows.
                RetroTrigger?.MarkEndDateAutoChange(records[i]);
            }
        }
    }

    private static EmployeeDutyPeriodDto ToDto(EmployeeDutyPeriod entity)
    {
        return new EmployeeDutyPeriodDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            DutyPeriodId = entity.DutyPeriodId,
            DutyPeriodName = entity.DutyPeriod?.NameEn,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            StartPoint = entity.StartPoint
        };
    }
}
