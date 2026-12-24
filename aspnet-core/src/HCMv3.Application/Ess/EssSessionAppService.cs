using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Extensions;
using HCMv3.Authorization;
using HCMv3.Ess.Dto;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Services;
using HCMv3.Workflow;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.Ess;

/// <inheritdoc cref="IEssSessionAppService"/>
[AbpAuthorize(AppPermissions.Ess)]
public class EssSessionAppService : HCMv3AppServiceBase, IEssSessionAppService
{
    private readonly IEmployeeSessionService _employeeSessionService;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IRepository<EmployeeManager> _employeeManagerRepository;
    private readonly IRepository<WorkflowTransactionType> _transactionTypeRepository;
    private readonly IRepository<WorkFlowApprover> _workFlowApproverRepository;
    private readonly IRepository<WorkflowRemark> _feedbackRepository;
    private readonly IRepository<WorkflowRequest> _workflowRequestRepository;

    public EssSessionAppService(
        IEmployeeSessionService employeeSessionService,
        IRepository<Employee> employeeRepository,
        IRepository<EmployeeManager> employeeManagerRepository,
        IRepository<WorkflowTransactionType> transactionTypeRepository,
        IRepository<WorkFlowApprover> workFlowApproverRepository,
        IRepository<WorkflowRemark> feedbackRepository,
        IRepository<WorkflowRequest> workflowRequestRepository)
    {
        _employeeSessionService = employeeSessionService;
        _employeeRepository = employeeRepository;
        _employeeManagerRepository = employeeManagerRepository;
        _transactionTypeRepository = transactionTypeRepository;
        _workFlowApproverRepository = workFlowApproverRepository;
        _feedbackRepository = feedbackRepository;
        _workflowRequestRepository = workflowRequestRepository;
    }

    public async Task<EssContextDto> GetEssContext()
    {
        var employeeId = await _employeeSessionService.GetCurrentEmployeeIdAsync();

        var result = new EssContextDto
        {
            IsLinkedToEmployee = employeeId.HasValue,
            EmployeeId = employeeId
        };

        // Before the unlinked return, deliberately. Which transactions the tenant has switched on is a fact
        // about the tenant and this user's permissions, not about their employee record -- and the menu
        // hides every entry that is not in this list. Left empty for an unlinked user (an administrator,
        // typically), it emptied the whole self-service menu down to group headings with nothing under
        // them, so the screens that explain the missing link could not be reached at all.
        result.AvailableTransactionTypes = await GetAvailableTransactionTypesAsync();

        // Returned rather than thrown. An unlinked user is a setup gap for HR to close, not an error the
        // employee did anything to cause -- the shell shows an explanation instead of a stack trace or a
        // silently empty page.
        if (!employeeId.HasValue)
        {
            return result;
        }

        var employee = await _employeeRepository.GetAll()
            .Where(e => e.Id == employeeId.Value)
            .Select(e => new
            {
                e.Code,
                e.FullNameEn,
                e.FullNameAr,
                HasPhoto = e.PhotoPath != null
            })
            .FirstOrDefaultAsync();

        if (employee != null)
        {
            result.EmployeeCode = employee.Code;
            result.EmployeeFullNameEn = employee.FullNameEn;
            result.EmployeeFullNameAr = employee.FullNameAr;
            result.HasPhoto = employee.HasPhoto;
        }

        var today = DateTime.Today;

        result.IsManager = await _employeeManagerRepository.GetAll()
            .AnyAsync(m => m.ManagerId == employeeId.Value
                           && m.ManagerId != m.EmployeeId
                           && m.StartDate <= today
                           && m.EndDate >= today);

        // The inbox badge. A single indexed query over WorkFlowApprovers joined to WorkflowRequests, for
        // every transaction type at once -- which is only possible because the workflow tables are generic.
        // Approvals AND outstanding feedback requests -- the same two things the Approvals list shows, so
        // the home tile and the list cannot disagree about how much is waiting.
        var pendingApprovals = await _workFlowApproverRepository.GetAll()
            .CountAsync(a => a.ApproverId == employeeId.Value
                             && !a.IsApproved
                             && a.WorkflowStep == a.WorkflowRequest.WorkflowStep
                             && a.WorkflowRequest.RequestStatus == RequestStatus.Open);

        var pendingFeedback = await _feedbackRepository.GetAll()
            .CountAsync(r => r.CCReceiverId == employeeId.Value
                             && r.RespondedAt == null
                             && r.WorkflowRequest.RequestStatus == RequestStatus.Open);

        result.PendingApprovalCount = pendingApprovals + pendingFeedback;

        // The other side of the workflow: what this employee is waiting on somebody else for. Most people
        // are on both sides, so the landing page has to distinguish the two counts rather than show one
        // number labelled "pending".
        result.MyPendingRequestCount = await _workflowRequestRepository.GetAll()
            .CountAsync(r => r.EmployeeId == employeeId.Value
                             && (r.RequestStatus == RequestStatus.Open || r.RequestStatus == RequestStatus.Draft));

        result.RecentRequests = await GetRecentRequestsAsync(employeeId.Value);

        return result;
    }

    /// <summary>
    /// The employee's last few requests of ANY type, newest first.
    ///
    /// <para>
    /// One query over <c>WorkflowRequests</c>, joined only to the catalog for a type name. The label comes
    /// from the summary each handler wrote at submit, so mixing leave, assets and loans in one list costs
    /// nothing -- no transaction table is touched. That is the same property the approver inbox relies on,
    /// seen from the requester's side.
    /// </para>
    /// </summary>
    private async Task<List<EssRecentRequestDto>> GetRecentRequestsAsync(int employeeId)
    {
        var requests = await _workflowRequestRepository.GetAll()
            .Where(r => r.EmployeeId == employeeId)
            .OrderByDescending(r => r.Id)
            .Take(RecentRequestCount)
            .Select(r => new EssRecentRequestDto
            {
                Id = r.Id,
                RequestType = r.RequestType,
                RequestNumber = r.RequestNumber,
                SummaryEn = r.SummaryEn,
                SummaryAr = r.SummaryAr,
                RequestStatus = r.RequestStatus,
                SubmittedOn = r.CreationTime,
                IsAmendment = r.IsAmendment
            })
            .ToListAsync();

        if (requests.Count == 0)
        {
            return requests;
        }

        var codes = requests.Select(r => r.RequestType).Distinct().ToList();

        var typeNames = (await _transactionTypeRepository.GetAll()
            .Where(t => codes.Contains(t.Code))
            .Select(t => new { t.Code, t.NameEn, t.NameAr })
            .ToListAsync())
            .ToDictionary(t => t.Code, StringComparer.OrdinalIgnoreCase);

        foreach (var request in requests)
        {
            if (!request.RequestType.IsNullOrWhiteSpace() && typeNames.TryGetValue(request.RequestType, out var type))
            {
                request.RequestTypeNameEn = type.NameEn;
                request.RequestTypeNameAr = type.NameAr;
            }
        }

        return requests;
    }

    private const int RecentRequestCount = 8;

    /// <summary>
    /// ESS-enabled, active, and permitted to this user. The permission check happens here rather than in
    /// the client so a type the user cannot raise never reaches the browser at all.
    /// </summary>
    private async Task<List<EssTransactionTypeDto>> GetAvailableTransactionTypesAsync()
    {
        var types = await _transactionTypeRepository.GetAll()
            .Where(t => t.IsEssEnabled && t.IsActive)
            .OrderBy(t => t.DisplayOrder)
            .ThenBy(t => t.Code)
            .ToListAsync();

        return types
            .Where(t => t.EssPermissionName.IsNullOrWhiteSpace() || PermissionChecker.IsGranted(t.EssPermissionName))
            .Select(t => new EssTransactionTypeDto
            {
                Code = t.Code,
                NameEn = t.NameEn,
                NameAr = t.NameAr,
                EssRoute = t.EssRoute,
                IconClass = t.IconClass,
                DisplayOrder = t.DisplayOrder,
                IsWorkflowEnabled = t.IsWorkflowEnabled
            })
            .ToList();
    }
}
