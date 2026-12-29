using System;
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

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="EmployeeSeparation"/> (legacy LHRMS "Employee Exit"), used by the employee
/// record's Separation tab and the Personnel Administration "Employee Exit" list.
///
/// <para>Save follows legacy <c>OnSaving</c> step for step:</para>
/// <list type="number">
/// <item><description><b>Calculations</b> (legacy <c>RecomputeNoticePeriod</c>/<c>RecomputePlannedLastDate</c>): the
/// notice period is worked out from the dates; the planned last day is the last day in service as first entered
/// and does not move on later edits.</description></item>
/// <item><description><b>PerformValidations</b>: last day not before submission; the stored record's employee must not
/// be settled or have a later on-hold (<c>ValidatePreviousEntry</c>); the employee being saved must not be settled,
/// must not already have an un-revoked exit, must not have a later on-hold, and must not be on a leave that still
/// needs its return date unless "Exit Without Leave Return" is ticked (#6007).</description></item>
/// <item><description><b>SaveOtherInfo</b>: contract end date, on-hold row, time register days after the last day,
/// payroll retro date, and advance end of service.</description></item>
/// <item><description>A newly revoked exit reactivates the employee (<c>ReactivateAfterExitRemoval</c>).</description></item>
/// </list>
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeSeparations)]
public class EmployeeSeparationsAppService : HCMv3AppServiceBase, IEmployeeSeparationsAppService
{
    private readonly IRepository<EmployeeSeparation> _repository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly ISeparationOnHoldService _separationOnHoldService;
    private readonly IEmployeeIndemnityQuotaSyncService _indemnityQuotaSyncService;
    private readonly IEmployeeSeparationExitService _exitService;

    public EmployeeSeparationsAppService(
        IRepository<EmployeeSeparation> repository,
        IRepository<Employee> employeeRepository,
        ISeparationOnHoldService separationOnHoldService,
        IEmployeeIndemnityQuotaSyncService indemnityQuotaSyncService,
        IEmployeeSeparationExitService exitService)
    {
        _repository = repository;
        _employeeRepository = employeeRepository;
        _separationOnHoldService = separationOnHoldService;
        _indemnityQuotaSyncService = indemnityQuotaSyncService;
        _exitService = exitService;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeSeparationDto>> GetAll(GetAllEmployeeSeparationsInput input)
    {
        input.Normalize();

        var filter = input.Filter?.Trim();

        var query = _repository.GetAll()
            .Include(s => s.Employee)
            .Include(s => s.SeparationReason)
            .WhereIf(input.EmployeeId.HasValue, s => s.EmployeeId == input.EmployeeId.Value)
            .WhereIf(!filter.IsNullOrWhiteSpace(), s =>
                s.Employee.Code.Contains(filter) ||
                s.Employee.FullNameEn.Contains(filter) ||
                s.Employee.FullNameAr.Contains(filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeSeparationDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeSeparationForEditOutput> GetEmployeeSeparationForEdit(EntityDto input)
    {
        var entity = await _repository.GetAll()
            .Include(s => s.Employee)
            .FirstOrDefaultAsync(s => s.Id == input.Id)
            ?? throw new EntityNotFoundException(typeof(EmployeeSeparation), input.Id);

        return new GetEmployeeSeparationForEditOutput
        {
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            EmployeeSeparation = new CreateOrEditEmployeeSeparationDto
            {
                Id = entity.Id,
                EmployeeId = entity.EmployeeId,
                SubmissionDate = entity.SubmissionDate,
                LastDayInService = entity.LastDayInService,
                NoticePeriodDays = entity.NoticePeriodDays,
                PlannedLastDayInService = entity.PlannedLastDayInService,
                SeparationType = entity.SeparationType,
                SeparationReasonId = entity.SeparationReasonId,
                ExitWithoutLeaveReturn = entity.ExitWithoutLeaveReturn,
                RevokeDate = entity.RevokeDate,
                OnHoldFromDate = entity.OnHoldFromDate,
                OnHoldTillDate = entity.OnHoldTillDate,
                OnHoldAll = entity.OnHoldAll,
                OnHoldBasicPay = entity.OnHoldBasicPay,
                OnHoldLeavePay = entity.OnHoldLeavePay,
                OnHoldIndemnityPay = entity.OnHoldIndemnityPay,
                OnHoldAirTicketPay = entity.OnHoldAirTicketPay,
                OnHoldLoanDeduction = entity.OnHoldLoanDeduction,
                OnHoldAllEarnings = entity.OnHoldAllEarnings,
                OnHoldAllDeductions = entity.OnHoldAllDeductions,
                BankTransfer = entity.BankTransfer,
                RevokeComments = entity.RevokeComments,
                Comments = entity.Comments,
                EmployeeActionId = entity.EmployeeActionId
            }
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeSeparationDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeSeparations_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeSeparationDto input)
    {
        var entity = MapToEntity(input, new EmployeeSeparation());
        entity.TenantId = AbpSession.TenantId ?? 0;

        // Legacy RecomputePlannedLastDate: a new exit plans to end on the last day in service.
        entity.PlannedLastDayInService = entity.LastDayInService;
        entity.NoticePeriodDays = await _exitService.CalculateNoticePeriodDaysAsync(entity.SubmissionDate, entity.LastDayInService);

        // PerformValidations. A new exit has no previous values, so ValidatePreviousEntry has nothing to check.
        Validate(entity);
        await _exitService.EnsureNotSettledAsync(entity.EmployeeId, entity.SubmissionDate);
        await _exitService.EnsureNoOtherActiveExitAsync(entity.EmployeeId, entity.SubmissionDate, null);
        await _separationOnHoldService.EnsureNoLaterOnHoldAsync(entity, null, null);
        await _exitService.EnsureLeaveReturnHandledAsync(entity);

        // SaveOtherInfo. The exit is saved first so the retro-reason line can name it.
        entity.Id = await _repository.InsertAndGetIdAsync(entity);
        await _exitService.ApplyAsync(entity);
        await _separationOnHoldService.ApplyAsync(entity, null, null);
        await ApplyAdvanceEndOfServiceAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeSeparations_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeSeparationDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);

        // Legacy prev* values (OnLoaded): the record as stored, before this edit.
        var previousEmployeeId = entity.EmployeeId;
        var previousSubmissionDate = entity.SubmissionDate;
        var previousLastDayInService = entity.LastDayInService;
        var previousOnHoldFromDate = entity.OnHoldFromDate;
        var previousRevokeDate = entity.RevokeDate;
        var previousPlannedLastDayInService = entity.PlannedLastDayInService;

        MapToEntity(input, entity);

        // Legacy RecomputePlannedLastDate: once set, the planned last day stays as first planned.
        entity.PlannedLastDayInService = previousPlannedLastDayInService == default
            ? entity.LastDayInService
            : previousPlannedLastDayInService;
        entity.NoticePeriodDays = await _exitService.CalculateNoticePeriodDaysAsync(entity.SubmissionDate, entity.LastDayInService);

        // PerformValidations: ValidatePreviousEntry (the record as stored), then the values being saved.
        Validate(entity);
        await _exitService.EnsureNotSettledAsync(previousEmployeeId, previousSubmissionDate);
        await _exitService.EnsureNotSettledAsync(entity.EmployeeId, entity.SubmissionDate);
        await _exitService.EnsureNoOtherActiveExitAsync(entity.EmployeeId, entity.SubmissionDate, entity.Id);
        await _separationOnHoldService.EnsureNoLaterOnHoldAsync(entity, previousEmployeeId, previousOnHoldFromDate);
        await _exitService.EnsureLeaveReturnHandledAsync(entity);

        // SaveOtherInfo.
        await _exitService.ApplyAsync(entity);
        await _separationOnHoldService.ApplyAsync(entity, previousEmployeeId, previousOnHoldFromDate);
        await ApplyAdvanceEndOfServiceAsync(entity);

        // Legacy: revoking an exit whose last day has passed makes the employee active again.
        if (!previousRevokeDate.HasValue && entity.RevokeDate.HasValue)
        {
            await _exitService.ReactivateAfterExitRemovalAsync(previousEmployeeId, entity.Id, previousLastDayInService);
        }

        await _repository.UpdateAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeSeparations_Delete)]
    public async Task Delete(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);

        // Legacy OnDeleting: ValidatePreviousEntry, delete the hold this exit created, reactivate the employee.
        await _exitService.EnsureNotSettledAsync(entity.EmployeeId, entity.SubmissionDate);
        await _separationOnHoldService.EnsureNoLaterOnHoldAsync(null, entity.EmployeeId, entity.OnHoldFromDate);
        await _separationOnHoldService.RemoveAsync(entity.EmployeeId, entity.OnHoldFromDate);
        await _exitService.ReactivateAfterExitRemovalAsync(entity.EmployeeId, entity.Id, entity.LastDayInService);

        await _repository.DeleteAsync(entity);
    }

    /// <summary>
    /// Employees for the dropdown of the Personnel Administration "Employee Exit" list, where the employee is chosen
    /// in the dialog rather than given by the employee record.
    /// </summary>
    [HttpPost]
    public async Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeSeparationEmployeesInput input)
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
    /// The notice period the dialog shows as the dates are typed (legacy <c>RecomputeNoticePeriod</c>). Save works
    /// it out again, so this is display only.
    /// </summary>
    [HttpPost]
    public Task<int> GetNoticePeriodDays(GetEmployeeSeparationNoticePeriodInput input)
    {
        return _exitService.CalculateNoticePeriodDaysAsync(input.SubmissionDate, input.LastDayInService);
    }

    /// <summary>
    /// Legacy <c>SaveOtherInfo</c> "Advance EndOfService": a reason that allows advance end of service accrues the
    /// employee's Indemnity Quota up to the last day in service, so indemnity can be paid before that day.
    /// </summary>
    private Task ApplyAdvanceEndOfServiceAsync(EmployeeSeparation entity)
    {
        return _indemnityQuotaSyncService.ApplyAdvanceEndOfServiceAsync(
            entity.EmployeeId, entity.SeparationReasonId, entity.LastDayInService);
    }

    /// <summary>Legacy <c>PerformValidations</c> required-field checks the DTO cannot express.</summary>
    private void Validate(EmployeeSeparation entity)
    {
        if (entity.SubmissionDate == default)
        {
            throw new UserFriendlyException(L("SubmissionDateCannotBeBlank"));
        }

        if (entity.LastDayInService == default)
        {
            throw new UserFriendlyException(L("LastDayInServiceCannotBeBlank"));
        }

        if (entity.LastDayInService.Date < entity.SubmissionDate.Date)
        {
            throw new UserFriendlyException(L("LastDayInServiceCannotBeEarlierThanSubmissionDate"));
        }
    }

    private static EmployeeSeparation MapToEntity(CreateOrEditEmployeeSeparationDto input, EmployeeSeparation entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.SubmissionDate = input.SubmissionDate.Date;
        // Legacy RecomputeLastDayInService: left blank, the last day in service is the submission date.
        entity.LastDayInService = input.LastDayInService == default
            ? input.SubmissionDate.Date
            : input.LastDayInService.Date;
        entity.SeparationType = input.SeparationType;
        entity.SeparationReasonId = input.SeparationReasonId;
        entity.ExitWithoutLeaveReturn = input.ExitWithoutLeaveReturn;
        entity.RevokeDate = input.RevokeDate?.Date;
        entity.OnHoldFromDate = input.OnHoldFromDate?.Date;
        entity.OnHoldTillDate = input.OnHoldTillDate?.Date;
        entity.OnHoldAll = input.OnHoldAll;
        entity.OnHoldBasicPay = input.OnHoldBasicPay;
        entity.OnHoldLeavePay = input.OnHoldLeavePay;
        entity.OnHoldIndemnityPay = input.OnHoldIndemnityPay;
        entity.OnHoldAirTicketPay = input.OnHoldAirTicketPay;
        entity.OnHoldLoanDeduction = input.OnHoldLoanDeduction;
        entity.OnHoldAllEarnings = input.OnHoldAllEarnings;
        entity.OnHoldAllDeductions = input.OnHoldAllDeductions;
        entity.BankTransfer = input.BankTransfer;
        entity.RevokeComments = input.RevokeComments;
        entity.Comments = input.Comments;
        entity.EmployeeActionId = input.EmployeeActionId ?? entity.EmployeeActionId;
        return entity;
    }

    private static EmployeeSeparationDto ToDto(EmployeeSeparation entity)
    {
        return new EmployeeSeparationDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            SubmissionDate = entity.SubmissionDate,
            LastDayInService = entity.LastDayInService,
            NoticePeriodDays = entity.NoticePeriodDays,
            PlannedLastDayInService = entity.PlannedLastDayInService,
            SeparationType = entity.SeparationType,
            SeparationReasonId = entity.SeparationReasonId,
            SeparationReasonName = entity.SeparationReason?.NameEn,
            ExitWithoutLeaveReturn = entity.ExitWithoutLeaveReturn,
            RevokeDate = entity.RevokeDate,
            OnHoldFromDate = entity.OnHoldFromDate,
            OnHoldTillDate = entity.OnHoldTillDate,
            RevokeComments = entity.RevokeComments,
            Comments = entity.Comments
        };
    }
}
