using System;
using System.Linq;
using System.Threading.Tasks;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.PayrollLock;
using HCMv3.PayrollManagement.Services;
using HCMv3.PersonnelAdministration;
using NSubstitute;
using Shouldly;
using Xunit;
using static HCMv3.Tests.PayrollManagement.PayrollEngineFakes;

namespace HCMv3.Tests.PayrollManagement;

/// <summary>
/// <see cref="AdvanceLeavePaidReset"/> -- legacy <c>uscSalaryRegisterDelete.ascx.cs</c> lines 831-878.
/// </summary>
// ReSharper disable once InconsistentNaming
public class AdvanceLeavePaidReset_Tests
{
    private const int EmployeeId = 7;
    private static readonly DateTime PaymentDate = new DateTime(2025, 1, 20);

    private static EmployeeAbsence Leave(
        int employeeId = EmployeeId,
        LeavePaymentType paymentType = LeavePaymentType.PayInAdvance,
        DateTime? paymentDate = null,
        bool advanceLeavePaid = true)
    {
        return new EmployeeAbsence
        {
            Id = 1,
            TenantId = 1,
            EmployeeId = employeeId,
            LeavePaymentType = paymentType,
            PaymentDate = paymentDate ?? PaymentDate,
            AdvanceLeavePaid = advanceLeavePaid
        };
    }

    private static Task<int> Reset(
        EmployeeAbsence leave,
        PayrollRunType runType = PayrollRunType.OffCycle,
        string reason = PayrollOffCycleReasons.AdvanceLeave,
        IPayrollRetroTrigger retroTrigger = null)
    {
        return AdvanceLeavePaidReset.ResetForDeletedRegisterAsync(
            Repo(leave), retroTrigger, EmployeeId, runType, reason, PaymentDate);
    }

    [Fact]
    public async Task Should_Clear_AdvanceLeavePaid_For_The_Matching_Leave()
    {
        var leave = Leave();

        (await Reset(leave)).ShouldBe(1);

        leave.AdvanceLeavePaid.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Clear_The_Flag_Through_The_Writer_When_One_Is_Given()
    {
        var leave = Leave();
        var writer = Substitute.For<IAdvanceLeavePaidFlagWriter>();
        writer.ClearAdvanceLeavePaidAsync(Arg.Any<System.Collections.Generic.IReadOnlyCollection<int>>()).Returns(1);

        var count = await AdvanceLeavePaidReset.ResetForDeletedRegisterAsync(
            Repo(leave), null, EmployeeId, PayrollRunType.OffCycle, PayrollOffCycleReasons.AdvanceLeave, PaymentDate, writer);

        count.ShouldBe(1);
        await writer.Received(1).ClearAdvanceLeavePaidAsync(
            Arg.Is<System.Collections.Generic.IReadOnlyCollection<int>>(ids => ids.Count == 1 && ids.Contains(leave.Id)));
        // The tracked entity is left alone, so no business-rule hook or payroll-lock guard fires.
        leave.AdvanceLeavePaid.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Not_Call_The_Writer_For_An_End_Of_Service_Register()
    {
        var writer = Substitute.For<IAdvanceLeavePaidFlagWriter>();

        await AdvanceLeavePaidReset.ResetForDeletedRegisterAsync(
            Repo(Leave()), null, EmployeeId, PayrollRunType.OffCycle, PayrollOffCycleReasons.EndOfService, PaymentDate, writer);

        await writer.DidNotReceive().ClearAdvanceLeavePaidAsync(Arg.Any<System.Collections.Generic.IReadOnlyCollection<int>>());
    }

    [Fact]
    public async Task Should_Mark_The_Reverted_Leave_StopRetroEffect()
    {
        var leave = Leave();
        var retroTrigger = Substitute.For<IPayrollRetroTrigger>();

        await Reset(leave, retroTrigger: retroTrigger);

        retroTrigger.Received(1).MarkStopRetroEffect(leave);
    }

    [Fact]
    public async Task Should_Do_Nothing_For_A_Regular_Register()
    {
        var leave = Leave();

        (await Reset(leave, runType: PayrollRunType.Regular)).ShouldBe(0);

        leave.AdvanceLeavePaid.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Do_Nothing_For_An_End_Of_Service_Register()
    {
        var leave = Leave();

        (await Reset(leave, reason: PayrollOffCycleReasons.EndOfService)).ShouldBe(0);

        leave.AdvanceLeavePaid.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Do_Nothing_For_A_Register_Without_A_Reason()
    {
        // Legacy line 832: PayrollReasonType != null.
        var leave = Leave();

        (await Reset(leave, reason: null)).ShouldBe(0);

        leave.AdvanceLeavePaid.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Ignore_A_Leave_Paid_On_Another_Date()
    {
        var leave = Leave(paymentDate: PaymentDate.AddDays(1));

        (await Reset(leave)).ShouldBe(0);
    }

    [Fact]
    public async Task Should_Ignore_A_Leave_That_Is_Not_Pay_In_Advance()
    {
        var leave = Leave(paymentType: LeavePaymentType.PayWithPayroll);

        (await Reset(leave)).ShouldBe(0);
    }

    [Fact]
    public async Task Should_Ignore_Another_Employees_Leave()
    {
        var leave = Leave(employeeId: EmployeeId + 1);

        (await Reset(leave)).ShouldBe(0);

        leave.AdvanceLeavePaid.ShouldBeTrue();
    }

    // ---- DeleteAdvanceRecoveryForDeletedRegisterAsync: legacy uscSalaryRegisterDelete.ascx.cs lines 837-851 ----

    private static EmployeePayment Payment(
        int id,
        string wageCode = "2005",
        int employeeId = EmployeeId,
        DateTime? offCyclePaymentDate = null)
    {
        return new EmployeePayment
        {
            Id = id,
            TenantId = 1,
            EmployeeId = employeeId,
            WageType = new WageType { Id = 100 + id, Code = wageCode },
            Amount = 10,
            PaymentDate = new DateTime(2025, 1, 1),
            OffCyclePaymentDate = offCyclePaymentDate ?? PaymentDate
        };
    }

    private static Task<int> DeleteRecovery(
        Abp.Domain.Repositories.IRepository<EmployeePayment> repository,
        PayrollRunType runType = PayrollRunType.OffCycle,
        string reason = PayrollOffCycleReasons.AdvanceLeave)
    {
        return AdvanceLeavePaidReset.DeleteAdvanceRecoveryForDeletedRegisterAsync(
            repository, EmployeeId, runType, reason, PaymentDate);
    }

    [Fact]
    public async Task Should_Delete_The_2005_Rows_Of_The_Deleted_OffCycle()
    {
        var aug = Payment(1);
        var sep = Payment(2);
        var repository = Repo(aug, sep);

        (await DeleteRecovery(repository)).ShouldBe(2);

        await repository.Received(1).DeleteAsync(aug);
        await repository.Received(1).DeleteAsync(sep);
    }

    [Fact]
    public async Task Should_Not_Delete_Other_Wage_Codes()
    {
        var loan = Payment(1, wageCode: "2001");
        var repository = Repo(loan);

        (await DeleteRecovery(repository)).ShouldBe(0);

        await repository.DidNotReceiveWithAnyArgs().DeleteAsync(default(EmployeePayment));
    }

    [Fact]
    public async Task Should_Not_Delete_2005_Rows_Of_Another_OffCycle_Payment_Date()
    {
        var other = Payment(1, offCyclePaymentDate: PaymentDate.AddMonths(-1));
        var repository = Repo(other);

        (await DeleteRecovery(repository)).ShouldBe(0);
    }

    [Fact]
    public async Task Should_Not_Delete_Another_Employees_2005_Rows()
    {
        var other = Payment(1, employeeId: EmployeeId + 1);
        var repository = Repo(other);

        (await DeleteRecovery(repository)).ShouldBe(0);
    }

    [Fact]
    public async Task Should_Not_Delete_2005_Rows_For_An_End_Of_Service_Register()
    {
        var row = Payment(1);
        var repository = Repo(row);

        (await DeleteRecovery(repository, reason: PayrollOffCycleReasons.EndOfService)).ShouldBe(0);
    }

    [Fact]
    public async Task Should_Not_Delete_2005_Rows_For_A_Regular_Register()
    {
        var row = Payment(1);
        var repository = Repo(row);

        (await DeleteRecovery(repository, runType: PayrollRunType.Regular)).ShouldBe(0);
    }
}
