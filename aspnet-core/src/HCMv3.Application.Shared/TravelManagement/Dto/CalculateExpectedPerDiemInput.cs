namespace HCMv3.TravelManagement.Dto;

/// <summary>
/// Input for <c>TravelDetailsAppService.CalculateExpectedPerDiemAsync</c>: a saved leg. The employee group
/// and sub-group are read from the traveller's org assignment covering the leg's departure date, as legacy's
/// <c>TravelDetail.PerDiemRate</c> did.
/// </summary>
public class CalculateExpectedPerDiemInput
{
    public int TravelDetailId { get; set; }
}
