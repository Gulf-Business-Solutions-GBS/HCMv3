using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Abp.Domain.Entities;
using Abp.Domain.Repositories;
using HCMv3.GeneralMasterInfo;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Services;
using HCMv3.PersonnelAdministration;
using HCMv3.SystemSecurity;
using HCMv3.SystemSettings;
using HCMv3.SystemSettings.Services;
using HCMv3.TimeManagement;
using HCMv3.Tests.EngineRuns;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

/// <summary>
/// The OFF-CYCLE orchestration of <see cref="PayrollEngineService"/> made identical to legacy
/// <c>HCM10.PayrollEngine/Program.cs</c>:
/// <list type="bullet">
/// <item><description>the off-cycle Time Engine window always starts on the 1st (legacy 578-583);</description></item>
/// <item><description>named employees on a live run with autorun off are filtered to Active or still separating
/// (legacy 5456-5464);</description></item>
/// <item><description>End Of Service autorun candidates need a CURRENT separation (legacy 505-506);</description></item>
/// <item><description>a reused off-cycle register takes this run's reason and payment date (legacy 1331, 1349);</description></item>
/// <item><description>requested codes that were not processed get a failed log row (legacy 1492-1576);</description></item>
/// <item><description>legacy's message wording (legacy 1707-1804).</description></item>
/// </list>
/// </summary>
public class PayrollEngineService_OffCycleOrchestration_Tests
{
    private const string PayrollAreaName = "PA";
    private static readonly DateTime PayInDate = new DateTime(2024, 6, 30);
    private static readonly DateTime OffCyclePaymentDate = new DateTime(2024, 6, 15);

    #region << Fix 1: off-cycle Time Engine window >>

    [Fact]
    public async Task Should_Start_The_OffCycle_Time_Engine_Window_On_The_First_Of_The_Month_Ignoring_NextTimeEvaluationFrom()
    {
        var harness = new Harness { AutorunEnabled = true };
        var input = harness.OffCycleAdvanceLeaveInput();
        harness.PayrollStatuses.Single().NextTimeEvaluationFrom = new DateTime(2024, 6, 20);
        var call = harness.CaptureTimeEngineCall();

        await harness.Build().RunAsync(input);

        call().StartDate.ShouldBe(new DateTime(2024, 6, 1));
    }

    [Fact]
    public async Task Should_Still_Resume_The_Regular_Time_Engine_Window_From_NextTimeEvaluationFrom()
    {
        var harness = new Harness { AutorunEnabled = true };
        harness.PayrollStatuses.Single().NextTimeEvaluationFrom = new DateTime(2024, 6, 20);
        var call = harness.CaptureTimeEngineCall();

        await harness.Build().RunAsync(harness.RegularInput());

        call().StartDate.ShouldBe(new DateTime(2024, 6, 20));
    }

    #endregion

    #region << Fix 5: named employees on a live run, autorun off >>

    [Fact]
    public async Task Should_Not_Select_A_Named_Inactive_Employee_Without_A_Separation()
    {
        var harness = new Harness();
        harness.Employees.Single().Status = EmployeeStatus.Inactive;

        await harness.Build().RunAsync(harness.RegularInput("E1"));

        harness.Progress.TotalsPublished.First().ShouldBe(0);
    }

    [Fact]
    public async Task Should_Select_A_Named_Inactive_Employee_Whose_Separation_Ends_In_The_Pay_Month()
    {
        var harness = new Harness();
        harness.Employees.Single().Status = EmployeeStatus.Inactive;
        harness.AddSeparation(Harness.EmployeeId, submission: new DateTime(2024, 5, 1), lastDay: new DateTime(2024, 6, 1));

        await harness.Build().RunAsync(harness.RegularInput("E1"));

        harness.Progress.TotalsPublished.First().ShouldBe(1);
    }

    [Fact]
    public async Task Should_Not_Select_A_Named_Inactive_Employee_Whose_Separation_Ended_Before_The_Pay_Month()
    {
        var harness = new Harness();
        harness.Employees.Single().Status = EmployeeStatus.Inactive;
        harness.AddSeparation(Harness.EmployeeId, submission: new DateTime(2024, 4, 1), lastDay: new DateTime(2024, 5, 31));

        await harness.Build().RunAsync(harness.RegularInput("E1"));

        harness.Progress.TotalsPublished.First().ShouldBe(0);
    }

    [Fact]
    public async Task Should_Not_Select_A_Named_Inactive_Employee_Whose_Separation_Was_Revoked()
    {
        var harness = new Harness();
        harness.Employees.Single().Status = EmployeeStatus.Inactive;
        harness.AddSeparation(Harness.EmployeeId, submission: new DateTime(2024, 5, 1), lastDay: new DateTime(2024, 6, 20),
            revokeDate: new DateTime(2024, 5, 10));

        await harness.Build().RunAsync(harness.RegularInput("E1"));

        harness.Progress.TotalsPublished.First().ShouldBe(0);
    }

    [Fact]
    public async Task Should_Select_A_Named_Active_Employee()
    {
        var harness = new Harness();

        await harness.Build().RunAsync(harness.RegularInput("E1"));

        harness.Progress.TotalsPublished.First().ShouldBe(1);
    }

    #endregion

    #region << Regular runs: leavers through their last month, never after an End Of Service settlement >>

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Should_Include_A_Leaver_In_The_Area_Wide_Regular_Run_Of_The_Last_Month(bool autorun)
    {
        var harness = new Harness { AutorunEnabled = autorun };
        harness.Employees.Single().Status = EmployeeStatus.Inactive;
        harness.AddSeparation(Harness.EmployeeId, submission: new DateTime(2024, 5, 1), lastDay: new DateTime(2024, 6, 10));

        await harness.Build().RunAsync(harness.RegularInput());

        harness.Progress.TotalsPublished.First().ShouldBe(1);
    }

    [Fact]
    public async Task Should_Not_Include_A_Leaver_In_The_Area_Wide_Regular_Run_After_The_Last_Month()
    {
        var harness = new Harness();
        harness.Employees.Single().Status = EmployeeStatus.Inactive;
        harness.AddSeparation(Harness.EmployeeId, submission: new DateTime(2024, 4, 1), lastDay: new DateTime(2024, 5, 31));

        await harness.Build().RunAsync(harness.RegularInput());

        harness.Progress.TotalsPublished.First().ShouldBe(0);
    }

    [Fact]
    public async Task Should_Exclude_An_Employee_Settled_By_End_Of_Service_From_That_Months_Regular_Run()
    {
        var harness = SettledByEndOfService(PayrollOffCycleReasons.EndOfService);

        await harness.Build().RunAsync(harness.RegularInput("E1"));

        harness.Progress.TotalsPublished.First().ShouldBe(0);
        harness.SalaryRegisters.ShouldNotContain(r => r.PayrollRunType == PayrollRunType.Regular);
    }

    [Fact]
    public async Task Should_Not_Exclude_An_Employee_With_Only_An_Advance_Leave_Off_Cycle_From_The_Regular_Run()
    {
        var harness = SettledByEndOfService(PayrollOffCycleReasons.AdvanceLeave);

        await harness.Build().RunAsync(harness.RegularInput("E1"));

        harness.Progress.TotalsPublished.First().ShouldBe(1);
    }

    [Fact]
    public async Task Should_Not_Exclude_An_Employee_Who_Rejoined_After_The_End_Of_Service_Settlement()
    {
        var harness = SettledByEndOfService(PayrollOffCycleReasons.EndOfService);
        harness.Rejoins.Add(new EmployeeRejoin
        {
            Id = 1, EmployeeId = Harness.EmployeeId, RejoinDate = OffCyclePaymentDate.AddDays(5)
        });

        await harness.Build().RunAsync(harness.RegularInput("E1"));

        harness.Progress.TotalsPublished.First().ShouldBe(1);
    }

    private static Harness SettledByEndOfService(string reason)
    {
        var harness = new Harness();
        harness.ReasonTypes.Add(new PayrollReasonType { Id = 7, NameEn = reason, NameAr = "R" });
        harness.AddExistingOffCycleRegister(7, OffCyclePaymentDate);
        return harness;
    }

    #endregion

    #region << Fix 6: End Of Service autorun candidates need a current separation >>

    [Fact]
    public async Task Should_Select_An_EndOfService_Candidate_With_A_Current_Separation()
    {
        var harness = Harness.EndOfServiceAutorun();
        harness.AddSeparation(Harness.EmployeeId, submission: new DateTime(2024, 5, 1), lastDay: new DateTime(2024, 6, 10));

        await harness.Build().RunAsync(harness.EndOfServiceInput());

        harness.Progress.TotalsPublished.First().ShouldBe(1);
    }

    [Fact]
    public async Task Should_Not_Select_An_EndOfService_Candidate_Without_A_Separation()
    {
        var harness = Harness.EndOfServiceAutorun();

        await harness.Build().RunAsync(harness.EndOfServiceInput());

        harness.Progress.TotalsPublished.First().ShouldBe(0);
    }

    [Fact]
    public async Task Should_Not_Select_An_EndOfService_Candidate_Whose_Separation_Was_Revoked()
    {
        var harness = Harness.EndOfServiceAutorun();
        harness.AddSeparation(Harness.EmployeeId, submission: new DateTime(2024, 5, 1), lastDay: new DateTime(2024, 6, 10),
            revokeDate: new DateTime(2024, 5, 20));

        await harness.Build().RunAsync(harness.EndOfServiceInput());

        harness.Progress.TotalsPublished.First().ShouldBe(0);
    }

    [Fact]
    public async Task Should_Not_Select_An_EndOfService_Candidate_Who_Rejoined_After_The_Separation()
    {
        var harness = Harness.EndOfServiceAutorun();
        harness.AddSeparation(Harness.EmployeeId, submission: new DateTime(2024, 5, 1), lastDay: new DateTime(2024, 6, 10));
        harness.Rejoins.Add(new EmployeeRejoin { Id = 1, EmployeeId = Harness.EmployeeId, RejoinDate = new DateTime(2024, 5, 20) });

        await harness.Build().RunAsync(harness.EndOfServiceInput());

        harness.Progress.TotalsPublished.First().ShouldBe(0);
    }

    [Fact]
    public async Task Should_Select_An_EndOfService_Candidate_Whose_Rejoin_Predates_The_Separation()
    {
        var harness = Harness.EndOfServiceAutorun();
        harness.AddSeparation(Harness.EmployeeId, submission: new DateTime(2024, 5, 1), lastDay: new DateTime(2024, 6, 10));
        harness.Rejoins.Add(new EmployeeRejoin { Id = 1, EmployeeId = Harness.EmployeeId, RejoinDate = new DateTime(2023, 1, 1) });

        await harness.Build().RunAsync(harness.EndOfServiceInput());

        harness.Progress.TotalsPublished.First().ShouldBe(1);
    }

    #endregion

    #region << Fix 7: re-running an existing off-cycle register >>

    [Fact]
    public async Task Should_Refresh_The_OffCyclePaymentDate_Of_A_Reused_OffCycle_Register()
    {
        var harness = new Harness();
        var input = harness.OffCycleAdvanceLeaveInput();
        var register = harness.AddExistingOffCycleRegister(reasonTypeId: null, offCyclePaymentDate: new DateTime(2024, 6, 1));

        await harness.Build().RunAsync(input);

        register.OffCyclePaymentDate.ShouldBe(OffCyclePaymentDate);
    }

    [Fact]
    public async Task Should_Clear_The_Reason_Of_A_Reused_OffCycle_Register_When_No_Reason_Type_Matches()
    {
        var harness = new Harness();
        var input = harness.OffCycleAdvanceLeaveInput();
        var register = harness.AddExistingOffCycleRegister(reasonTypeId: 3, offCyclePaymentDate: OffCyclePaymentDate);

        await harness.Build().RunAsync(input);

        register.PayrollReasonTypeId.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Set_The_Matching_Reason_On_A_Reused_OffCycle_Register()
    {
        var harness = new Harness();
        var input = harness.OffCycleAdvanceLeaveInput();
        harness.ReasonTypes.Add(new PayrollReasonType { Id = 4, NameEn = PayrollOffCycleReasons.AdvanceLeave, NameAr = "AL" });
        var register = harness.AddExistingOffCycleRegister(reasonTypeId: 3, offCyclePaymentDate: OffCyclePaymentDate);

        await harness.Build().RunAsync(input);

        register.PayrollReasonTypeId.ShouldBe(4);
    }

    #endregion

    #region << Fix 10: requested codes that were not processed >>

    [Fact]
    public async Task Should_Log_A_Code_Missing_From_The_Employee_Profile()
    {
        var harness = new Harness();

        await harness.Build().RunAsync(harness.RegularInput("E1,ZZ9"));

        var log = harness.PayrollLogs.Single(r => r.Message == "Employee code : 'ZZ9' not found in employee profile.");
        log.Status.ShouldBe(1);
        log.EmployeeId.ShouldBeNull();
        log.NoOfEmployee.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Show_An_Unprocessed_Code_On_The_Run_Progress_Grid_As_Failed()
    {
        var harness = new Harness();

        var result = await harness.Build().RunAsync(harness.RegularInput("E1,ZZ9"));

        var row = harness.Progress.Employees.Single(r => r.EmployeeCode == "ZZ9");
        row.Succeeded.ShouldBeFalse();
        row.Message.ShouldBe("Employee code : 'ZZ9' not found in employee profile.");
        result.EmployeeResults.Single(r => r.EmployeeCode == "ZZ9").Succeeded.ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Log_An_Employee_Who_Is_Not_In_Any_Payroll_Area()
    {
        var harness = new Harness();
        harness.AddSecondEmployee(EmployeeStatus.Inactive);
        harness.AreaByEmployeeId[Harness.SecondEmployeeId] = null;

        await harness.Build().RunAsync(harness.RegularInput("E2"));

        harness.PayrollLogs.ShouldContain(r => r.EmployeeId == Harness.SecondEmployeeId
                                               && r.Status == 1
                                               && r.Message == "Employee is not in any payroll area. Check OrgAssignment in employee profile.");
    }

    [Fact]
    public async Task Should_Log_An_Employee_Who_Is_In_Another_Payroll_Area()
    {
        var harness = new Harness();
        harness.AddSecondEmployee(EmployeeStatus.Inactive);
        harness.AreaByEmployeeId[Harness.SecondEmployeeId] = new PayrollArea { Id = 8, Code = "PB", Name = "PB" };

        await harness.Build().RunAsync(harness.RegularInput("E2"));

        harness.PayrollLogs.ShouldContain(r => r.Message == "Employee is in payroll area : PB .Please select correct payroll area.");
    }

    [Fact]
    public async Task Should_Log_An_Inactive_Employee()
    {
        var harness = new Harness();
        harness.AddSecondEmployee(EmployeeStatus.Inactive);

        await harness.Build().RunAsync(harness.RegularInput("E2"));

        harness.PayrollLogs.ShouldContain(r => r.EmployeeId == Harness.SecondEmployeeId && r.Message == "Employee is inactive.");
    }

    [Fact]
    public async Task Should_Log_An_Active_Employee_Without_An_OffCycle_Transaction()
    {
        var harness = new Harness { AutorunEnabled = true };
        var input = harness.OffCycleAdvanceLeaveInput();
        harness.Absences.Clear();

        await harness.Build().RunAsync(input);

        harness.PayrollLogs.ShouldContain(r => r.EmployeeId == Harness.EmployeeId
                                               && r.Status == 1
                                               && r.Message == "Off Cycle transaction not found for : 'Advance Leave' for selected period.");
    }

    [Fact]
    public async Task Should_Log_An_EndOfService_Employee_Without_A_Fnf_Transaction()
    {
        var harness = Harness.EndOfServiceAutorun();
        harness.FnFPayments.Clear();

        await harness.Build().RunAsync(harness.EndOfServiceInput());

        harness.PayrollLogs.ShouldContain(r => r.EmployeeId == Harness.EmployeeId
                                               && r.Message == "Fnf transaction not found for : 'End Of Service' for selected period.");
    }

    [Fact]
    public async Task Should_Not_Log_Anything_Extra_When_Every_Requested_Code_Was_Selected()
    {
        var harness = new Harness();

        var result = await harness.Build().RunAsync(harness.RegularInput("E1"));

        result.EmployeeResults.ShouldAllBe(r => r.EmployeeCode == "E1");
        harness.Progress.TotalsPublished.Count.ShouldBe(1);
    }

    #endregion

    #region << Fix 11: messages >>

    [Fact]
    public async Task Should_Name_The_Employee_In_Full_When_No_Advance_Leave_Is_Found_For_The_OffCycle()
    {
        var harness = new Harness();
        var input = harness.OffCycleAdvanceLeaveInput();
        harness.Absences.Clear();

        var result = await harness.Build().RunAsync(input);

        result.EmployeeResults.Single(r => r.EmployeeCode == "E1").Message
            .ShouldStartWith("Leaves not found for offcycle payment for Employee :E1 Ali Ahmed");
    }

    [Fact]
    public async Task Should_Use_The_OffCycle_Wording_When_A_Time_Register_Is_Not_Approved_On_An_OffCycle()
    {
        var harness = new Harness { TimeRegisterApprovalEnabled = true };
        var input = harness.OffCycleAdvanceLeaveInput();
        harness.TimeRegisters.Add(new TimeRegister
        {
            Id = 1,
            EmployeeId = Harness.EmployeeId,
            DayDate = new DateTime(2024, 6, 10),
            Status = TimeRegisterStatus.Opened
        });

        var result = await harness.Build().RunAsync(input);

        result.EmployeeResults.Single(r => r.EmployeeCode == "E1").Message
            .ShouldContain("Time register records with status not approved found for offcycle payment for Employee : E1 between");
    }

    #endregion

    #region << #6007: Exit Without Leave Return >>

    private static Harness EndOfServiceWithALeaveMissingItsReturnDate(bool exitWithoutLeaveReturn)
    {
        var harness = Harness.EndOfServiceAutorun();
        harness.NotReturnFromLeaveLogicEnabled = true;
        harness.AddSeparation(Harness.EmployeeId, submission: new DateTime(2024, 5, 20), lastDay: new DateTime(2024, 5, 20));
        harness.Separations.Single().ExitWithoutLeaveReturn = exitWithoutLeaveReturn;
        harness.Absences.Add(new EmployeeAbsence
        {
            Id = 90,
            EmployeeId = Harness.EmployeeId,
            AbsenceType = new AbsenceType { Id = 9, NameEn = "Annual Leave", IsReturnDateRequired = true },
            StartDate = new DateTime(2024, 5, 1),
            EndDate = new DateTime(2024, 5, 20)
        });
        return harness;
    }

    [Fact]
    public async Task Should_Stop_End_Of_Service_When_The_Leave_Has_No_Return_Date()
    {
        var harness = EndOfServiceWithALeaveMissingItsReturnDate(exitWithoutLeaveReturn: false);

        var result = await harness.Build().RunAsync(harness.EndOfServiceInput());

        result.EmployeeResults.Single(r => r.EmployeeCode == "E1").Message
            .ShouldContain("check 'Exit Without Leave Return' in Employee Exit to process End Of Service");
        harness.SalaryRegisters.ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Calculate_End_Of_Service_For_An_Exit_Marked_Exit_Without_Leave_Return()
    {
        var harness = EndOfServiceWithALeaveMissingItsReturnDate(exitWithoutLeaveReturn: true);

        var result = await harness.Build().RunAsync(harness.EndOfServiceInput());

        (result.EmployeeResults.Single(r => r.EmployeeCode == "E1").Message ?? string.Empty)
            .ShouldNotContain("ReturnDate not found");
        harness.SalaryRegisters.ShouldNotBeEmpty();
    }

    #endregion

    #region << Harness >>

    /// <summary>
    /// A <see cref="PayrollEngineService"/> over in-memory repositories and substituted collaborators: one active
    /// employee "E1 Ali Ahmed" in payroll area "PA", a locked control record on June 2024.
    /// </summary>
    private sealed class Harness
    {
        public const int EmployeeId = 1;
        public const int SecondEmployeeId = 2;
        public const int PayrollAreaId = 7;

        public readonly List<Employee> Employees = new List<Employee>();
        public readonly List<EmployeeOrgAssignment> OrgAssignments = new List<EmployeeOrgAssignment>();
        public readonly List<EmployeeContract> Contracts = new List<EmployeeContract>();
        public readonly List<EmployeePayrollStatus> PayrollStatuses = new List<EmployeePayrollStatus>();
        public readonly List<EmployeeAbsence> Absences = new List<EmployeeAbsence>();
        public readonly List<EmployeeFnFPayment> FnFPayments = new List<EmployeeFnFPayment>();
        public readonly List<EmployeeSeparation> Separations = new List<EmployeeSeparation>();
        public readonly List<EmployeeRejoin> Rejoins = new List<EmployeeRejoin>();
        public readonly List<SalaryRegister> SalaryRegisters = new List<SalaryRegister>();
        public readonly List<PayrollCalendar> PayrollCalendars = new List<PayrollCalendar>();
        public readonly List<PayrollReasonType> ReasonTypes = new List<PayrollReasonType>();
        public readonly List<PayrollLog> PayrollLogs = new List<PayrollLog>();
        public readonly List<TimeRegister> TimeRegisters = new List<TimeRegister>();
        public readonly List<ExecutionLog> ExecutionLogs = new List<ExecutionLog>();
        public readonly List<TimeLog> TimeLogs = new List<TimeLog>();

        /// <summary>Overrides the payroll area an employee resolves to; absent means <see cref="PayrollArea"/>.</summary>
        public readonly Dictionary<int, PayrollArea> AreaByEmployeeId = new Dictionary<int, PayrollArea>();

        public readonly PayrollArea PayrollArea;
        public readonly PayrollControlRecord ControlRecord;

        public readonly HCMv3.TimeManagement.Services.ITimeEngineService TimeEngineService =
            Substitute.For<HCMv3.TimeManagement.Services.ITimeEngineService>();

        public RecordingEngineRunProgressWriter Progress { get; } = new RecordingEngineRunProgressWriter();

        public bool AutorunEnabled { get; set; }

        public bool TimeRegisterApprovalEnabled { get; set; }

        public bool NotReturnFromLeaveLogicEnabled { get; set; }

        public Harness()
        {
            PayrollArea = new PayrollArea { Id = PayrollAreaId, Code = "PA", Name = PayrollAreaName, CutOffDay = 0 };

            ControlRecord = new PayrollControlRecord
            {
                Id = 1,
                PayrollAreaId = PayrollAreaId,
                PayrollArea = PayrollArea,
                CalendarMonthEnd = PayInDate,
                CalendarMonthStart = new DateTime(2024, 6, 1),
                PeriodLocked = true,
                PeriodClosed = false
            };

            PayrollCalendars.Add(new PayrollCalendar { Id = 1, PayrollAreaId = PayrollAreaId, PayrollMonth = 6, PayrollYear = 2024 });

            AddEmployee(EmployeeId, "E1", EmployeeStatus.Active);
            Employees.Single().FullNameEn = "Ali Ahmed";

            TimeEngineService.CreateTimeRegisterAsync(Arg.Any<HCMv3.TimeManagement.Services.TimeEngineRunInput>())
                .Returns(_ => Task.FromResult(new HCMv3.TimeManagement.Services.TimeEngineRunResult()));
        }

        public void AddSecondEmployee(EmployeeStatus status) => AddEmployee(SecondEmployeeId, "E2", status);

        private void AddEmployee(int id, string code, EmployeeStatus status)
        {
            Employees.Add(new Employee { Id = id, Code = code, Status = status, JoiningDate = new DateTime(2020, 1, 1) });
            OrgAssignments.Add(new EmployeeOrgAssignment
            {
                Id = id, EmployeeId = id, StartDate = new DateTime(2020, 1, 1), EndDate = new DateTime(2099, 1, 1)
            });
            Contracts.Add(new EmployeeContract
            {
                Id = id, EmployeeId = id, StartDate = new DateTime(2020, 1, 1), EndDate = new DateTime(2099, 1, 1)
            });
            PayrollStatuses.Add(new EmployeePayrollStatus { Id = id, EmployeeId = id });
        }

        public void AddSeparation(int employeeId, DateTime submission, DateTime lastDay, DateTime? revokeDate = null)
        {
            Separations.Add(new EmployeeSeparation
            {
                Id = Separations.Count + 1,
                EmployeeId = employeeId,
                SubmissionDate = submission,
                LastDayInService = lastDay,
                RevokeDate = revokeDate
            });
        }

        public SalaryRegister AddExistingOffCycleRegister(int? reasonTypeId, DateTime offCyclePaymentDate)
        {
            var register = new SalaryRegister
            {
                Id = 50,
                EmployeeId = EmployeeId,
                ForPeriod = PayInDate,
                InPeriod = PayInDate,
                PayrollRunType = PayrollRunType.OffCycle,
                PayrollResultType = PayrollResultType.Current,
                PayrollReasonTypeId = reasonTypeId,
                OffCyclePaymentDate = offCyclePaymentDate
            };
            SalaryRegisters.Add(register);
            return register;
        }

        /// <summary>Records the last Time Engine call and returns an accessor for it.</summary>
        public Func<HCMv3.TimeManagement.Services.TimeEngineRunInput> CaptureTimeEngineCall()
        {
            HCMv3.TimeManagement.Services.TimeEngineRunInput captured = null;

            TimeEngineService
                .CreateTimeRegisterAsync(Arg.Do<HCMv3.TimeManagement.Services.TimeEngineRunInput>(i => captured = i))
                .Returns(_ => Task.FromResult(new HCMv3.TimeManagement.Services.TimeEngineRunResult()));

            return () =>
            {
                captured.ShouldNotBeNull("the engine never called the Time Engine");
                return captured;
            };
        }

        public PayrollEngineRunInput RegularInput(string employeeCodes = null)
        {
            return new PayrollEngineRunInput
            {
                PayrollRunType = PayrollRunType.Regular,
                PayInDate = PayInDate,
                PayrollAreaName = PayrollAreaName,
                EmployeeCodes = employeeCodes,
                RegisterTarget = PayrollRegisterTarget.Live
            };
        }

        /// <summary>
        /// The control record CLOSED on May 2024 (an off-cycle needs it one period behind), and an advance-paid
        /// annual leave for E1 paid on 15/06/2024 and ending 10/07/2024.
        /// </summary>
        public PayrollEngineRunInput OffCycleAdvanceLeaveInput()
        {
            CloseControlRecordOnMay();

            var absenceType = new AbsenceType { Id = 90, Code = "1", NameEn = "Annual Leave", IsPaid = true, IsActive = true };

            Absences.Add(new EmployeeAbsence
            {
                Id = 90,
                EmployeeId = EmployeeId,
                AbsenceTypeId = absenceType.Id,
                AbsenceType = absenceType,
                Employee = Employees.Single(e => e.Id == EmployeeId),
                StartDate = new DateTime(2024, 6, 20),
                EndDate = new DateTime(2024, 7, 10),
                LeavePaymentType = LeavePaymentType.PayInAdvance,
                PaymentDate = OffCyclePaymentDate
            });

            // At or after the off-cycle payment date, or the engine refuses with "Time Engine not run".
            foreach (var status in PayrollStatuses)
            {
                status.NextTimeEvaluationFrom = new DateTime(2024, 6, 20);
            }

            return new PayrollEngineRunInput
            {
                PayrollRunType = PayrollRunType.OffCycle,
                PayInDate = PayInDate,
                PayrollAreaName = PayrollAreaName,
                EmployeeCodes = "E1",
                OffCyclePaymentDate = OffCyclePaymentDate,
                OffCycleReason = PayrollOffCycleReasons.AdvanceLeave,
                RegisterTarget = PayrollRegisterTarget.Live
            };
        }

        /// <summary>Autorun on, an inactive (exiting) E1 with a full-and-final compensation on 15/06/2024.</summary>
        public static Harness EndOfServiceAutorun()
        {
            var harness = new Harness { AutorunEnabled = true };
            harness.CloseControlRecordOnMay();
            harness.Employees.Single().Status = EmployeeStatus.Inactive;
            harness.FnFPayments.Add(new EmployeeFnFPayment
            {
                Id = 1,
                EmployeeId = EmployeeId,
                CompensationDate = OffCyclePaymentDate
            });
            return harness;
        }

        public PayrollEngineRunInput EndOfServiceInput()
        {
            return new PayrollEngineRunInput
            {
                PayrollRunType = PayrollRunType.OffCycle,
                PayInDate = PayInDate,
                PayrollAreaName = PayrollAreaName,
                EmployeeCodes = "E1",
                OffCyclePaymentDate = OffCyclePaymentDate,
                OffCycleReason = PayrollOffCycleReasons.EndOfService,
                RegisterTarget = PayrollRegisterTarget.Live
            };
        }

        private void CloseControlRecordOnMay()
        {
            ControlRecord.CalendarMonthEnd = new DateTime(2024, 5, 31);
            ControlRecord.CalendarMonthStart = new DateTime(2024, 5, 1);
            ControlRecord.PeriodLocked = false;
            ControlRecord.PeriodClosed = true;
        }

        public PayrollEngineService Build()
        {
            var settingsAccessor = Substitute.For<ISysSettingsAccessor>();
            settingsAccessor.GetPayrollSettingsAsync().Returns(new ManagePayrollSettings
            {
                DecimalInSalaryRegister = 6,
                EnableNotReturnFromLeaveLogic = NotReturnFromLeaveLogicEnabled
            });
            settingsAccessor.GetTimeSettingsAsync().Returns(new ManageTimeSettings
            {
                EnableTimeEngineAutorun = AutorunEnabled,
                EnableTimeRegisterApproval = TimeRegisterApprovalEnabled
            });
            settingsAccessor.GetSecuritySettingsAsync().Returns(new ManageSecuritySettings());

            var areaResolver = Substitute.For<IEmployeePayrollAreaResolver>();
            areaResolver.GetEmployeeIdsInPayrollAreaAsync(Arg.Any<string>(), Arg.Any<DateTime>())
                .Returns(_ => Task.FromResult(Employees.Select(e => e.Id).ToList()));
            areaResolver.GetEmployeePayrollAreaAsync(Arg.Any<int>(), Arg.Any<DateTime>())
                .Returns(call => Task.FromResult(
                    AreaByEmployeeId.TryGetValue(call.Arg<int>(), out var area) ? area : PayrollArea));

            var basicPayService = Substitute.For<IEmployeeBasicPayCalculationService>();
            basicPayService.GetBasicPayWageTypeIdsAsync(Arg.Any<int>(), Arg.Any<DateTime>())
                .Returns(_ => Task.FromResult(new List<int>()));
            var leavePayService = Substitute.For<IEmployeeLeavePayCalculationService>();
            leavePayService.GetLeavePayWageTypeIdsAsync().Returns(_ => Task.FromResult(new List<int>()));

            var engine = new PayrollEngineService(
                Writable(Employees),
                Writable(OrgAssignments),
                Writable(Contracts),
                Writable(PayrollStatuses),
                Writable(new List<EmployeeOnHold>()),
                Writable(Absences),
                Writable(new List<EmployeeAbsAdjustment>()),
                Writable(FnFPayments),
                Writable(Separations),
                Writable(new List<EmployeePayment>()),
                Writable(new List<EmployeeRecurringPayment>()),
                Writable(new List<EmployeeOvertime>()),
                Writable(new List<EmployeeAttendance>()),
                Writable(new List<EmployeeSubGroupPayment>()),
                Writable(SalaryRegisters),
                Writable(new List<PayrollControlRecord> { ControlRecord }),
                Writable(PayrollCalendars),
                Writable(new List<PayrollArea> { PayrollArea }),
                Writable(ReasonTypes),
                Writable(PayrollLogs),
                Writable(new List<WageType>()),
                Writable(new List<WageTypeException>()),
                Writable(TimeRegisters),
                Writable(ExecutionLogs),
                settingsAccessor,
                areaResolver,
                Substitute.For<IWageTypeCalculatorResolver>(),
                basicPayService,
                leavePayService,
                new FakePayrollRegisterStore(),
                Substitute.For<IPayrollAdvancePaymentService>(),
                TimeEngineService,
                Writable(TimeLogs),
                Substitute.For<ITimeTypeCumulationService>(),
                Substitute.For<IPayrollArrearCalculationService>(),
                Substitute.For<IEmployeePaymentCalculationService>(),
                Substitute.For<IEmployeeOvertimePayCalculationService>(),
                Substitute.For<IEmployeeAttendancePayCalculationService>());

            engine.ProgressWriter = Progress;
            engine.EmployeeRejoinRepository = Writable(Rejoins);

            return engine;
        }
    }

    /// <summary>A writable in-memory repository (the engine inserts registers and log rows and reads ids back).</summary>
    private static IRepository<TEntity> Writable<TEntity>(List<TEntity> list)
        where TEntity : class, IEntity<int>
    {
        var repository = Substitute.For<IRepository<TEntity>>();

        repository.GetAll().Returns(_ => list.AsQueryable());
        repository.GetAllIncluding(Arg.Any<Expression<Func<TEntity, object>>[]>()).Returns(_ => list.AsQueryable());

        repository.InsertAsync(Arg.Any<TEntity>()).Returns(call =>
        {
            var entity = call.Arg<TEntity>();
            if (entity.Id == 0)
            {
                entity.Id = NextId(list);
            }

            list.Add(entity);
            return Task.FromResult(entity);
        });

        repository.InsertAndGetIdAsync(Arg.Any<TEntity>()).Returns(call =>
        {
            var entity = call.Arg<TEntity>();
            if (entity.Id == 0)
            {
                entity.Id = NextId(list);
            }

            list.Add(entity);
            return Task.FromResult(entity.Id);
        });

        repository.UpdateAsync(Arg.Any<TEntity>()).Returns(call => Task.FromResult(call.Arg<TEntity>()));

        repository.DeleteAsync(Arg.Any<TEntity>()).Returns(call =>
        {
            list.Remove(call.Arg<TEntity>());
            return Task.CompletedTask;
        });

        repository.FirstOrDefaultAsync(Arg.Any<int>()).Returns(call =>
        {
            var id = call.Arg<int>();
            return Task.FromResult(list.FirstOrDefault(e => e.Id == id));
        });

        return repository;
    }

    private static int NextId<TEntity>(List<TEntity> list) where TEntity : IEntity<int>
    {
        return list.Count == 0 ? 1 : list.Max(e => e.Id) + 1;
    }

    #endregion
}
