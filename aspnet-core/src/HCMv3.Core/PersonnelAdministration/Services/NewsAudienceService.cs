using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Dependency;
using Abp.Domain.Repositories;
using Abp.Organizations;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration.Services;

/// <summary>
/// Port of legacy <c>DashboardRepository.GetEmployeeDocumentsDeptWise</c>. Legacy collected every org level of the
/// employee's current assignment (the root down to their own unit) and showed the announcements addressed to any of
/// them, so an announcement to the company or to a division reaches everyone underneath. Here an assignment holds
/// one unit on Zero's tree, and the levels above it are the prefixes of its code ("00001.00002" is under "00001").
///
/// <para>
/// An announcement with no unit can no longer be saved, but ones saved before the unit became required are still
/// shown to everybody, as they always were.
/// </para>
/// </summary>
public class NewsAudienceService : INewsAudienceService, ITransientDependency
{
    private readonly IRepository<News> _newsRepository;
    private readonly IRepository<EmployeeOrgAssignment> _orgAssignmentRepository;
    private readonly IRepository<OrganizationUnit, long> _organizationUnitRepository;

    public NewsAudienceService(
        IRepository<News> newsRepository,
        IRepository<EmployeeOrgAssignment> orgAssignmentRepository,
        IRepository<OrganizationUnit, long> organizationUnitRepository)
    {
        _newsRepository = newsRepository;
        _orgAssignmentRepository = orgAssignmentRepository;
        _organizationUnitRepository = organizationUnitRepository;
    }

    public async Task<IQueryable<News>> GetVisibleNewsAsync(int? employeeId, DateTime now)
    {
        var unitIds = await GetUnitAndAncestorIdsAsync(employeeId, now.Date);

        return _newsRepository.GetAll()
            .Where(n => n.IssueDate <= now && now <= n.ExpiryDate)
            .Where(n => n.OrganizationUnitId == null || unitIds.Contains(n.OrganizationUnitId.Value));
    }

    private async Task<List<long>> GetUnitAndAncestorIdsAsync(int? employeeId, DateTime today)
    {
        if (employeeId == null)
        {
            return new List<long>();
        }

        var unitId = await _orgAssignmentRepository.GetAll()
            .Where(a => a.EmployeeId == employeeId.Value && a.StartDate <= today && a.EndDate >= today)
            .OrderByDescending(a => a.StartDate)
            .Select(a => a.OrganizationUnitId)
            .FirstOrDefaultAsync();

        if (unitId == null)
        {
            return new List<long>();
        }

        var code = await _organizationUnitRepository.GetAll()
            .Where(u => u.Id == unitId.Value)
            .Select(u => u.Code)
            .FirstOrDefaultAsync();

        if (code == null)
        {
            return new List<long>();
        }

        var parts = code.Split('.');
        var codes = Enumerable.Range(1, parts.Length).Select(n => string.Join('.', parts.Take(n))).ToList();

        return await _organizationUnitRepository.GetAll()
            .Where(u => codes.Contains(u.Code))
            .Select(u => u.Id)
            .ToListAsync();
    }
}
