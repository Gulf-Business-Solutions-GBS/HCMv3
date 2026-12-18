using System.Threading.Tasks;
using Abp.Domain.Services;

namespace HCMv3.TravelManagement;

/// <summary>
/// The rules and the effect of a <see cref="TravelCancellationRequest"/>, in one place so they hold whether
/// the request is routed for approval or recorded directly.
/// </summary>
public interface ITravelCancellationService : IDomainService
{
    /// <summary>
    /// Legacy <c>WorkFlowServices.cs</c> lines 4462-4547: the trip is required, must be an approved trip, and
    /// must not already have a cancellation request (rejected ones aside).
    /// </summary>
    Task ValidateAsync(TravelCancellationRequest request);

    /// <summary>
    /// Legacy <c>TravelDeskRequest.OnSaving</c> lines 255-292: deletes the trip's cost lines, then its legs,
    /// then the trip. Does nothing when the trip is already gone.
    /// </summary>
    Task CancelTravelAsync(int travelId);
}
