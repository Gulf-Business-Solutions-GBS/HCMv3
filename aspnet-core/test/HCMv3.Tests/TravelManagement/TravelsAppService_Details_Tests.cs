using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.TravelManagement;
using HCMv3.TravelManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.TravelManagement;

/// <summary>
/// The Travel form as one screen (legacy Travel -> Travel Detail -> Travel Detail Cost): legs and cost lines
/// saved with the header, the automatic "PerDiem Expense" line, and the calculated per-diem fields.
/// </summary>
// ReSharper disable once InconsistentNaming
public class TravelsAppService_Details_Tests : TravelManagementAppServiceTestBase
{
    private int _employeeId;
    private int _travelTypeId;
    private int _fromId;
    private int _toId;
    private int _airFareId;

    private TravelsAppService CreateAppService() =>
        CreateService(() => new TravelsAppService(
            FakeRepository.For<Travel>(Context),
            new HCMv3.Tests.PerformanceManagement.FakeAdminTransactionSubmitter(),
            TravelCostRollupTestFactory.Create(Context),
            FakeRepository.For<HCMv3.Recruitment.Applicant>(Context),
            FakeRepository.For<TravelDetail>(Context),
            FakeRepository.For<TravelDetailCost>(Context),
            TravelPerDiemTestFactory.Create(Context)));

    /// <summary>An employee on a 40-a-night Kuwait -> Dubai rate, and an "Air Fare" expense type.</summary>
    private void Arrange(double rate = 40)
    {
        _employeeId = CreateEmployee();
        _travelTypeId = CreateTravelType();
        _fromId = CreateTravelDestination("Kuwait");
        _toId = CreateTravelDestination("Dubai");

        var groupId = CreateEmployeeGroup();
        var subGroupId = CreateEmployeeSubGroup(groupId);
        AssignEmployeeGroup(_employeeId, groupId, subGroupId);
        CreatePerDiemRate(_fromId, _toId, groupId, subGroupId, rate);

        var airFare = new ExpenseType { TenantId = AbpSession.TenantId ?? 1, NameEn = "Air Fare", NameAr = "Air Fare" };
        Context.ExpenseTypes.Add(airFare);
        Context.SaveChanges();
        _airFareId = airFare.Id;
    }

    private CreateOrEditTravelDetailDto Leg(int nights, params double[] airFares) => new CreateOrEditTravelDetailDto
    {
        DepartureId = _fromId,
        ArrivalId = _toId,
        DepartureDate = new DateTime(2024, 3, 1),
        ArrivalDate = new DateTime(2024, 3, 1).AddDays(nights),
        TotalNights = nights,
        TravelDetailCosts = airFares
            .Select(a => new CreateOrEditTravelDetailCostDto { ExpenseTypeId = _airFareId, Amount = a })
            .ToList()
    };

    private CreateOrEditTravelDto Trip(params CreateOrEditTravelDetailDto[] legs) => new CreateOrEditTravelDto
    {
        EmployeeId = _employeeId,
        TravelTypeId = _travelTypeId,
        StartDate = new DateTime(2024, 3, 1),
        EndDate = new DateTime(2024, 3, 10),
        TravelDetails = legs.ToList()
    };

    private async Task<CreateOrEditTravelDto> CreateAndLoadAsync(TravelsAppService service, CreateOrEditTravelDto trip)
    {
        await service.CreateOrEdit(trip);
        var id = Context.Travels.OrderByDescending(t => t.Id).First().Id;
        return (await service.GetTravelForEdit(new EntityDto(id))).Travel;
    }

    private int PerDiemExpenseTypeId => Context.ExpenseTypes.Single(e => e.NameEn == "PerDiem Expense").Id;

    [Fact]
    public async Task Should_Add_A_PerDiem_Expense_Line_To_Each_Leg_Of_A_New_Trip()
    {
        Arrange(40);
        var service = CreateAppService();

        await service.CreateOrEdit(Trip(Leg(3, 250)));

        var leg = Context.TravelDetails.Single();
        var costs = Context.TravelDetailCosts.Where(c => c.TravelDetailId == leg.Id).ToList();
        costs.Count.ShouldBe(2);
        costs.Single(c => c.ExpenseTypeId == PerDiemExpenseTypeId).Amount.ShouldBe(120);
    }

    [Fact]
    public async Task Should_Total_A_Leg_As_Its_Cost_Lines_Including_PerDiem_And_The_Trip_As_Its_Legs()
    {
        Arrange(40);
        var service = CreateAppService();

        await service.CreateOrEdit(Trip(Leg(3, 250), Leg(1, 100, 10.5)));

        var legs = Context.TravelDetails.OrderBy(d => d.Id).ToList();
        legs[0].TotalAmount.ShouldBe(370);      // 250 + 3 x 40
        legs[1].TotalAmount.ShouldBe(150.5);    // 100 + 10.5 + 1 x 40
        Context.Travels.Single().TotalTravelCost.ShouldBe(520.5);
    }

    [Fact]
    public async Task Should_Return_Legs_With_Costs_And_Calculated_PerDiem_For_Edit()
    {
        Arrange(40);
        var service = CreateAppService();

        var loaded = await CreateAndLoadAsync(service, Trip(Leg(3, 250)));

        loaded.TravelDetails.Count.ShouldBe(1);
        var leg = loaded.TravelDetails[0];
        leg.PerDiemRate.ShouldBe(40);
        leg.PerDiemAmount.ShouldBe(120);
        leg.TotalAmount.ShouldBe(370);
        leg.TravelDetailCosts.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Update_A_Leg_And_Its_Cost_Line_When_The_Trip_Is_Saved()
    {
        Arrange(40);
        var service = CreateAppService();
        var trip = await CreateAndLoadAsync(service, Trip(Leg(3, 250)));

        trip.TravelDetails[0].TotalNights = 5;
        trip.TravelDetails[0].TravelDetailCosts.Single(c => c.ExpenseTypeId == _airFareId).Amount = 300;
        await service.CreateOrEdit(trip);

        var leg = Context.TravelDetails.Single();
        leg.TotalNights.ShouldBe(5);
        // Legacy: the PerDiem Expense line is written once, for a new leg, and not touched again.
        leg.TotalAmount.ShouldBe(420);
        Context.Travels.Single().TotalTravelCost.ShouldBe(420);
    }

    [Fact]
    public async Task Should_Add_A_New_Leg_With_Its_PerDiem_Line_When_The_Trip_Is_Saved()
    {
        Arrange(40);
        var service = CreateAppService();
        var trip = await CreateAndLoadAsync(service, Trip(Leg(3, 250)));

        trip.TravelDetails.Add(Leg(2, 90));
        await service.CreateOrEdit(trip);

        Context.TravelDetails.Count().ShouldBe(2);
        var newLeg = Context.TravelDetails.OrderBy(d => d.Id).Last();
        newLeg.TravelId.ShouldBe(trip.Id.Value);
        newLeg.TotalAmount.ShouldBe(170);       // 90 + 2 x 40
        Context.Travels.Single().TotalTravelCost.ShouldBe(540);
    }

    [Fact]
    public async Task Should_Delete_A_Leg_And_Its_Cost_Lines_When_It_Is_Missing_From_The_Saved_Trip()
    {
        Arrange(40);
        var service = CreateAppService();
        var trip = await CreateAndLoadAsync(service, Trip(Leg(3, 250), Leg(1, 100)));
        var removedLegId = trip.TravelDetails[1].Id.Value;

        trip.TravelDetails.RemoveAt(1);
        await service.CreateOrEdit(trip);

        Context.TravelDetails.Count().ShouldBe(1);
        Context.TravelDetailCosts.Any(c => c.TravelDetailId == removedLegId).ShouldBeFalse();
        Context.Travels.Single().TotalTravelCost.ShouldBe(370);
    }

    [Fact]
    public async Task Should_Add_And_Delete_Cost_Lines_Of_An_Existing_Leg_When_The_Trip_Is_Saved()
    {
        Arrange(40);
        var service = CreateAppService();
        var trip = await CreateAndLoadAsync(service, Trip(Leg(3, 250)));

        var costs = trip.TravelDetails[0].TravelDetailCosts;
        costs.RemoveAll(c => c.ExpenseTypeId == _airFareId);
        costs.Add(new CreateOrEditTravelDetailCostDto { ExpenseTypeId = _airFareId, Amount = 75.25 });
        await service.CreateOrEdit(trip);

        var leg = Context.TravelDetails.Single();
        Context.TravelDetailCosts.Count(c => c.TravelDetailId == leg.Id).ShouldBe(2);
        leg.TotalAmount.ShouldBe(195.25);       // 75.25 + 3 x 40
    }

    [Fact]
    public async Task Should_Leave_Legs_Alone_When_The_Trip_Is_Saved_Without_A_Leg_List()
    {
        Arrange(40);
        var service = CreateAppService();
        var trip = await CreateAndLoadAsync(service, Trip(Leg(3, 250)));

        trip.TravelDetails = null;
        trip.Comments = "Header only";
        await service.CreateOrEdit(trip);

        Context.TravelDetails.Count().ShouldBe(1);
        Context.Travels.Single().TotalTravelCost.ShouldBe(370);
    }

    [Fact]
    public async Task Should_Refuse_A_Leg_Id_That_Belongs_To_Another_Trip()
    {
        Arrange(40);
        var service = CreateAppService();
        var first = await CreateAndLoadAsync(service, Trip(Leg(3, 250)));
        var second = await CreateAndLoadAsync(service, Trip(Leg(1, 100)));

        second.TravelDetails[0].Id = first.TravelDetails[0].Id;

        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(second));
    }

    [Fact]
    public async Task Should_Refuse_A_Cost_Line_Id_That_Belongs_To_Another_Leg()
    {
        Arrange(40);
        var service = CreateAppService();
        var trip = await CreateAndLoadAsync(service, Trip(Leg(3, 250), Leg(1, 100)));

        trip.TravelDetails[1].TravelDetailCosts[0].Id = trip.TravelDetails[0].TravelDetailCosts[0].Id;

        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(trip));
    }

    [Fact]
    public async Task Should_Throw_When_A_Leg_Arrives_Before_It_Departs()
    {
        Arrange(40);
        var service = CreateAppService();
        var leg = Leg(1);
        leg.ArrivalDate = leg.DepartureDate.AddDays(-1);

        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(Trip(leg)));
    }

    [Fact]
    public async Task Should_Delete_Legs_And_Cost_Lines_With_The_Trip()
    {
        Arrange(40);
        var service = CreateAppService();
        var trip = await CreateAndLoadAsync(service, Trip(Leg(3, 250)));

        await service.Delete(new EntityDto(trip.Id.Value));

        Context.Travels.Count().ShouldBe(0);
        Context.TravelDetails.Count().ShouldBe(0);
        Context.TravelDetailCosts.Count().ShouldBe(0);
    }

    [Fact]
    public async Task Should_Calculate_PerDiem_For_An_Unsaved_Leg()
    {
        Arrange(40);
        var service = CreateAppService();

        var output = await service.CalculatePerDiem(new CalculateTravelPerDiemInput
        {
            EmployeeId = _employeeId,
            DepartureId = _fromId,
            ArrivalId = _toId,
            DepartureDate = new DateTime(2024, 3, 1),
            TotalNights = 4,
            PerDiemPayPercentage = 50
        });

        output.PerDiemRate.ShouldBe(40);
        output.PerDiemAmount.ShouldBe(160);
        output.PerDiemPayAmount.ShouldBe(80);
    }

    [Fact]
    public async Task Should_Calculate_No_PerDiem_For_An_Applicant_Leg()
    {
        Arrange(40);
        var service = CreateAppService();

        var output = await service.CalculatePerDiem(new CalculateTravelPerDiemInput
        {
            EmployeeId = null,
            DepartureId = _fromId,
            ArrivalId = _toId,
            DepartureDate = new DateTime(2024, 3, 1),
            TotalNights = 4
        });

        output.PerDiemRate.ShouldBe(0);
        output.PerDiemAmount.ShouldBe(0);
    }
}
