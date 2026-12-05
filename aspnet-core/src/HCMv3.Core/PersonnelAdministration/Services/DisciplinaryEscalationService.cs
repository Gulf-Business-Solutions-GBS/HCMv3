using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Domain.Repositories;
using Abp.Domain.Uow;
using HCMv3.GeneralMasterInfo;
using HCMv3.Workflow;

namespace HCMv3.PersonnelAdministration.Services;

/// <inheritdoc cref="IDisciplinaryEscalationService"/>
/// <remarks>
/// <c>HCMv3.Core</c> has no reference to EntityFrameworkCore, so this uses the synchronous
/// <c>IQueryable</c> from <c>IRepository&lt;T&gt;.GetAll()</c> -- the same pattern as
/// <see cref="LeaveBalanceService"/>.
/// </remarks>
[UnitOfWork]
public class DisciplinaryEscalationService : HCMv3DomainServiceBase, IDisciplinaryEscalationService
{
    private readonly IRepository<EmployeeDisciplinary> _disciplinaryRepository;
    private readonly IRepository<DisciplinaryType> _typeRepository;
    private readonly IRepository<DisciplinaryTypeDetail> _typeDetailRepository;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public DisciplinaryEscalationService(
        IRepository<EmployeeDisciplinary> disciplinaryRepository,
        IRepository<DisciplinaryType> typeRepository,
        IRepository<DisciplinaryTypeDetail> typeDetailRepository,
        IUnitOfWorkManager unitOfWorkManager)
    {
        _disciplinaryRepository = disciplinaryRepository;
        _typeRepository = typeRepository;
        _typeDetailRepository = typeDetailRepository;
        _unitOfWorkManager = unitOfWorkManager;
    }

    public async Task<DisciplinaryEscalation> ResolveAsync(
        int employeeId,
        int disciplinaryTypeId,
        DateTime disciplinaryDate,
        int? excludeDisciplinaryId = null)
    {
        var type = _typeRepository.GetAll()
            .Where(t => t.Id == disciplinaryTypeId)
            .Select(t => new { t.NameEn, t.NameAr, t.RepeatDurationInDays })
            .FirstOrDefault();

        var repeatDurationInDays = type?.RepeatDurationInDays ?? 0;
        var windowEnd = disciplinaryDate.Date;

        // Inclusive at BOTH ends, matching legacy: an offence exactly RepeatDurationInDays earlier is still
        // inside the window, and one on the same day counts too. A type with no repeat duration collapses
        // the window to the single day, which is the honest reading of "does not repeat".
        var windowStart = windowEnd.AddDays(-repeatDurationInDays);

        var result = new DisciplinaryEscalation
        {
            EmployeeId = employeeId,
            DisciplinaryTypeId = disciplinaryTypeId,
            DisciplinaryTypeNameEn = type?.NameEn,
            DisciplinaryTypeNameAr = type?.NameAr,
            RepeatDurationInDays = repeatDurationInDays,
            WindowStartDate = windowStart,
            WindowEndDate = windowEnd
        };

        // Pending records have to be visible or the ladder is defeated by raising two offences before
        // either is decided -- see the interface remarks.
        using (_unitOfWorkManager.Current.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            var priorOfThisType = CountedViolations()
                .Where(r => r.EmployeeId == employeeId
                            && r.DisciplinaryTypeId == disciplinaryTypeId
                            && r.DisciplinaryDate <= windowEnd
                            && (excludeDisciplinaryId == null || r.Id != excludeDisciplinaryId.Value))
                .Select(r => new
                {
                    r.Id,
                    r.EmployeeId,
                    r.DisciplinaryTypeId,
                    r.DisciplinaryDate,
                    r.Severity,
                    r.WorkflowStatus
                })
                .OrderByDescending(r => r.DisciplinaryDate)
                .ToList();

            result.History = priorOfThisType
                .Select(r => new DisciplinaryEscalationHistoryEntry
                {
                    Id = r.Id,
                    DisciplinaryDate = r.DisciplinaryDate,
                    Severity = r.Severity,
                    IsWithinRepeatWindow = r.DisciplinaryDate.Date >= windowStart,
                    WorkflowStatus = r.WorkflowStatus
                })
                .ToList();

            result.PriorDisciplinaryCount = result.History.Count(h => h.IsWithinRepeatWindow);

            // Each earlier offence shows the penalty it resolves to itself -- worked out, like this one,
            // because no penalty is stored on the record.
            var historyPenalties = await ResolvePenaltiesAsync(priorOfThisType
                .Select(r => new DisciplinaryPenaltyQuery(r.Id, r.EmployeeId, r.DisciplinaryTypeId, r.DisciplinaryDate))
                .ToList());

            foreach (var entry in result.History)
            {
                var penalty = historyPenalties[entry.Id];
                entry.DisciplinaryDeductionTypeId = penalty.DisciplinaryDeductionTypeId;
                entry.DisciplinaryDeductionTypeNameEn = penalty.DisciplinaryDeductionTypeNameEn;
            }
        }

        var tier = PickTier(LoadTiers(new[] { disciplinaryTypeId }), disciplinaryTypeId, result.OffenceNumber);
        if (tier != null)
        {
            result.DisciplinaryDeductionTypeId = tier.DisciplinaryDeductionTypeId;
            result.DisciplinaryDeductionTypeNameEn = tier.NameEn;
            result.DisciplinaryDeductionTypeNameAr = tier.NameAr;
        }

        return result;
    }

    public Task<IReadOnlyDictionary<int, DisciplinaryPenalty>> ResolvePenaltiesAsync(
        IReadOnlyCollection<DisciplinaryPenaltyQuery> violations)
    {
        var result = new Dictionary<int, DisciplinaryPenalty>();
        if (violations == null || violations.Count == 0)
        {
            return Task.FromResult<IReadOnlyDictionary<int, DisciplinaryPenalty>>(result);
        }

        var typeIds = violations.Select(v => v.DisciplinaryTypeId).Distinct().ToList();
        var employeeIds = violations.Select(v => v.EmployeeId).Distinct().ToList();
        var latestDate = violations.Max(v => v.DisciplinaryDate).Date;

        var repeatDays = _typeRepository.GetAll()
            .Where(t => typeIds.Contains(t.Id))
            .Select(t => new { t.Id, t.RepeatDurationInDays })
            .ToList()
            .ToDictionary(t => t.Id, t => t.RepeatDurationInDays);

        var tiers = LoadTiers(typeIds);

        List<(int Id, int EmployeeId, int DisciplinaryTypeId, DateTime Date)> candidates;
        using (_unitOfWorkManager.Current.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            candidates = CountedViolations()
                .Where(r => employeeIds.Contains(r.EmployeeId)
                            && typeIds.Contains(r.DisciplinaryTypeId)
                            && r.DisciplinaryDate <= latestDate)
                .Select(r => new { r.Id, r.EmployeeId, r.DisciplinaryTypeId, r.DisciplinaryDate })
                .ToList()
                .Select(r => (r.Id, r.EmployeeId, r.DisciplinaryTypeId, r.DisciplinaryDate.Date))
                .ToList();
        }

        var byEmployeeAndType = candidates.ToLookup(c => (c.EmployeeId, c.DisciplinaryTypeId));

        foreach (var violation in violations)
        {
            var windowEnd = violation.DisciplinaryDate.Date;
            var windowStart = windowEnd.AddDays(-repeatDays.GetValueOrDefault(violation.DisciplinaryTypeId));

            var prior = byEmployeeAndType[(violation.EmployeeId, violation.DisciplinaryTypeId)]
                .Count(c => c.Id != violation.Id && c.Date >= windowStart && c.Date <= windowEnd);

            var penalty = new DisciplinaryPenalty { OffenceNumber = prior + 1 };
            var tier = PickTier(tiers, violation.DisciplinaryTypeId, penalty.OffenceNumber);
            if (tier != null)
            {
                penalty.DisciplinaryDeductionTypeId = tier.DisciplinaryDeductionTypeId;
                penalty.DisciplinaryDeductionTypeNameEn = tier.NameEn;
                penalty.DisciplinaryDeductionTypeNameAr = tier.NameAr;
            }

            result[violation.Id] = penalty;
        }

        return Task.FromResult<IReadOnlyDictionary<int, DisciplinaryPenalty>>(result);
    }

    /// <summary>
    /// Every record that counts as an offence: everything except a refused one. An accusation an approver
    /// rejected is not an offence and must not push the next one up a rung.
    /// </summary>
    private IQueryable<EmployeeDisciplinary> CountedViolations()
    {
        return _disciplinaryRepository.GetAll()
            .Where(r => r.WorkflowStatus == null
                        || r.WorkflowStatus == RequestStatus.Draft
                        || r.WorkflowStatus == RequestStatus.Open
                        || r.WorkflowStatus == RequestStatus.Approved
                        || r.WorkflowStatus == RequestStatus.Closed);
    }

    private List<Tier> LoadTiers(IEnumerable<int> typeIds)
    {
        var ids = typeIds.Select(id => (int?)id).ToList();

        return _typeDetailRepository.GetAll()
            .Where(d => ids.Contains(d.DisciplinaryTypeId))
            .Select(d => new Tier
            {
                DisciplinaryTypeId = d.DisciplinaryTypeId.Value,
                DisciplinaryCount = d.DisciplinaryCount,
                DisciplinaryDeductionTypeId = d.DisciplinaryDeductionTypeId,
                NameEn = d.DisciplinaryDeductionType != null ? d.DisciplinaryDeductionType.NameEn : null,
                NameAr = d.DisciplinaryDeductionType != null ? d.DisciplinaryDeductionType.NameAr : null
            })
            .ToList();
    }

    /// <summary>
    /// Reads the penalty off the type's tiers: the highest <c>DisciplinaryCount</c> that does not exceed
    /// this offence's number. Tiers of 1/3/5 therefore give tier 1 for offences one and two, tier 3 for
    /// three and four, and tier 5 from the fifth on -- the ladder holds at its top rung rather than falling
    /// off it.
    /// </summary>
    private static Tier PickTier(IEnumerable<Tier> tiers, int disciplinaryTypeId, int offenceNumber)
    {
        return tiers
            .Where(t => t.DisciplinaryTypeId == disciplinaryTypeId && t.DisciplinaryCount <= offenceNumber)
            .OrderByDescending(t => t.DisciplinaryCount)
            .FirstOrDefault();
    }

    private class Tier
    {
        public int DisciplinaryTypeId { get; set; }

        public int DisciplinaryCount { get; set; }

        public int? DisciplinaryDeductionTypeId { get; set; }

        public string NameEn { get; set; }

        public string NameAr { get; set; }
    }
}
