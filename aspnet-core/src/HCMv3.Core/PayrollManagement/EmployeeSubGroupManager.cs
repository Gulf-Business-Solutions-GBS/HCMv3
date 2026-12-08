using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using Abp.UI;
using HCMv3.ManpowerPlanningManagement;
using HCMv3.PersonnelAdministration;
using HCMv3.TravelManagement;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.PayrollManagement;

/// <summary>
/// Which of a Grade's setting tabs <see cref="EmployeeSubGroupManager.CopyAsync"/> copies (legacy
/// <c>EmployeeSubGroupCopy</c> check boxes).
/// </summary>
public class EmployeeSubGroupCopyOptions
{
    public bool CopyLeave { get; set; } = true;
    public bool CopyIndemnity { get; set; } = true;
    public bool CopyAirTicket { get; set; } = true;
    public bool CopyHealthReimburse { get; set; } = true;
    public bool CopyBenefit { get; set; } = true;
    public bool CopyFund { get; set; } = true;
    public bool CopyPayment { get; set; } = true;
    public bool CopyAssetAllowance { get; set; } = true;
    public bool CopyBonus { get; set; } = true;
    public bool CopyCommission { get; set; } = true;
    public bool CopyWageType { get; set; } = true;
    public bool CopyLeaveTypes { get; set; } = true;
}

/// <summary>
/// Grade (EmployeeSubGroup) operations that span the grade and its 12 setting tabs:
/// <list type="bullet">
/// <item><description><see cref="CopyAsync"/>: legacy "Copy Grade" (<c>ObjectCopyController</c>).</description></item>
/// <item><description><see cref="DeleteGradesAsync"/>: the setting tabs are owned by the grade (legacy
/// <c>[Aggregated]</c>), so they go with it. A grade still used by an org assignment, position or travel
/// per diem cannot be deleted.</description></item>
/// </list>
/// </summary>
public class EmployeeSubGroupManager : HCMv3DomainServiceBase
{
    private readonly IRepository<EmployeeSubGroup> _subGroupRepository;
    private readonly IRepository<EmployeeSubGroupAbsence> _absenceRepository;
    private readonly IRepository<EmployeeSubGroupAbsenceType> _absenceTypeRepository;
    private readonly IRepository<EmployeeSubGroupAssetAllowance> _assetAllowanceRepository;
    private readonly IRepository<EmployeeSubGroupBenefit> _benefitRepository;
    private readonly IRepository<EmployeeSubGroupBenefitDetail> _benefitDetailRepository;
    private readonly IRepository<EmployeeSubGroupBonus> _bonusRepository;
    private readonly IRepository<EmployeeSubGroupCommission> _commissionRepository;
    private readonly IRepository<EmployeeSubGroupFund> _fundRepository;
    private readonly IRepository<EmployeeSubGroupGratuity> _gratuityRepository;
    private readonly IRepository<EmployeeSubGroupHealthReimburse> _healthReimburseRepository;
    private readonly IRepository<EmployeeSubGroupPayment> _paymentRepository;
    private readonly IRepository<EmployeeSubGroupTicket> _ticketRepository;
    private readonly IRepository<EmployeeSubGroupWageType> _wageTypeRepository;
    private readonly IRepository<EmployeeOrgAssignment> _orgAssignmentRepository;
    private readonly IRepository<Position> _positionRepository;
    private readonly IRepository<TravelPerDiem> _travelPerDiemRepository;

    public EmployeeSubGroupManager(
        IRepository<EmployeeSubGroup> subGroupRepository,
        IRepository<EmployeeSubGroupAbsence> absenceRepository,
        IRepository<EmployeeSubGroupAbsenceType> absenceTypeRepository,
        IRepository<EmployeeSubGroupAssetAllowance> assetAllowanceRepository,
        IRepository<EmployeeSubGroupBenefit> benefitRepository,
        IRepository<EmployeeSubGroupBenefitDetail> benefitDetailRepository,
        IRepository<EmployeeSubGroupBonus> bonusRepository,
        IRepository<EmployeeSubGroupCommission> commissionRepository,
        IRepository<EmployeeSubGroupFund> fundRepository,
        IRepository<EmployeeSubGroupGratuity> gratuityRepository,
        IRepository<EmployeeSubGroupHealthReimburse> healthReimburseRepository,
        IRepository<EmployeeSubGroupPayment> paymentRepository,
        IRepository<EmployeeSubGroupTicket> ticketRepository,
        IRepository<EmployeeSubGroupWageType> wageTypeRepository,
        IRepository<EmployeeOrgAssignment> orgAssignmentRepository,
        IRepository<Position> positionRepository,
        IRepository<TravelPerDiem> travelPerDiemRepository)
    {
        _subGroupRepository = subGroupRepository;
        _absenceRepository = absenceRepository;
        _absenceTypeRepository = absenceTypeRepository;
        _assetAllowanceRepository = assetAllowanceRepository;
        _benefitRepository = benefitRepository;
        _benefitDetailRepository = benefitDetailRepository;
        _bonusRepository = bonusRepository;
        _commissionRepository = commissionRepository;
        _fundRepository = fundRepository;
        _gratuityRepository = gratuityRepository;
        _healthReimburseRepository = healthReimburseRepository;
        _paymentRepository = paymentRepository;
        _ticketRepository = ticketRepository;
        _wageTypeRepository = wageTypeRepository;
        _orgAssignmentRepository = orgAssignmentRepository;
        _positionRepository = positionRepository;
        _travelPerDiemRepository = travelPerDiemRepository;
    }

    /// <summary>
    /// Throws when a Salary Profile (if <paramref name="employeeGroupId"/> is given) or any of the grades is
    /// still used outside the profile's own setup.
    /// </summary>
    public async Task EnsureNotInUseAsync(int? employeeGroupId, IReadOnlyCollection<int> gradeIds)
    {
        var usedBy = await FindUsageAsync(employeeGroupId, gradeIds);
        if (usedBy != null)
        {
            var subject = employeeGroupId.HasValue ? L("EmployeeGroup") : L("EmployeeSubGroup");
            throw new UserFriendlyException(L("CannotDeleteRecordLinkedWith", subject, L(usedBy)));
        }
    }

    /// <summary>
    /// Returns the localization key of the first kind of record that uses the profile/grades, or null.
    /// </summary>
    public async Task<string> FindUsageAsync(int? employeeGroupId, IReadOnlyCollection<int> gradeIds)
    {
        var ids = gradeIds ?? Array.Empty<int>();

        if (await _orgAssignmentRepository.GetAll().AnyAsync(o =>
                (o.EmployeeSubGroupId.HasValue && ids.Contains(o.EmployeeSubGroupId.Value)) ||
                (employeeGroupId.HasValue && o.EmployeeGroupId == employeeGroupId)))
        {
            return "OrgAssignment";
        }

        if (await _positionRepository.GetAll().AnyAsync(p =>
                (p.EmployeeSubGroupId.HasValue && ids.Contains(p.EmployeeSubGroupId.Value)) ||
                (employeeGroupId.HasValue && p.EmployeeGroupId == employeeGroupId)))
        {
            return "Position";
        }

        if (await _travelPerDiemRepository.GetAll().AnyAsync(t =>
                ids.Contains(t.EmployeeSubGroupId) ||
                (employeeGroupId.HasValue && t.EmployeeGroupId == employeeGroupId)))
        {
            return "TravelPerDiems";
        }

        return null;
    }

    /// <summary>
    /// Soft-deletes the grades together with all their setting tabs.
    /// </summary>
    public async Task DeleteGradesAsync(IReadOnlyCollection<int> gradeIds)
    {
        if (gradeIds.Count == 0)
        {
            return;
        }

        var benefitIds = await _benefitRepository.GetAll()
            .Where(b => gradeIds.Contains(b.EmployeeSubGroupId))
            .Select(b => b.Id)
            .ToListAsync();

        await _benefitDetailRepository.DeleteAsync(d => benefitIds.Contains(d.EmployeeSubGroupBenefitId));
        await _benefitRepository.DeleteAsync(x => gradeIds.Contains(x.EmployeeSubGroupId));
        await _absenceRepository.DeleteAsync(x => gradeIds.Contains(x.EmployeeSubGroupId));
        await _absenceTypeRepository.DeleteAsync(x => gradeIds.Contains(x.EmployeeSubGroupId));
        await _assetAllowanceRepository.DeleteAsync(x => gradeIds.Contains(x.EmployeeSubGroupId));
        await _bonusRepository.DeleteAsync(x => gradeIds.Contains(x.EmployeeSubGroupId));
        await _commissionRepository.DeleteAsync(x => gradeIds.Contains(x.EmployeeSubGroupId));
        await _fundRepository.DeleteAsync(x => gradeIds.Contains(x.EmployeeSubGroupId));
        await _gratuityRepository.DeleteAsync(x => gradeIds.Contains(x.EmployeeSubGroupId));
        await _healthReimburseRepository.DeleteAsync(x => gradeIds.Contains(x.EmployeeSubGroupId));
        await _paymentRepository.DeleteAsync(x => gradeIds.Contains(x.EmployeeSubGroupId));
        await _ticketRepository.DeleteAsync(x => gradeIds.Contains(x.EmployeeSubGroupId));
        await _wageTypeRepository.DeleteAsync(x => gradeIds.Contains(x.EmployeeSubGroupId));
        await _subGroupRepository.DeleteAsync(x => gradeIds.Contains(x.Id));
    }

    /// <summary>
    /// Legacy "Copy Grade": copies the source grade's header fields onto <paramref name="target"/> (a new grade
    /// already given its profile, code and names, and saved) and copies each selected setting tab.
    /// Unlike legacy, every field is copied (legacy skipped Leave's MaxLimitReachNotificationInDays, Payment's
    /// PayMonth and Benefit Detail's AgeLimit).
    /// </summary>
    public async Task CopyAsync(EmployeeSubGroup source, EmployeeSubGroup target, EmployeeSubGroupCopyOptions options)
    {
        var sourceId = source.Id;
        var targetId = target.Id;
        var tenantId = target.TenantId;

        if (options.CopyLeave)
        {
            foreach (var x in await _absenceRepository.GetAllListAsync(r => r.EmployeeSubGroupId == sourceId))
            {
                await _absenceRepository.InsertAsync(new EmployeeSubGroupAbsence
                {
                    TenantId = tenantId,
                    EmployeeSubGroupId = targetId,
                    AbsenceTypeId = x.AbsenceTypeId,
                    StartDate = x.StartDate,
                    EndDate = x.EndDate,
                    ChangeYear = x.ChangeYear,
                    TotalDays = x.TotalDays,
                    MaxLimit = x.MaxLimit,
                    AbsenceDeductionRuleId = x.AbsenceDeductionRuleId,
                    MaxLimitReachNotificationInDays = x.MaxLimitReachNotificationInDays
                });
            }
        }

        if (options.CopyIndemnity)
        {
            foreach (var x in await _gratuityRepository.GetAllListAsync(r => r.EmployeeSubGroupId == sourceId))
            {
                await _gratuityRepository.InsertAsync(new EmployeeSubGroupGratuity
                {
                    TenantId = tenantId,
                    EmployeeSubGroupId = targetId,
                    StartDate = x.StartDate,
                    EndDate = x.EndDate,
                    ChangeYear = x.ChangeYear,
                    GratuityDays = x.GratuityDays,
                    BasisDays = x.BasisDays,
                    ImpactFromDateOfJoining = x.ImpactFromDateOfJoining
                });
            }
        }

        if (options.CopyAirTicket)
        {
            foreach (var x in await _ticketRepository.GetAllListAsync(r => r.EmployeeSubGroupId == sourceId))
            {
                await _ticketRepository.InsertAsync(new EmployeeSubGroupTicket
                {
                    TenantId = tenantId,
                    EmployeeSubGroupId = targetId,
                    TicketTypeId = x.TicketTypeId,
                    StartDate = x.StartDate,
                    EndDate = x.EndDate,
                    TicketCount = x.TicketCount,
                    MaxAmount = x.MaxAmount,
                    FixAmount = x.FixAmount,
                    FareType = x.FareType,
                    AgeLimit = x.AgeLimit,
                    AccrualPeriod = x.AccrualPeriod
                });
            }
        }

        if (options.CopyHealthReimburse)
        {
            foreach (var x in await _healthReimburseRepository.GetAllListAsync(r => r.EmployeeSubGroupId == sourceId))
            {
                await _healthReimburseRepository.InsertAsync(new EmployeeSubGroupHealthReimburse
                {
                    TenantId = tenantId,
                    EmployeeSubGroupId = targetId,
                    StartDate = x.StartDate,
                    EndDate = x.EndDate,
                    DependantTypeId = x.DependantTypeId,
                    Amount = x.Amount,
                    AgeLimit = x.AgeLimit
                });
            }
        }

        if (options.CopyBenefit)
        {
            foreach (var x in await _benefitRepository.GetAllListAsync(r => r.EmployeeSubGroupId == sourceId))
            {
                var newBenefitId = await _benefitRepository.InsertAndGetIdAsync(new EmployeeSubGroupBenefit
                {
                    TenantId = tenantId,
                    EmployeeSubGroupId = targetId,
                    BenefitTypeId = x.BenefitTypeId,
                    MaxAmount = x.MaxAmount
                });

                var sourceBenefitId = x.Id;
                foreach (var d in await _benefitDetailRepository.GetAllListAsync(r => r.EmployeeSubGroupBenefitId == sourceBenefitId))
                {
                    await _benefitDetailRepository.InsertAsync(new EmployeeSubGroupBenefitDetail
                    {
                        TenantId = tenantId,
                        EmployeeSubGroupBenefitId = newBenefitId,
                        StartDate = d.StartDate,
                        EndDate = d.EndDate,
                        DependantTypeId = d.DependantTypeId,
                        Amount = d.Amount,
                        AgeLimit = d.AgeLimit
                    });
                }
            }
        }

        if (options.CopyFund)
        {
            foreach (var x in await _fundRepository.GetAllListAsync(r => r.EmployeeSubGroupId == sourceId))
            {
                await _fundRepository.InsertAsync(new EmployeeSubGroupFund
                {
                    TenantId = tenantId,
                    EmployeeSubGroupId = targetId,
                    FromPay = x.FromPay,
                    ToPay = x.ToPay,
                    FundDedType = x.FundDedType,
                    Percentage = x.Percentage,
                    MinAmount = x.MinAmount,
                    MaxAmount = x.MaxAmount,
                    FixAmount = x.FixAmount
                });
            }
        }

        if (options.CopyPayment)
        {
            foreach (var x in await _paymentRepository.GetAllListAsync(r => r.EmployeeSubGroupId == sourceId))
            {
                await _paymentRepository.InsertAsync(new EmployeeSubGroupPayment
                {
                    TenantId = tenantId,
                    EmployeeSubGroupId = targetId,
                    WageTypeId = x.WageTypeId,
                    Amount = x.Amount,
                    PayInterval = x.PayInterval,
                    PayMonth = x.PayMonth
                });
            }
        }

        if (options.CopyAssetAllowance)
        {
            foreach (var x in await _assetAllowanceRepository.GetAllListAsync(r => r.EmployeeSubGroupId == sourceId))
            {
                await _assetAllowanceRepository.InsertAsync(new EmployeeSubGroupAssetAllowance
                {
                    TenantId = tenantId,
                    EmployeeSubGroupId = targetId,
                    WageTypeId = x.WageTypeId,
                    Amount = x.Amount
                });
            }
        }

        if (options.CopyBonus)
        {
            foreach (var x in await _bonusRepository.GetAllListAsync(r => r.EmployeeSubGroupId == sourceId))
            {
                await _bonusRepository.InsertAsync(new EmployeeSubGroupBonus
                {
                    TenantId = tenantId,
                    EmployeeSubGroupId = targetId,
                    StartDate = x.StartDate,
                    EndDate = x.EndDate,
                    ChangeYear = x.ChangeYear,
                    Percentage = x.Percentage
                });
            }
        }

        if (options.CopyCommission)
        {
            foreach (var x in await _commissionRepository.GetAllListAsync(r => r.EmployeeSubGroupId == sourceId))
            {
                await _commissionRepository.InsertAsync(new EmployeeSubGroupCommission
                {
                    TenantId = tenantId,
                    EmployeeSubGroupId = targetId,
                    WageTypeId = x.WageTypeId
                });
            }
        }

        if (options.CopyWageType)
        {
            foreach (var x in await _wageTypeRepository.GetAllListAsync(r => r.EmployeeSubGroupId == sourceId))
            {
                await _wageTypeRepository.InsertAsync(new EmployeeSubGroupWageType
                {
                    TenantId = tenantId,
                    EmployeeSubGroupId = targetId,
                    WageTypeId = x.WageTypeId
                });
            }
        }

        if (options.CopyLeaveTypes)
        {
            foreach (var x in await _absenceTypeRepository.GetAllListAsync(r => r.EmployeeSubGroupId == sourceId))
            {
                await _absenceTypeRepository.InsertAsync(new EmployeeSubGroupAbsenceType
                {
                    TenantId = tenantId,
                    EmployeeSubGroupId = targetId,
                    AbsenceTypeId = x.AbsenceTypeId
                });
            }
        }
    }
}
