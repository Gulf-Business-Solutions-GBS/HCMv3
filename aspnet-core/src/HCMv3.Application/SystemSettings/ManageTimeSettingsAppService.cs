using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Extensions;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PayrollManagement;
using HCMv3.SystemSettings.Dto;
using HCMv3.SystemSettings.Services;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.SystemSettings;

/// <summary>
/// Application service for <see cref="ManageTimeSettings"/> (ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.SysSettings.ManageTimeSettings</c>, 47 flat properties). Legacy
/// <c>OnDeleting</c> unconditionally throws -- ported to <see cref="DeleteTimeSettings"/>.
///
/// <para>
/// Legacy keeps ONE record per tenant: <c>SysService.GetTimeSettings</c> creates it on the first read
/// (seeding it from <c>SysTenantConfig</c>) and <c>CustomizeAllActionController</c> switches New and Delete
/// off for the settings screens. So the list read creates the record when it is missing, and a second
/// record is refused.
/// </para>
/// </summary>
[AbpAuthorize(AppPermissions.Pages_SystemSettings_TimeSettings)]
public class ManageTimeSettingsAppService : HCMv3AppServiceBase, IManageTimeSettingsAppService
{
    private readonly IRepository<ManageTimeSettings> _repository;

    private readonly IRepository<AbsenceViolationRule> _absenceViolationRuleRepository;

    private readonly ISysSettingsAccessor _sysSettingsAccessor;

    public ManageTimeSettingsAppService(
        IRepository<ManageTimeSettings> repository,
        IRepository<AbsenceViolationRule> absenceViolationRuleRepository,
        ISysSettingsAccessor sysSettingsAccessor)
    {
        _repository = repository;
        _absenceViolationRuleRepository = absenceViolationRuleRepository;
        _sysSettingsAccessor = sysSettingsAccessor;
    }

    public async Task<PagedResultDto<TimeSettingsListDto>> GetTimeSettingsList(PagedAndSortedResultRequestDto input)
    {
        // Legacy GetTimeSettings: the first read creates the tenant's record.
        await _sysSettingsAccessor.GetTimeSettingsAsync();

        var query = _repository.GetAll();

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting.IsNullOrWhiteSpace() ? "Id" : input.Sorting)
            .PageBy(input)
            .ToListAsync();

        // Legacy lists the absence violation rule itself, so the list carries its name.
        var ruleIds = items
            .Where(i => i.AbsenceViolationRuleId.HasValue)
            .Select(i => i.AbsenceViolationRuleId.Value)
            .Distinct()
            .ToList();
        var ruleNames = ruleIds.Count == 0
            ? new Dictionary<int, string>()
            : await _absenceViolationRuleRepository.GetAll()
                .Where(r => ruleIds.Contains(r.Id))
                .ToDictionaryAsync(r => r.Id, r => r.NameEn);

        var dtos = items.Select(ToListDto).ToList();
        foreach (var dto in dtos)
        {
            if (dto.AbsenceViolationRuleId.HasValue
                && ruleNames.TryGetValue(dto.AbsenceViolationRuleId.Value, out var ruleName))
            {
                dto.AbsenceViolationRuleName = ruleName;
            }
        }

        return new PagedResultDto<TimeSettingsListDto>(totalCount, dtos);
    }

    public async Task<TimeSettingsEditDto> GetTimeSettingsForEdit(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);
        return ToEditDto(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_SystemSettings_TimeSettings_Create, AppPermissions.Pages_SystemSettings_TimeSettings_Edit)]
    public async Task CreateOrEditTimeSettings(TimeSettingsEditDto input)
    {
        if (input.Id == 0)
        {
            await CreateAsync(input);
        }
        else
        {
            await UpdateAsync(input);
        }
    }

    [AbpAuthorize(AppPermissions.Pages_SystemSettings_TimeSettings_Delete)]
    public Task DeleteTimeSettings(EntityDto input)
    {
        throw new UserFriendlyException(L("CannotDeleteSystemSettingsRecord"));
    }

    /// <summary>
    /// The absence violation rules to pick from on the Violation Rule tab (legacy shows a lookup). Served
    /// here so that the screen needs only its own permission, not the payroll master-data one.
    /// </summary>
    public async Task<List<SimpleLookupDto>> GetAbsenceViolationRulesForLookup()
    {
        var rules = await _absenceViolationRuleRepository.GetAll()
            .OrderBy(r => r.NameEn)
            .ToListAsync();

        return rules
            .Select(r => new SimpleLookupDto { Id = r.Id, Code = r.Code, NameEn = r.NameEn, NameAr = r.NameAr })
            .ToList();
    }

    private async Task CreateAsync(TimeSettingsEditDto input)
    {
        if (await _repository.GetAll().AnyAsync())
        {
            throw new UserFriendlyException(L("SystemSettingsRecordAlreadyExists"));
        }

        var entity = MapToEntity(input, new ManageTimeSettings());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await _repository.InsertAsync(entity);
    }

    private async Task UpdateAsync(TimeSettingsEditDto input)
    {
        var entity = await _repository.GetAsync(input.Id);
        MapToEntity(input, entity);

        await _repository.UpdateAsync(entity);
    }

    private static ManageTimeSettings MapToEntity(TimeSettingsEditDto input, ManageTimeSettings entity)
    {
        entity.EarliestEvaluationDate = input.EarliestEvaluationDate;
        entity.FutureEvaluationInDays = input.FutureEvaluationInDays;
        entity.EnableRosterDuty = input.EnableRosterDuty;
        entity.ReadonlyFiltersInRosterPlanner = input.ReadonlyFiltersInRosterPlanner;
        entity.ExcludePaidLeaveAccrualOnAbsent = input.ExcludePaidLeaveAccrualOnAbsent;
        entity.EnableTimeAttendanceIntegration = input.EnableTimeAttendanceIntegration;
        entity.EnableMiddleTierTimeEvents = input.EnableMiddleTierTimeEvents;
        entity.EnableAttendanceOnHoliday = input.EnableAttendanceOnHoliday;
        entity.EnableAttendanceOnWeekOff = input.EnableAttendanceOnWeekOff;
        entity.EnableAttendanceOnRestDay = input.EnableAttendanceOnRestDay;
        entity.HourlyLeavelogicEnable = input.HourlyLeavelogicEnable;
        entity.HourlyLeaveShouldSignIn = input.HourlyLeaveShouldSignIn;
        entity.HourlyLeaveShouldSignOut = input.HourlyLeaveShouldSignOut;
        entity.EnableTimeEngineAutorun = input.EnableTimeEngineAutorun;
        entity.LeaveDeductionStartMonth = input.LeaveDeductionStartMonth;
        entity.EnableOvertimeInTimeEngine = input.EnableOvertimeInTimeEngine;
        entity.TimeEventImportPath = input.TimeEventImportPath;
        entity.CountWeekoffOnPH = input.CountWeekoffOnPH;
        entity.RestrictUnpaidleaveIfAnnualleaveAvailable = input.RestrictUnpaidleaveIfAnnualleaveAvailable;
        entity.EnableIsTravelling = input.EnableIsTravelling;
        entity.AllowPaidleaveBackdateEntry = input.AllowPaidleaveBackdateEntry;
        entity.SickLeaveAttachMandatory = input.SickLeaveAttachMandatory;
        entity.EnableMySqlIntegration = input.EnableMySqlIntegration;
        entity.EnablePayFullWithPayroll = input.EnablePayFullWithPayroll;
        entity.EnableAutoReturnInConsecutiveLeave = input.EnableAutoReturnInConsecutiveLeave;
        entity.CountRestDayOnPH = input.CountRestDayOnPH;
        entity.EnableTimeAttIntegrationAPI = input.EnableTimeAttIntegrationAPI;
        entity.ForfeitRule = input.ForfeitRule;
        entity.RosterPlannerFrequency = input.RosterPlannerFrequency;
        entity.AllowFutureDatedReturnFromLeave = input.AllowFutureDatedReturnFromLeave;
        entity.EnableAutoHalfDayLeave = input.EnableAutoHalfDayLeave;
        entity.EnableSettleFractionalLeaveBalance = input.EnableSettleFractionalLeaveBalance;
        entity.EnableTimeRegisterApproval = input.EnableTimeRegisterApproval;
        entity.AutoApproveTimeLog = input.AutoApproveTimeLog;
        entity.TimeEventSyncBatchCount = input.TimeEventSyncBatchCount;
        entity.TimeEventSyncFreq = input.TimeEventSyncFreq;
        entity.MidTierSyncBatchCount = input.MidTierSyncBatchCount;
        entity.MidTierSyncFreq = input.MidTierSyncFreq;
        entity.EnableBookingQuotaInLeaveRequest = input.EnableBookingQuotaInLeaveRequest;
        entity.AllowDuplicateInTimeEvent = input.AllowDuplicateInTimeEvent;
        entity.UseActualTransInPlannedTimePolicy = input.UseActualTransInPlannedTimePolicy;
        entity.AbsenceViolationRuleId = input.AbsenceViolationRuleId;
        entity.AbsenceViolationEffectiveDate = input.AbsenceViolationEffectiveDate;
        entity.EnableGeoFence = input.EnableGeoFence;
        entity.HideDutyTimingsOnRosterPlanner = input.HideDutyTimingsOnRosterPlanner;
        entity.AllowBackdatedRosterChange = input.AllowBackdatedRosterChange;
        entity.BackdatedRosterChangeDays = input.BackdatedRosterChangeDays;

        return entity;
    }

    private static TimeSettingsListDto ToListDto(ManageTimeSettings entity)
    {
        return new TimeSettingsListDto
        {
            Id = entity.Id,
            EarliestEvaluationDate = entity.EarliestEvaluationDate,
            FutureEvaluationInDays = entity.FutureEvaluationInDays,
            EnableRosterDuty = entity.EnableRosterDuty,
            ReadonlyFiltersInRosterPlanner = entity.ReadonlyFiltersInRosterPlanner,
            ExcludePaidLeaveAccrualOnAbsent = entity.ExcludePaidLeaveAccrualOnAbsent,
            EnableTimeAttendanceIntegration = entity.EnableTimeAttendanceIntegration,
            EnableMiddleTierTimeEvents = entity.EnableMiddleTierTimeEvents,
            EnableAttendanceOnHoliday = entity.EnableAttendanceOnHoliday,
            EnableAttendanceOnWeekOff = entity.EnableAttendanceOnWeekOff,
            EnableAttendanceOnRestDay = entity.EnableAttendanceOnRestDay,
            HourlyLeavelogicEnable = entity.HourlyLeavelogicEnable,
            HourlyLeaveShouldSignIn = entity.HourlyLeaveShouldSignIn,
            HourlyLeaveShouldSignOut = entity.HourlyLeaveShouldSignOut,
            EnableTimeEngineAutorun = entity.EnableTimeEngineAutorun,
            LeaveDeductionStartMonth = entity.LeaveDeductionStartMonth,
            EnableOvertimeInTimeEngine = entity.EnableOvertimeInTimeEngine,
            TimeEventImportPath = entity.TimeEventImportPath,
            CountWeekoffOnPH = entity.CountWeekoffOnPH,
            RestrictUnpaidleaveIfAnnualleaveAvailable = entity.RestrictUnpaidleaveIfAnnualleaveAvailable,
            EnableIsTravelling = entity.EnableIsTravelling,
            AllowPaidleaveBackdateEntry = entity.AllowPaidleaveBackdateEntry,
            SickLeaveAttachMandatory = entity.SickLeaveAttachMandatory,
            EnableMySqlIntegration = entity.EnableMySqlIntegration,
            EnablePayFullWithPayroll = entity.EnablePayFullWithPayroll,
            EnableAutoReturnInConsecutiveLeave = entity.EnableAutoReturnInConsecutiveLeave,
            CountRestDayOnPH = entity.CountRestDayOnPH,
            EnableTimeAttIntegrationAPI = entity.EnableTimeAttIntegrationAPI,
            ForfeitRule = entity.ForfeitRule,
            RosterPlannerFrequency = entity.RosterPlannerFrequency,
            AllowFutureDatedReturnFromLeave = entity.AllowFutureDatedReturnFromLeave,
            EnableAutoHalfDayLeave = entity.EnableAutoHalfDayLeave,
            EnableSettleFractionalLeaveBalance = entity.EnableSettleFractionalLeaveBalance,
            EnableTimeRegisterApproval = entity.EnableTimeRegisterApproval,
            AutoApproveTimeLog = entity.AutoApproveTimeLog,
            TimeEventSyncBatchCount = entity.TimeEventSyncBatchCount,
            TimeEventSyncFreq = entity.TimeEventSyncFreq,
            MidTierSyncBatchCount = entity.MidTierSyncBatchCount,
            MidTierSyncFreq = entity.MidTierSyncFreq,
            EnableBookingQuotaInLeaveRequest = entity.EnableBookingQuotaInLeaveRequest,
            AllowDuplicateInTimeEvent = entity.AllowDuplicateInTimeEvent,
            UseActualTransInPlannedTimePolicy = entity.UseActualTransInPlannedTimePolicy,
            AbsenceViolationRuleId = entity.AbsenceViolationRuleId,
            AbsenceViolationEffectiveDate = entity.AbsenceViolationEffectiveDate,
            EnableGeoFence = entity.EnableGeoFence,
            HideDutyTimingsOnRosterPlanner = entity.HideDutyTimingsOnRosterPlanner,
            AllowBackdatedRosterChange = entity.AllowBackdatedRosterChange,
            BackdatedRosterChangeDays = entity.BackdatedRosterChangeDays
        };
    }

    private static TimeSettingsEditDto ToEditDto(ManageTimeSettings entity)
    {
        return new TimeSettingsEditDto
        {
            Id = entity.Id,
            EarliestEvaluationDate = entity.EarliestEvaluationDate,
            FutureEvaluationInDays = entity.FutureEvaluationInDays,
            EnableRosterDuty = entity.EnableRosterDuty,
            ReadonlyFiltersInRosterPlanner = entity.ReadonlyFiltersInRosterPlanner,
            ExcludePaidLeaveAccrualOnAbsent = entity.ExcludePaidLeaveAccrualOnAbsent,
            EnableTimeAttendanceIntegration = entity.EnableTimeAttendanceIntegration,
            EnableMiddleTierTimeEvents = entity.EnableMiddleTierTimeEvents,
            EnableAttendanceOnHoliday = entity.EnableAttendanceOnHoliday,
            EnableAttendanceOnWeekOff = entity.EnableAttendanceOnWeekOff,
            EnableAttendanceOnRestDay = entity.EnableAttendanceOnRestDay,
            HourlyLeavelogicEnable = entity.HourlyLeavelogicEnable,
            HourlyLeaveShouldSignIn = entity.HourlyLeaveShouldSignIn,
            HourlyLeaveShouldSignOut = entity.HourlyLeaveShouldSignOut,
            EnableTimeEngineAutorun = entity.EnableTimeEngineAutorun,
            LeaveDeductionStartMonth = entity.LeaveDeductionStartMonth,
            EnableOvertimeInTimeEngine = entity.EnableOvertimeInTimeEngine,
            TimeEventImportPath = entity.TimeEventImportPath,
            CountWeekoffOnPH = entity.CountWeekoffOnPH,
            RestrictUnpaidleaveIfAnnualleaveAvailable = entity.RestrictUnpaidleaveIfAnnualleaveAvailable,
            EnableIsTravelling = entity.EnableIsTravelling,
            AllowPaidleaveBackdateEntry = entity.AllowPaidleaveBackdateEntry,
            SickLeaveAttachMandatory = entity.SickLeaveAttachMandatory,
            EnableMySqlIntegration = entity.EnableMySqlIntegration,
            EnablePayFullWithPayroll = entity.EnablePayFullWithPayroll,
            EnableAutoReturnInConsecutiveLeave = entity.EnableAutoReturnInConsecutiveLeave,
            CountRestDayOnPH = entity.CountRestDayOnPH,
            EnableTimeAttIntegrationAPI = entity.EnableTimeAttIntegrationAPI,
            ForfeitRule = entity.ForfeitRule,
            RosterPlannerFrequency = entity.RosterPlannerFrequency,
            AllowFutureDatedReturnFromLeave = entity.AllowFutureDatedReturnFromLeave,
            EnableAutoHalfDayLeave = entity.EnableAutoHalfDayLeave,
            EnableSettleFractionalLeaveBalance = entity.EnableSettleFractionalLeaveBalance,
            EnableTimeRegisterApproval = entity.EnableTimeRegisterApproval,
            AutoApproveTimeLog = entity.AutoApproveTimeLog,
            TimeEventSyncBatchCount = entity.TimeEventSyncBatchCount,
            TimeEventSyncFreq = entity.TimeEventSyncFreq,
            MidTierSyncBatchCount = entity.MidTierSyncBatchCount,
            MidTierSyncFreq = entity.MidTierSyncFreq,
            EnableBookingQuotaInLeaveRequest = entity.EnableBookingQuotaInLeaveRequest,
            AllowDuplicateInTimeEvent = entity.AllowDuplicateInTimeEvent,
            UseActualTransInPlannedTimePolicy = entity.UseActualTransInPlannedTimePolicy,
            AbsenceViolationRuleId = entity.AbsenceViolationRuleId,
            AbsenceViolationEffectiveDate = entity.AbsenceViolationEffectiveDate,
            EnableGeoFence = entity.EnableGeoFence,
            HideDutyTimingsOnRosterPlanner = entity.HideDutyTimingsOnRosterPlanner,
            AllowBackdatedRosterChange = entity.AllowBackdatedRosterChange,
            BackdatedRosterChangeDays = entity.BackdatedRosterChangeDays
        };
    }
}
