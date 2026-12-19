using System.Collections.Generic;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Linq.Extensions;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.AccommodationManagement.Dto;
using HCMv3.PersonnelAdministration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.AccommodationManagement;

/// <summary>
/// Application service for the employee accommodation assignment header (ported from legacy XAF
/// EmployeeAccommodation business object). Its <c>Services</c> aggregated child collection is loaded, saved and
/// deleted together with the header here, as in legacy; <see cref="AccommodationServicesAppService"/> still
/// serves the standalone list.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_AccommodationManagement_EmployeeAccommodations)]
public class EmployeeAccommodationsAppService : HCMv3AppServiceBase, IEmployeeAccommodationsAppService
{
    private readonly IRepository<EmployeeAccommodation> _employeeAccommodationRepository;
    private readonly IRepository<AccommodationServices> _accommodationServicesRepository;
    private readonly IRepository<Employee> _employeeRepository;

    public EmployeeAccommodationsAppService(
        IRepository<EmployeeAccommodation> employeeAccommodationRepository,
        IRepository<AccommodationServices> accommodationServicesRepository,
        IRepository<Employee> employeeRepository)
    {
        _employeeAccommodationRepository = employeeAccommodationRepository;
        _accommodationServicesRepository = accommodationServicesRepository;
        _employeeRepository = employeeRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeAccommodationDto>> GetAll(GetAllEmployeeAccommodationsInput input)
    {
        input.Normalize();

        var query = _employeeAccommodationRepository.GetAll()
            .Include(a => a.Employee)
            .Include(a => a.AccommodationType)
            .Include(a => a.Location)
            .Include(a => a.Building)
            .Include(a => a.Floor)
            .Include(a => a.Flat)
            .Include(a => a.Room)
            .Include(a => a.Bed)
            .WhereIf(input.EmployeeId.HasValue, a => a.EmployeeId == input.EmployeeId.Value);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeAccommodationDto>(
            totalCount,
            items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeAccommodationForEditOutput> GetEmployeeAccommodationForEdit(EntityDto input)
    {
        var entity = await _employeeAccommodationRepository.GetAsync(input.Id);

        var dto = ToCreateOrEditDto(entity);
        var services = await _accommodationServicesRepository.GetAll()
            .Where(s => s.EmployeeAccommodationId == entity.Id)
            .OrderBy(s => s.StartDate)
            .ThenBy(s => s.Id)
            .ToListAsync();
        dto.Services = services.Select(ToServiceDto).ToList();

        return new GetEmployeeAccommodationForEditOutput
        {
            EmployeeAccommodation = dto
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeAccommodationDto input)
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

    [AbpAuthorize(AppPermissions.Pages_AccommodationManagement_EmployeeAccommodations_Delete)]
    public async Task Delete(EntityDto input)
    {
        // Legacy parity: Services is an aggregated collection, so its rows go with the accommodation.
        var serviceIds = await _accommodationServicesRepository.GetAll()
            .Where(s => s.EmployeeAccommodationId == input.Id)
            .Select(s => s.Id)
            .ToListAsync();
        foreach (var serviceId in serviceIds)
        {
            await _accommodationServicesRepository.DeleteAsync(serviceId);
        }

        await _employeeAccommodationRepository.DeleteAsync(input.Id);
    }

    [AbpAuthorize(AppPermissions.Pages_AccommodationManagement_EmployeeAccommodations_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeAccommodationDto input)
    {
        var entity = MapToEntity(input, new EmployeeAccommodation());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await ValidateAsync(entity);
        ValidateServices(input.Services);

        await _employeeAccommodationRepository.InsertAsync(entity);
        await SaveServicesAsync(entity, input.Services);
    }

    [AbpAuthorize(AppPermissions.Pages_AccommodationManagement_EmployeeAccommodations_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeAccommodationDto input)
    {
        var entity = await _employeeAccommodationRepository.GetAsync(input.Id.Value);
        entity = MapToEntity(input, entity);

        await ValidateAsync(entity);
        ValidateServices(input.Services);

        await _employeeAccommodationRepository.UpdateAsync(entity);
        await SaveServicesAsync(entity, input.Services);
    }

    /// <summary>
    /// Legacy <c>AccommodationServices.PerformValidation</c> parity for the rows sent with the header: a
    /// service type is required and EndDate &gt;= StartDate.
    /// </summary>
    private void ValidateServices(List<CreateOrEditAccommodationServicesDto> services)
    {
        if (services == null)
        {
            return;
        }

        foreach (var service in services)
        {
            if (service.AccommodationServiceTypeId <= 0)
            {
                throw new UserFriendlyException(L("AccommodationServiceTypeCannotBeBlank"));
            }

            if (service.EndDate.Date < service.StartDate.Date)
            {
                throw new UserFriendlyException(L("EndDateCannotBeEarlierThanStartDate"));
            }
        }
    }

    /// <summary>
    /// Brings the stored services in line with the rows sent with the header. <c>null</c> means the caller
    /// did not send the list, so the stored rows are left alone.
    /// </summary>
    private async Task SaveServicesAsync(EmployeeAccommodation entity, List<CreateOrEditAccommodationServicesDto> services)
    {
        if (services == null)
        {
            return;
        }

        var existing = entity.Id == 0
            ? new List<AccommodationServices>()
            : await _accommodationServicesRepository.GetAll()
                .Where(s => s.EmployeeAccommodationId == entity.Id)
                .ToListAsync();

        var keptIds = services.Where(s => s.Id.HasValue).Select(s => s.Id.Value).ToHashSet();
        foreach (var removed in existing.Where(s => !keptIds.Contains(s.Id)))
        {
            await _accommodationServicesRepository.DeleteAsync(removed.Id);
        }

        foreach (var service in services)
        {
            var row = service.Id.HasValue ? existing.FirstOrDefault(s => s.Id == service.Id.Value) : null;
            var isNew = row == null;
            if (isNew)
            {
                // The navigation, not the id: a new header has no id until the unit of work saves.
                row = new AccommodationServices { TenantId = entity.TenantId, EmployeeAccommodation = entity };
            }

            row.AccommodationServiceTypeId = service.AccommodationServiceTypeId;
            row.StartDate = service.StartDate.Date;
            row.EndDate = service.EndDate.Date;
            row.Comments = service.Comments;

            if (isNew)
            {
                await _accommodationServicesRepository.InsertAsync(row);
            }
            else
            {
                await _accommodationServicesRepository.UpdateAsync(row);
            }
        }
    }

    private static EmployeeAccommodation MapToEntity(CreateOrEditEmployeeAccommodationDto input, EmployeeAccommodation entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.StartDate = input.StartDate.Date;
        entity.EndDate = input.EndDate.Date;
        entity.AccommodationTypeId = input.AccommodationTypeId;
        entity.DeductionAmount = input.DeductionAmount;
        entity.LocationId = input.LocationId;
        entity.BuildingId = input.BuildingId;
        entity.FloorId = input.FloorId;
        entity.FlatId = input.FlatId;
        entity.RoomId = input.RoomId;
        entity.BedId = input.BedId;
        entity.Comments = input.Comments;

        return entity;
    }

    /// <summary>
    /// Legacy <c>PerformValidation</c> parity: EndDate &gt;= StartDate and no overlapping date range with
    /// another (non-deleted) accommodation assignment for the same employee.
    /// </summary>
    private async Task ValidateAsync(EmployeeAccommodation entity)
    {
        if (entity.EndDate < entity.StartDate)
        {
            throw new UserFriendlyException(L("EndDateCannotBeEarlierThanStartDate"));
        }

        var overlaps = await _employeeAccommodationRepository.GetAll()
            .AnyAsync(a => a.Id != entity.Id
                           && a.EmployeeId == entity.EmployeeId
                           && a.StartDate.Date <= entity.EndDate.Date
                           && a.EndDate.Date >= entity.StartDate.Date);
        if (overlaps)
        {
            var employeeCode = await _employeeRepository.GetAll()
                .Where(e => e.Id == entity.EmployeeId)
                .Select(e => e.Code)
                .FirstOrDefaultAsync();
            throw new UserFriendlyException(L("AccommodationConflictForEmployee", employeeCode));
        }
    }

    private static EmployeeAccommodationDto ToDto(EmployeeAccommodation entity)
    {
        return new EmployeeAccommodationDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            AccommodationTypeId = entity.AccommodationTypeId,
            AccommodationTypeName = entity.AccommodationType?.NameEn,
            DeductionAmount = entity.DeductionAmount,
            LocationId = entity.LocationId,
            LocationName = entity.Location?.NameEn,
            BuildingId = entity.BuildingId,
            BuildingName = entity.Building?.NameEn,
            FloorId = entity.FloorId,
            FloorName = entity.Floor?.NameEn,
            FlatId = entity.FlatId,
            FlatName = entity.Flat?.NameEn,
            RoomId = entity.RoomId,
            RoomName = entity.Room?.NameEn,
            BedId = entity.BedId,
            BedName = entity.Bed?.NameEn,
            Comments = entity.Comments
        };
    }

    private static CreateOrEditAccommodationServicesDto ToServiceDto(AccommodationServices entity)
    {
        return new CreateOrEditAccommodationServicesDto
        {
            Id = entity.Id,
            EmployeeAccommodationId = entity.EmployeeAccommodationId,
            AccommodationServiceTypeId = entity.AccommodationServiceTypeId,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            Comments = entity.Comments
        };
    }

    private static CreateOrEditEmployeeAccommodationDto ToCreateOrEditDto(EmployeeAccommodation entity)
    {
        return new CreateOrEditEmployeeAccommodationDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            AccommodationTypeId = entity.AccommodationTypeId,
            DeductionAmount = entity.DeductionAmount,
            LocationId = entity.LocationId,
            BuildingId = entity.BuildingId,
            FloorId = entity.FloorId,
            FlatId = entity.FlatId,
            RoomId = entity.RoomId,
            BedId = entity.BedId,
            Comments = entity.Comments
        };
    }
}
