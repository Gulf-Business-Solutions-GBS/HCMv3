using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Runtime.Validation;
using Abp.UI;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Dto;
using Newtonsoft.Json;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

/// <summary>
/// The pay-in and off-cycle payment dates reach <see cref="IPayrollEngineAppService.RunPayrollEngine"/> as plain
/// "dd/MM/yyyy" text, as legacy's screen passed them to its engine, so the day queued is exactly the day the screen
/// showed whatever time zone the server runs in. A DateTime instead arrived converted to the server's zone, and on
/// a server behind the browser 31/12 became 30/12 and the regular run was refused as "not current".
/// </summary>
// ReSharper disable once InconsistentNaming
public class PayrollEngineAppService_RunPayrollEngine_Tests : AppTestBase
{
    private const string Area = "Default Payroll Area";

    public PayrollEngineAppService_RunPayrollEngine_Tests()
    {
        LoginAsDefaultTenantAdmin();
    }

    [Fact]
    public async Task Should_Queue_The_Pay_In_Date_As_The_Exact_Day_Written()
    {
        await RunAsync(new RunPayrollEngineInput { PayInDate = "31/12/2026", PayrollAreaName = Area });

        var queued = QueuedPayrollJobs().Last().PayInDate;
        queued.ShouldBe(new DateTime(2026, 12, 31));
        queued.TimeOfDay.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public async Task Should_Queue_The_Off_Cycle_Payment_Date_As_The_Exact_Day_Written()
    {
        await RunAsync(new RunPayrollEngineInput
        {
            PayrollRunType = PayrollRunType.OffCycle,
            PayInDate = "31/01/2027",
            OffCyclePaymentDate = "05/01/2027",
            OffCycleReason = "End Of Service",
            EmployeeCodes = "1001",
            PayrollAreaName = Area
        });

        QueuedPayrollJobs().Last().OffCyclePaymentDate.ShouldBe(new DateTime(2027, 1, 5));
    }

    [Fact]
    public async Task Should_Queue_No_Off_Cycle_Payment_Date_When_None_Is_Given()
    {
        await RunAsync(new RunPayrollEngineInput { PayInDate = "31/12/2026", PayrollAreaName = Area });

        QueuedPayrollJobs().Last().OffCyclePaymentDate.ShouldBe(default(DateTime));
    }

    [Theory]
    [InlineData("2026-12-31")]
    [InlineData("12/31/2026")]
    [InlineData("31/13/2026")]
    public async Task Should_Refuse_A_Pay_In_Date_That_Is_Not_Day_Month_Year(string payInDate)
    {
        await Should.ThrowAsync<UserFriendlyException>(() =>
            RunAsync(new RunPayrollEngineInput { PayInDate = payInDate, PayrollAreaName = Area }));

        QueuedPayrollJobs().ShouldBeEmpty();
    }

    /// <summary>Blank, or a full date-time with a zone (what the old DateTime field sent), fails input validation.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("2026-12-31T00:00:00.000+05:30")]
    public async Task Should_Reject_A_Blank_Or_Date_Time_Pay_In_Date_As_Invalid_Input(string payInDate)
    {
        await Should.ThrowAsync<AbpValidationException>(() =>
            RunAsync(new RunPayrollEngineInput { PayInDate = payInDate, PayrollAreaName = Area }));

        QueuedPayrollJobs().ShouldBeEmpty();
    }

    private Task RunAsync(RunPayrollEngineInput input) =>
        Resolve<IPayrollEngineAppService>().RunPayrollEngine(input);

    private List<PayrollEngineJobArgs> QueuedPayrollJobs() => UsingDbContext(context => context.BackgroundJobs
        .Where(j => j.JobType.Contains(nameof(PayrollEngineBackgroundJob)))
        .OrderBy(j => j.Id)
        .ToList()
        .Select(j => JsonConvert.DeserializeObject<PayrollEngineJobArgs>(j.JobArgs))
        .ToList());
}
