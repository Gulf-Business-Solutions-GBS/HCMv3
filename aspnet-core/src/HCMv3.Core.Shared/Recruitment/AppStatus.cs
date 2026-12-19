namespace HCMv3.Recruitment;

/// <summary>
/// Ported from legacy XAF <c>HCM10.Module.BusinessObjects.Recruitment.AppStatus</c>.
/// </summary>
public enum AppStatus
{
    Applied = 0,
    Shortlisted = 1,
    Interviewed = 2,
    JobOffer = 3,
    Hired = 4,
    Rejected = 5,
    Joined = 6,
    Interview2 = 7,
    Interview3 = 8,
    OfferAccepted = 9,
    OfferAcceptedNoShow = 10,
    RejectOffer = 11,
    OnHold = 12,
    InternalHire = 13
}

/// <summary>
/// The order legacy lists the statuses in (<c>ApplicantStatusHistoryController</c>): the hiring pipeline, not
/// the numeric values (7-13 were added to legacy later, so they are out of pipeline order).
/// </summary>
public static class AppStatusOrder
{
    public static readonly AppStatus[] Display =
    {
        AppStatus.Applied,
        AppStatus.Shortlisted,
        AppStatus.Interviewed,
        AppStatus.Interview2,
        AppStatus.Interview3,
        AppStatus.JobOffer,
        AppStatus.OfferAccepted,
        AppStatus.OfferAcceptedNoShow,
        AppStatus.Hired,
        AppStatus.Joined,
        AppStatus.Rejected,
        AppStatus.RejectOffer,
        AppStatus.OnHold,
        AppStatus.InternalHire
    };
}
