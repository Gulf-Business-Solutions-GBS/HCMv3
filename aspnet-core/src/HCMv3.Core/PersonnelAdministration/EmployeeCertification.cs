using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Abp.Domain.Entities;
using Abp.Domain.Entities.Auditing;
using HCMv3.GeneralMasterInfo;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Employee certification/course record (ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.PersonnelAdministration.EmployeeCertification</c>). Legacy has
/// no period-overlap check; its blank-field and duplicate-certificate checks live in
/// <c>EmployeeCertificationsAppService</c>.
/// </summary>
public class EmployeeCertification : FullAuditedEntity, IMustHaveTenant
{
    public int TenantId { get; set; }

    public virtual int EmployeeId { get; set; }

    public virtual Employee Employee { get; set; }

    public virtual DateTime StartDate { get; set; }

    public virtual DateTime EndDate { get; set; }

    [Required]
    [StringLength(256)]
    public virtual string Course { get; set; }

    public virtual int InstitutionId { get; set; }

    public virtual Institution Institution { get; set; }

    [StringLength(64)]
    public virtual string Duration { get; set; }

    [StringLength(256)]
    public virtual string Certificate { get; set; }

    [StringLength(64)]
    public virtual string Grade { get; set; }

    /// <summary>
    /// Legacy <c>CertificationType</c>. Existing rows read as <c>Professional</c>
    /// (0), the legacy default. Only <c>Training</c> rows can be linked
    /// from an <c>EmployeeTraining</c>.
    /// </summary>
    public virtual CertificationType CertificationType { get; set; }

    /// <summary>
    /// Legacy calculated <c>CodeCertificate</c>: employee code and certificate joined by a dash, or whichever of
    /// the two is filled. <see cref="Employee"/> must be loaded.
    /// </summary>
    public string GetCodeCertificate()
    {
        return string.Join("-", new[] { Employee?.Code, Certificate }.Where(part => !string.IsNullOrEmpty(part)));
    }
}
