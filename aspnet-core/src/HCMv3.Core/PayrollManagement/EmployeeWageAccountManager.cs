using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using Abp.UI;
using HCMv3.OrganizationManagement;
using HCMv3.PayrollManagement.PayrollLock;
using HCMv3.PersonnelAdministration;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PayrollManagement;

/// <summary>
/// Rules of a "WageAccount Assignment" row (legacy <c>EmployeeWageAccount.PerformValidation</c> and
/// <c>SetEndDate</c>), shared by the screen, the Copy action and the automatic rows added when an org assignment
/// moves the employee to another cost centre.
/// </summary>
public class EmployeeWageAccountManager : HCMv3DomainServiceBase
{
    public static readonly DateTime InfiniteEndDate = new(9999, 12, 31);

    private readonly IRepository<EmployeeWageAccount> _repository;
    private readonly IRepository<CostElement> _costElementRepository;
    private readonly IRepository<CostElementType> _costElementTypeRepository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IRepository<WageType> _wageTypeRepository;

    public EmployeeWageAccountManager(
        IRepository<EmployeeWageAccount> repository,
        IRepository<CostElement> costElementRepository,
        IRepository<CostElementType> costElementTypeRepository,
        IRepository<Employee> employeeRepository,
        IRepository<WageType> wageTypeRepository)
    {
        _repository = repository;
        _costElementRepository = costElementRepository;
        _costElementTypeRepository = costElementTypeRepository;
        _employeeRepository = employeeRepository;
        _wageTypeRepository = wageTypeRepository;
    }

    /// <summary>
    /// Property-injected: a re-closed row must be marked before it is saved. See
    /// <see cref="IPayrollRetroTrigger.MarkEndDateAutoChange"/>.
    /// </summary>
    public IPayrollRetroTrigger RetroTrigger { get; set; }

    /// <summary>
    /// Legacy <c>PerformValidation</c>, in the same order: required fields; each cost element slot holds an element of
    /// that slot's type; no second row with the same employee, wage type, effective date, account and cost elements;
    /// and the cost percentages of one employee, wage type and effective date add up to at most 100.
    /// </summary>
    public async Task ValidateAsync(EmployeeWageAccount entity)
    {
        if (entity.EmployeeId <= 0)
        {
            throw new UserFriendlyException(L("EmployeeCannotBeBlank"));
        }

        if (entity.WageTypeId <= 0)
        {
            throw new UserFriendlyException(L("WageTypeCannotBeBlank"));
        }

        if (entity.AccountInfoId <= 0)
        {
            throw new UserFriendlyException(L("AccountInfoCannotBeBlank"));
        }

        if (entity.StartDate == default)
        {
            throw new UserFriendlyException(L("StartDateCannotBeNull"));
        }

        await ValidateCostElementTypesAsync(entity);

        var duplicate = await _repository.GetAll()
            .AnyAsync(a => a.Id != entity.Id &&
                           a.EmployeeId == entity.EmployeeId &&
                           a.WageTypeId == entity.WageTypeId &&
                           a.StartDate == entity.StartDate &&
                           a.AccountInfoId == entity.AccountInfoId &&
                           a.CostElement1Id == entity.CostElement1Id &&
                           a.CostElement2Id == entity.CostElement2Id &&
                           a.CostElement3Id == entity.CostElement3Id &&
                           a.CostElement4Id == entity.CostElement4Id &&
                           a.CostElement5Id == entity.CostElement5Id &&
                           a.CostElement6Id == entity.CostElement6Id &&
                           a.CostElement7Id == entity.CostElement7Id);
        if (duplicate)
        {
            var employee = await GetEmployeeAsync(entity.EmployeeId);
            throw new UserFriendlyException(L(
                "EmployeeWageAccountDuplicateFound",
                employee?.Code,
                entity.StartDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                await GetWageTypeNameAsync(entity.WageTypeId)));
        }

        var existingTotal = await _repository.GetAll()
            .Where(a => a.Id != entity.Id &&
                        a.EmployeeId == entity.EmployeeId &&
                        a.WageTypeId == entity.WageTypeId &&
                        a.StartDate == entity.StartDate)
            .SumAsync(a => (double?)a.CostPercentage) ?? 0;

        var totalCostPercentage = existingTotal + entity.CostPercentage;
        if (totalCostPercentage > 100)
        {
            var employee = await GetEmployeeAsync(entity.EmployeeId);
            throw new UserFriendlyException(L(
                "EmployeeWageAccountTotalCostPercentageExceeded",
                employee == null ? null : employee.Code + "-" + employee.FullNameEn,
                await GetWageTypeNameAsync(entity.WageTypeId),
                entity.StartDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                totalCostPercentage));
        }
    }

    /// <summary>
    /// Legacy "Check CostElementType": slot N may only hold a cost element whose type's code is "CostElementN".
    /// An element with no type is let through, as legacy does.
    /// </summary>
    private async Task ValidateCostElementTypesAsync(EmployeeWageAccount entity)
    {
        var slots = new (string SlotCode, int? CostElementId)[]
        {
            (CostElementNames.CostElement1, entity.CostElement1Id),
            (CostElementNames.CostElement2, entity.CostElement2Id),
            (CostElementNames.CostElement3, entity.CostElement3Id),
            (CostElementNames.CostElement4, entity.CostElement4Id),
            (CostElementNames.CostElement5, entity.CostElement5Id),
            (CostElementNames.CostElement6, entity.CostElement6Id),
            (CostElementNames.CostElement7, entity.CostElement7Id),
        };

        var ids = slots.Where(s => s.CostElementId.HasValue).Select(s => s.CostElementId.Value).Distinct().ToList();
        if (ids.Count == 0)
        {
            return;
        }

        var elements = await _costElementRepository.GetAll()
            .Where(c => ids.Contains(c.Id))
            .Select(c => new
            {
                c.Id,
                c.Code,
                c.NameEn,
                TypeCode = c.CostElementType.Code,
                TypeNameEn = c.CostElementType.NameEn,
                HasType = c.CostElementTypeId != null
            })
            .ToListAsync();

        foreach (var (slotCode, costElementId) in slots)
        {
            var element = elements.FirstOrDefault(e => e.Id == costElementId);
            if (element == null || !element.HasType || element.TypeCode == slotCode)
            {
                continue;
            }

            var slotType = await _costElementTypeRepository.GetAll()
                .Where(t => t.Code == slotCode)
                .Select(t => new { t.Code, t.NameEn })
                .FirstOrDefaultAsync();

            throw new UserFriendlyException(L(
                "EmployeeWageAccountCostElementTypeMismatch",
                slotType?.Code ?? slotCode,
                slotType?.NameEn,
                element.TypeCode,
                element.TypeNameEn,
                element.Code + "-" + element.NameEn));
        }
    }

    /// <summary>
    /// Legacy <c>SetEndDate</c>: within one employee and wage type, each row ends the day before the next LATER
    /// effective date, or runs to 31/12/9999 when there is none. Rows sharing an effective date (a cost split) end on
    /// the same day.
    /// </summary>
    public async Task SetEndDatesAsync(int employeeId, int wageTypeId)
    {
        var records = await _repository.GetAll()
            .Where(a => a.EmployeeId == employeeId && a.WageTypeId == wageTypeId)
            .OrderBy(a => a.StartDate)
            .ToListAsync();

        foreach (var record in records)
        {
            var next = records
                .Where(r => r.StartDate > record.StartDate)
                .OrderBy(r => r.StartDate)
                .FirstOrDefault();
            var newEndDate = next != null ? next.StartDate.AddDays(-1) : InfiniteEndDate;
            if (record.EndDate != newEndDate)
            {
                record.EndDate = newEndDate;

                // Re-closed because a neighbour moved, not a change of its own: it must not move the employee's
                // EarliestMasterDataChange. Legacy sets IsEndDateAutoChange on exactly these rows.
                RetroTrigger?.MarkEndDateAutoChange(record);
            }
        }
    }

    private Task<Employee> GetEmployeeAsync(int employeeId)
    {
        return _employeeRepository.GetAll().FirstOrDefaultAsync(e => e.Id == employeeId);
    }

    private Task<string> GetWageTypeNameAsync(int wageTypeId)
    {
        return _wageTypeRepository.GetAll().Where(w => w.Id == wageTypeId).Select(w => w.NameEn).FirstOrDefaultAsync();
    }
}
