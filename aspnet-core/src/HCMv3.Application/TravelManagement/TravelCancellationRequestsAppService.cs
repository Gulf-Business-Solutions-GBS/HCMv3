using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.TravelManagement.Dto;
using HCMv3.TravelManagement.Workflow;
using HCMv3.Workflow;
using HCMv3.Workflow.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.TravelManagement;

/// <summary>
/// Application service for <see cref="TravelCancellationRequest"/> (legacy
/// <c>TravelDeskCancellationRequest</c>). An employee's request is raised through
/// <see cref="IAdminTransactionSubmitter"/>, so it is routed when the catalog says so; when it is not routed
/// (workflow off for the type, recorded directly, or an applicant's trip) it takes effect at once and the
/// trip is removed here. When it is routed, <see cref="TravelCancellationWorkflowTransactionHandler"/> removes
/// the trip on approval.
///
/// <para>The <c>ApprovedOnly</c> filter is off throughout: this screen owns the request and must keep showing
/// it while it waits. The soft-delete filter is off when reading the trip, because a cancelled trip is a
/// deleted one and the request must still say which trip it was.</para>
/// </summary>
[AbpAuthorize(AppPermissions.Pages_TravelManagement_TravelCancellationRequests)]
public class TravelCancellationRequestsAppService : HCMv3AppServiceBase, ITravelCancellationRequestsAppService
{
    private readonly IRepository<TravelCancellationRequest> _repository;
    private readonly IRepository<Travel> _travelRepository;
    private readonly IRepository<TravelCancelReason> _cancelReasonRepository;
    private readonly ITravelCancellationService _cancellationService;
    private readonly IAdminTransactionSubmitter _transactionSubmitter;

    public TravelCancellationRequestsAppService(
        IRepository<TravelCancellationRequest> repository,
        IRepository<Travel> travelRepository,
        IRepository<TravelCancelReason> cancelReasonRepository,
        ITravelCancellationService cancellationService,
        IAdminTransactionSubmitter transactionSubmitter)
    {
        _repository = repository;
        _travelRepository = travelRepository;
        _cancelReasonRepository = cancelReasonRepository;
        _cancellationService = cancellationService;
        _transactionSubmitter = transactionSubmitter;
    }

    [HttpPost]
    public async Task<PagedResultDto<TravelCancellationRequestDto>> GetAll(GetAllTravelCancellationRequestsInput input)
    {
        input.Normalize();

        using (CurrentUnitOfWork.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            var query = _repository.GetAll()
                .WhereIf(input.EmployeeId.HasValue, r => r.EmployeeId == input.EmployeeId);

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderBy(input.Sorting)
                .PageBy(input)
                .ToListAsync();

            var travels = await GetTravelLookupsAsync(items.Select(i => i.TravelId).Distinct().ToList());

            var reasonIds = items.Where(i => i.TravelCancelReasonId.HasValue)
                .Select(i => i.TravelCancelReasonId.Value).Distinct().ToList();
            var reasons = await _cancelReasonRepository.GetAll()
                .Where(r => reasonIds.Contains(r.Id))
                .Select(r => new { r.Id, r.NameEn })
                .ToListAsync();

            var dtos = items.Select(item =>
            {
                var travel = travels.FirstOrDefault(t => t.Id == item.TravelId);

                return new TravelCancellationRequestDto
                {
                    Id = item.Id,
                    TravelId = item.TravelId,
                    TravelCode = travel?.Code,
                    EmployeeId = item.EmployeeId,
                    EmployeeCode = travel?.EmployeeCode,
                    EmployeeFullNameEn = travel?.EmployeeFullNameEn,
                    ApplicantFullNameEn = travel?.ApplicantFullNameEn,
                    TravelTypeNameEn = travel?.TravelTypeNameEn,
                    StartDate = travel?.StartDate,
                    EndDate = travel?.EndDate,
                    TravelCancelReasonId = item.TravelCancelReasonId,
                    TravelCancelReasonNameEn = reasons.FirstOrDefault(r => r.Id == item.TravelCancelReasonId)?.NameEn,
                    RequestComments = item.RequestComments,
                    WorkflowStatus = item.WorkflowStatus,
                    WorkflowRequestId = item.WorkflowRequestId,
                    CreationTime = item.CreationTime
                };
            }).ToList();

            return new PagedResultDto<TravelCancellationRequestDto>(totalCount, dtos);
        }
    }

    public async Task<GetTravelCancellationRequestForEditOutput> GetTravelCancellationRequestForEdit(EntityDto input)
    {
        using (CurrentUnitOfWork.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            var entity = await _repository.GetAsync(input.Id);
            var travels = await GetTravelLookupsAsync(new List<int> { entity.TravelId });

            return new GetTravelCancellationRequestForEditOutput
            {
                TravelCancellationRequest = new CreateOrEditTravelCancellationRequestDto
                {
                    Id = entity.Id,
                    TravelId = entity.TravelId,
                    TravelCancelReasonId = entity.TravelCancelReasonId,
                    RequestComments = entity.RequestComments
                },
                Travel = travels.FirstOrDefault()
            };
        }
    }

    /// <summary>
    /// Legacy lookup on the cancellation form: only requests already turned into a Travel and not already
    /// cancelled -- here, trips in effect that have no cancellation request other than a rejected one.
    /// </summary>
    public async Task<ListResultDto<TravelForCancellationLookupDto>> GetTravelsForLookup()
    {
        using (CurrentUnitOfWork.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            var requestedTravelIds = _repository.GetAll()
                .Where(r => r.WorkflowStatus != RequestStatus.Rejected)
                .Select(r => r.TravelId);

            var travelIds = await _travelRepository.GetAll()
                .Where(t => t.WorkflowStatus == null
                            || t.WorkflowStatus == RequestStatus.Approved
                            || t.WorkflowStatus == RequestStatus.Closed)
                .Where(t => !requestedTravelIds.Contains(t.Id))
                .Select(t => t.Id)
                .ToListAsync();

            var travels = await GetTravelLookupsAsync(travelIds);

            return new ListResultDto<TravelForCancellationLookupDto>(travels.OrderByDescending(t => t.Id).ToList());
        }
    }

    public async Task CreateOrEdit(CreateOrEditTravelCancellationRequestDto input)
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

    [AbpAuthorize(AppPermissions.Pages_TravelManagement_TravelCancellationRequests_Create)]
    protected virtual async Task CreateAsync(CreateOrEditTravelCancellationRequestDto input)
    {
        using (CurrentUnitOfWork.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            var entity = new TravelCancellationRequest
            {
                TenantId = AbpSession.TenantId ?? 0,
                TravelId = input.TravelId,
                TravelCancelReasonId = input.TravelCancelReasonId,
                RequestComments = input.RequestComments
            };

            // Checked here as well as by the handler: with workflow off for the type the handler never runs.
            await _cancellationService.ValidateAsync(entity);

            // The request is about the trip's employee and is routed by them.
            entity.EmployeeId = await _travelRepository.GetAll()
                .Where(t => t.Id == entity.TravelId)
                .Select(t => t.EmployeeId)
                .FirstOrDefaultAsync();

            if (!entity.EmployeeId.HasValue)
            {
                // An applicant's trip: recorded, not routed, the same rule as the trip itself.
                entity.WorkflowStatus = null;
                await _repository.InsertAsync(entity);
            }
            else
            {
                await _transactionSubmitter.CreateAndSubmitAsync(
                    _repository,
                    entity,
                    TravelCancellationWorkflowTransactionHandler.TravelCancellationRequestType,
                    "TRC",
                    null,
                    input.RecordDirectly);
            }

            // In effect straight away (not routed, or recorded directly): cancel the trip now. A routed
            // request is Open here and the handler cancels the trip when it is approved.
            if (IsInEffect(entity.WorkflowStatus))
            {
                await _cancellationService.CancelTravelAsync(entity.TravelId);
            }
        }
    }

    [AbpAuthorize(AppPermissions.Pages_TravelManagement_TravelCancellationRequests_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditTravelCancellationRequestDto input)
    {
        using (CurrentUnitOfWork.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            var entity = await _repository.GetAsync(input.Id.Value);

            if (entity.TravelId != input.TravelId)
            {
                throw new UserFriendlyException(L("TheTravelOfACancellationRequestCannotBeChanged"));
            }

            entity.TravelCancelReasonId = input.TravelCancelReasonId;
            entity.RequestComments = input.RequestComments;

            await _repository.UpdateAsync(entity);
        }
    }

    /// <summary>
    /// A request that has taken effect is the record of why the trip is gone, so it stays. One that is still
    /// waiting, was sent back or was rejected can be removed.
    /// </summary>
    [AbpAuthorize(AppPermissions.Pages_TravelManagement_TravelCancellationRequests_Delete)]
    public async Task Delete(EntityDto input)
    {
        using (CurrentUnitOfWork.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            var entity = await _repository.GetAsync(input.Id);

            if (IsInEffect(entity.WorkflowStatus))
            {
                throw new UserFriendlyException(L("AnApprovedTravelCancellationCannotBeDeleted"));
            }

            await _repository.DeleteAsync(input.Id);
        }
    }

    private static bool IsInEffect(RequestStatus? status)
    {
        return status == null || status == RequestStatus.Approved || status == RequestStatus.Closed;
    }

    /// <summary>The trips' display fields, read with the soft-delete filter off so a cancelled trip still shows.</summary>
    private async Task<List<TravelForCancellationLookupDto>> GetTravelLookupsAsync(List<int> travelIds)
    {
        if (travelIds.Count == 0)
        {
            return new List<TravelForCancellationLookupDto>();
        }

        using (CurrentUnitOfWork.DisableFilter(AbpDataFilters.SoftDelete))
        {
            return await _travelRepository.GetAll()
                .Where(t => travelIds.Contains(t.Id))
                .Select(t => new TravelForCancellationLookupDto
                {
                    Id = t.Id,
                    Code = t.Code,
                    EmployeeCode = t.Employee != null ? t.Employee.Code : null,
                    EmployeeFullNameEn = t.Employee != null
                        ? (t.Employee.FirstNameEn ?? "") + " " + (t.Employee.LastNameEn ?? "")
                        : null,
                    ApplicantFullNameEn = t.Applicant != null
                        ? (t.Applicant.FirstNameEn ?? "") + " " + (t.Applicant.LastNameEn ?? "")
                        : null,
                    TravelTypeNameEn = t.TravelType != null ? t.TravelType.NameEn : null,
                    StartDate = t.StartDate,
                    EndDate = t.EndDate
                })
                .ToListAsync();
        }
    }
}
