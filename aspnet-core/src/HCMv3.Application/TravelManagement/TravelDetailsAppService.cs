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
using HCMv3.TravelManagement.Dto;
using HCMv3.Workflow;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HCMv3.TravelManagement;

/// <summary>
/// Application service for <see cref="TravelDetail"/>, the aggregated child of <see cref="Travel"/> (ported
/// from legacy XAF <c>HCM10.Module.BusinessObjects.TravelManagement.TravelDetail</c>). Legacy
/// <c>PerformValidation</c> parity ported here: ArrivalDate must not be earlier than DepartureDate. Delete is
/// blocked when child <see cref="TravelDetailCost"/> rows exist (legacy <c>OnDeleting</c> parity). Legacy's
/// non-persistent <c>PerDiemRate</c>/<c>PerDiemAmount</c> are calculated by <see cref="ITravelPerDiemService"/>
/// and returned with every leg; a new leg gets its "PerDiem Expense" cost line (legacy
/// <c>SavePerDiemAmount()</c>). Create,
/// update and delete re-sum the trip's TotalTravelCost through <see cref="ITravelCostRollupService"/>
/// (legacy <c>TravelDetail.UpdateTotalAmount</c>).
/// </summary>
[AbpAuthorize(AppPermissions.Pages_TravelManagement_TravelDetails)]
public class TravelDetailsAppService : HCMv3AppServiceBase, ITravelDetailsAppService
{
    private readonly IRepository<TravelDetail> _repository;
    private readonly IRepository<TravelDetailCost> _travelDetailCostRepository;
    private readonly IRepository<Travel> _travelRepository;
    private readonly ITravelCostRollupService _costRollupService;
    private readonly ITravelPerDiemService _perDiemService;

    public TravelDetailsAppService(
        IRepository<TravelDetail> repository,
        IRepository<TravelDetailCost> travelDetailCostRepository,
        IRepository<Travel> travelRepository,
        ITravelCostRollupService costRollupService,
        ITravelPerDiemService perDiemService)
    {
        _repository = repository;
        _travelDetailCostRepository = travelDetailCostRepository;
        _travelRepository = travelRepository;
        _costRollupService = costRollupService;
        _perDiemService = perDiemService;
    }

    /// <summary>
    /// The legs, scoped to trips the caller can see.
    ///
    /// <para>
    /// That semi-join against the Travel query is what makes a leg hide with its trip. <c>TravelDetail</c>
    /// deliberately carries no <c>WorkflowStatus</c> of its own -- it is not a request, it hangs off one --
    /// so the <c>ApprovedOnly</c> filter never touches it directly. It applies to <see cref="Travel"/>, and
    /// asking only for legs of a visible trip is what carries that decision down. Without it, the itinerary
    /// of a trip nobody has approved yet would be listed here in full.
    /// </para>
    /// <para>
    /// The filter is then disabled for the travel desk's own drill-down, exactly as on the Travel register
    /// above: this screen owns the transaction, so an in-flight trip's legs are its business. Every other
    /// caller keeps the filter and gets neither the header nor the legs.
    /// </para>
    /// </summary>
    [HttpPost]
    public async Task<PagedResultDto<TravelDetailDto>> GetAll(GetAllTravelDetailsInput input)
    {
        input.Normalize();

        using (CurrentUnitOfWork.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            var visibleTravelIds = _travelRepository.GetAll().Select(t => t.Id);

            var query = _repository.GetAll()
                .Include(d => d.Departure)
                .Include(d => d.Arrival)
                .Include(d => d.Hotel)
                .Include(d => d.TravelAirline)
                .Where(d => visibleTravelIds.Contains(d.TravelId))
                .WhereIf(input.TravelId.HasValue, d => d.TravelId == input.TravelId);

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderBy(input.Sorting)
                .PageBy(input)
                .ToListAsync();

            var travelIds = items.Select(i => i.TravelId).Distinct().ToList();
            var travellers = await _travelRepository.GetAll()
                .Where(t => travelIds.Contains(t.Id))
                .Select(t => new { t.Id, t.EmployeeId })
                .ToListAsync();

            var dtos = new List<TravelDetailDto>();
            foreach (var item in items)
            {
                var employeeId = travellers.FirstOrDefault(t => t.Id == item.TravelId)?.EmployeeId;
                var rate = await _perDiemService.GetRateAsync(
                    employeeId, item.DepartureId, item.ArrivalId, item.DepartureDate);

                var dto = ToDto(item);
                dto.PerDiemRate = rate;
                dto.PerDiemAmount = TravelPerDiemFormula.PerDiemAmount(employeeId.HasValue, item.TotalNights, rate);
                dtos.Add(dto);
            }

            return new PagedResultDto<TravelDetailDto>(totalCount, dtos);
        }
    }

    public async Task<GetTravelDetailForEditOutput> GetTravelDetailForEdit(EntityDto input)
    {
        var entity = await _repository.GetAsync(input.Id);

        return new GetTravelDetailForEditOutput
        {
            TravelDetail = ToCreateOrEditDto(entity)
        };
    }

    public async Task CreateOrEdit(CreateOrEditTravelDetailDto input)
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

    [AbpAuthorize(AppPermissions.Pages_TravelManagement_TravelDetails_Create)]
    protected virtual async Task CreateAsync(CreateOrEditTravelDetailDto input)
    {
        var entity = MapToEntity(input, new TravelDetail());
        entity.TenantId = AbpSession.TenantId ?? 0;

        ValidateDates(entity);

        await _repository.InsertAsync(entity);
        await CurrentUnitOfWork.SaveChangesAsync();

        // Legacy TravelDetail.SavePerDiemAmount (TravelDetail.cs lines 280-320): a new leg gets a "PerDiem
        // Expense" cost line of TotalNights x rate. It is not touched again when the leg is edited.
        var perDiemLine = await _perDiemService.BuildPerDiemCostLineAsync(
            await GetTravellerEmployeeIdAsync(entity.TravelId), entity, entity.TenantId);
        if (perDiemLine != null)
        {
            perDiemLine.TravelDetailId = entity.Id;
            await _travelDetailCostRepository.InsertAsync(perDiemLine);
            await CurrentUnitOfWork.SaveChangesAsync();
        }

        // Leg = rounded sum of its cost lines, then the trip re-sums its legs, this one included (legacy
        // TravelDetail.cs lines 227, 262-279 and TravelDetailCost.cs lines 111-133).
        await _costRollupService.RecalculateTravelDetailTotalAsync(entity.Id);
        await _costRollupService.RecalculateTravelTotalAsync(entity.TravelId);
    }

    [AbpAuthorize(AppPermissions.Pages_TravelManagement_TravelDetails_Edit)]
    protected virtual async Task UpdateAsync(CreateOrEditTravelDetailDto input)
    {
        var entity = await _repository.GetAsync(input.Id.Value);
        entity = MapToEntity(input, entity);

        ValidateDates(entity);

        await _repository.UpdateAsync(entity);

        // Legacy TravelDetail.cs lines 227, 262-279. Only the trip the leg belongs to NOW is re-summed: if
        // the leg was moved to another trip, the old trip keeps its old total, exactly as in legacy.
        await CurrentUnitOfWork.SaveChangesAsync();
        await _costRollupService.RecalculateTravelTotalAsync(entity.TravelId);
    }

    /// <summary>
    /// Legacy <c>OnDeleting</c> parity: block delete while child <see cref="TravelDetailCost"/> rows exist.
    /// </summary>
    [AbpAuthorize(AppPermissions.Pages_TravelManagement_TravelDetails_Delete)]
    public async Task Delete(EntityDto input)
    {
        var hasCosts = await _travelDetailCostRepository.GetAll()
            .AnyAsync(c => c.TravelDetailId == input.Id);
        if (hasCosts)
        {
            throw new UserFriendlyException(L("DeleteTravelDetailCostsFirst"));
        }

        var travelId = await _repository.GetAll()
            .Where(d => d.Id == input.Id)
            .Select(d => (int?)d.TravelId)
            .FirstOrDefaultAsync();

        await _repository.DeleteAsync(input.Id);

        // Legacy TravelDetail.OnDeleting -> UpdateTotalAmount(this.Oid) (TravelDetail.cs lines 260, 268):
        // the trip total without this leg.
        if (travelId.HasValue)
        {
            await CurrentUnitOfWork.SaveChangesAsync();
            await _costRollupService.RecalculateTravelTotalAsync(travelId.Value);
        }
    }

    /// <summary>
    /// Legacy <c>TravelDetail.PerDiemRate</c>/<c>PerDiemAmount</c> for a saved leg. Both are 0 for an
    /// applicant's trip: per diem is priced by the traveller's employee group and sub-group, and an applicant
    /// has none.
    /// </summary>
    public async Task<CalculateExpectedPerDiemOutput> CalculateExpectedPerDiemAsync(CalculateExpectedPerDiemInput input)
    {
        var detail = await _repository.GetAsync(input.TravelDetailId);
        var employeeId = await GetTravellerEmployeeIdAsync(detail.TravelId);

        var rate = await _perDiemService.GetRateAsync(
            employeeId, detail.DepartureId, detail.ArrivalId, detail.DepartureDate);

        // Same arithmetic the payroll rule uses (TravelPerDiemPayWageTypeCalculator), so the two cannot drift.
        var amount = TravelPerDiemFormula.PerDiemAmount(employeeId.HasValue, detail.TotalNights, rate);

        return new CalculateExpectedPerDiemOutput
        {
            PerDiemRate = rate,
            PerDiemAmount = amount,
            PerDiemPayPercentage = detail.PerDiemPayPercentage,

            // Legacy payroll GetTravelPerDiemPay: (PerDiemAmount * PerDiemPayPercentage) / 100, not rounded again.
            PerDiemPayAmount = TravelPerDiemFormula.PerDiemPayAmount(amount, detail.PerDiemPayPercentage)
        };
    }

    /// <summary>The employee the trip belongs to; null for an applicant's trip. Reads in-flight trips too.</summary>
    private async Task<int?> GetTravellerEmployeeIdAsync(int travelId)
    {
        using (CurrentUnitOfWork.DisableFilter(HCMv3DataFilters.ApprovedOnly))
        {
            return await _travelRepository.GetAll()
                .Where(t => t.Id == travelId)
                .Select(t => t.EmployeeId)
                .FirstOrDefaultAsync();
        }
    }

    /// <summary>
    /// Legacy <c>PerformValidation</c>: arrival not before departure, and "Per Diem Pay (%) should between 0
    /// and 100".
    /// </summary>
    private void ValidateDates(TravelDetail entity)
    {
        if (entity.ArrivalDate.Date < entity.DepartureDate.Date)
        {
            throw new UserFriendlyException(L("ArrivalDateCannotBeEarlierThanDepartureDate"));
        }

        if (entity.PerDiemPayPercentage < 0 || entity.PerDiemPayPercentage > 100)
        {
            throw new UserFriendlyException(L("PerDiemPayPercentageMustBeBetween0And100"));
        }
    }

    private static TravelDetail MapToEntity(CreateOrEditTravelDetailDto input, TravelDetail entity)
    {
        entity.TravelId = input.TravelId;
        entity.DepartureId = input.DepartureId;
        entity.ArrivalId = input.ArrivalId;
        entity.DepartureDate = input.DepartureDate;
        entity.DepartureTime = input.DepartureTime;
        entity.ArrivalDate = input.ArrivalDate;
        entity.ArrivalTime = input.ArrivalTime;
        entity.PerDiemPayPercentage = input.PerDiemPayPercentage;
        entity.HotelId = input.HotelId;
        entity.TravelAirlineId = input.TravelAirlineId;
        entity.NightStay = input.NightStay;
        entity.TotalNights = input.TotalNights;
        entity.IsVisaRequired = input.IsVisaRequired;
        entity.VisaComments = input.VisaComments;
        entity.IsHotelRequired = input.IsHotelRequired;
        entity.HotelComments = input.HotelComments;
        entity.AnyOtherExpense = input.AnyOtherExpense;
        entity.OtherComments = input.OtherComments;
        entity.Comments = input.Comments;

        return entity;
    }

    private static TravelDetailDto ToDto(TravelDetail entity)
    {
        return new TravelDetailDto
        {
            Id = entity.Id,
            TravelId = entity.TravelId,
            DepartureId = entity.DepartureId,
            DepartureNameEn = entity.Departure?.NameEn,
            ArrivalId = entity.ArrivalId,
            ArrivalNameEn = entity.Arrival?.NameEn,
            DepartureDate = entity.DepartureDate,
            DepartureTime = entity.DepartureTime,
            ArrivalDate = entity.ArrivalDate,
            ArrivalTime = entity.ArrivalTime,
            HotelId = entity.HotelId,
            HotelNameEn = entity.Hotel?.NameEn,
            TravelAirlineId = entity.TravelAirlineId,
            TravelAirlineNameEn = entity.TravelAirline?.NameEn,
            NightStay = entity.NightStay,
            TotalNights = entity.TotalNights,
            TotalAmount = entity.TotalAmount,
            PerDiemPayPercentage = entity.PerDiemPayPercentage,
            IsVisaRequired = entity.IsVisaRequired,
            VisaComments = entity.VisaComments,
            IsHotelRequired = entity.IsHotelRequired,
            HotelComments = entity.HotelComments,
            AnyOtherExpense = entity.AnyOtherExpense,
            OtherComments = entity.OtherComments,
            Comments = entity.Comments
        };
    }

    private static CreateOrEditTravelDetailDto ToCreateOrEditDto(TravelDetail entity)
    {
        return new CreateOrEditTravelDetailDto
        {
            Id = entity.Id,
            TravelId = entity.TravelId,
            DepartureId = entity.DepartureId,
            ArrivalId = entity.ArrivalId,
            DepartureDate = entity.DepartureDate,
            DepartureTime = entity.DepartureTime,
            ArrivalDate = entity.ArrivalDate,
            ArrivalTime = entity.ArrivalTime,
            HotelId = entity.HotelId,
            TravelAirlineId = entity.TravelAirlineId,
            NightStay = entity.NightStay,
            TotalNights = entity.TotalNights,
            PerDiemPayPercentage = entity.PerDiemPayPercentage,
            IsVisaRequired = entity.IsVisaRequired,
            VisaComments = entity.VisaComments,
            IsHotelRequired = entity.IsHotelRequired,
            HotelComments = entity.HotelComments,
            AnyOtherExpense = entity.AnyOtherExpense,
            OtherComments = entity.OtherComments,
            Comments = entity.Comments,
            // Read-only for the form: the rounded sum of the leg's cost lines.
            TotalAmount = entity.TotalAmount
        };
    }
}
