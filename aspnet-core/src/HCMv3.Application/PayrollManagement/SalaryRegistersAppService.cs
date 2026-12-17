using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Linq.Extensions;
using Abp.Timing;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.PayrollManagement.Dto;
using HCMv3.PersonnelAdministration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PayrollManagement;

/// <summary>
/// Application service for the calculated salary register header (ported from legacy XAF SalaryRegister
/// business object).
///
/// LOCK CASCADE PARITY: the legacy's session-cached <c>prevLocked</c>/<c>OnLoaded</c> guard is replicated
/// per-request here — on update, the persisted entity is loaded first and its previous <see cref="SalaryRegister.Locked"/>
/// value is compared to the incoming one: if BOTH are true, the update is rejected ("a Locked register
/// cannot be updated while remaining Locked"). On delete, the persisted <see cref="SalaryRegister.Locked"/>
/// value alone blocks the operation.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PayrollManagement_SalaryRegisters)]
public class SalaryRegistersAppService : HCMv3AppServiceBase, ISalaryRegistersAppService
{
    private readonly IRepository<SalaryRegister> _salaryRegisterRepository;

    public SalaryRegistersAppService(IRepository<SalaryRegister> salaryRegisterRepository)
    {
        _salaryRegisterRepository = salaryRegisterRepository;
    }

    /// <summary>
    /// Property-injected so callers that build this service by hand keep compiling; without it the list
    /// simply has no payroll area column.
    /// </summary>
    public IRepository<EmployeeOrgAssignment> EmployeeOrgAssignmentRepository { get; set; }

    /// <summary>
    /// Leaves, for the AdvanceLeavePaid reset on deleting an off-cycle register (see
    /// <see cref="AdvanceLeavePaidReset"/>). Property-injected like <see cref="EmployeeOrgAssignmentRepository"/>;
    /// without it no leave is reverted.
    /// </summary>
    public IRepository<EmployeeAbsence> EmployeeAbsenceRepository { get; set; }

    /// <summary>Marks the reverted leaves StopRetroEffect. Property-injected; optional.</summary>
    public HCMv3.PayrollManagement.PayrollLock.IPayrollRetroTrigger RetroTrigger { get; set; }

    /// <summary>
    /// Employee payments, to delete the 2005 recovery rows of a deleted off-cycle register (see
    /// <see cref="AdvanceLeavePaidReset.DeleteAdvanceRecoveryForDeletedRegisterAsync"/>). Property-injected;
    /// without it none are deleted.
    /// </summary>
    public IRepository<EmployeePayment> EmployeePaymentRepository { get; set; }

    /// <summary>
    /// Clears AdvanceLeavePaid on delete without the leave business rules or payroll lock, as legacy's raw SQL
    /// does. Property-injected; without it the reset falls back to a tracked update.
    /// </summary>
    public HCMv3.PayrollManagement.Services.IAdvanceLeavePaidFlagWriter AdvanceLeavePaidFlagWriter { get; set; }

    [HttpPost]
    public async Task<PagedResultDto<SalaryRegisterDto>> GetAll(GetAllSalaryRegistersInput input)
    {
        input.Normalize();

        var filter = string.IsNullOrWhiteSpace(input.Filter) ? null : input.Filter.Trim();
        var today = Clock.Now.Date;
        var currentAssignments = EmployeeOrgAssignmentRepository?.GetAll()
            .Where(a => a.StartDate <= today && a.EndDate >= today);

        var query = _salaryRegisterRepository.GetAll()
            .Include(r => r.Employee)
            .Include(r => r.PayrollReasonType)
            .WhereIf(input.EmployeeId.HasValue, r => r.EmployeeId == input.EmployeeId)
            .WhereIf(filter != null, r =>
                (r.Employee.Code != null && r.Employee.Code.Contains(filter))
                || (r.Employee.FullNameEn != null && r.Employee.FullNameEn.Contains(filter))
                || (r.Employee.FullNameAr != null && r.Employee.FullNameAr.Contains(filter))
                || (r.PayrollReasonType != null && r.PayrollReasonType.NameEn != null
                    && r.PayrollReasonType.NameEn.Contains(filter)))
            .WhereIf(input.PayrollAreaId.HasValue && currentAssignments != null,
                r => currentAssignments.Any(a => a.EmployeeId == r.EmployeeId && a.PayrollAreaId == input.PayrollAreaId));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        var dtos = items.Select(ToDto).ToList();
        await FillCurrentPayrollAreasAsync(dtos, currentAssignments);

        return new PagedResultDto<SalaryRegisterDto>(totalCount, dtos);
    }

    private static async Task FillCurrentPayrollAreasAsync(
        List<SalaryRegisterDto> dtos, IQueryable<EmployeeOrgAssignment> currentAssignments)
    {
        if (currentAssignments == null || dtos.Count == 0)
        {
            return;
        }

        var employeeIds = dtos.Select(d => d.EmployeeId).Distinct().ToList();
        var areas = await currentAssignments
            .Where(a => employeeIds.Contains(a.EmployeeId) && a.PayrollAreaId != null)
            .Select(a => new { a.EmployeeId, a.PayrollAreaId, a.PayrollArea.Name })
            .ToListAsync();
        var byEmployee = areas.GroupBy(a => a.EmployeeId).ToDictionary(g => g.Key, g => g.First());

        foreach (var dto in dtos)
        {
            if (byEmployee.TryGetValue(dto.EmployeeId, out var area))
            {
                dto.PayrollAreaId = area.PayrollAreaId;
                dto.PayrollAreaName = area.Name;
            }
        }
    }

    /// <summary>One register with its display names and current payroll area, for the register's own page.</summary>
    public async Task<SalaryRegisterDto> GetSalaryRegister(EntityDto input)
    {
        var entity = await GetWithNamesAsync(input.Id);

        var today = Clock.Now.Date;
        var dtos = new List<SalaryRegisterDto> { ToDto(entity) };
        await FillCurrentPayrollAreasAsync(dtos, EmployeeOrgAssignmentRepository?.GetAll()
            .Where(a => a.StartDate <= today && a.EndDate >= today));

        return dtos[0];
    }

    public async Task<GetSalaryRegisterForEditOutput> GetSalaryRegisterForEdit(EntityDto input)
    {
        var entity = await GetWithNamesAsync(input.Id);

        return new GetSalaryRegisterForEditOutput
        {
            SalaryRegister = ToCreateOrEditDto(entity),
            EmployeeCode = entity.Employee?.Code,
            EmployeeName = entity.Employee?.FullNameEn
        };
    }

    private async Task<SalaryRegister> GetWithNamesAsync(int id)
    {
        return await _salaryRegisterRepository.GetAll()
                   .Include(r => r.Employee)
                   .Include(r => r.PayrollReasonType)
                   .FirstOrDefaultAsync(r => r.Id == id)
               ?? throw new Abp.Domain.Entities.EntityNotFoundException(typeof(SalaryRegister), id);
    }

    public async Task CreateOrEdit(CreateOrEditSalaryRegisterDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PayrollManagement_SalaryRegisters_Delete)]
    public async Task Delete(EntityDto input)
    {
        var entity = await _salaryRegisterRepository.GetAsync(input.Id);
        if (entity.Locked)
        {
            throw new UserFriendlyException(L("LockedSalaryRegisterCannotBeDeleted"));
        }

        // Legacy uscSalaryRegisterDelete.ascx.cs lines 831-878: deleting an off-cycle register (other than End
        // Of Service) un-flags the Pay-In-Advance leaves it paid.
        if (entity.PayrollRunType == PayrollRunType.OffCycle && EmployeeAbsenceRepository != null)
        {
            var reasonNameEn = _salaryRegisterRepository.GetAll()
                .Where(r => r.Id == entity.Id)
                .Select(r => r.PayrollReasonType.NameEn)
                .FirstOrDefault();

            await AdvanceLeavePaidReset.ResetForDeletedRegisterAsync(
                EmployeeAbsenceRepository,
                RetroTrigger,
                entity.EmployeeId,
                entity.PayrollRunType,
                reasonNameEn,
                entity.OffCyclePaymentDate,
                AdvanceLeavePaidFlagWriter);

            // Legacy lines 837-851: and the 2005 recovery rows the run posted.
            await AdvanceLeavePaidReset.DeleteAdvanceRecoveryForDeletedRegisterAsync(
                EmployeePaymentRepository,
                entity.EmployeeId,
                entity.PayrollRunType,
                reasonNameEn,
                entity.OffCyclePaymentDate);
        }

        await _salaryRegisterRepository.DeleteAsync(input.Id);
    }

    [AbpAuthorize(AppPermissions.Pages_PayrollManagement_SalaryRegisters_Create)]
    protected virtual async Task CreateAsync(CreateOrEditSalaryRegisterDto input)
    {
        var entity = MapToEntity(input, new SalaryRegister());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await _salaryRegisterRepository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PayrollManagement_SalaryRegisters_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditSalaryRegisterDto input)
    {
        var entity = await _salaryRegisterRepository.GetAsync(input.Id.Value);

        var wasLocked = entity.Locked;
        if (wasLocked && input.Locked)
        {
            throw new UserFriendlyException(L("LockedSalaryRegisterCannotBeUpdated"));
        }

        entity = MapToEntity(input, entity);

        await _salaryRegisterRepository.UpdateAsync(entity);
    }

    private static SalaryRegister MapToEntity(CreateOrEditSalaryRegisterDto input, SalaryRegister entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.ForPeriod = input.ForPeriod;
        entity.InPeriod = input.InPeriod;
        entity.PayrollRunType = input.PayrollRunType;
        entity.PayrollResultType = input.PayrollResultType;
        entity.PayrollReasonTypeId = input.PayrollReasonTypeId;
        entity.OffCyclePaymentDate = input.OffCyclePaymentDate;
        entity.Locked = input.Locked;

        return entity;
    }

    private static SalaryRegisterDto ToDto(SalaryRegister entity)
    {
        return new SalaryRegisterDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeName = entity.Employee?.FullNameEn,
            ForPeriod = entity.ForPeriod,
            InPeriod = entity.InPeriod,
            PayrollRunType = entity.PayrollRunType,
            PayrollResultType = entity.PayrollResultType,
            PayrollReasonTypeId = entity.PayrollReasonTypeId,
            PayrollReasonTypeName = entity.PayrollReasonType?.NameEn,
            OffCyclePaymentDate = entity.OffCyclePaymentDate,
            Locked = entity.Locked
        };
    }

    private static CreateOrEditSalaryRegisterDto ToCreateOrEditDto(SalaryRegister entity)
    {
        return new CreateOrEditSalaryRegisterDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            ForPeriod = entity.ForPeriod,
            InPeriod = entity.InPeriod,
            PayrollRunType = entity.PayrollRunType,
            PayrollResultType = entity.PayrollResultType,
            PayrollReasonTypeId = entity.PayrollReasonTypeId,
            OffCyclePaymentDate = entity.OffCyclePaymentDate,
            Locked = entity.Locked
        };
    }
}
