using System;
using System.ComponentModel.DataAnnotations;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;
using Abp.Organizations;
using HCMv3.GeneralMasterInfo;
using HCMv3.OrganizationManagement;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Company news/announcement record (ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.PersonnelAdministration.News</c>). Recipients are the employees under
/// <see cref="OrganizationUnit"/>. <c>FixedDailyNotificationService.SendNewsNotificationsAsync</c> sends the in-app
/// notifications and emails once and then sets <see cref="NotificationSent"/>.
///
/// Differences from legacy:
/// - <c>EmailSetup</c> (which SMTP account to send from) is not stored: email goes out through the tenant's own
///   email settings, so there is one sender and nothing to choose. The form shows it read-only.
/// - <c>DocAttachment</c> is an <c>AppAttachment</c> owned by this record (see <c>NewsAttachmentOwnerPolicy</c>).
/// </summary>
public class News : FullAuditedEntity, IMustHaveTenant
{
    public int TenantId { get; set; }

    public virtual int? NewsTypeId { get; set; }

    public virtual NewsType NewsType { get; set; }

    /// <summary>English title. Renamed from legacy's confusingly-named <c>DocumentNum</c> property
    /// (legacy display name was already "Title").</summary>
    [Required]
    [StringLength(256)]
    public virtual string Title { get; set; }

    [StringLength(256)]
    public virtual string TitleAr { get; set; }

    public virtual DateTime IssueDate { get; set; }

    public virtual DateTime ExpiryDate { get; set; }

    public virtual int? OrganizationUnitTypeId { get; set; }

    public virtual OrganizationUnitType OrganizationUnitType { get; set; }

    /// <summary>
    /// FK to <c>Abp.Organizations.OrganizationUnit.Id</c> (a <c>long</c>) -- the org unit whose employees
    /// (recursively, per fan-out logic implemented elsewhere) receive this news item.
    /// </summary>
    public virtual long? OrganizationUnitId { get; set; }

    public virtual OrganizationUnit OrganizationUnit { get; set; }

    public virtual bool SendNotification { get; set; }

    public virtual bool SendEmail { get; set; }

    [StringLength(500)]
    public virtual string Comments { get; set; }

    [StringLength(500)]
    public virtual string CommentAr { get; set; }

    public virtual bool NotificationSent { get; set; }

    public virtual string DocumentHtml { get; set; }
}
