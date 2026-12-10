using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;

namespace HCMv3.TimeManagement;

/// <summary>
/// Per-week child of <see cref="DutyPeriod"/> (ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.TimeManagement.DutyPeriodDetail</c>): one week of a rotating roster,
/// edited inside the Duty Period form and linked back via <see cref="DutyPeriodId"/>.
///
/// The legacy <c>PerformValidation</c> (Week &gt; 0, all 7 Day1Duty..Day7Duty filled, Week not repeated
/// within the DutyPeriod) is applied in <c>DutyPeriodDetailsAppService</c>; the day columns stay nullable
/// in the database.
/// </summary>
public class DutyPeriodDetail : FullAuditedEntity, IMustHaveTenant
{
    public int TenantId { get; set; }

    public virtual int DutyPeriodId { get; set; }

    public virtual DutyPeriod DutyPeriod { get; set; }

    public virtual int Week { get; set; }

    public virtual int? Day1DutyId { get; set; }

    public virtual Duty Day1Duty { get; set; }

    public virtual int? Day2DutyId { get; set; }

    public virtual Duty Day2Duty { get; set; }

    public virtual int? Day3DutyId { get; set; }

    public virtual Duty Day3Duty { get; set; }

    public virtual int? Day4DutyId { get; set; }

    public virtual Duty Day4Duty { get; set; }

    public virtual int? Day5DutyId { get; set; }

    public virtual Duty Day5Duty { get; set; }

    public virtual int? Day6DutyId { get; set; }

    public virtual Duty Day6Duty { get; set; }

    public virtual int? Day7DutyId { get; set; }

    public virtual Duty Day7Duty { get; set; }
}
