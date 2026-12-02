using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Dependency;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;

namespace HCMv3.PersonnelAdministration.Services;

/// <summary>
/// Legacy <c>EmployeeBank.SetEndDate</c>: the End Date is never entered. Each of an employee's bank records ends
/// the day before the next Effective Date and the latest stays open-ended, so on any day exactly one record says
/// where the salary goes.
///
/// <para>
/// Runs after every save, delete and approval. A pending self-service request is hidden by the ApprovedOnly filter
/// and so stays out of the chain until it is approved -- an account nobody has agreed to never closes the
/// current one.
/// </para>
/// </summary>
public class EmployeeBankEndDateChain : ITransientDependency
{
    public static readonly DateTime OpenEnded = new(9999, 12, 31);

    private readonly IRepository<EmployeeBank> _repository;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public EmployeeBankEndDateChain(IRepository<EmployeeBank> repository, IUnitOfWorkManager unitOfWorkManager)
    {
        _repository = repository;
        _unitOfWorkManager = unitOfWorkManager;
    }

    public async Task RecalculateAsync(int employeeId)
    {
        // The row just saved, moved or deleted has to be visible to the query below.
        await _unitOfWorkManager.Current.SaveChangesAsync();

        var records = (await _repository.GetAllListAsync(b => b.EmployeeId == employeeId))
            .OrderBy(b => b.StartDate)
            .ToList();

        for (var i = 0; i < records.Count; i++)
        {
            var endDate = i + 1 < records.Count ? records[i + 1].StartDate.Date.AddDays(-1) : OpenEnded;
            if (records[i].EndDate != endDate)
            {
                records[i].EndDate = endDate;
            }
        }

        await _unitOfWorkManager.Current.SaveChangesAsync();
    }
}
