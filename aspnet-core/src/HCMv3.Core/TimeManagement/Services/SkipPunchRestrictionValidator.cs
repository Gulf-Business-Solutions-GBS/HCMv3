using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;
using Abp.UI;
using HCMv3.SystemSettings.Services;
using HCMv3.Workflow;

namespace HCMv3.TimeManagement.Services;

/// <inheritdoc cref="ISkipPunchRestrictionValidator"/>
public class SkipPunchRestrictionValidator : HCMv3DomainServiceBase, ISkipPunchRestrictionValidator
{
    private readonly IRepository<TimeEvent> _timeEventRepository;
    private readonly ISysSettingsAccessor _sysSettingsAccessor;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public SkipPunchRestrictionValidator(
        IRepository<TimeEvent> timeEventRepository,
        ISysSettingsAccessor sysSettingsAccessor,
        IUnitOfWorkManager unitOfWorkManager)
    {
        _timeEventRepository = timeEventRepository;
        _sysSettingsAccessor = sysSettingsAccessor;
        _unitOfWorkManager = unitOfWorkManager;
    }

    public async Task ValidateNewRequestAsync(int employeeId, DateTime punchDate)
    {
        var settings = await _sysSettingsAccessor.GetWorkflowSettingsAsync();
        if (settings == null)
        {
            // Only outside a tenant, where no settings record exists and legacy never ran.
            return;
        }

        // 0 (or less) = a back dated request is not allowed at all.
        var backDatedDays = Math.Max(0, settings.SkipPunchAllowBackDatedDays);

        if (punchDate.Date < DateTime.Today.AddDays(-backDatedDays))
        {
            throw new UserFriendlyException(backDatedDays == 0
                ? L("BackDatedSkipPunchRequestIsNotAllowed")
                : L("SkipPunchRequestIsAllowedOnlyUpToDaysBackDated", backDatedDays));
        }

        if (settings.SkipPunchNoOfTimesPerMonth <= 0)
        {
            return;
        }

        var monthStart = new DateTime(punchDate.Year, punchDate.Month, 1);
        var monthEnd = monthStart.AddMonths(1);

        int requestsInMonth;

        // The filter has to come off: a request still waiting for approval is Open, which is exactly what
        // ApprovedOnly hides, and those are the requests the limit is about.
        using (_unitOfWorkManager.Current.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            // Requests only, never the punches a device or an import produced: a row that went through
            // workflow, or one self-service created while workflow was switched off for the type (ESS
            // source without a position -- a geo punch always carries the position it was taken at).
            requestsInMonth = _timeEventRepository.GetAll()
                .Where(e => e.EmployeeId == employeeId
                            && e.TransDate >= monthStart
                            && e.TransDate < monthEnd)
                .Where(e => e.WorkflowRequestId != null
                            || e.WorkflowStatus != null
                            || (e.TransSource == TransSource.ESS && e.Latitude == 0 && e.Longitude == 0))
                .Count(e => e.WorkflowStatus == null || e.WorkflowStatus != RequestStatus.Rejected);
        }

        if (requestsInMonth >= settings.SkipPunchNoOfTimesPerMonth)
        {
            throw new UserFriendlyException(L(
                "OnlySkipPunchRequestsAreAllowedPerMonth",
                settings.SkipPunchNoOfTimesPerMonth,
                monthStart.ToString("MMM yyyy")));
        }
    }
}
