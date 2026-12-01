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
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="EmployeeRemuneration"/> (ported from legacy XAF EmployeeRemuneration
/// business object, Wave 4 deferred bucket). Ports the essential active validation only: Employee/
/// PaymentDate required and PaymentNumber != 0.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeRemunerations)]
public class EmployeeRemunerationsAppService : HCMv3AppServiceBase, IEmployeeRemunerationsAppService
{
    private readonly IRepository<EmployeeRemuneration> _repository;
    private readonly IRepository<Employee> _employeeRepository;

    public EmployeeRemunerationsAppService(
        IRepository<EmployeeRemuneration> repository,
        IRepository<Employee> employeeRepository)
    {
        _repository = repository;
        _employeeRepository = employeeRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeRemunerationDto>> GetAll(GetAllEmployeeRemunerationsInput input)
    {
        input.Normalize();

        var query = _repository.GetAll()
            .Include(e => e.Employee)
            .Include(e => e.WageType)
            .WhereIf(input.EmployeeId.HasValue, e => e.EmployeeId == input.EmployeeId.Value)
            .WhereIf(!input.Filter.IsNullOrWhiteSpace(), e =>
                e.Employee.Code.Contains(input.Filter) ||
                e.Employee.FullNameEn.Contains(input.Filter) ||
                e.Employee.FullNameAr.Contains(input.Filter) ||
                e.Comments.Contains(input.Filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeRemunerationDto>(totalCount, items.Select(ToDto).ToList());
    }

    /// <summary>
    /// Every employee, for the form's dropdown when it is opened from the Remuneration list (legacy menu
    /// Payroll Transaction > Remuneration). Under this screen's own permission.
    /// </summary>
    [HttpPost]
    public async Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeRemunerationEmployeesInput input)
    {
        var filter = input.Filter?.Trim();

        var items = await _employeeRepository.GetAll()
            .WhereIf(!filter.IsNullOrWhiteSpace(), e =>
                e.Code.Contains(filter) ||
                e.FullNameEn.Contains(filter) ||
                e.FullNameAr.Contains(filter))
            .OrderBy(e => e.Code.Length)
            .ThenBy(e => e.Code)
            .Select(e => new SimpleLookupDto
            {
                Id = e.Id,
                Code = e.Code,
                NameEn = e.FullNameEn,
                NameAr = e.FullNameAr
            })
            .ToListAsync();

        return new ListResultDto<SimpleLookupDto>(items);
    }

    public async Task<GetEmployeeRemunerationForEditOutput> GetEmployeeRemunerationForEdit(EntityDto input)
    {
        var entity = await _repository.GetAll()
            .Include(e => e.Employee)
            .FirstOrDefaultAsync(e => e.Id == input.Id)
            ?? throw new Abp.Domain.Entities.EntityNotFoundException(typeof(EmployeeRemuneration), input.Id);

        return new GetEmployeeRemunerationForEditOutput
        {
            EmployeeRemuneration = new CreateOrEditEmployeeRemunerationDto
            {
                Id = entity.Id,
                EmployeeId = entity.EmployeeId,
                WageTypeId = entity.WageTypeId,
                PaymentDate = entity.PaymentDate,
                PaymentNumber = entity.PaymentNumber,
                PaymentUnit = entity.PaymentUnit,
                Comments = entity.Comments
            },
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeRemunerationDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeRemunerations_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeRemunerationDto input)
    {
        var entity = MapToEntity(input, new EmployeeRemuneration());
        entity.TenantId = AbpSession.TenantId ?? 0;

        ValidateEntity(entity);
        await _repository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeRemunerations_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeRemunerationDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        MapToEntity(input, entity);

        ValidateEntity(entity);
        await _repository.UpdateAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeRemunerations_Delete)]
    public async Task Delete(EntityDto input)
    {
        await _repository.DeleteAsync(input.Id);
    }

    private void ValidateEntity(EmployeeRemuneration entity)
    {
        // Legacy PerformValidations order: Employee, PaymentDate, PaymentNumber. [Required] cannot catch a 0 id.
        if (entity.EmployeeId <= 0)
        {
            throw new UserFriendlyException(L("EmployeeCannotBeBlank"));
        }

        if (entity.PaymentNumber == 0)
        {
            throw new UserFriendlyException(L("PaymentNumberCannotBeZero"));
        }
    }

    private static EmployeeRemuneration MapToEntity(CreateOrEditEmployeeRemunerationDto input, EmployeeRemuneration entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.WageTypeId = input.WageTypeId;
        entity.PaymentDate = input.PaymentDate.Date;
        entity.PaymentNumber = input.PaymentNumber;
        entity.PaymentUnit = input.PaymentUnit;
        entity.Comments = input.Comments;
        return entity;
    }

    private static EmployeeRemunerationDto ToDto(EmployeeRemuneration entity)
    {
        return new EmployeeRemunerationDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            WageTypeId = entity.WageTypeId,
            WageTypeNameEn = entity.WageType?.NameEn,
            PaymentDate = entity.PaymentDate,
            PaymentNumber = entity.PaymentNumber,
            PaymentUnit = entity.PaymentUnit,
            Comments = entity.Comments
        };
    }
}
