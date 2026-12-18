using System.ComponentModel.DataAnnotations;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;
using HCMv3.PersonnelAdministration;
using HCMv3.Workflow;

namespace HCMv3.TravelManagement;

/// <summary>
/// A request to cancel an approved trip (ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.Workflow.Travel.TravelDeskCancellationRequest</c>). When it is approved
/// the trip is removed with its legs and cost lines (legacy <c>OnSaving</c> lines 255-292).
///
/// <para>
/// Legacy pointed at the <c>TravelDeskRequest</c> that had been turned into a <c>Travel</c>. Here the request
/// and the trip are one row, so this points at the <see cref="Travel"/> itself. The trip is soft-deleted on
/// approval, so the screens read it with the soft-delete filter off to keep showing what was cancelled.
/// </para>
///
/// <para>
/// <see cref="TravelCancelReasonId"/> is an HCMv3 addition: legacy had the Travel Cancellation Reason master
/// but never stored a reason anywhere. It is optional.
/// </para>
/// </summary>
public class TravelCancellationRequest : FullAuditedEntity, IMustHaveTenant, IHasEmployeeId, IWorkflowEnabledEntity
{
    public int TenantId { get; set; }

    /// <summary>The trip's employee, copied from the trip. Null when the trip is an applicant's.</summary>
    public virtual int? EmployeeId { get; set; }

    public virtual Employee Employee { get; set; }

    int IHasEmployeeId.EmployeeId => EmployeeId ?? 0;

    public virtual int TravelId { get; set; }

    public virtual Travel Travel { get; set; }

    public virtual int? TravelCancelReasonId { get; set; }

    public virtual TravelCancelReason TravelCancelReason { get; set; }

    [StringLength(1000)]
    public virtual string RequestComments { get; set; }

    public virtual int? WorkflowRequestId { get; set; }

    public virtual RequestStatus? WorkflowStatus { get; set; }
}
