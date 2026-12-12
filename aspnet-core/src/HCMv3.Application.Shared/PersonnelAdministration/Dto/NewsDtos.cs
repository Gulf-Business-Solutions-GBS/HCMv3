using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Abp.Application.Services.Dto;
using Abp.Extensions;
using Abp.Runtime.Validation;
using HCMv3.GeneralMasterInfo.Dto;

namespace HCMv3.PersonnelAdministration.Dto;

public class NewsDto : EntityDto<int>
{
    public int? NewsTypeId { get; set; }
    public string NewsTypeNameEn { get; set; }
    public string Title { get; set; }
    public string TitleAr { get; set; }
    public DateTime IssueDate { get; set; }
    public DateTime ExpiryDate { get; set; }
    public int? OrganizationUnitTypeId { get; set; }
    public string OrganizationUnitTypeNameEn { get; set; }
    public long? OrganizationUnitId { get; set; }
    public string OrganizationUnitDisplayName { get; set; }
    public bool SendNotification { get; set; }
    public bool SendEmail { get; set; }
    public string Comments { get; set; }
    public string CommentAr { get; set; }
    public bool NotificationSent { get; set; }
    public string DocumentHtml { get; set; }
}

public class CreateOrEditNewsDto
{
    public int? Id { get; set; }

    public int? NewsTypeId { get; set; }

    [Required]
    [StringLength(256)]
    public string Title { get; set; }

    [StringLength(256)]
    public string TitleAr { get; set; }

    [Required]
    public DateTime IssueDate { get; set; }

    [Required]
    public DateTime ExpiryDate { get; set; }

    public int? OrganizationUnitTypeId { get; set; }

    public long? OrganizationUnitId { get; set; }

    public bool SendNotification { get; set; }

    public bool SendEmail { get; set; }

    [StringLength(500)]
    public string Comments { get; set; }

    [StringLength(500)]
    public string CommentAr { get; set; }

    public string DocumentHtml { get; set; }
}

public class GetNewsForEditOutput
{
    public CreateOrEditNewsDto News { get; set; }

    /// <summary>Set by the daily job once it has notified the recipients; never by the form.</summary>
    public bool NotificationSent { get; set; }
}

/// <summary>Everything the form offers to choose from.</summary>
public class GetNewsLookupsOutput
{
    public List<SimpleLookupDto> NewsTypes { get; set; }

    public List<SimpleLookupDto> OrganizationUnitTypes { get; set; }

    public List<NewsOrganizationUnitDto> OrganizationUnits { get; set; }

    /// <summary>Who the emails are sent from (legacy <c>EmailSetup</c>); empty when email is not set up.</summary>
    public string EmailSetup { get; set; }
}

/// <summary>A unit with its level, so the form can offer only the units of the chosen level.</summary>
public class NewsOrganizationUnitDto : EntityDto<long>
{
    public string NameEn { get; set; }

    public string NameAr { get; set; }

    public int OrganizationUnitTypeId { get; set; }
}

public class GetAllNewsInput : PagedAndSortedResultRequestDto, IShouldNormalize
{
    public string Filter { get; set; }

    public void Normalize()
    {
        if (Sorting.IsNullOrWhiteSpace())
        {
            Sorting = "IssueDate DESC";
        }
    }
}
