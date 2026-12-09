using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Dependency;
using Abp.Domain.Repositories;
using HCMv3.PayrollManagement.Services;
using HCMv3.PersonnelAdministration;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.EntityFrameworkCore.PayrollManagement;

/// <inheritdoc cref="IAdvanceLeavePaidFlagWriter"/>
/// <remarks>
/// The EF Core equivalent of legacy's raw <c>Update EmployeeAbsence SET AdvanceLeavePaid = 1 WHERE OID = ...</c>
/// (<c>HCM10.PayrollEngine/EmployeeLeavePayService.cs</c> line 235): a set-based <c>ExecuteUpdateAsync</c>.
/// It goes straight to the database, so the change tracker never sees a modified <see cref="EmployeeAbsence"/>,
/// <c>SaveChanges</c> raises no <c>EntityUpdating</c> event, and the business-rule hook does not run. The query
/// comes from the repository, so it runs on the current unit of work's DbContext and transaction, with ABP's
/// tenant and soft-delete filters applied.
/// </remarks>
public class AdvanceLeavePaidFlagWriter : IAdvanceLeavePaidFlagWriter, ITransientDependency
{
    private readonly IRepository<EmployeeAbsence> _employeeAbsenceRepository;

    public AdvanceLeavePaidFlagWriter(IRepository<EmployeeAbsence> employeeAbsenceRepository)
    {
        _employeeAbsenceRepository = employeeAbsenceRepository;
    }

    public Task<int> MarkAdvanceLeavePaidAsync(IReadOnlyCollection<int> employeeAbsenceIds)
        => SetAdvanceLeavePaidAsync(employeeAbsenceIds, true);

    public Task<int> ClearAdvanceLeavePaidAsync(IReadOnlyCollection<int> employeeAbsenceIds)
        => SetAdvanceLeavePaidAsync(employeeAbsenceIds, false);

    private async Task<int> SetAdvanceLeavePaidAsync(IReadOnlyCollection<int> employeeAbsenceIds, bool value)
    {
        if (employeeAbsenceIds == null || employeeAbsenceIds.Count == 0)
        {
            return 0;
        }

        var ids = employeeAbsenceIds.Distinct().ToList();

        return await _employeeAbsenceRepository.GetAll()
            .Where(a => ids.Contains(a.Id))
            .ExecuteUpdateAsync(setters => setters.SetProperty(a => a.AdvanceLeavePaid, value));
    }
}
