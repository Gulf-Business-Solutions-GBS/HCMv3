using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using Abp.UI;
using HCMv3.Workflow;

namespace HCMv3.TravelManagement;

/// <inheritdoc cref="ITravelCancellationService"/>
public class TravelCancellationService : HCMv3DomainServiceBase, ITravelCancellationService
{
    private readonly IRepository<TravelCancellationRequest> _requestRepository;
    private readonly IRepository<Travel> _travelRepository;
    private readonly IRepository<TravelDetail> _travelDetailRepository;
    private readonly IRepository<TravelDetailCost> _travelDetailCostRepository;

    public TravelCancellationService(
        IRepository<TravelCancellationRequest> requestRepository,
        IRepository<Travel> travelRepository,
        IRepository<TravelDetail> travelDetailRepository,
        IRepository<TravelDetailCost> travelDetailCostRepository)
    {
        _requestRepository = requestRepository;
        _travelRepository = travelRepository;
        _travelDetailRepository = travelDetailRepository;
        _travelDetailCostRepository = travelDetailCostRepository;
    }

    public Task ValidateAsync(TravelCancellationRequest request)
    {
        // Legacy: "Travel Desk Request cannot be blank."
        if (request.TravelId <= 0)
        {
            throw new UserFriendlyException(L("TravelIsRequired"));
        }

        using (UnitOfWorkManager.Current?.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            // Legacy: "Travel Desk Request is not used in a Travel Transaction." A legacy Travel existed only
            // once its request had been approved; here that is a trip that is in effect.
            var travel = _travelRepository.GetAll().FirstOrDefault(t => t.Id == request.TravelId);
            var isApproved = travel != null
                             && (travel.WorkflowStatus == null
                                 || travel.WorkflowStatus == RequestStatus.Approved
                                 || travel.WorkflowStatus == RequestStatus.Closed);
            if (!isApproved)
            {
                throw new UserFriendlyException(L("OnlyAnApprovedTravelCanBeCancelled"));
            }

            // Legacy: "A cancellation request already exists for this Travel Desk Request."
            var alreadyRequested = _requestRepository.GetAll()
                .Any(r => r.Id != request.Id
                          && r.TravelId == request.TravelId
                          && r.WorkflowStatus != RequestStatus.Rejected);
            if (alreadyRequested)
            {
                throw new UserFriendlyException(L("ACancellationRequestAlreadyExistsForThisTravel"));
            }
        }

        return Task.CompletedTask;
    }

    public async Task CancelTravelAsync(int travelId)
    {
        using (UnitOfWorkManager.Current?.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            var legIds = _travelDetailRepository.GetAll()
                .Where(d => d.TravelId == travelId)
                .Select(d => d.Id)
                .ToList();

            var costIds = _travelDetailCostRepository.GetAll()
                .Where(c => legIds.Contains(c.TravelDetailId))
                .Select(c => c.Id)
                .ToList();

            foreach (var costId in costIds)
            {
                await _travelDetailCostRepository.DeleteAsync(costId);
            }

            foreach (var legId in legIds)
            {
                await _travelDetailRepository.DeleteAsync(legId);
            }

            if (_travelRepository.GetAll().Any(t => t.Id == travelId))
            {
                await _travelRepository.DeleteAsync(travelId);
            }
        }
    }
}
