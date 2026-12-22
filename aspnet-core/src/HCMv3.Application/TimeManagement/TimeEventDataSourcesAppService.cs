using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Extensions;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.GeneralMasterInfo;
using HCMv3.TimeManagement.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.TimeManagement;

/// <summary>
/// Application service for <see cref="TimeEventDataSource"/> (ported from the legacy XAF business object).
/// The legacy <c>PerformValidation</c> rules live here, in the same order.
///
/// Not ported: legacy refuses a Code change once a time event carries the source. HCMv3 time events do not
/// reference a data source yet, so there is nothing to check against.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_TimeManagement_TimeEventDataSources)]
public class TimeEventDataSourcesAppService : HCMv3AppServiceBase, ITimeEventDataSourcesAppService
{
    private readonly IRepository<TimeEventDataSource> _repository;
    private readonly IRepository<TimeAttAPI> _timeAttApiRepository;
    private readonly IRepository<AccessUnit> _accessUnitRepository;

    public TimeEventDataSourcesAppService(
        IRepository<TimeEventDataSource> repository,
        IRepository<TimeAttAPI> timeAttApiRepository,
        IRepository<AccessUnit> accessUnitRepository)
    {
        _repository = repository;
        _timeAttApiRepository = timeAttApiRepository;
        _accessUnitRepository = accessUnitRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<TimeEventDataSourceDto>> GetAll(GetAllTimeEventDataSourcesInput input)
    {
        input.Normalize();

        var query = _repository.GetAll()
            .Include(d => d.TimeAttAPI)
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), d =>
                d.Code.Contains(input.Filter) ||
                d.NameEn.Contains(input.Filter) ||
                d.NameAr.Contains(input.Filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<TimeEventDataSourceDto>(
            totalCount,
            items.Select(entity =>
            {
                var dto = ObjectMapper.Map<TimeEventDataSourceDto>(entity);
                dto.TimeAttAPITokenUrl = entity.TimeAttAPI?.TokenUrl;
                return dto;
            }).ToList());
    }

    public async Task<GetTimeEventDataSourceForEditOutput> GetTimeEventDataSourceForEdit(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);

        return new GetTimeEventDataSourceForEditOutput
        {
            TimeEventDataSource = ObjectMapper.Map<CreateOrEditTimeEventDataSourceDto>(entity)
        };
    }

    public async Task CreateOrEdit(CreateOrEditTimeEventDataSourceDto input)
    {
        if (input.Id.HasValue)
        {
            await UpdateAsync(input);
        }
        else
        {
            await CreateAsync(input);
        }
    }

    [AbpAuthorize(AppPermissions.Pages_TimeManagement_TimeEventDataSources_Create)]
    protected virtual async Task CreateAsync(CreateOrEditTimeEventDataSourceDto input)
    {
        var entity = ObjectMapper.Map<TimeEventDataSource>(input);
        entity.TenantId = AbpSession.TenantId ?? 0;

        await ValidateAsync(entity);

        await _repository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_TimeManagement_TimeEventDataSources_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditTimeEventDataSourceDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);

        ObjectMapper.Map(input, entity);

        await ValidateAsync(entity);

        await _repository.UpdateAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_TimeManagement_TimeEventDataSources_Delete)]
    public async Task Delete(EntityDto input)
    {
        // Legacy (XPO) refuses to delete an object other records still point at.
        if (await _accessUnitRepository.GetAll().AnyAsync(a => a.TimeEventDataSourceId == input.Id))
        {
            throw new UserFriendlyException(L("TimeEventDataSourceInUseByAccessUnits"));
        }

        await _repository.DeleteAsync(input.Id);
    }

    public async Task<List<TimeAttAPILookupDto>> GetTimeAttAPIsForLookup()
    {
        return await _timeAttApiRepository.GetAll()
            .OrderBy(a => a.TokenUrl)
            .Select(a => new TimeAttAPILookupDto { Id = a.Id, TokenUrl = a.TokenUrl })
            .ToListAsync();
    }

    /// <summary>Legacy <c>PerformValidation</c>, rule for rule and in the same order.</summary>
    private async Task ValidateAsync(TimeEventDataSource entity)
    {
        if (entity.Code.IsNullOrWhiteSpace() || entity.Code.Length > TimeEventDataSourceConsts.MaxCodeLength)
        {
            throw new UserFriendlyException(L("TimeEventDataSourceCodeRequired"));
        }

        if (entity.Code != entity.Code.Trim())
        {
            throw new UserFriendlyException(L("TimeEventDataSourceCodeNoSpaces"));
        }

        if (entity.NameEn.IsNullOrWhiteSpace())
        {
            throw new UserFriendlyException(L("NameEnCannotBeBlank"));
        }

        if (entity.NameAr.IsNullOrWhiteSpace())
        {
            entity.NameAr = entity.NameEn;
        }

        if (await _repository.GetAll().AnyAsync(d => d.Id != entity.Id && d.NameEn == entity.NameEn))
        {
            throw new UserFriendlyException(L("NameEnAlreadyExists"));
        }

        if (await _repository.GetAll().AnyAsync(d => d.Id != entity.Id && d.NameAr == entity.NameAr))
        {
            throw new UserFriendlyException(L("NameArAlreadyExists"));
        }

        if (!Enum.IsDefined(typeof(TimeAttendanceSourceType), entity.SourceType))
        {
            throw new UserFriendlyException(L("InvalidAttendanceSourceType"));
        }

        if (await _repository.GetAll().AnyAsync(d => d.Id != entity.Id && d.Code == entity.Code))
        {
            throw new UserFriendlyException(L("TimeEventDataSourceCodeAlreadyExists"));
        }

        if (entity.SourceType == TimeAttendanceSourceType.BioTimeAPI && entity.TimeAttAPIId == null)
        {
            throw new UserFriendlyException(L("BioTimeRequiresTimeAttAPI"));
        }
    }
}
