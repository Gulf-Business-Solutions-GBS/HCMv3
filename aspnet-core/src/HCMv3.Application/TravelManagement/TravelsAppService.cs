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
using HCMv3.Recruitment;
using HCMv3.TravelManagement.Dto;
using HCMv3.TravelManagement.Workflow;
using HCMv3.Workflow;
using HCMv3.Workflow.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.TravelManagement;

/// <summary>
/// Application service for <see cref="Travel"/> (ported from legacy XAF
/// <c>HCM10.Module.BusinessObjects.TravelManagement.Travel</c>). Legacy <c>PerformValidation</c> parity
/// ported here: auto Code, duplicate Code check, EndDate must not be earlier than StartDate, and the trip
/// belongs to an employee or a job applicant -- exactly one (see <see cref="TravelParty"/>). TotalTravelCost is kept by
/// <see cref="ITravelCostRollupService"/> on create and on every update (legacy <c>Travel.UpdateTotalAmount</c>).
///
/// <para>
/// APPROVAL LIVES IN THE ENGINE. A trip booked here is raised through
/// <see cref="IAdminTransactionSubmitter"/>, exactly as a self-service request is raised through
/// <c>MyTravelAppService</c> -- a travel desk books on somebody's behalf, and that booking is the same
/// decision, so it takes the same route and is judged by the same
/// <see cref="TravelWorkflowTransactionHandler"/>. Nothing here writes approval state, and with workflow
/// switched off for the type the submitter simply inserts, which is the pre-workflow behaviour.
/// </para>
/// <para>
/// AN APPLICANT TRIP IS RECORDED, NOT ROUTED. Routing is decided by the employee a request is about -- their
/// manager, their organisation unit, the routing rules matched against them -- and an applicant has none of
/// those. Legacy's Travel screen was direct entry for everybody, so recording an applicant's trip straight
/// away is legacy behaviour; it is the employee path that HCMv3 added approval to.
/// </para>
/// <para>
/// The <c>ApprovedOnly</c> filter is disabled throughout, for the same reason as the manpower plan register:
/// this screen OWNS the transaction, so a trip that vanished from it the moment it was submitted would
/// leave the person who booked it with no way to see what became of it.
/// </para>
/// </summary>
[AbpAuthorize(AppPermissions.Pages_TravelManagement_Travels)]
public class TravelsAppService : HCMv3AppServiceBase, ITravelsAppService
{
    private readonly IRepository<Travel> _repository;
    private readonly IAdminTransactionSubmitter _transactionSubmitter;
    private readonly ITravelCostRollupService _costRollupService;
    private readonly IRepository<Applicant> _applicantRepository;
    private readonly IRepository<TravelDetail> _travelDetailRepository;
    private readonly IRepository<TravelDetailCost> _travelDetailCostRepository;
    private readonly ITravelPerDiemService _perDiemService;

    public TravelsAppService(
        IRepository<Travel> repository,
        IAdminTransactionSubmitter transactionSubmitter,
        ITravelCostRollupService costRollupService,
        IRepository<Applicant> applicantRepository,
        IRepository<TravelDetail> travelDetailRepository,
        IRepository<TravelDetailCost> travelDetailCostRepository,
        ITravelPerDiemService perDiemService)
    {
        _repository = repository;
        _transactionSubmitter = transactionSubmitter;
        _costRollupService = costRollupService;
        _applicantRepository = applicantRepository;
        _travelDetailRepository = travelDetailRepository;
        _travelDetailCostRepository = travelDetailCostRepository;
        _perDiemService = perDiemService;
    }

    /// <inheritdoc/>
    [HttpPost]
    public async Task<CalculateExpectedPerDiemOutput> CalculatePerDiem(CalculateTravelPerDiemInput input)
    {
        var employeeId = TravelParty.Normalize(input.EmployeeId);

        var rate = await _perDiemService.GetRateAsync(
            employeeId, input.DepartureId, input.ArrivalId, input.DepartureDate);
        var amount = TravelPerDiemFormula.PerDiemAmount(employeeId.HasValue, input.TotalNights, rate);

        return new CalculateExpectedPerDiemOutput
        {
            PerDiemRate = rate,
            PerDiemAmount = amount,
            PerDiemPayPercentage = input.PerDiemPayPercentage,
            PerDiemPayAmount = TravelPerDiemFormula.PerDiemPayAmount(amount, input.PerDiemPayPercentage)
        };
    }

    /// <summary>
    /// The applicants a trip or a claim can be booked for. Served here, under the travel permission, so the
    /// travel desk does not also need the Recruitment screens just to fill in one drop-down.
    /// </summary>
    public async Task<ListResultDto<TravelApplicantLookupDto>> GetApplicantsForLookup()
    {
        var applicants = await _applicantRepository.GetAll()
            .OrderBy(a => a.Code)
            .Select(a => new TravelApplicantLookupDto
            {
                Id = a.Id,
                Code = a.Code,
                FullNameEn = (a.FirstNameEn ?? "") + " " + (a.LastNameEn ?? ""),
                FullNameAr = (a.FirstNameAr ?? "") + " " + (a.LastNameAr ?? "")
            })
            .ToListAsync();

        return new ListResultDto<TravelApplicantLookupDto>(applicants);
    }

    [HttpPost]
    public async Task<PagedResultDto<TravelDto>> GetAll(GetAllTravelsInput input)
    {
        input.Normalize();

        using (CurrentUnitOfWork.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            var query = _repository.GetAll()
                .Include(t => t.Employee)
                .Include(t => t.Applicant)
                .Include(t => t.TravelType)
                .WhereIf(input.EmployeeId.HasValue, t => t.EmployeeId == input.EmployeeId)
                .WhereIf(input.ApplicantId.HasValue, t => t.ApplicantId == input.ApplicantId)
                .WhereIf(!input.Filter.IsNullOrWhiteSpace(), t => t.Code.Contains(input.Filter));

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderBy(input.Sorting)
                .PageBy(input)
                .ToListAsync();

            return new PagedResultDto<TravelDto>(
                totalCount,
                items.Select(ToDto).ToList());
        }
    }

    public async Task<GetTravelForEditOutput> GetTravelForEdit(EntityDto input)
    {
        // Same reason as GetAll: an in-flight trip is still the owning screen's business.
        using (CurrentUnitOfWork.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            var entity = await _repository.GetAsync(input.Id);

            var travel = ToCreateOrEditDto(entity);
            travel.TravelDetails = await GetDetailsForEditAsync(entity);

            return new GetTravelForEditOutput
            {
                Travel = travel,
                TotalTravelCost = entity.TotalTravelCost
            };
        }
    }

    public async Task CreateOrEdit(CreateOrEditTravelDto input)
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

    [AbpAuthorize(AppPermissions.Pages_TravelManagement_Travels_Create)]
    protected virtual async Task CreateAsync(CreateOrEditTravelDto input)
    {
        var entity = MapToEntity(input, new Travel());
        entity.TenantId = AbpSession.TenantId ?? 0;

        // Legs travel with the header so they exist by the time the handler validates the submission -- EF
        // inserts the graph, and the submitter saves before it submits. Same shape as the manpower plan.
        entity.TravelDetails = BuildDetails(input, entity.TenantId);
        foreach (var leg in entity.TravelDetails)
        {
            ValidateLeg(leg);
        }

        // Legacy TravelDetail.SavePerDiemAmount (TravelDetail.cs lines 280-320): a new leg gets a "PerDiem
        // Expense" cost line of TotalNights x rate.
        await _perDiemService.AddPerDiemCostLinesAsync(entity.EmployeeId, entity.TravelDetails, entity.TenantId);

        // Legacy Travel.UpdateTotalAmount (Travel.cs lines 194-211) and TravelDetailCost.UpdateTotalAmount
        // (TravelDetailCost.cs lines 117-118): leg = rounded sum of its costs, trip = rounded sum of its legs.
        await _costRollupService.ApplyToNewTravelAsync(entity);

        await ValidateAsync(entity);
        await AssignCodeIfEmptyAsync(entity);

        if (!entity.EmployeeId.HasValue)
        {
            // An applicant's trip: recorded, not routed -- see class remarks. Null status means "in effect",
            // the same state the submitter leaves a row in when workflow is off for the type.
            entity.WorkflowStatus = null;
            await _repository.InsertAsync(entity);
            return;
        }

        await _transactionSubmitter.CreateAndSubmitAsync(
            _repository,
            entity,
            TravelWorkflowTransactionHandler.TravelRequestType,
            "TRV",
            entity.TravelTypeId);
    }

    [AbpAuthorize(AppPermissions.Pages_TravelManagement_Travels_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditTravelDto input)
    {
        using (CurrentUnitOfWork.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            var entity = await _repository.GetAsync(input.Id.Value);
            var raisedForApproval = entity.WorkflowRequestId.HasValue;

            entity = MapToEntity(input, entity);

            // The approval request was raised against the employee and is routed by them. Moving the trip to
            // an applicant afterwards would leave an approver deciding a request about somebody who is no
            // longer on it.
            if (raisedForApproval && !entity.EmployeeId.HasValue)
            {
                throw new UserFriendlyException(L("ATripSentForApprovalCannotBeMovedToAnApplicant"));
            }

            await ValidateAsync(entity);
            await AssignCodeIfEmptyAsync(entity);

            await _repository.UpdateAsync(entity);

            await SyncDetailsAsync(entity, input);

            // Legacy Travel.OnSaving (Travel.cs lines 153-156): every save of the header re-sums its legs.
            await _costRollupService.RecalculateTravelTotalAsync(entity.Id);
        }
    }

    [AbpAuthorize(AppPermissions.Pages_TravelManagement_Travels_Delete)]
    public async Task Delete(EntityDto input)
    {
        using (CurrentUnitOfWork.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            // The legs and cost lines are part of the trip (legacy: aggregated collections), so they go with it.
            var legIds = await _travelDetailRepository.GetAll()
                .Where(d => d.TravelId == input.Id)
                .Select(d => d.Id)
                .ToListAsync();

            var costIds = await _travelDetailCostRepository.GetAll()
                .Where(c => legIds.Contains(c.TravelDetailId))
                .Select(c => c.Id)
                .ToListAsync();

            foreach (var costId in costIds)
            {
                await _travelDetailCostRepository.DeleteAsync(costId);
            }

            foreach (var legId in legIds)
            {
                await _travelDetailRepository.DeleteAsync(legId);
            }

            await _repository.DeleteAsync(input.Id);
        }
    }

    /// <summary>
    /// The trip's legs and cost lines for the form, each leg with its calculated per-diem rate and amount.
    /// </summary>
    private async Task<List<CreateOrEditTravelDetailDto>> GetDetailsForEditAsync(Travel travel)
    {
        var legs = await _travelDetailRepository.GetAll()
            .Where(d => d.TravelId == travel.Id)
            .OrderBy(d => d.DepartureDate)
            .ThenBy(d => d.Id)
            .ToListAsync();

        var legIds = legs.Select(l => l.Id).ToList();

        var costs = await _travelDetailCostRepository.GetAll()
            .Where(c => legIds.Contains(c.TravelDetailId))
            .OrderBy(c => c.Id)
            .ToListAsync();

        var result = new List<CreateOrEditTravelDetailDto>();
        foreach (var leg in legs)
        {
            var rate = await _perDiemService.GetRateAsync(
                travel.EmployeeId, leg.DepartureId, leg.ArrivalId, leg.DepartureDate);

            result.Add(new CreateOrEditTravelDetailDto
            {
                Id = leg.Id,
                TravelId = leg.TravelId,
                DepartureId = leg.DepartureId,
                ArrivalId = leg.ArrivalId,
                DepartureDate = leg.DepartureDate,
                DepartureTime = leg.DepartureTime,
                ArrivalDate = leg.ArrivalDate,
                ArrivalTime = leg.ArrivalTime,
                HotelId = leg.HotelId,
                TravelAirlineId = leg.TravelAirlineId,
                NightStay = leg.NightStay,
                TotalNights = leg.TotalNights,
                PerDiemPayPercentage = leg.PerDiemPayPercentage,
                IsVisaRequired = leg.IsVisaRequired,
                VisaComments = leg.VisaComments,
                IsHotelRequired = leg.IsHotelRequired,
                HotelComments = leg.HotelComments,
                AnyOtherExpense = leg.AnyOtherExpense,
                OtherComments = leg.OtherComments,
                Comments = leg.Comments,
                PerDiemRate = rate,
                PerDiemAmount = TravelPerDiemFormula.PerDiemAmount(travel.EmployeeId.HasValue, leg.TotalNights, rate),
                TotalAmount = leg.TotalAmount,
                TravelDetailCosts = costs
                    .Where(c => c.TravelDetailId == leg.Id)
                    .Select(c => new CreateOrEditTravelDetailCostDto
                    {
                        Id = c.Id,
                        TravelDetailId = c.TravelDetailId,
                        ExpenseTypeId = c.ExpenseTypeId,
                        CurrencyId = c.CurrencyId,
                        Amount = c.Amount,
                        Comments = c.Comments
                    })
                    .ToList()
            });
        }

        return result;
    }

    /// <summary>
    /// Saves the legs and cost lines posted with an existing trip, as the legacy Travel form did: the posted
    /// list is the complete set. Ids are checked against the trip, so a posted id cannot reach another trip's
    /// leg or another leg's cost line. Totals are then recalculated from what is stored.
    /// </summary>
    private async Task SyncDetailsAsync(Travel travel, CreateOrEditTravelDto input)
    {
        if (input.TravelDetails == null)
        {
            return;
        }

        var storedLegs = await _travelDetailRepository.GetAll()
            .Where(d => d.TravelId == travel.Id)
            .ToListAsync();
        var storedLegIds = storedLegs.Select(l => l.Id).ToList();

        var storedCosts = await _travelDetailCostRepository.GetAll()
            .Where(c => storedLegIds.Contains(c.TravelDetailId))
            .ToListAsync();

        var postedLegIds = input.TravelDetails.Where(l => l.Id.HasValue).Select(l => l.Id.Value).ToList();
        if (postedLegIds.Any(id => !storedLegIds.Contains(id)))
        {
            throw new UserFriendlyException(L("TravelDetailDoesNotBelongToThisTravel"));
        }

        foreach (var removedLeg in storedLegs.Where(l => !postedLegIds.Contains(l.Id)))
        {
            foreach (var cost in storedCosts.Where(c => c.TravelDetailId == removedLeg.Id))
            {
                await _travelDetailCostRepository.DeleteAsync(cost.Id);
            }

            await _travelDetailRepository.DeleteAsync(removedLeg.Id);
        }

        var keptLegs = new List<TravelDetail>();
        foreach (var legInput in input.TravelDetails)
        {
            if (!legInput.Id.HasValue)
            {
                var newLeg = ApplyLeg(legInput, new TravelDetail { TenantId = travel.TenantId, TravelId = travel.Id });
                ValidateLeg(newLeg);

                newLeg.TravelDetailCosts = (legInput.TravelDetailCosts ?? new List<CreateOrEditTravelDetailCostDto>())
                    .Select(c => ApplyCost(c, new TravelDetailCost { TenantId = travel.TenantId }))
                    .ToList();

                // Legacy TravelDetail.SavePerDiemAmount: only a NEW leg gets the "PerDiem Expense" line, and
                // it is not touched again afterwards.
                await _perDiemService.AddPerDiemCostLinesAsync(travel.EmployeeId, new[] { newLeg }, travel.TenantId);

                await _travelDetailRepository.InsertAsync(newLeg);
                keptLegs.Add(newLeg);
                continue;
            }

            var leg = ApplyLeg(legInput, storedLegs.First(l => l.Id == legInput.Id.Value));
            ValidateLeg(leg);
            await _travelDetailRepository.UpdateAsync(leg);
            keptLegs.Add(leg);

            if (legInput.TravelDetailCosts == null)
            {
                continue;
            }

            var legCosts = storedCosts.Where(c => c.TravelDetailId == leg.Id).ToList();
            var postedCostIds = legInput.TravelDetailCosts.Where(c => c.Id.HasValue).Select(c => c.Id.Value).ToList();
            if (postedCostIds.Any(id => legCosts.All(c => c.Id != id)))
            {
                throw new UserFriendlyException(L("TravelDetailCostDoesNotBelongToThisTravelDetail"));
            }

            foreach (var removedCost in legCosts.Where(c => !postedCostIds.Contains(c.Id)))
            {
                await _travelDetailCostRepository.DeleteAsync(removedCost.Id);
            }

            foreach (var costInput in legInput.TravelDetailCosts)
            {
                if (costInput.Id.HasValue)
                {
                    var cost = ApplyCost(costInput, legCosts.First(c => c.Id == costInput.Id.Value));
                    await _travelDetailCostRepository.UpdateAsync(cost);
                }
                else
                {
                    var cost = ApplyCost(costInput, new TravelDetailCost { TenantId = travel.TenantId });
                    cost.TravelDetailId = leg.Id;
                    await _travelDetailCostRepository.InsertAsync(cost);
                }
            }
        }

        await CurrentUnitOfWork.SaveChangesAsync();

        // Legacy TravelDetailCost.UpdateTotalAmount: leg = rounded sum of its cost lines.
        foreach (var leg in keptLegs)
        {
            await _costRollupService.RecalculateTravelDetailTotalAsync(leg.Id);
        }
    }

    /// <summary>
    /// Legacy <c>TravelDetail.PerformValidation</c>: arrival not before departure, and "Per Diem Pay (%)
    /// should between 0 and 100".
    /// </summary>
    private void ValidateLeg(TravelDetail leg)
    {
        if (leg.ArrivalDate.Date < leg.DepartureDate.Date)
        {
            throw new UserFriendlyException(L("ArrivalDateCannotBeEarlierThanDepartureDate"));
        }

        if (leg.PerDiemPayPercentage < 0 || leg.PerDiemPayPercentage > 100)
        {
            throw new UserFriendlyException(L("PerDiemPayPercentageMustBeBetween0And100"));
        }
    }

    /// <summary>
    /// Legacy <c>PerformValidation</c> parity: an employee or an applicant (exactly one -- see
    /// <see cref="TravelParty"/>), and EndDate must not be earlier than StartDate.
    /// </summary>
    private Task ValidateAsync(Travel entity)
    {
        if (!TravelParty.HasExactlyOne(entity.EmployeeId, entity.ApplicantId))
        {
            throw new UserFriendlyException(L("SelectEitherAnEmployeeOrAnApplicant"));
        }

        if (entity.EndDate.Date < entity.StartDate.Date)
        {
            throw new UserFriendlyException(L("EndDateCannotBeEarlierThanStartDate"));
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Legacy <c>GetMaxCode</c> parity: when Code is blank, assign (max existing numeric code) + 1.
    /// </summary>
    private async Task AssignCodeIfEmptyAsync(Travel entity)
    {
        if (!entity.Code.IsNullOrWhiteSpace())
        {
            var duplicateCode = await _repository.GetAll()
                .AnyAsync(t => t.Id != entity.Id && t.Code == entity.Code);
            if (duplicateCode)
            {
                throw new UserFriendlyException(L("DuplicateCodeFound"));
            }

            return;
        }

        var numericCodes = await _repository.GetAll()
            .Where(t => t.Code != null && t.Code != "")
            .Select(t => t.Code)
            .ToListAsync();

        var maxCode = numericCodes
            .Select(c => int.TryParse(c, out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max();

        entity.Code = (maxCode + 1).ToString();
    }

    private static Travel MapToEntity(CreateOrEditTravelDto input, Travel entity)
    {
        entity.Code = input.Code;
        entity.EmployeeId = TravelParty.Normalize(input.EmployeeId);
        entity.ApplicantId = TravelParty.Normalize(input.ApplicantId);
        entity.TravelTypeId = input.TravelTypeId;
        entity.StartDate = input.StartDate;
        entity.EndDate = input.EndDate;
        entity.TravelPurpose = input.TravelPurpose;
        entity.Comments = input.Comments;

        return entity;
    }

    /// <summary>
    /// The legs and their cost lines for a new trip. TravelId and TravelDetailId are left unset on purpose --
    /// EF fills them in from the graph, and a client-supplied parent id here would be a way to attach a leg
    /// to somebody else's trip.
    /// </summary>
    private static List<TravelDetail> BuildDetails(CreateOrEditTravelDto input, int tenantId)
    {
        if (input.TravelDetails == null)
        {
            return new List<TravelDetail>();
        }

        return input.TravelDetails.Select(legInput =>
        {
            var leg = ApplyLeg(legInput, new TravelDetail { TenantId = tenantId });

            // Totalled by ITravelCostRollupService.ApplyToNewTravelAsync once the graph is built.
            leg.TravelDetailCosts = (legInput.TravelDetailCosts ?? new List<CreateOrEditTravelDetailCostDto>())
                .Select(cost => ApplyCost(cost, new TravelDetailCost { TenantId = tenantId }))
                .ToList();

            return leg;
        }).ToList();
    }

    /// <summary>The posted leg onto the entity. The parent id and the stored total are never taken from the client.</summary>
    private static TravelDetail ApplyLeg(CreateOrEditTravelDetailDto input, TravelDetail leg)
    {
        leg.DepartureId = input.DepartureId;
        leg.ArrivalId = input.ArrivalId;
        leg.DepartureDate = input.DepartureDate;
        leg.DepartureTime = input.DepartureTime;
        leg.ArrivalDate = input.ArrivalDate;
        leg.ArrivalTime = input.ArrivalTime;
        leg.HotelId = input.HotelId;
        leg.TravelAirlineId = input.TravelAirlineId;
        leg.NightStay = input.NightStay;
        leg.TotalNights = input.TotalNights;
        leg.PerDiemPayPercentage = input.PerDiemPayPercentage;
        leg.IsVisaRequired = input.IsVisaRequired;
        leg.VisaComments = input.VisaComments;
        leg.IsHotelRequired = input.IsHotelRequired;
        leg.HotelComments = input.HotelComments;
        leg.AnyOtherExpense = input.AnyOtherExpense;
        leg.OtherComments = input.OtherComments;
        leg.Comments = input.Comments;

        return leg;
    }

    /// <summary>The posted cost line onto the entity. The parent id is never taken from the client.</summary>
    private static TravelDetailCost ApplyCost(CreateOrEditTravelDetailCostDto input, TravelDetailCost cost)
    {
        cost.ExpenseTypeId = input.ExpenseTypeId;
        cost.CurrencyId = input.CurrencyId;
        cost.Amount = input.Amount;
        cost.Comments = input.Comments;

        return cost;
    }

    private static TravelDto ToDto(Travel entity)
    {
        return new TravelDto
        {
            Id = entity.Id,
            Code = entity.Code,
            EmployeeId = entity.EmployeeId,
            EmployeeCode = entity.Employee?.Code,
            EmployeeFullNameEn = entity.Employee != null
                ? $"{entity.Employee.FirstNameEn} {entity.Employee.LastNameEn}"
                : null,
            ApplicantId = entity.ApplicantId,
            ApplicantCode = entity.Applicant?.Code,
            ApplicantFullNameEn = entity.Applicant != null
                ? $"{entity.Applicant.FirstNameEn} {entity.Applicant.LastNameEn}"
                : null,
            TravelTypeId = entity.TravelTypeId,
            TravelTypeNameEn = entity.TravelType?.NameEn,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            TotalTravelCost = entity.TotalTravelCost,
            TravelPurpose = entity.TravelPurpose,
            Comments = entity.Comments,
            WorkflowStatus = entity.WorkflowStatus,
            WorkflowRequestId = entity.WorkflowRequestId
        };
    }

    private static CreateOrEditTravelDto ToCreateOrEditDto(Travel entity)
    {
        return new CreateOrEditTravelDto
        {
            Id = entity.Id,
            Code = entity.Code,
            EmployeeId = entity.EmployeeId,
            ApplicantId = entity.ApplicantId,
            TravelTypeId = entity.TravelTypeId,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            TravelPurpose = entity.TravelPurpose,
            Comments = entity.Comments
        };
    }
}
