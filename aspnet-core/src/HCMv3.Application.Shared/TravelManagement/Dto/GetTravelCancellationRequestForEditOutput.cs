namespace HCMv3.TravelManagement.Dto;

/// <summary>Output of <c>GetTravelCancellationRequestForEdit</c>.</summary>
public class GetTravelCancellationRequestForEditOutput
{
    public CreateOrEditTravelCancellationRequestDto TravelCancellationRequest { get; set; }

    /// <summary>The trip being cancelled, read-only on the form.</summary>
    public TravelForCancellationLookupDto Travel { get; set; }
}
