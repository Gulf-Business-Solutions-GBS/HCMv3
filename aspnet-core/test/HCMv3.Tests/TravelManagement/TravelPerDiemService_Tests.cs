using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HCMv3.TravelManagement;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.TravelManagement;

/// <summary>
/// Legacy <c>HCM10.Module/BusinessObjects/TravelManagement/TravelDetail.cs</c>: <c>PerDiemRate</c> (lines
/// 107-132), <c>PerDiemAmount</c> (lines 135-143) and <c>SavePerDiemAmount</c> (lines 280-320).
/// </summary>
// ReSharper disable once InconsistentNaming
public class TravelPerDiemService_Tests : TravelManagementAppServiceTestBase
{
    private readonly DateTime _departure = new DateTime(2024, 3, 1);

    private (int employeeId, int fromId, int toId, int groupId, int subGroupId) Arrange(double rate = 40)
    {
        var employeeId = CreateEmployee();
        var fromId = CreateTravelDestination("Kuwait");
        var toId = CreateTravelDestination("Dubai");
        var groupId = CreateEmployeeGroup();
        var subGroupId = CreateEmployeeSubGroup(groupId);
        CreatePerDiemRate(fromId, toId, groupId, subGroupId, rate);
        return (employeeId, fromId, toId, groupId, subGroupId);
    }

    [Fact]
    public async Task Should_Find_Rate_By_Route_And_The_Group_Of_The_Assignment_Covering_Departure()
    {
        var (employeeId, fromId, toId, groupId, subGroupId) = Arrange(40);
        AssignEmployeeGroup(employeeId, groupId, subGroupId);

        var rate = await TravelPerDiemTestFactory.Create(Context).GetRateAsync(employeeId, fromId, toId, _departure);

        rate.ShouldBe(40);
    }

    [Fact]
    public async Task Should_Use_The_Assignment_In_Effect_On_The_Departure_Date()
    {
        var (employeeId, fromId, toId, groupId, subGroupId) = Arrange(40);
        var laterSubGroupId = CreateEmployeeSubGroup(groupId);
        CreatePerDiemRate(fromId, toId, groupId, laterSubGroupId, 75);

        AssignEmployeeGroup(employeeId, groupId, subGroupId, new DateTime(2020, 1, 1), new DateTime(2024, 2, 29));
        AssignEmployeeGroup(employeeId, groupId, laterSubGroupId, new DateTime(2024, 3, 1), new DateTime(9999, 12, 31));

        var service = TravelPerDiemTestFactory.Create(Context);

        (await service.GetRateAsync(employeeId, fromId, toId, new DateTime(2024, 2, 10))).ShouldBe(40);
        (await service.GetRateAsync(employeeId, fromId, toId, new DateTime(2024, 3, 1))).ShouldBe(75);
    }

    [Fact]
    public async Task Should_Return_Zero_Rate_For_An_Applicant_Trip()
    {
        var (_, fromId, toId, _, _) = Arrange(40);

        var rate = await TravelPerDiemTestFactory.Create(Context).GetRateAsync(null, fromId, toId, _departure);

        rate.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Return_Zero_Rate_When_No_Assignment_Covers_The_Departure_Date()
    {
        var (employeeId, fromId, toId, groupId, subGroupId) = Arrange(40);
        AssignEmployeeGroup(employeeId, groupId, subGroupId, new DateTime(2025, 1, 1), new DateTime(2025, 12, 31));

        var rate = await TravelPerDiemTestFactory.Create(Context).GetRateAsync(employeeId, fromId, toId, _departure);

        rate.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Return_Zero_Rate_When_The_Route_Has_No_Rate_Row()
    {
        var (employeeId, fromId, toId, groupId, subGroupId) = Arrange(40);
        AssignEmployeeGroup(employeeId, groupId, subGroupId);

        // The rate is From -> To; the return direction has no row of its own.
        var rate = await TravelPerDiemTestFactory.Create(Context).GetRateAsync(employeeId, toId, fromId, _departure);

        rate.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Create_The_PerDiem_Expense_Type_Once()
    {
        var service = TravelPerDiemTestFactory.Create(Context);

        var first = await service.GetOrCreatePerDiemExpenseTypeIdAsync(1);
        var second = await service.GetOrCreatePerDiemExpenseTypeIdAsync(1);

        second.ShouldBe(first);
        var expenseType = Context.ExpenseTypes.Single();
        expenseType.NameEn.ShouldBe("PerDiem Expense");
        expenseType.NameAr.ShouldBe("PerDiem Expense");
        expenseType.Code.ShouldBe("1");
    }

    [Fact]
    public async Task Should_Build_A_PerDiem_Cost_Line_Of_Nights_Times_Rate_Rounded_To_3_Decimals()
    {
        var (employeeId, fromId, toId, groupId, subGroupId) = Arrange(33.3335);
        AssignEmployeeGroup(employeeId, groupId, subGroupId);
        var leg = new TravelDetail { DepartureId = fromId, ArrivalId = toId, DepartureDate = _departure, TotalNights = 3 };

        var line = await TravelPerDiemTestFactory.Create(Context).BuildPerDiemCostLineAsync(employeeId, leg, 1);

        line.ShouldNotBeNull();
        line.Amount.ShouldBe(Math.Round(3 * 33.3335, 3));
        line.ExpenseTypeId.ShouldBe(Context.ExpenseTypes.Single(e => e.NameEn == "PerDiem Expense").Id);
    }

    [Fact]
    public async Task Should_Not_Add_A_Second_PerDiem_Line_To_A_Leg_That_Has_One()
    {
        var (employeeId, fromId, toId, groupId, subGroupId) = Arrange(40);
        AssignEmployeeGroup(employeeId, groupId, subGroupId);
        var service = TravelPerDiemTestFactory.Create(Context);
        var leg = new TravelDetail { DepartureId = fromId, ArrivalId = toId, DepartureDate = _departure, TotalNights = 2 };

        await service.AddPerDiemCostLinesAsync(employeeId, new List<TravelDetail> { leg }, 1);
        await service.AddPerDiemCostLinesAsync(employeeId, new List<TravelDetail> { leg }, 1);

        leg.TravelDetailCosts.Count.ShouldBe(1);
        leg.TravelDetailCosts.Single().Amount.ShouldBe(80);
    }

    [Fact]
    public async Task Should_Add_A_Zero_PerDiem_Line_For_An_Applicant_Leg()
    {
        var (_, fromId, toId, _, _) = Arrange(40);
        var leg = new TravelDetail { DepartureId = fromId, ArrivalId = toId, DepartureDate = _departure, TotalNights = 2 };

        await TravelPerDiemTestFactory.Create(Context).AddPerDiemCostLinesAsync(null, new List<TravelDetail> { leg }, 1);

        leg.TravelDetailCosts.Single().Amount.ShouldBe(0);
    }
}
