using System.ComponentModel.DataAnnotations;

namespace HCMv3.TravelManagement.Dto;

/// <summary>
/// Create/Update input DTO for <see cref="TravelCancellationRequest"/>. <c>Id == null</c> means create;
/// otherwise update. The trip cannot be changed once the request exists.
/// </summary>
public class CreateOrEditTravelCancellationRequestDto
{
    public int? Id { get; set; }

    [Range(1, int.MaxValue)]
    public int TravelId { get; set; }

    public int? TravelCancelReasonId { get; set; }

    [StringLength(1000)]
    public string RequestComments { get; set; }

    /// <summary>
    /// Record it without approval. Honoured only when the transaction type allows direct entry and the user
    /// holds the permission; refused otherwise.
    /// </summary>
    public bool RecordDirectly { get; set; }
}
