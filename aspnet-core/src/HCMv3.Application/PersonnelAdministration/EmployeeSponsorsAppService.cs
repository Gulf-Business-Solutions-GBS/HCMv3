using System;
using System.Linq;
using System.Linq.Dynamic.Core;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Authorization;
using Abp.Domain.Repositories;
using Abp.Linq.Extensions;
using Abp.Timing;
using Abp.UI;
using HCMv3.Authorization;
using HCMv3.GovtRelationsManagement;
using HCMv3.PersonnelAdministration.Dto;
using HCMv3.SystemSettings.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PersonnelAdministration;

/// <summary>
/// Application service for <see cref="EmployeeSponsor"/> (ported from legacy XAF EmployeeSponsor business
/// object, Wave 3 deferred bucket).
///
/// SPONSOR / GOVERNMENT JOB TITLE QUOTA (legacy <c>EmployeeSponsor.UpdateQuotaBalance</c> and <c>OnDeleting</c>),
/// only when <c>ManagePersonnelSettings.EnableSponsorGovtJobTitleQuota</c> is on:
/// <list type="bullet">
/// <item><description>An assignment counts against its <see cref="SponsorJobTitle"/> row only while its
/// Start/End dates cover TODAY.</description></item>
/// <item><description>On save the previous assignment (when it was in force) gives its place back, then the new
/// one takes a place -- refused when the citizen / non-citizen balance is below 1, or when the Sponsor +
/// Govt. Job Title pair has no quota row.</description></item>
/// <item><description>On delete an assignment in force gives its place back.</description></item>
/// <item><description>Citizen = the employee's nationality group is named "Citizen"; non-citizen = any other
/// group; a nationality with no group counts as neither.</description></item>
/// </list>
/// </summary>
[AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeSponsors)]
public class EmployeeSponsorsAppService : HCMv3AppServiceBase, IEmployeeSponsorsAppService
{
    private readonly IRepository<EmployeeSponsor> _repository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IRepository<SponsorJobTitle> _sponsorJobTitleRepository;
    private readonly IRepository<Sponsor> _sponsorRepository;
    private readonly IRepository<GovtJobTitle> _govtJobTitleRepository;
    private readonly ISysSettingsAccessor _sysSettingsAccessor;

    public EmployeeSponsorsAppService(
        IRepository<EmployeeSponsor> repository,
        IRepository<Employee> employeeRepository,
        IRepository<SponsorJobTitle> sponsorJobTitleRepository,
        IRepository<Sponsor> sponsorRepository,
        IRepository<GovtJobTitle> govtJobTitleRepository,
        ISysSettingsAccessor sysSettingsAccessor)
    {
        _sponsorRepository = sponsorRepository;
        _govtJobTitleRepository = govtJobTitleRepository;
        _sysSettingsAccessor = sysSettingsAccessor;
        _repository = repository;
        _employeeRepository = employeeRepository;
        _sponsorJobTitleRepository = sponsorJobTitleRepository;
    }

    [HttpPost]
    public async Task<PagedResultDto<EmployeeSponsorDto>> GetAll(GetAllEmployeeSponsorsInput input)
    {
        input.Normalize();

        var query = _repository.GetAll()
            .Include(s => s.Employee)
            .Include(s => s.Sponsor)
            .Include(s => s.GovtJobTitle)
            .Include(s => s.SalaryCurrency)
            .Include(s => s.WorkVisaType)
            .WhereIf(input.EmployeeId.HasValue, s => s.EmployeeId == input.EmployeeId.Value);

        var totalCount = await query.CountAsync();

        var items = await query
            .OrderBy(input.Sorting)
            .PageBy(input)
            .ToListAsync();

        return new PagedResultDto<EmployeeSponsorDto>(totalCount, items.Select(ToDto).ToList());
    }

    public async Task<GetEmployeeSponsorForEditOutput> GetEmployeeSponsorForEdit(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);

        return new GetEmployeeSponsorForEditOutput
        {
            EmployeeSponsor = ToCreateOrEditDto(entity)
        };
    }

    public async Task CreateOrEdit(CreateOrEditEmployeeSponsorDto input)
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

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeSponsors_Delete)]
    public async Task Delete(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);

        // Legacy OnDeleting: an assignment in force today gives its place back.
        if (await IsSponsorQuotaEnabledAsync())
        {
            await ReleaseQuotaAsync(QuotaSnapshot.Of(entity), Clock.Now.Date);
        }

        await _repository.DeleteAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeSponsors_Create)]
    protected virtual async Task CreateAsync(CreateOrEditEmployeeSponsorDto input)
    {
        var entity = MapToEntity(input, new EmployeeSponsor());
        entity.TenantId = AbpSession.TenantId ?? 0;

        if (entity.EndDate < entity.StartDate)
        {
            throw new UserFriendlyException(L("EndDateCannotBeEarlierThanStartDate"));
        }

        await UpdateQuotaBalanceAsync(entity, previous: null);

        await _repository.InsertAsync(entity);
    }

    [AbpAuthorize(AppPermissions.Pages_PersonnelAdministration_EmployeeSponsors_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditEmployeeSponsorDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        var previous = QuotaSnapshot.Of(entity);
        MapToEntity(input, entity);

        if (entity.EndDate < entity.StartDate)
        {
            throw new UserFriendlyException(L("EndDateCannotBeEarlierThanStartDate"));
        }

        await UpdateQuotaBalanceAsync(entity, previous);

        await _repository.UpdateAsync(entity);
    }

    private const string CitizenNationalityGroup = "Citizen";

    /// <summary>What an assignment counted against before this save (legacy's <c>prev*</c> fields).</summary>
    private sealed class QuotaSnapshot
    {
        public int EmployeeId { get; private set; }
        public int SponsorId { get; private set; }
        public int GovtJobTitleId { get; private set; }
        public DateTime StartDate { get; private set; }
        public DateTime EndDate { get; private set; }

        public static QuotaSnapshot Of(EmployeeSponsor entity) => new QuotaSnapshot
        {
            EmployeeId = entity.EmployeeId,
            SponsorId = entity.SponsorId,
            GovtJobTitleId = entity.GovtJobTitleId,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate
        };
    }

    private async Task<bool> IsSponsorQuotaEnabledAsync()
    {
        var personnelSettings = await _sysSettingsAccessor.GetPersonnelSettingsAsync();
        return personnelSettings != null && personnelSettings.EnableSponsorGovtJobTitleQuota;
    }

    /// <summary>
    /// Legacy <c>EmployeeSponsor.UpdateQuotaBalance</c> (lines 266-348): give back the previous assignment's
    /// place, then take one for the new values.
    /// </summary>
    private async Task UpdateQuotaBalanceAsync(EmployeeSponsor entity, QuotaSnapshot previous)
    {
        if (!await IsSponsorQuotaEnabledAsync())
        {
            return;
        }

        var today = Clock.Now.Date;

        if (previous != null)
        {
            await ReleaseQuotaAsync(previous, today);
        }

        if (entity.StartDate.Date > today || entity.EndDate.Date < today)
        {
            return;
        }

        // The same tracked row as the one released above when Sponsor and Govt. Job Title did not change, so
        // the balance checked below already has the old place back (legacy "If Same Sponsor, Same GovtJobTitle").
        var sponsorJobTitle = await _sponsorJobTitleRepository.GetAll()
            .FirstOrDefaultAsync(t => t.SponsorId == entity.SponsorId && t.GovtJobTitleId == entity.GovtJobTitleId);
        if (sponsorJobTitle == null)
        {
            throw new UserFriendlyException(L(
                "NoSponsorJobTitleQuotaFound",
                await SponsorNameAsync(entity.SponsorId),
                await GovtJobTitleNameAsync(entity.GovtJobTitleId)));
        }

        var group = await NationalityGroupNameAsync(entity.EmployeeId);
        if (group == null)
        {
            return;
        }

        if (group == CitizenNationalityGroup)
        {
            var balance = sponsorJobTitle.CitizenQuotaAccrued - sponsorJobTitle.CitizenQuotaUsed;
            if (balance < 1)
            {
                throw new UserFriendlyException(L(
                    "CitizenGovtJobTitleQuotaNotAvailable",
                    balance,
                    await SponsorNameAsync(entity.SponsorId),
                    await GovtJobTitleNameAsync(entity.GovtJobTitleId)));
            }

            sponsorJobTitle.CitizenQuotaUsed += 1;
        }
        else
        {
            var balance = sponsorJobTitle.NonCitizenQuotaAccrued - sponsorJobTitle.NonCitizenQuotaUsed;
            if (balance < 1)
            {
                throw new UserFriendlyException(L(
                    "NonCitizenGovtJobTitleQuotaNotAvailable",
                    balance,
                    await SponsorNameAsync(entity.SponsorId),
                    await GovtJobTitleNameAsync(entity.GovtJobTitleId)));
            }

            sponsorJobTitle.NonCitizenQuotaUsed += 1;
        }

        await _sponsorJobTitleRepository.UpdateAsync(sponsorJobTitle);
    }

    /// <summary>
    /// Legacy "Update Previous Values" (lines 276-306, and <c>OnDeleting</c> 349-390): an assignment that was in
    /// force today hands its place back. Legacy has no floor at zero, and neither has this.
    /// </summary>
    private async Task ReleaseQuotaAsync(QuotaSnapshot previous, DateTime today)
    {
        if (previous.StartDate.Date > today || previous.EndDate.Date < today)
        {
            return;
        }

        var sponsorJobTitle = await _sponsorJobTitleRepository.GetAll()
            .FirstOrDefaultAsync(t => t.SponsorId == previous.SponsorId && t.GovtJobTitleId == previous.GovtJobTitleId);
        if (sponsorJobTitle == null)
        {
            throw new UserFriendlyException(L(
                "NoSponsorJobTitleQuotaFound",
                await SponsorNameAsync(previous.SponsorId),
                await GovtJobTitleNameAsync(previous.GovtJobTitleId)));
        }

        var group = await NationalityGroupNameAsync(previous.EmployeeId);
        if (group == null)
        {
            return;
        }

        if (group == CitizenNationalityGroup)
        {
            sponsorJobTitle.CitizenQuotaUsed -= 1;
        }
        else
        {
            sponsorJobTitle.NonCitizenQuotaUsed -= 1;
        }

        await _sponsorJobTitleRepository.UpdateAsync(sponsorJobTitle);
    }

    /// <summary>The name of the employee's nationality group; null when the nationality has no group.</summary>
    private Task<string> NationalityGroupNameAsync(int employeeId) =>
        _employeeRepository.GetAll()
            .Where(e => e.Id == employeeId)
            .Select(e => e.Nationality.NationalityGroup == null ? null : e.Nationality.NationalityGroup.NameEn)
            .FirstOrDefaultAsync();

    private Task<string> SponsorNameAsync(int sponsorId) =>
        _sponsorRepository.GetAll().Where(r => r.Id == sponsorId).Select(r => r.NameEn).FirstOrDefaultAsync();

    private Task<string> GovtJobTitleNameAsync(int govtJobTitleId) =>
        _govtJobTitleRepository.GetAll().Where(r => r.Id == govtJobTitleId).Select(r => r.NameEn).FirstOrDefaultAsync();

    private static EmployeeSponsor MapToEntity(CreateOrEditEmployeeSponsorDto input, EmployeeSponsor entity)
    {
        entity.EmployeeId = input.EmployeeId;
        entity.SponsorId = input.SponsorId;
        entity.GovtJobTitleId = input.GovtJobTitleId;
        entity.EmpSponsorRelation = input.EmpSponsorRelation;
        entity.StartDate = input.StartDate.Date;
        entity.EndDate = input.EndDate.Date;
        entity.ContractSalary = input.ContractSalary;
        entity.SalaryCurrencyId = input.SalaryCurrencyId;
        entity.ResidencyType = input.ResidencyType;
        entity.WorkVisaTypeId = input.WorkVisaTypeId;
        return entity;
    }

    private static EmployeeSponsorDto ToDto(EmployeeSponsor entity)
    {
        return new EmployeeSponsorDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee?.FullNameEn,
            SponsorId = entity.SponsorId,
            SponsorNameEn = entity.Sponsor?.NameEn,
            GovtJobTitleId = entity.GovtJobTitleId,
            GovtJobTitleNameEn = entity.GovtJobTitle?.NameEn,
            EmpSponsorRelation = entity.EmpSponsorRelation,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            ContractSalary = entity.ContractSalary,
            SalaryCurrencyId = entity.SalaryCurrencyId,
            SalaryCurrencyNameEn = entity.SalaryCurrency?.NameEn,
            ResidencyType = entity.ResidencyType,
            WorkVisaTypeId = entity.WorkVisaTypeId,
            WorkVisaTypeNameEn = entity.WorkVisaType?.NameEn
        };
    }

    private static CreateOrEditEmployeeSponsorDto ToCreateOrEditDto(EmployeeSponsor entity)
    {
        return new CreateOrEditEmployeeSponsorDto
        {
            Id = entity.Id,
            EmployeeId = entity.EmployeeId,
            SponsorId = entity.SponsorId,
            GovtJobTitleId = entity.GovtJobTitleId,
            EmpSponsorRelation = entity.EmpSponsorRelation,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            ContractSalary = entity.ContractSalary,
            SalaryCurrencyId = entity.SalaryCurrencyId,
            ResidencyType = entity.ResidencyType,
            WorkVisaTypeId = entity.WorkVisaTypeId
        };
    }
}
