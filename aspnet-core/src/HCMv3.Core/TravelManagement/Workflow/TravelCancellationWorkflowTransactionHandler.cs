using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;
using HCMv3.Workflow.Services;

namespace HCMv3.TravelManagement.Workflow;

/// <summary>
/// Workflow handler for <see cref="TravelCancellationRequest"/> (legacy
/// <c>TravelDeskCancellationRequest</c>). Approval removes the trip with its legs and cost lines; the rules
/// and the removal live in <see cref="ITravelCancellationService"/>.
/// </summary>
public class TravelCancellationWorkflowTransactionHandler : WorkflowTransactionHandlerBase<TravelCancellationRequest>
{
    /// <summary>Must match the <c>WorkflowTransactionType.Code</c> seeded for travel cancellation requests.</summary>
    public const string TravelCancellationRequestType = "TravelCancellationRequest";

    private readonly ITravelCancellationService _cancellationService;
    private readonly IRepository<Travel> _travelRepository;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public TravelCancellationWorkflowTransactionHandler(
        IRepository<TravelCancellationRequest> repository,
        ITravelCancellationService cancellationService,
        IRepository<Travel> travelRepository,
        IUnitOfWorkManager unitOfWorkManager)
        : base(repository, unitOfWorkManager)
    {
        _cancellationService = cancellationService;
        _travelRepository = travelRepository;
        _unitOfWorkManager = unitOfWorkManager;
    }

    public override string RequestType => TravelCancellationRequestType;

    public override async Task ValidateBeforeSubmitAsync(WorkflowTransactionContext context)
    {
        var request = await GetTargetAsync(context);
        if (request == null)
        {
            return;
        }

        await _cancellationService.ValidateAsync(request);
    }

    public override async Task OnApprovedAsync(WorkflowTransactionContext context)
    {
        await base.OnApprovedAsync(context);

        if (context.IsAmendment)
        {
            return;
        }

        var request = await GetTargetAsync(context);
        if (request != null)
        {
            await _cancellationService.CancelTravelAsync(request.TravelId);
        }
    }

    public override async Task<WorkflowSummary> BuildSummaryAsync(WorkflowTransactionContext context)
    {
        var request = await GetTargetAsync(context);
        if (request == null)
        {
            return null;
        }

        Travel travel;
        using (_unitOfWorkManager.Current.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            travel = _travelRepository.GetAll().FirstOrDefault(t => t.Id == request.TravelId);
        }

        if (travel == null)
        {
            return new WorkflowSummary("Travel cancellation", "إلغاء سفر");
        }

        var period = $"{travel.StartDate:dd MMM yyyy} - {travel.EndDate:dd MMM yyyy}";

        return new WorkflowSummary(
            $"Cancel travel {travel.Code}, {period}",
            $"إلغاء السفر {travel.Code}، {period}");
    }
}
