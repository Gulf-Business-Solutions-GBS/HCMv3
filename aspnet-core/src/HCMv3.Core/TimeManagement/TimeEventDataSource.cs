using System.ComponentModel.DataAnnotations;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;

namespace HCMv3.TimeManagement;

/// <summary>
/// A source of attendance punches, such as one device database or one BioTime server (ported from legacy
/// XAF <c>HCM10.Module.BusinessObjects.TimeManagement.TimeEventDataSource</c>). An
/// <see cref="GeneralMasterInfo.AccessUnit"/> names the source it belongs to, so two sources can each have a
/// device with the same name and IP address.
///
/// Legacy mapping notes:
///  - <c>SysCreator/SysCreatedOn/SysModifier/SysModifiedOn</c> -> <see cref="FullAuditedEntity"/>.
///  - <c>SysTenant</c> -> <see cref="IMustHaveTenant.TenantId"/>.
///  - <c>PerformValidation</c> -> the application service.
///  - The server/database/user/password fields sit behind <c>#if FUTURE_DIRECT_INTEGRATION</c> in legacy and
///    are not compiled there, so they are not ported.
/// </summary>
public class TimeEventDataSource : FullAuditedEntity, IMustHaveTenant
{
    public int TenantId { get; set; }

    [Required]
    [StringLength(TimeEventDataSourceConsts.MaxCodeLength)]
    public virtual string Code { get; set; }

    [Required]
    [StringLength(TimeEventDataSourceConsts.MaxNameEnLength)]
    public virtual string NameEn { get; set; }

    [Required]
    [StringLength(TimeEventDataSourceConsts.MaxNameArLength)]
    public virtual string NameAr { get; set; }

    public virtual bool IsActive { get; set; }

    public virtual TimeAttendanceSourceType SourceType { get; set; }

    /// <summary>Required when <see cref="SourceType"/> is <see cref="TimeAttendanceSourceType.BioTimeAPI"/>.</summary>
    public virtual int? TimeAttAPIId { get; set; }

    public virtual TimeAttAPI TimeAttAPI { get; set; }

    /// <summary>Legacy record-lock flag (0 = unlocked). Preserved as-is for parity with the legacy data model.</summary>
    public virtual int Locked { get; set; }
}
