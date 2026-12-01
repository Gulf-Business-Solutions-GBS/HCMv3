using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;
using HCMv3.PayrollManagement;

namespace HCMv3.PersonnelAdministration.Dto;

public class EmployeeBasicPayDto : EntityDto<int>
{
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public double Amount { get; set; }
    public PayType PayType { get; set; }
    public PayInterval PayInterval { get; set; }
    public int? EmployeeActionId { get; set; }
}

public class CreateOrEditEmployeeBasicPayDto
{
    public int? Id { get; set; }

    [Required]
    public int EmployeeId { get; set; }

    /// <summary>
    /// Effective Date. There is no end date to enter: it runs to the day before the employee's next basic pay
    /// (open-ended for the latest one) and is recomputed on every save and delete, as in the legacy HRMS.
    /// </summary>
    [Required]
    public DateTime StartDate { get; set; }

    public PayType PayType { get; set; }

    public PayInterval PayInterval { get; set; }

    public int? EmployeeActionId { get; set; }

    /// <summary>
    /// The complete list of Basic Pay Detail lines, saved together with the header: lines without an id are added,
    /// lines with one are updated, and existing lines left out are deleted. Null leaves the lines as they are
    /// (and is what a user who may not see the lines gets back).
    /// </summary>
    public List<EmployeeBasicPayLineDto> Details { get; set; }
}

/// <summary>
/// One Basic Pay Detail line as edited with its header. The dependant fields are hidden, as in the legacy HRMS,
/// so they are not carried here and stay as they are on an existing line.
/// </summary>
public class EmployeeBasicPayLineDto
{
    public int? Id { get; set; }

    [Range(1, int.MaxValue)]
    public int WageTypeId { get; set; }

    /// <summary>For display only: names a line's wage type that can no longer be picked. Ignored when saving.</summary>
    public string WageTypeName { get; set; }

    public double Amount { get; set; }

    [Range(1, int.MaxValue)]
    public int CurrencyId { get; set; }
}

public class GetEmployeeBasicPayForEditOutput
{
    public CreateOrEditEmployeeBasicPayDto EmployeeBasicPay { get; set; }
}

public class GetAllEmployeeBasicPaysInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    public int? EmployeeId { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "StartDate DESC";
        }
    }
}
