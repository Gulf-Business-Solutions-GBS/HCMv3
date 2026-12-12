using System;
using System.ComponentModel.DataAnnotations;
using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;

namespace HCMv3.PersonnelAdministration.Dto;

public class EmployeeRelationshipDto : EntityDto<int>
{
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }
    public int RelationshipTypeId { get; set; }
    public string RelationshipTypeName { get; set; }
    public int RelatedEmployeeId { get; set; }
    public string RelatedEmployeeCode { get; set; }
    public string RelatedEmployeeFullNameEn { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
}

public class CreateOrEditEmployeeRelationshipDto
{
    public int? Id { get; set; }

    [Required]
    public int EmployeeId { get; set; }

    [Required]
    public int RelationshipTypeId { get; set; }

    [Required]
    public int RelatedEmployeeId { get; set; }

    [Required]
    public DateTime StartDate { get; set; }

    [Required]
    public DateTime EndDate { get; set; }
}

public class GetEmployeeRelationshipForEditOutput
{
    public CreateOrEditEmployeeRelationshipDto EmployeeRelationship { get; set; }

    /// <summary>The two employees and how they are related, shown in the dialog.</summary>
    public string EmployeeCode { get; set; }
    public string EmployeeFullNameEn { get; set; }
    public string RelationshipTypeName { get; set; }
    public string RelatedEmployeeCode { get; set; }
    public string RelatedEmployeeFullNameEn { get; set; }
}

/// <summary>The employees the dialog's Employee and Related Employee lookups offer (legacy: every employee).</summary>
public class GetEmployeeRelationshipEmployeesInput
{
    /// <summary>Optional text matched against the employee's code and English and Arabic names.</summary>
    public string Filter { get; set; }
}

public class GetAllEmployeeRelationshipsInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    public int? EmployeeId { get; set; }

    /// <summary>Optional text matched against the relationship type and the codes and names of both employees.</summary>
    public string Filter { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "StartDate DESC";
        }
    }
}
