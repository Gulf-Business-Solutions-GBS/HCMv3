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
using HCMv3.AccommodationManagement.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.AccommodationManagement;

/// <summary>
/// Application service for the Building master (ported from legacy XAF Building business object). Its
/// <c>Contract</c> aggregated child collection is loaded, saved and deleted together with the building here,
/// as in legacy; <see cref="BuildingContractsAppService"/> still serves the standalone list.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_AccommodationManagement_Buildings)]
public class BuildingsAppService : HCMv3AppServiceBase, IBuildingsAppService
{
    private readonly IRepository<Building> _buildingRepository;
    private readonly IRepository<BuildingContract> _buildingContractRepository;

    public BuildingsAppService(
        IRepository<Building> buildingRepository,
        IRepository<BuildingContract> buildingContractRepository)
    {
        _buildingRepository = buildingRepository;
        _buildingContractRepository = buildingContractRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<BuildingDto>> GetAll(GetAllBuildingsInput input)
    {
        input.Normalize();

        var query = _buildingRepository.GetAll()
            .Include(b => b.Location)
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), b =>
                b.Code.Contains(input.Filter) ||
                b.NameEn.Contains(input.Filter) ||
                b.NameAr.Contains(input.Filter))
            .WhereIf(input.LocationId.HasValue, b => b.LocationId == input.LocationId.Value);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<BuildingDto>(
            totalCount,
            items.Select(ToDto).ToList());
    }

    public async Task<GetBuildingForEditOutput> GetBuildingForEdit(EntityDto input)
    {
        var entity = await _buildingRepository.GetAsync(input.Id);

        var dto = ToCreateOrEditDto(entity);
        var contracts = await _buildingContractRepository.GetAll()
            .Where(c => c.BuildingId == entity.Id)
            .OrderBy(c => c.StartDate)
            .ThenBy(c => c.Id)
            .ToListAsync();
        dto.Contracts = contracts.Select(ToContractDto).ToList();

        return new GetBuildingForEditOutput
        {
            Building = dto
        };
    }

    public async Task CreateOrEdit(CreateOrEditBuildingDto input)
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

    [AbpAuthorize(AppPermissions.Pages_AccommodationManagement_Buildings_Delete)]
    public async Task Delete(EntityDto input)
    {
        // Legacy parity: Contract is an aggregated collection, so its rows go with the building.
        var contractIds = await _buildingContractRepository.GetAll()
            .Where(c => c.BuildingId == input.Id)
            .Select(c => c.Id)
            .ToListAsync();
        foreach (var contractId in contractIds)
        {
            await _buildingContractRepository.DeleteAsync(contractId);
        }

        await _buildingRepository.DeleteAsync(input.Id);
    }

    [AbpAuthorize(AppPermissions.Pages_AccommodationManagement_Buildings_Create)]
    protected virtual async Task CreateAsync(CreateOrEditBuildingDto input)
    {
        var entity = MapToEntity(input, new Building());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await AssignCodeIfEmptyAsync(entity);
        await ValidateAsync(entity);
        ValidateContracts(input.Contracts);

        await _buildingRepository.InsertAsync(entity);
        await SaveContractsAsync(entity, input.Contracts);
    }

    [AbpAuthorize(AppPermissions.Pages_AccommodationManagement_Buildings_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditBuildingDto input)
    {
        var entity = await _buildingRepository.GetAsync(input.Id.Value);
        entity = MapToEntity(input, entity);

        await AssignCodeIfEmptyAsync(entity);
        await ValidateAsync(entity);
        ValidateContracts(input.Contracts);

        await _buildingRepository.UpdateAsync(entity);
        await SaveContractsAsync(entity, input.Contracts);
    }

    /// <summary>
    /// Legacy <c>BuildingContract.PerformValidation</c> parity for the rows sent with the building:
    /// EndDate &gt;= StartDate.
    /// </summary>
    private void ValidateContracts(List<CreateOrEditBuildingContractDto> contracts)
    {
        if (contracts == null)
        {
            return;
        }

        if (contracts.Any(c => c.EndDate.Date < c.StartDate.Date))
        {
            throw new UserFriendlyException(L("EndDateCannotBeEarlierThanStartDate"));
        }
    }

    /// <summary>
    /// Brings the stored contracts in line with the rows sent with the building. <c>null</c> means the caller
    /// did not send the list, so the stored rows are left alone.
    /// </summary>
    private async Task SaveContractsAsync(Building entity, List<CreateOrEditBuildingContractDto> contracts)
    {
        if (contracts == null)
        {
            return;
        }

        var existing = entity.Id == 0
            ? new List<BuildingContract>()
            : await _buildingContractRepository.GetAll()
                .Where(c => c.BuildingId == entity.Id)
                .ToListAsync();

        var keptIds = contracts.Where(c => c.Id.HasValue).Select(c => c.Id.Value).ToHashSet();
        foreach (var removed in existing.Where(c => !keptIds.Contains(c.Id)))
        {
            await _buildingContractRepository.DeleteAsync(removed.Id);
        }

        foreach (var contract in contracts)
        {
            var row = contract.Id.HasValue ? existing.FirstOrDefault(c => c.Id == contract.Id.Value) : null;
            var isNew = row == null;
            if (isNew)
            {
                // The navigation, not the id: a new building has no id until the unit of work saves.
                row = new BuildingContract { TenantId = entity.TenantId, Building = entity };
            }

            row.StartDate = contract.StartDate.Date;
            row.EndDate = contract.EndDate.Date;
            row.Comments = contract.Comments;

            if (isNew)
            {
                await _buildingContractRepository.InsertAsync(row);
            }
            else
            {
                await _buildingContractRepository.UpdateAsync(row);
            }
        }
    }

    private static Building MapToEntity(CreateOrEditBuildingDto input, Building entity)
    {
        entity.Code = input.Code;
        entity.NameEn = input.NameEn;
        // Legacy parity: a blank Arabic name takes the English name.
        entity.NameAr = input.NameAr.IsNullOrWhiteSpace() ? input.NameEn : input.NameAr;
        entity.LocationId = input.LocationId;
        entity.Comments = input.Comments;

        return entity;
    }

    /// <summary>
    /// Legacy <c>GetMaxCode</c> parity: when Code is blank, assign (max existing numeric code) + 1.
    /// </summary>
    private async Task AssignCodeIfEmptyAsync(Building entity)
    {
        if (!entity.Code.IsNullOrWhiteSpace())
        {
            return;
        }

        var numericCodes = await _buildingRepository.GetAll()
            .Where(b => b.Code != null && b.Code != "")
            .Select(b => b.Code)
            .ToListAsync();

        var maxCode = numericCodes
            .Select(c => int.TryParse(c, out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        entity.Code = (maxCode + 1).ToString();
    }

    /// <summary>
    /// Legacy <c>PerformValidation</c> parity: unique Code and unique NameEn/NameAr.
    /// </summary>
    private async Task ValidateAsync(Building entity)
    {
        var duplicateCode = await _buildingRepository.GetAll()
            .AnyAsync(b => b.Id != entity.Id && b.Code == entity.Code);
        if (duplicateCode)
        {
            throw new UserFriendlyException(L("DuplicateCodeFound"));
        }

        var duplicateName = await _buildingRepository.GetAll()
            .AnyAsync(b => b.Id != entity.Id &&
                           (b.NameEn == entity.NameEn || b.NameAr == entity.NameAr));
        if (duplicateName)
        {
            throw new UserFriendlyException(L("NameAlreadyInUse"));
        }
    }

    private static BuildingDto ToDto(Building entity)
    {
        return new BuildingDto
        {
            Id = entity.Id,
            Code = entity.Code,
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            LocationId = entity.LocationId,
            LocationName = entity.Location?.NameEn,
            Comments = entity.Comments
        };
    }

    private static CreateOrEditBuildingContractDto ToContractDto(BuildingContract entity)
    {
        return new CreateOrEditBuildingContractDto
        {
            Id = entity.Id,
            BuildingId = entity.BuildingId,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            Comments = entity.Comments
        };
    }

    private static CreateOrEditBuildingDto ToCreateOrEditDto(Building entity)
    {
        return new CreateOrEditBuildingDto
        {
            Id = entity.Id,
            Code = entity.Code,
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            LocationId = entity.LocationId,
            Comments = entity.Comments
        };
    }
}
