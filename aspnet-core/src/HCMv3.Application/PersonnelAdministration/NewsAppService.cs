using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Configuration;
using Abp.Domain.Repositories;
using Abp.Extensions;
using Abp.Linq.Extensions;
using Abp.Net.Mail;
using Abp.Organizations;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.GeneralMasterInfo;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.Net.Emailing;
using HCMv3.OrganizationManagement;
using HCMv3.PersonnelAdministration.Dto;
using HCMv3.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="News"/> (ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.PersonnelAdministration.News</c>). Legacy <c>PerformValidation</c> parity:
/// type, org unit type and org unit are required, and the issue date may not be after the expiry date. The unit must
/// be of the chosen type, which legacy ensured by only offering such units.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_News)]
public class NewsAppService : HCMv3AppServiceBase, INewsAppService
{
    private readonly IRepository<News> _repository;
    private readonly IRepository<NewsType> _newsTypeRepository;
    private readonly IRepository<OrganizationUnitType> _organizationUnitTypeRepository;
    private readonly IRepository<OrganizationUnit, long> _organizationUnitRepository;
    private readonly IRepository<OrgUnitProfile> _orgUnitProfileRepository;
    private readonly IAttachmentManager _attachmentManager;

    public NewsAppService(
        IRepository<News> repository,
        IRepository<NewsType> newsTypeRepository,
        IRepository<OrganizationUnitType> organizationUnitTypeRepository,
        IRepository<OrganizationUnit, long> organizationUnitRepository,
        IRepository<OrgUnitProfile> orgUnitProfileRepository,
        IAttachmentManager attachmentManager)
    {
        _repository = repository;
        _newsTypeRepository = newsTypeRepository;
        _organizationUnitTypeRepository = organizationUnitTypeRepository;
        _organizationUnitRepository = organizationUnitRepository;
        _orgUnitProfileRepository = orgUnitProfileRepository;
        _attachmentManager = attachmentManager;
    }

    [HttpPost]
    public async Task<PagedResultDto<NewsDto>> GetAll(GetAllNewsInput input)
    {
        input.Normalize();

        var query = _repository.GetAll()
            .Include(n => n.NewsType)
            .Include(n => n.OrganizationUnitType)
            .Include(n => n.OrganizationUnit)
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), n =>
                n.Title.Contains(input.Filter)
                || n.TitleAr.Contains(input.Filter)
                || n.NewsType.NameEn.Contains(input.Filter)
                || n.OrganizationUnit.DisplayName.Contains(input.Filter)
                || n.Comments.Contains(input.Filter)
                || n.CommentAr.Contains(input.Filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<NewsDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetNewsForEditOutput> GetNewsForEdit(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);

        return new GetNewsForEditOutput
        {
            News = ToCreateOrEditDto(entity),
            NotificationSent = entity.NotificationSent
        };
    }

    public async Task<GetNewsLookupsOutput> GetNewsLookups()
    {
        return new GetNewsLookupsOutput
        {
            NewsTypes = await _newsTypeRepository.GetAll()
                .OrderBy(t => t.NameEn)
                .Select(t => new SimpleLookupDto { Id = t.Id, Code = t.Code, NameEn = t.NameEn, NameAr = t.NameAr })
                .ToListAsync(),
            OrganizationUnitTypes = await _organizationUnitTypeRepository.GetAll()
                .OrderBy(t => t.Code)
                .Select(t => new SimpleLookupDto { Id = t.Id, Code = t.Code, NameEn = t.NameEn, NameAr = t.NameAr })
                .ToListAsync(),
            OrganizationUnits = await (
                    from unit in _organizationUnitRepository.GetAll()
                    join profile in _orgUnitProfileRepository.GetAll() on unit.Id equals profile.OrganizationUnitId
                    orderby unit.DisplayName
                    select new NewsOrganizationUnitDto
                    {
                        Id = unit.Id,
                        NameEn = unit.DisplayName,
                        NameAr = profile.NameAr,
                        OrganizationUnitTypeId = profile.OrganizationUnitTypeId
                    })
                .ToListAsync(),
            EmailSetup = await GetEmailSetupAsync()
        };
    }

    public async Task<int> CreateOrEdit(CreateOrEditNewsDto input)
    {
        return input.Id.HasValue ? await UpdateAsync(input) : await CreateAsync(input);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_News_Delete)]
    public async Task Delete(EntityDto input)
    {
        await _repository.DeleteAsync(input.Id);
        await _attachmentManager.DeleteAllAsync(NewsAttachmentOwnerPolicy.Type, input.Id.ToString());
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_News_Create)]
    protected virtual async Task<int> CreateAsync(CreateOrEditNewsDto input)
    {
        var entity = MapToEntity(input, new News());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await ValidateAsync(entity);

        return await _repository.InsertAndGetIdAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_News_Edit)]
    protected virtual async Task<int> UpdateAsync(CreateOrEditNewsDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        entity = MapToEntity(input, entity);

        await ValidateAsync(entity);

        await _repository.UpdateAsync(entity);

        return entity.Id;
    }

    private async Task ValidateAsync(News entity)
    {
        if (entity.NewsTypeId == null)
        {
            throw new UserFriendlyException(L("PleaseSelectAnnouncementType"));
        }

        if (entity.OrganizationUnitTypeId == null)
        {
            throw new UserFriendlyException(L("PleaseSelectOrganizationUnitType"));
        }

        if (entity.OrganizationUnitId == null)
        {
            throw new UserFriendlyException(L("PleaseSelectOrganizationUnit"));
        }

        if (!await _orgUnitProfileRepository.GetAll().AnyAsync(p =>
                p.OrganizationUnitId == entity.OrganizationUnitId
                && p.OrganizationUnitTypeId == entity.OrganizationUnitTypeId))
        {
            throw new UserFriendlyException(L("OrganizationUnitIsNotOfTheSelectedType"));
        }

        if (entity.IssueDate > entity.ExpiryDate)
        {
            throw new UserFriendlyException(L("IssueDateShouldBeLessOrEqualToExpiryDate"));
        }
    }

    /// <summary>The address and server emails go out from, or null if the tenant's email settings are incomplete.</summary>
    private async Task<string> GetEmailSetupAsync()
    {
        var fromAddress = await SettingManager.GetSettingValueAsync(EmailSettingNames.DefaultFromAddress);
        var host = await SettingManager.GetSettingValueAsync(EmailSettingNames.Smtp.Host);

        var missing = EmailSettingsChecker.FindMissingSettings(
            fromAddress,
            host,
            await SettingManager.GetSettingValueAsync<bool>(EmailSettingNames.Smtp.UseDefaultCredentials),
            await SettingManager.GetSettingValueAsync(EmailSettingNames.Smtp.UserName),
            await SettingManager.GetSettingValueAsync(EmailSettingNames.Smtp.Password));

        return missing.Count == 0 ? $"{fromAddress} ({host})" : null;
    }

    private static News MapToEntity(CreateOrEditNewsDto input, News entity)
    {
        entity.NewsTypeId = input.NewsTypeId;
        entity.Title = input.Title;
        entity.TitleAr = input.TitleAr;
        entity.IssueDate = input.IssueDate;
        entity.ExpiryDate = input.ExpiryDate;
        entity.OrganizationUnitTypeId = input.OrganizationUnitTypeId;
        entity.OrganizationUnitId = input.OrganizationUnitId;
        entity.SendNotification = input.SendNotification;
        entity.SendEmail = input.SendEmail;
        entity.Comments = input.Comments;
        entity.CommentAr = input.CommentAr;
        entity.DocumentHtml = input.DocumentHtml;
        return entity;
    }

    private static NewsDto ToDto(News entity)
    {
        return new NewsDto
        {
            Id = entity.Id,
            NewsTypeId = entity.NewsTypeId,
            NewsTypeNameEn = entity.NewsType?.NameEn,
            Title = entity.Title,
            TitleAr = entity.TitleAr,
            IssueDate = entity.IssueDate,
            ExpiryDate = entity.ExpiryDate,
            OrganizationUnitTypeId = entity.OrganizationUnitTypeId,
            OrganizationUnitTypeNameEn = entity.OrganizationUnitType?.NameEn,
            OrganizationUnitId = entity.OrganizationUnitId,
            OrganizationUnitDisplayName = entity.OrganizationUnit?.DisplayName,
            SendNotification = entity.SendNotification,
            SendEmail = entity.SendEmail,
            Comments = entity.Comments,
            CommentAr = entity.CommentAr,
            NotificationSent = entity.NotificationSent,
            DocumentHtml = entity.DocumentHtml
        };
    }

    private static CreateOrEditNewsDto ToCreateOrEditDto(News entity)
    {
        return new CreateOrEditNewsDto
        {
            Id = entity.Id,
            NewsTypeId = entity.NewsTypeId,
            Title = entity.Title,
            TitleAr = entity.TitleAr,
            IssueDate = entity.IssueDate,
            ExpiryDate = entity.ExpiryDate,
            OrganizationUnitTypeId = entity.OrganizationUnitTypeId,
            OrganizationUnitId = entity.OrganizationUnitId,
            SendNotification = entity.SendNotification,
            SendEmail = entity.SendEmail,
            Comments = entity.Comments,
            CommentAr = entity.CommentAr,
            DocumentHtml = entity.DocumentHtml
        };
    }
}
