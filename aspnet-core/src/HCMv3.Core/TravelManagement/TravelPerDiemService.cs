using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using HCMv3.PersonnelAdministration;

namespace HCMv3.TravelManagement;

/// <inheritdoc cref="ITravelPerDiemService"/>
/// <remarks>
/// Rows are read with <c>ToList()</c>/<c>FirstOrDefault()</c>, the way <see cref="TravelCostRollupService"/>
/// does. The payroll rule (<c>TravelPerDiemPayWageTypeCalculator</c>) resolves the rate the same way from the
/// org assignments it already holds; both use <see cref="TravelPerDiemFormula"/> for the arithmetic.
/// </remarks>
public class TravelPerDiemService : HCMv3DomainServiceBase, ITravelPerDiemService
{
    /// <summary>Legacy <c>TravelDetail.cs</c> lines 287-295: NameEn = NameAr = "PerDiem Expense".</summary>
    public const string PerDiemExpenseTypeName = "PerDiem Expense";

    private readonly IRepository<EmployeeOrgAssignment> _orgAssignmentRepository;
    private readonly IRepository<TravelPerDiem> _travelPerDiemRepository;
    private readonly IRepository<ExpenseType> _expenseTypeRepository;

    public TravelPerDiemService(
        IRepository<EmployeeOrgAssignment> orgAssignmentRepository,
        IRepository<TravelPerDiem> travelPerDiemRepository,
        IRepository<ExpenseType> expenseTypeRepository)
    {
        _orgAssignmentRepository = orgAssignmentRepository;
        _travelPerDiemRepository = travelPerDiemRepository;
        _expenseTypeRepository = expenseTypeRepository;
    }

    public Task<double> GetRateAsync(int? employeeId, int departureId, int arrivalId, DateTime departureDate)
    {
        if (!employeeId.HasValue)
        {
            return Task.FromResult(0d);
        }

        // Legacy TravelDetail.cs lines 115-118.
        var assignment = _orgAssignmentRepository.GetAll()
            .Where(r => r.EmployeeId == employeeId.Value
                        && r.StartDate <= departureDate
                        && r.EndDate >= departureDate
                        && r.EmployeeGroupId != null
                        && r.EmployeeSubGroupId != null)
            .OrderBy(r => r.Id)
            .Select(r => new { r.EmployeeGroupId, r.EmployeeSubGroupId })
            .FirstOrDefault();

        if (assignment == null)
        {
            return Task.FromResult(0d);
        }

        // Legacy TravelDetail.cs lines 122-126.
        var rate = _travelPerDiemRepository.GetAll()
            .Where(p => p.FromDestinationId == departureId
                        && p.ToDestinationId == arrivalId
                        && p.EmployeeGroupId == assignment.EmployeeGroupId.Value
                        && p.EmployeeSubGroupId == assignment.EmployeeSubGroupId.Value)
            .OrderBy(p => p.Id)
            .Select(p => p.Amount)
            .FirstOrDefault();

        return Task.FromResult(rate);
    }

    public Task<int?> FindPerDiemExpenseTypeIdAsync()
    {
        var id = _expenseTypeRepository.GetAll()
            .Where(e => e.NameEn == PerDiemExpenseTypeName)
            .OrderBy(e => e.Id)
            .Select(e => (int?)e.Id)
            .FirstOrDefault();

        return Task.FromResult(id);
    }

    public async Task<int> GetOrCreatePerDiemExpenseTypeIdAsync(int tenantId)
    {
        var existingId = await FindPerDiemExpenseTypeIdAsync();
        if (existingId.HasValue)
        {
            return existingId.Value;
        }

        // Legacy GetMaxCode: (max existing numeric code) + 1.
        var maxCode = _expenseTypeRepository.GetAll()
            .Where(e => e.Code != null && e.Code != "")
            .Select(e => e.Code)
            .ToList()
            .Select(c => int.TryParse(c, out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        var expenseType = new ExpenseType
        {
            TenantId = tenantId,
            Code = (maxCode + 1).ToString(),
            NameEn = PerDiemExpenseTypeName,
            NameAr = PerDiemExpenseTypeName
        };

        await _expenseTypeRepository.InsertAsync(expenseType);

        // The id is needed straight away for the cost line.
        if (UnitOfWorkManager?.Current != null)
        {
            await UnitOfWorkManager.Current.SaveChangesAsync();
        }

        return expenseType.Id;
    }

    public async Task<TravelDetailCost> BuildPerDiemCostLineAsync(int? employeeId, TravelDetail leg, int tenantId)
    {
        var expenseTypeId = await GetOrCreatePerDiemExpenseTypeIdAsync(tenantId);

        // Legacy TravelDetail.cs lines 296-298: only when the leg has no "PerDiem Expense" line yet.
        if (leg.TravelDetailCosts != null && leg.TravelDetailCosts.Any(c => c.ExpenseTypeId == expenseTypeId))
        {
            return null;
        }

        var rate = await GetRateAsync(employeeId, leg.DepartureId, leg.ArrivalId, leg.DepartureDate);

        return new TravelDetailCost
        {
            TenantId = tenantId,
            ExpenseTypeId = expenseTypeId,
            Amount = TravelPerDiemFormula.PerDiemAmount(employeeId.HasValue, leg.TotalNights, rate)
        };
    }

    public async Task AddPerDiemCostLinesAsync(int? employeeId, IEnumerable<TravelDetail> newLegs, int tenantId)
    {
        if (newLegs == null)
        {
            return;
        }

        foreach (var leg in newLegs)
        {
            var line = await BuildPerDiemCostLineAsync(employeeId, leg, tenantId);
            if (line == null)
            {
                continue;
            }

            leg.TravelDetailCosts ??= new List<TravelDetailCost>();
            leg.TravelDetailCosts.Add(line);
        }
    }
}
