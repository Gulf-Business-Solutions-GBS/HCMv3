using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Extensions;
using Abp.Linq.Extensions;
using Abp.Timing;
using HCMv3.Authorization;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;
using HCMv3.PersonnelAdministration.Services;
using HCMv3.SystemSettings.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="EmployeeFnFPayment"/> (ported from legacy XAF EmployeeFnFPayment, the
/// "End of Service" screen).
///
/// <para>Saving and deleting run legacy's F&amp;F side effects through <see cref="IFullAndFinalSettlementService"/>:
/// the validations, the indemnity (<c>EmployeeGratuity</c>) row the end-of-service off-cycle pays from, leave
/// encashment, ticket compensation, the indemnity pay adjustment, and the employee going inactive.
/// The asset check, bonus pay, loans, the position and the login go through
/// <see cref="IFullAndFinalExitService"/>, called from the settlement service at legacy's own points.</para>
///
/// <para>The screen's calculated read-outs (legacy's non-persisted getters) come from
/// <see cref="GetFullAndFinalBalances"/> (per employee) and <see cref="GetFullAndFinalAmounts"/> (per entered
/// date and days). <c>IndemnityCompensateAmount</c> is read-only in legacy and is worked out again on save.</para>
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeFnFPayments)]
public class EmployeeFnFPaymentsAppService : HCMv3AppServiceBase, IEmployeeFnFPaymentsAppService
{
    private readonly IRepository<EmployeeFnFPayment> _repository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IRepository<EmployeeSeparation> _separationRepository;
    private readonly IRepository<EmployeeBasicPay> _basicPayRepository;
    private readonly IRepository<EmployeeBasicPayDetail> _basicPayDetailRepository;
    private readonly IRepository<EmployeeSponsor> _sponsorRepository;
    private readonly IFullAndFinalSettlementService _settlementService;
    private readonly IFullAndFinalExitService _exitService;
    private readonly ISysSettingsAccessor _settings;

    public EmployeeFnFPaymentsAppService(
        IRepository<EmployeeFnFPayment> repository,
        IRepository<Employee> employeeRepository,
        IRepository<EmployeeSeparation> separationRepository,
        IRepository<EmployeeBasicPay> basicPayRepository,
        IRepository<EmployeeBasicPayDetail> basicPayDetailRepository,
        IRepository<EmployeeSponsor> sponsorRepository,
        IFullAndFinalSettlementService settlementService,
        IFullAndFinalExitService exitService,
        ISysSettingsAccessor settings)
    {
        _repository = repository;
        _employeeRepository = employeeRepository;
        _separationRepository = separationRepository;
        _basicPayRepository = basicPayRepository;
        _basicPayDetailRepository = basicPayDetailRepository;
        _sponsorRepository = sponsorRepository;
        _settlementService = settlementService;
        _exitService = exitService;
        _settings = settings;
    }

    public async Task<FullAndFinalBalancesDto> GetFullAndFinalBalances(EntityDto input)
    {
        var employeeId = input.Id;
        var balances = await _settlementService.GetBalancesAsync(employeeId);

        var dto = new FullAndFinalBalancesDto
        {
            LeaveAccrualDays = balances.LeaveAccrualDays,
            LeaveRemainingDays = balances.LeaveRemainingDays,
            GratuityAccrualDays = balances.GratuityAccrualDays,
            GratuityRemainingDays = balances.GratuityRemainingDays,
            SuggestedIndemnityDays = balances.SuggestedIndemnityDays,
            TicketAccrualCount = balances.TicketAccrualCount,
            TicketRemainingCount = balances.TicketRemainingCount,
            Dependant1TicketCount = balances.Dependant1TicketCount,
            Dependant1TicketRemainingCount = balances.Dependant1TicketRemainingCount,
            Dependant2TicketCount = balances.Dependant2TicketCount,
            Dependant2TicketRemainingCount = balances.Dependant2TicketRemainingCount,
            Dependant3TicketCount = balances.Dependant3TicketCount,
            Dependant3TicketRemainingCount = balances.Dependant3TicketRemainingCount,
            AutoFillLeaveCompensateDays = balances.AutoFillLeaveCompensateDays,
            AutoFillGratuityCompensateDays = balances.AutoFillGratuityCompensateDays,
            LoanDueAmount = balances.LoanDueAmount,
            LoanBalanceDueAmount = balances.LoanBalanceDueAmount,
            SuggestedBonusPay = balances.SuggestedBonusPay
        };

        // Legacy EmployeeFnfPaymentController.OnViewControlsCreated: with auto-fill on, the two compensate-day
        // fields are editable only when EditableAutoFillFnFCompensation is on too.
        var payrollSettings = await _settings.GetPayrollSettingsAsync();
        var autoFill = payrollSettings?.AutoFillFnFCompensation ?? false;
        dto.CompensateDaysEditable = !autoFill || (payrollSettings?.EditableAutoFillFnFCompensation ?? false);

        // Legacy "Basic Info" tab.
        dto.JoiningDate = await _employeeRepository.GetAll()
            .Where(e => e.Id == employeeId)
            .Select(e => (DateTime?)e.JoiningDate)
            .FirstOrDefaultAsync();
        dto.LastDayInService = await LastDayInServiceAsync(employeeId);
        dto.TotalUnpaidDays = await _settlementService.GetTotalUnpaidDaysAsync(employeeId);

        // Legacy BasicPayStart/End/Total and the BasicPay grid: the basic pay current TODAY (not the compensation date).
        var today = Clock.Now.Date;
        var basicPay = await _basicPayRepository.GetAll()
            .Where(r => r.EmployeeId == employeeId && r.StartDate <= today && r.EndDate >= today)
            .OrderBy(r => r.Id)
            .FirstOrDefaultAsync();
        if (basicPay != null)
        {
            dto.BasicPayStart = basicPay.StartDate;
            dto.BasicPayEnd = basicPay.EndDate;
            dto.BasicTotal = basicPay.Amount;
            dto.BasicPayDetails = await _basicPayDetailRepository.GetAll()
                .Where(r => r.EmployeeBasicPayId == basicPay.Id)
                .OrderBy(r => r.Id)
                .Select(r => new FullAndFinalBasicPayDetailDto
                {
                    WageTypeName = r.WageType.NameEn,
                    Amount = r.Amount,
                    CurrencyName = r.Currency.NameEn
                })
                .ToListAsync();
        }

        // Legacy "Sponsor Info" tab: sponsor assignments current today.
        dto.Sponsors = await _sponsorRepository.GetAll()
            .Where(r => r.EmployeeId == employeeId && r.StartDate <= today && r.EndDate >= today)
            .OrderBy(r => r.StartDate)
            .Select(r => new FullAndFinalSponsorDto
            {
                SponsorName = r.Sponsor.NameEn,
                StartDate = r.StartDate,
                EndDate = r.EndDate,
                GovtJobTitleName = r.GovtJobTitle.NameEn,
                EmpSponsorRelation = r.EmpSponsorRelation,
                ContractSalary = r.ContractSalary,
                SalaryCurrencyName = r.SalaryCurrency.NameEn,
                ResidencyType = r.ResidencyType,
                WorkVisaTypeName = r.WorkVisaType.NameEn
            })
            .ToListAsync();

        dto.PendingLoans = (await _exitService.GetPendingLoansAsync(employeeId))
            .Select(l => new FullAndFinalPendingLoanDto { LoanTypeName = l.LoanTypeName, BalanceDueAmount = l.BalanceDueAmount })
            .ToList();

        return dto;
    }

    [HttpPost]
    public async Task<FullAndFinalAmountsDto> GetFullAndFinalAmounts(GetFullAndFinalAmountsInput input)
    {
        var amounts = await _settlementService.GetAmountsAsync(
            input.EmployeeId,
            input.CompensationDate?.Date ?? default,
            input.LeaveCompensateDays,
            input.GratuityCompensateDays,
            input.IndemnityPayAdjustment);

        return new FullAndFinalAmountsDto
        {
            ExpectedLeaveAmount = amounts.ExpectedLeaveAmount,
            SuggestedCompensateDays = amounts.SuggestedCompensateDays,
            SuggestedCompensateAmount = amounts.SuggestedCompensateAmount,
            IndemnityCompensateAmount = amounts.IndemnityCompensateAmount,
            TotalIndemnityPay = amounts.TotalIndemnityPay
        };
    }

    /// <summary>
    /// Legacy <c>EmpEmployee</c> (EmployeeFnFPayment.cs line 42): employees with an un-revoked exit whose latest
    /// exit (by submission date) has no F&amp;F on or after its submission date.
    /// </summary>
    [HttpPost]
    public async Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeFnFPaymentEmployeesInput input)
    {
        var filter = input?.Filter?.Trim();

        var latestSubmissionByEmployee = (await _separationRepository.GetAll()
                .Where(s => s.RevokeDate == null)
                .Select(s => new { s.EmployeeId, s.SubmissionDate })
                .ToListAsync())
            .GroupBy(s => s.EmployeeId)
            .ToDictionary(g => g.Key, g => g.Max(s => s.SubmissionDate));

        if (latestSubmissionByEmployee.Count == 0)
        {
            return new ListResultDto<SimpleLookupDto>(new List<SimpleLookupDto>());
        }

        var separatedIds = latestSubmissionByEmployee.Keys.ToList();
        var latestFnFByEmployee = (await _repository.GetAll()
                .Where(f => separatedIds.Contains(f.EmployeeId))
                .Select(f => new { f.EmployeeId, f.CompensationDate })
                .ToListAsync())
            .GroupBy(f => f.EmployeeId)
            .ToDictionary(g => g.Key, g => g.Max(f => f.CompensationDate));

        var validIds = latestSubmissionByEmployee
            .Where(e => !latestFnFByEmployee.TryGetValue(e.Key, out var compensationDate) || compensationDate < e.Value)
            .Select(e => e.Key)
            .ToList();

        var items = await _employeeRepository.GetAll()
            .Where(e => validIds.Contains(e.Id))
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

    [HttpPost]
    public async Task<PagedResultDto<EmployeeFnFPaymentDto>> GetAll(GetAllEmployeeFnFPaymentsInput input)
    {
        input.Normalize();

        var filter = input.Filter?.Trim();

        var query = _repository.GetAll()
            .Include(f => f.Employee)
            .WhereIf(input.EmployeeId.HasValue, f => f.EmployeeId == input.EmployeeId.Value)
            .WhereIf(!filter.IsNullOrWhiteSpace(), f =>
                f.Employee.Code.Contains(filter) ||
                f.Employee.FullNameEn.Contains(filter) ||
                f.Employee.FullNameAr.Contains(filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        // Legacy list column "Last Day In Service" is the employee's latest un-revoked exit.
        var employeeIds = items.Select(f => f.EmployeeId).Distinct().ToList();
        var lastDayByEmployee = (await _separationRepository.GetAll()
                .Where(s => employeeIds.Contains(s.EmployeeId) && s.RevokeDate == null)
                .Select(s => new { s.EmployeeId, s.LastDayInService })
                .ToListAsync())
            .GroupBy(s => s.EmployeeId)
            .ToDictionary(g => g.Key, g => g.Max(s => s.LastDayInService));

        var dtos = items.Select(entity =>
        {
            var dto = ToDto(entity);
            dto.LastDayInService = lastDayByEmployee.TryGetValue(entity.EmployeeId, out var lastDay) ? lastDay : null;
            return dto;
        }).ToList();

        return new PagedResultDto<EmployeeFnFPaymentDto>(totalCount, dtos);
    }

    public async Task<GetEmployeeFnFPaymentForEditOutput> GetEmployeeFnFPaymentForEdit(EntityDto input)
    {
        var entity = await _repository.GetAll()
            .Include(f => f.Employee)
            .FirstOrDefaultAsync(f => f.Id == input.Id)
            ?? await _repository.GetAsync(input.Id);

        return new GetEmployeeFnFPaymentForEditOutput
        {
            EmployeeFnFPayment = ToCreateOrEditDto(entity),
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeFnFPaymentDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeFnFPayments_Delete)]
    public async Task Delete(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);
        var previous = ToSettlementValues(entity);

        await _settlementService.ValidateDeleteAsync(previous, entity.Id);
        await _settlementService.UndoAsync(previous);

        await _repository.DeleteAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeFnFPayments_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeFnFPaymentDto input)
    {
        var entity = MapToEntity(input, new EmployeeFnFPayment());
        entity.TenantId = AbpSession.TenantId ?? 0;
        await RecalculateIndemnityCompensateAmountAsync(entity);

        var current = ToSettlementValues(entity, input.SettleLoanInEndOfService);
        await _settlementService.ValidateSaveAsync(current, previous: null, currentFnFPaymentId: null);

        await _repository.InsertAsync(entity);
        await _settlementService.ApplyAsync(current, previous: null);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeFnFPayments_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeFnFPaymentDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);

        // Legacy's prev* fields (captured in OnLoaded): what the last save wrote must be undone first.
        var previous = ToSettlementValues(entity);

        MapToEntity(input, entity);
        await RecalculateIndemnityCompensateAmountAsync(entity);
        var current = ToSettlementValues(entity, input.SettleLoanInEndOfService);

        await _settlementService.ValidateSaveAsync(current, previous, entity.Id);

        await _repository.UpdateAsync(entity);
        await _settlementService.ApplyAsync(current, previous);
    }

    /// <summary>
    /// Legacy <c>IndemnityCompensateAmount</c> is a disabled field its getter keeps recomputing from the indemnity
    /// compensate days while an un-revoked exit exists. Without one, the stored figure is kept, as legacy.
    /// </summary>
    private async Task RecalculateIndemnityCompensateAmountAsync(EmployeeFnFPayment entity)
    {
        if (entity.EmployeeId == 0 || entity.CompensationDate == default)
        {
            return;
        }

        var hasActiveExit = await _separationRepository.GetAll()
            .AnyAsync(s => s.EmployeeId == entity.EmployeeId && s.RevokeDate == null);
        if (!hasActiveExit)
        {
            return;
        }

        var amounts = await _settlementService.GetAmountsAsync(
            entity.EmployeeId, entity.CompensationDate, entity.LeaveCompensateDays, entity.GratuityCompensateDays, entity.IndemnityPayAdjustment);
        entity.IndemnityCompensateAmount = amounts.IndemnityCompensateAmount;
    }

    private async Task<DateTime?> LastDayInServiceAsync(int employeeId)
    {
        return await _separationRepository.GetAll()
            .Where(s => s.EmployeeId == employeeId && s.RevokeDate == null)
            .Select(s => (DateTime?)s.LastDayInService)
            .MaxAsync();
    }

    /// <summary>
    /// The values one save works with. <paramref name="settleLoanInEndOfService"/> is legacy's non-persisted tick
    /// box, so it comes from the input and is never true for the PREVIOUS values.
    /// </summary>
    private static FullAndFinalValues ToSettlementValues(EmployeeFnFPayment entity, bool settleLoanInEndOfService = false)
    {
        return new FullAndFinalValues
        {
            SettleLoanInEndOfService = settleLoanInEndOfService,
            EmployeeId = entity.EmployeeId,
            CompensationDate = entity.CompensationDate,
            LeaveCompensateDays = entity.LeaveCompensateDays,
            GratuityCompensateDays = entity.GratuityCompensateDays,
            IndemnityPayAdjustment = entity.IndemnityPayAdjustment,
            TicketCompensateCount = entity.TicketCompensateCount,
            Dependant1TicketCompensateCount = entity.Dependant1TicketCompensateCount,
            Dependant2TicketCompensateCount = entity.Dependant2TicketCompensateCount,
            Dependant3TicketCompensateCount = entity.Dependant3TicketCompensateCount,
            CompensateBonusPay = entity.CompensateBonusPay
        };
    }

    private static EmployeeFnFPayment MapToEntity(CreateOrEditEmployeeFnFPaymentDto input, EmployeeFnFPayment entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.EmployeeActionId = input.EmployeeActionId;
        entity.EmployeeBasicPayDetailId = input.EmployeeBasicPayDetailId;
        entity.CompensationDate = input.CompensationDate.Date;
        entity.LeaveCompensateDays = input.LeaveCompensateDays;
        entity.GratuityCompensateDays = input.GratuityCompensateDays;
        entity.IndemnityCompensateAmount = input.IndemnityCompensateAmount;
        entity.IndemnityPayAdjustment = input.IndemnityPayAdjustment;
        entity.TicketCompensateCount = input.TicketCompensateCount;
        entity.Dependant1TicketCompensateCount = input.Dependant1TicketCompensateCount;
        entity.Dependant2TicketCompensateCount = input.Dependant2TicketCompensateCount;
        entity.Dependant3TicketCompensateCount = input.Dependant3TicketCompensateCount;
        entity.CompensateLoanAmount = input.CompensateLoanAmount;
        entity.CompensateBonusPay = input.CompensateBonusPay;
        entity.Comments = input.Comments;
        return entity;
    }

    private static EmployeeFnFPaymentDto ToDto(EmployeeFnFPayment entity)
    {
        return new EmployeeFnFPaymentDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            JoiningDate = entity.Employee?.JoiningDate,
            EmployeeActionId = entity.EmployeeActionId,
            EmployeeBasicPayDetailId = entity.EmployeeBasicPayDetailId,
            CompensationDate = entity.CompensationDate,
            LeaveCompensateDays = entity.LeaveCompensateDays,
            GratuityCompensateDays = entity.GratuityCompensateDays,
            IndemnityCompensateAmount = entity.IndemnityCompensateAmount,
            IndemnityPayAdjustment = entity.IndemnityPayAdjustment,
            TicketCompensateCount = entity.TicketCompensateCount,
            Dependant1TicketCompensateCount = entity.Dependant1TicketCompensateCount,
            Dependant2TicketCompensateCount = entity.Dependant2TicketCompensateCount,
            Dependant3TicketCompensateCount = entity.Dependant3TicketCompensateCount,
            CompensateLoanAmount = entity.CompensateLoanAmount,
            CompensateBonusPay = entity.CompensateBonusPay,
            Comments = entity.Comments
        };
    }

    private static CreateOrEditEmployeeFnFPaymentDto ToCreateOrEditDto(EmployeeFnFPayment entity)
    {
        return new CreateOrEditEmployeeFnFPaymentDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeActionId = entity.EmployeeActionId,
            EmployeeBasicPayDetailId = entity.EmployeeBasicPayDetailId,
            CompensationDate = entity.CompensationDate,
            LeaveCompensateDays = entity.LeaveCompensateDays,
            GratuityCompensateDays = entity.GratuityCompensateDays,
            IndemnityCompensateAmount = entity.IndemnityCompensateAmount,
            IndemnityPayAdjustment = entity.IndemnityPayAdjustment,
            TicketCompensateCount = entity.TicketCompensateCount,
            Dependant1TicketCompensateCount = entity.Dependant1TicketCompensateCount,
            Dependant2TicketCompensateCount = entity.Dependant2TicketCompensateCount,
            Dependant3TicketCompensateCount = entity.Dependant3TicketCompensateCount,
            CompensateLoanAmount = entity.CompensateLoanAmount,
            CompensateBonusPay = entity.CompensateBonusPay,
            Comments = entity.Comments
        };
    }
}
