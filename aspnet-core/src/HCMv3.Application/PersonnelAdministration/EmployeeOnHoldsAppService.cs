using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Entities;
using Abp.Domain.Repositories;
using Abp.Extensions;
using Abp.Linq.Extensions;
using HCMv3.Authorization;
using HCMv3.GeneralMasterInfo.Dto;
using HCMv3.PersonnelAdministration.Dto;
using HCMv3.PersonnelAdministration.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="EmployeeOnHold"/> (ported from legacy XAF EmployeeOnHold business
/// object). Serves both the On Hold section of an employee's record and the Personnel Administration
/// "Employee On-Hold" list. All legacy save rules, the month normalization of the dates included, run in
/// <see cref="IEmployeeOnHoldService.ValidateAsync"/>.
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeOnHolds)]
public class EmployeeOnHoldsAppService : HCMv3AppServiceBase, IEmployeeOnHoldsAppService
{
    private readonly IRepository<EmployeeOnHold> _repository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IEmployeeOnHoldService _onHoldService;

    public EmployeeOnHoldsAppService(
        IRepository<EmployeeOnHold> repository,
        IRepository<Employee> employeeRepository,
        IEmployeeOnHoldService onHoldService)
    {
        _repository = repository;
        _employeeRepository = employeeRepository;
        _onHoldService = onHoldService;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeOnHoldDto>> GetAll(GetAllEmployeeOnHoldsInput input)
    {
        input.Normalize();

        var filter = input.Filter?.Trim();

        var query = _repository.GetAll()
            .Include(o => o.Employee)
            .WhereIf(input.EmployeeId.HasValue, o => o.EmployeeId == input.EmployeeId.Value)
            .WhereIf(!filter.IsNullOrWhiteSpace(), o =>
                o.Employee.Code.Contains(filter) ||
                o.Employee.FullNameEn.Contains(filter) ||
                o.Employee.FullNameAr.Contains(filter) ||
                o.Comments.Contains(filter));

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeOnHoldDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeOnHoldForEditOutput> GetEmployeeOnHoldForEdit(EntityDto input)
    {
        var entity = await _repository.GetAll()
            .Include(o => o.Employee)
            .FirstOrDefaultAsync(o => o.Id == input.Id)
            ?? throw new EntityNotFoundException(typeof(EmployeeOnHold), input.Id);

        return new GetEmployeeOnHoldForEditOutput
        {
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            EmployeeOnHold = new CreateOrEditEmployeeOnHoldDto
            {
                Id = entity.Id,
                EmployeeId = entity.EmployeeId,
                StartDate = entity.StartDate,
                EndDate = entity.EndDate,
                OnHold = entity.OnHold,
                OnHoldBasicPay = entity.OnHoldBasicPay,
                OnHoldLeavePay = entity.OnHoldLeavePay,
                OnHoldIndemnityPay = entity.OnHoldIndemnityPay,
                OnHoldAirTicketPay = entity.OnHoldAirTicketPay,
                OnHoldLoanDeduction = entity.OnHoldLoanDeduction,
                OnHoldAllEarnings = entity.OnHoldAllEarnings,
                OnHoldAllDeductions = entity.OnHoldAllDeductions,
                BankTransfer = entity.BankTransfer,
                Comments = entity.Comments,
                EmployeeActionId = entity.EmployeeActionId
            }
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeOnHoldDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeOnHolds_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeOnHoldDto input)
    {
        var entity = MapToEntity(input, new EmployeeOnHold());
        entity.TenantId = AbpSession.TenantId ?? 0;

        await ValidateAsync(entity);
        await _repository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeOnHolds_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeOnHoldDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        MapToEntity(input, entity);

        await ValidateAsync(entity);
        await _repository.UpdateAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeOnHolds_Delete)]
    public async Task Delete(EntityDto input)
    {
        await _repository.DeleteAsync(input.Id);
    }

    /// <summary>
    /// Employees for the dropdown of the Personnel Administration "Employee On-Hold" list, where the employee is
    /// chosen in the dialog rather than given by the employee record.
    /// </summary>
    [HttpPost]
    public async Task<ListResultDto<SimpleLookupDto>> GetEmployeesForLookup(GetEmployeeOnHoldEmployeesInput input)
    {
        var filter = input?.Filter?.Trim();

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

    /// <summary>
    /// Shared with the separation screen, which writes holds too (legacy: both paths ended in
    /// <c>EmployeeOnHold.OnSaving</c>). See <see cref="IEmployeeOnHoldService"/>.
    /// </summary>
    private Task ValidateAsync(EmployeeOnHold entity) => _onHoldService.ValidateAsync(entity);

    private static EmployeeOnHold MapToEntity(CreateOrEditEmployeeOnHoldDto input, EmployeeOnHold entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.StartDate = input.StartDate.Date;
        entity.EndDate = input.EndDate.Date;
        entity.OnHold = input.OnHold;
        entity.OnHoldBasicPay = input.OnHoldBasicPay;
        entity.OnHoldLeavePay = input.OnHoldLeavePay;
        entity.OnHoldIndemnityPay = input.OnHoldIndemnityPay;
        entity.OnHoldAirTicketPay = input.OnHoldAirTicketPay;
        entity.OnHoldLoanDeduction = input.OnHoldLoanDeduction;
        entity.OnHoldAllEarnings = input.OnHoldAllEarnings;
        entity.OnHoldAllDeductions = input.OnHoldAllDeductions;
        entity.BankTransfer = input.BankTransfer;
        entity.Comments = input.Comments;
        entity.EmployeeActionId = input.EmployeeActionId;
        return entity;
    }

    private static EmployeeOnHoldDto ToDto(EmployeeOnHold entity)
    {
        return new EmployeeOnHoldDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            OnHold = entity.OnHold,
            OnHoldBasicPay = entity.OnHoldBasicPay,
            OnHoldLeavePay = entity.OnHoldLeavePay,
            OnHoldIndemnityPay = entity.OnHoldIndemnityPay,
            OnHoldAirTicketPay = entity.OnHoldAirTicketPay,
            OnHoldLoanDeduction = entity.OnHoldLoanDeduction,
            OnHoldAllEarnings = entity.OnHoldAllEarnings,
            OnHoldAllDeductions = entity.OnHoldAllDeductions,
            BankTransfer = entity.BankTransfer,
            Comments = entity.Comments,
            EmployeeActionId = entity.EmployeeActionId
        };
    }
}
