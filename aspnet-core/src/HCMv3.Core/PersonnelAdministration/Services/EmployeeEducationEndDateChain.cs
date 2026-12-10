using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Dependency;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;

namespace HCMv3.PersonnelAdministration.Services;

/// <summary>
/// Legacy <c>EmployeeEducation.SetEndDate</c>: the End Date is never entered. Each of an employee's education
/// records ends the day before the next later Effective Date and the latest stays open-ended. Payroll's social
/// security education allowance reads the record valid at month end, so this chain decides which one counts.
///
/// <para>
/// As in the legacy code, "next" means the first record with a strictly later Effective Date, so two records
/// sharing an Effective Date get the same End Date (legacy has no duplicate-date rule for education).
/// </para>
/// </summary>
public class EmployeeEducationEndDateChain : ITransientDependency
{
    public static readonly DateTime OpenEnded = new(9999, 12, 31);

    private readonly IRepository<EmployeeEducation> _repository;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public EmployeeEducationEndDateChain(
        IRepository<EmployeeEducation> repository,
        IUnitOfWorkManager unitOfWorkManager)
    {
        _repository = repository;
        _unitOfWorkManager = unitOfWorkManager;
    }

    public async Task RecalculateAsync(int employeeId)
    {
        // The row just saved, moved or deleted has to be visible to the query below.
        await _unitOfWorkManager.Current.SaveChangesAsync();

        var records = (await _repository.GetAllListAsync(e => e.EmployeeId == employeeId))
            .OrderBy(e => e.StartDate)
            .ToList();

        foreach (var record in records)
        {
            var next = records.FirstOrDefault(r => r.StartDate > record.StartDate);
            var endDate = next != null ? next.StartDate.Date.AddDays(-1) : OpenEnded;
            if (record.EndDate != endDate)
            {
                record.EndDate = endDate;
            }
        }

        await _unitOfWorkManager.Current.SaveChangesAsync();
    }
}
