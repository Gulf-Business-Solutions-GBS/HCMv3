using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Extensions;
using Abp.Linq.Extensions;
using Abp.Timing;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.GeneralMasterInfo;

/// <summary>
/// Application service for the Asset master (ported from legacy XAF Asset business object).
/// The legacy <c>PerformValidation</c> logic (auto Code, duplicate Code/Name checks) lives here,
/// out of the persistence lifecycle. Entity/DTO mapping is done manually (not via Mapperly) since
/// the list DTO also needs the FK's display name (AssetTypeName) resolved -- same bespoke pattern
/// as <see cref="CitiesAppService"/>.
///
/// <para>
/// <c>AssetAllocationStatus</c> is calculated, exactly as legacy's non-persistent property: Occupied when an
/// <see cref="EmployeeAsset"/> row covers today, otherwise Unoccupied. The stored column is no longer written
/// or read here; whatever the client sends for it is ignored.
/// </para>
/// </summary>
[AbpAuthorize(AppPermissions.Pages_GeneralMasterInfo_Assets)]
public class AssetsAppService : HCMv3AppServiceBase, IAssetsAppService
{
    private readonly IRepository<Asset> _assetRepository;
    private readonly IRepository<EmployeeAsset> _employeeAssetRepository;

    public AssetsAppService(
        IRepository<Asset> assetRepository,
        IRepository<EmployeeAsset> employeeAssetRepository)
    {
        _assetRepository = assetRepository;
        _employeeAssetRepository = employeeAssetRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<AssetDto>> GetAll(GetAllAssetsInput input)
    {
        input.Normalize();

        var query = _assetRepository.GetAll()
            .Include(a => a.AssetType)
            .Include(a => a.EarningWageType)
            .Include(a => a.DeductionWageType)
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), a =>
                a.Code.Contains(input.Filter) ||
                a.NameEn.Contains(input.Filter) ||
                a.NameAr.Contains(input.Filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        var occupiedAssetIds = await GetOccupiedAssetIdsAsync(items.Select(a => a.Id).ToList());

        return new PagedResultDto<AssetDto>(
            totalCount,
            items.Select(a => ToDto(a, occupiedAssetIds.Contains(a.Id))).ToList());
    }

    public async Task<GetAssetForEditOutput> GetAssetForEdit(EntityDto input)
    {
        var asset = await _assetRepository.GetAsync(input.Id);

        var occupiedAssetIds = await GetOccupiedAssetIdsAsync(new List<int> { asset.Id });

        return new GetAssetForEditOutput
        {
            Asset = ToCreateOrEditDto(asset, occupiedAssetIds.Contains(asset.Id))
        };
    }

    public async Task CreateOrEdit(CreateOrEditAssetDto input)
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

    [AbpAuthorize(AppPermissions.Pages_GeneralMasterInfo_Assets_Create)]
    protected virtual async Task CreateAsync(CreateOrEditAssetDto input)
    {
        var asset = new Asset
        {
            Code = input.Code,
            NameEn = input.NameEn,
            NameAr = input.NameAr,
            Brand = input.Brand,
            Model = input.Model,
            Color = input.Color,
            VIN_Number = input.VIN_Number,
            Serial = input.Serial,
            PlateNumber = input.PlateNumber,
            Barcode = input.Barcode,
            Year = input.Year,
            ExpiryDate = input.ExpiryDate,
            Value = input.Value,
            AssetTypeId = input.AssetTypeId,
            Status = input.Status,
            EarningWageTypeId = input.EarningWageTypeId,
            DeductionWageTypeId = input.DeductionWageTypeId,
            TenantId = AbpSession.TenantId ?? 0
        };

        await AssignCodeIfEmptyAsync(asset);
        await ValidateUniquenessAsync(asset);

        await _assetRepository.InsertAsync(asset);
    }

    [AbpAuthorize(AppPermissions.Pages_GeneralMasterInfo_Assets_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditAssetDto input)
    {
        var asset = await _assetRepository.GetAsync(input.Id.Value);

        asset.Code = input.Code;
        asset.NameEn = input.NameEn;
        asset.NameAr = input.NameAr;
        asset.Brand = input.Brand;
        asset.Model = input.Model;
        asset.Color = input.Color;
        asset.VIN_Number = input.VIN_Number;
        asset.Serial = input.Serial;
        asset.PlateNumber = input.PlateNumber;
        asset.Barcode = input.Barcode;
        asset.Year = input.Year;
        asset.ExpiryDate = input.ExpiryDate;
        asset.Value = input.Value;
        asset.AssetTypeId = input.AssetTypeId;
        asset.Status = input.Status;
        asset.EarningWageTypeId = input.EarningWageTypeId;
        asset.DeductionWageTypeId = input.DeductionWageTypeId;

        await AssignCodeIfEmptyAsync(asset);
        await ValidateUniquenessAsync(asset);
        await ValidateNotInUseWhenInactiveAsync(asset);

        await _assetRepository.UpdateAsync(asset);
    }

    [AbpAuthorize(AppPermissions.Pages_GeneralMasterInfo_Assets_Delete)]
    public async Task Delete(EntityDto input)
    {
        await _assetRepository.DeleteAsync(input.Id);
    }

    /// <summary>
    /// Legacy <c>GetMaxCode</c> parity: when Code is blank, assign (max existing numeric code) + 1.
    /// </summary>
    private async Task AssignCodeIfEmptyAsync(Asset asset)
    {
        if (!asset.Code.IsNullOrWhiteSpace())
        {
            return;
        }

        var numericCodes = await _assetRepository.GetAll()
            .Where(a => a.Code != null && a.Code != "")
            .Select(a => a.Code)
            .ToListAsync();

        var maxCode = numericCodes
            .Select(c => int.TryParse(c, out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        asset.Code = (maxCode + 1).ToString();
    }

    /// <summary>
    /// Legacy <c>PerformValidation</c> parity: unique Code and unique NameEn/NameAr.
    /// </summary>
    private async Task ValidateUniquenessAsync(Asset asset)
    {
        var duplicateCode = await _assetRepository.GetAll()
            .AnyAsync(a => a.Id != asset.Id && a.Code == asset.Code);
        if (duplicateCode)
        {
            throw new UserFriendlyException(L("DuplicateCodeFound"));
        }

        var duplicateName = await _assetRepository.GetAll()
            .AnyAsync(a => a.Id != asset.Id &&
                           (a.NameEn == asset.NameEn || a.NameAr == asset.NameAr));
        if (duplicateName)
        {
            throw new UserFriendlyException(L("NameAlreadyInUse"));
        }
    }

    /// <summary>
    /// Legacy <c>PerformValidation</c> parity: an asset an employee is holding today cannot be made Inactive.
    /// The message names the holder and the period, as legacy did.
    /// </summary>
    private async Task ValidateNotInUseWhenInactiveAsync(Asset asset)
    {
        if (asset.Status != AssetStatus.Inactive)
        {
            return;
        }

        var today = Clock.Now.Date;
        var holding = await _employeeAssetRepository.GetAll()
            .Include(e => e.Employee)
            .Where(e => e.AssetId == asset.Id && e.StartDate <= today && e.EndDate >= today)
            .OrderBy(e => e.Id)
            .FirstOrDefaultAsync();

        if (holding != null)
        {
            throw new UserFriendlyException(L(
                "AssetCannotBeInactivatedInUse",
                asset.NameEn,
                (holding.Employee?.Code + " " + holding.Employee?.FullNameEn).Trim(),
                holding.StartDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                holding.EndDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)));
        }
    }

    /// <summary>
    /// Legacy <c>Asset.AssetAllocationStatus</c>: of the given assets, those an employee holds today.
    /// </summary>
    private async Task<HashSet<int>> GetOccupiedAssetIdsAsync(List<int> assetIds)
    {
        if (assetIds.Count == 0)
        {
            return new HashSet<int>();
        }

        var today = Clock.Now.Date;
        var ids = await _employeeAssetRepository.GetAll()
            .Where(e => assetIds.Contains(e.AssetId) && e.StartDate <= today && e.EndDate >= today)
            .Select(e => e.AssetId)
            .Distinct()
            .ToListAsync();

        return new HashSet<int>(ids);
    }

    private static AssetAllocationStatus ToAllocationStatus(bool occupied)
    {
        return occupied ? AssetAllocationStatus.Occupied : AssetAllocationStatus.Unoccupied;
    }

    private static AssetDto ToDto(Asset asset, bool occupied)
    {
        return new AssetDto
        {
            Id = asset.Id,
            Code = asset.Code,
            NameEn = asset.NameEn,
            NameAr = asset.NameAr,
            Brand = asset.Brand,
            Model = asset.Model,
            Color = asset.Color,
            VIN_Number = asset.VIN_Number,
            Serial = asset.Serial,
            PlateNumber = asset.PlateNumber,
            Barcode = asset.Barcode,
            Year = asset.Year,
            ExpiryDate = asset.ExpiryDate,
            Value = asset.Value,
            AssetTypeId = asset.AssetTypeId,
            AssetTypeName = asset.AssetType?.NameEn,
            Status = asset.Status,
            AssetAllocationStatus = ToAllocationStatus(occupied),
            EarningWageTypeId = asset.EarningWageTypeId,
            EarningWageTypeName = asset.EarningWageType?.NameEn,
            DeductionWageTypeId = asset.DeductionWageTypeId,
            DeductionWageTypeName = asset.DeductionWageType?.NameEn
        };
    }

    private static CreateOrEditAssetDto ToCreateOrEditDto(Asset asset, bool occupied)
    {
        return new CreateOrEditAssetDto
        {
            Id = asset.Id,
            Code = asset.Code,
            NameEn = asset.NameEn,
            NameAr = asset.NameAr,
            Brand = asset.Brand,
            Model = asset.Model,
            Color = asset.Color,
            VIN_Number = asset.VIN_Number,
            Serial = asset.Serial,
            PlateNumber = asset.PlateNumber,
            Barcode = asset.Barcode,
            Year = asset.Year,
            ExpiryDate = asset.ExpiryDate,
            Value = asset.Value,
            AssetTypeId = asset.AssetTypeId,
            Status = asset.Status,
            AssetAllocationStatus = ToAllocationStatus(occupied),
            EarningWageTypeId = asset.EarningWageTypeId,
            DeductionWageTypeId = asset.DeductionWageTypeId
        };
    }
}
