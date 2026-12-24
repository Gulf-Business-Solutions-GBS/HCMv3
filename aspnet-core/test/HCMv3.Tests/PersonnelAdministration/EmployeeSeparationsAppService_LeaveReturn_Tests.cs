using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using HCMv3.SystemSettings;
using HCMv3.PayrollManagement;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

/// <summary>
/// Legacy (LHRMS) #6007 "Exit Without Leave Return": an exit is refused while the employee is on a leave that
/// still needs its return date, unless the box is ticked; ticked, the exit must end on that leave's end date.
/// </summary>
// ReSharper disable once InconsistentNaming
public class EmployeeSeparationsAppService_LeaveReturn_Tests : AppTestBase
{
    private static readonly DateTime LeaveStart = new DateTime(2023, 3, 1);
    private static readonly DateTime LeaveEnd = new DateTime(2023, 3, 20);

    private readonly IEmployeeSeparationsAppService _appService;

    public EmployeeSeparationsAppService_LeaveReturn_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeSeparationsAppService>();
    }

    private int TenantId => AbpSession.TenantId ?? 1;

    private void SetNotReturnFromLeaveLogic(bool enabled)
    {
        UsingDbContext(context =>
        {
            var settings = context.Set<ManagePayrollSettings>().FirstOrDefault(s => s.TenantId == TenantId)
                           ?? context.Set<ManagePayrollSettings>().Add(new ManagePayrollSettings { TenantId = TenantId }).Entity;
            settings.EnableNotReturnFromLeaveLogic = enabled;
        });
    }

    private int CreateEmployee(string code)
    {
        var nationalityId = UsingDbContext(context => context.Nationalities.Add(new Nationality
        {
            TenantId = TenantId,
            Code = Guid.NewGuid().ToString("N").Substring(0, 8),
            NameEn = "N",
            NameAr = "N"
        }).Entity).Id;

        return UsingDbContext(context => context.Set<Employee>().Add(new Employee
        {
            TenantId = TenantId,
            Code = code,
            FirstNameEn = "F",
            LastNameEn = "L",
            FirstNameAr = "ف",
            LastNameAr = "ل",
            FullNameEn = "Leaver " + code,
            FullNameAr = "ف ل",
            BirthDate = new DateTime(1990, 1, 1),
            JoiningDate = new DateTime(2020, 1, 1),
            ProbationEndDate = new DateTime(2020, 4, 1),
            NationalityId = nationalityId,
            Status = EmployeeStatus.Active
        }).Entity).Id;
    }

    private int CreateReason(string code)
    {
        return UsingDbContext(context => context.Set<SeparationReason>().Add(new SeparationReason
        {
            TenantId = TenantId,
            Code = code,
            NameEn = code,
            NameAr = code
        }).Entity).Id;
    }

    private void AddLeave(int employeeId, bool returnDateRequired = true, DateTime? returnDate = null, double absenceHours = 0)
    {
        var absenceTypeId = UsingDbContext(context => context.Set<AbsenceType>().Add(new AbsenceType
        {
            TenantId = TenantId,
            NameEn = "Annual " + Guid.NewGuid(),
            NameAr = "AT",
            IsActive = true,
            IsPaid = true,
            IsReturnDateRequired = returnDateRequired
        }).Entity).Id;

        UsingDbContext(context => context.Set<EmployeeAbsence>().Add(new EmployeeAbsence
        {
            TenantId = TenantId,
            EmployeeId = employeeId,
            AbsenceTypeId = absenceTypeId,
            StartDate = LeaveStart,
            EndDate = LeaveEnd,
            InitialEndDate = LeaveEnd,
            CalendarDays = 20,
            TotalLeaveDays = 20,
            AbsenceHours = absenceHours,
            ReturnDate = returnDate ?? default,
            IsReturned = returnDate.HasValue
        }));
    }

    private static CreateOrEditEmployeeSeparationDto Exit(
        int employeeId, int reasonId, DateTime submission, DateTime lastDay, bool exitWithoutLeaveReturn = false)
    {
        return new CreateOrEditEmployeeSeparationDto
        {
            EmployeeId = employeeId,
            SubmissionDate = submission,
            LastDayInService = lastDay,
            SeparationType = SeparationType.Resignation,
            SeparationReasonId = reasonId,
            ExitWithoutLeaveReturn = exitWithoutLeaveReturn
        };
    }

    private EmployeeSeparation StoredExit(int employeeId)
    {
        return UsingDbContext(context => context.Set<EmployeeSeparation>().SingleOrDefault(s => s.EmployeeId == employeeId));
    }

    [Fact]
    public async Task Should_Refuse_An_Exit_While_The_Employee_Has_Not_Returned_From_Leave()
    {
        // Arrange
        SetNotReturnFromLeaveLogic(true);
        var employeeId = CreateEmployee("LR01");
        var reasonId = CreateReason("LRR01");
        AddLeave(employeeId);

        // Act
        var ex = await Should.ThrowAsync<UserFriendlyException>(() =>
            _appService.CreateOrEdit(Exit(employeeId, reasonId, new DateTime(2023, 4, 1), new DateTime(2023, 4, 30))));

        // Assert
        ex.Message.ShouldContain("has not returned from leave");
        ex.Message.ShouldContain(LeaveEnd.ToString("dd/MM/yyyy"));
        StoredExit(employeeId).ShouldBeNull();
    }

    [Fact]
    public async Task Should_Refuse_An_Edit_While_The_Employee_Has_Not_Returned_From_Leave()
    {
        // Arrange: the exit is saved first, the leave appears afterwards.
        SetNotReturnFromLeaveLogic(true);
        var employeeId = CreateEmployee("LR02");
        var reasonId = CreateReason("LRR02");
        await _appService.CreateOrEdit(Exit(employeeId, reasonId, new DateTime(2023, 4, 1), new DateTime(2023, 4, 30)));
        AddLeave(employeeId);
        var edit = Exit(employeeId, reasonId, new DateTime(2023, 4, 1), new DateTime(2023, 5, 15));
        edit.Id = StoredExit(employeeId).Id;

        // Act / Assert
        var ex = await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(edit));
        ex.Message.ShouldContain("has not returned from leave");
    }

    [Fact]
    public async Task Should_Allow_The_Exit_When_Not_Return_From_Leave_Logic_Is_Off()
    {
        // Arrange
        SetNotReturnFromLeaveLogic(false);
        var employeeId = CreateEmployee("LR03");
        var reasonId = CreateReason("LRR03");
        AddLeave(employeeId);

        // Act
        await _appService.CreateOrEdit(Exit(employeeId, reasonId, new DateTime(2023, 4, 1), new DateTime(2023, 4, 30)));

        // Assert
        StoredExit(employeeId).ShouldNotBeNull();
    }

    [Fact]
    public async Task Should_Allow_The_Exit_Once_The_Return_Date_Is_Entered()
    {
        // Arrange
        SetNotReturnFromLeaveLogic(true);
        var employeeId = CreateEmployee("LR04");
        var reasonId = CreateReason("LRR04");
        AddLeave(employeeId, returnDate: new DateTime(2023, 3, 21));

        // Act
        await _appService.CreateOrEdit(Exit(employeeId, reasonId, new DateTime(2023, 4, 1), new DateTime(2023, 4, 30)));

        // Assert
        StoredExit(employeeId).ShouldNotBeNull();
    }

    [Theory]
    [InlineData(false, 0d)] // the leave type does not need a return date
    [InlineData(true, 4d)]  // hourly leave is ignored, as in the payroll engine
    public async Task Should_Ignore_Leave_That_Needs_No_Return_Date(bool returnDateRequired, double absenceHours)
    {
        // Arrange
        SetNotReturnFromLeaveLogic(true);
        var employeeId = CreateEmployee("LR05" + (returnDateRequired ? "A" : "B"));
        var reasonId = CreateReason("LRR05" + (returnDateRequired ? "A" : "B"));
        AddLeave(employeeId, returnDateRequired, absenceHours: absenceHours);

        // Act
        await _appService.CreateOrEdit(Exit(employeeId, reasonId, new DateTime(2023, 4, 1), new DateTime(2023, 4, 30)));

        // Assert
        StoredExit(employeeId).ShouldNotBeNull();
    }

    [Fact]
    public async Task Should_Not_Check_The_Leave_Return_Of_A_Revoked_Exit()
    {
        // Arrange
        SetNotReturnFromLeaveLogic(true);
        var employeeId = CreateEmployee("LR06");
        var reasonId = CreateReason("LRR06");
        AddLeave(employeeId);
        var input = Exit(employeeId, reasonId, new DateTime(2023, 4, 1), new DateTime(2023, 4, 30));
        input.RevokeDate = new DateTime(2023, 4, 10);

        // Act
        await _appService.CreateOrEdit(input);

        // Assert
        StoredExit(employeeId).ShouldNotBeNull();
    }

    [Fact]
    public async Task Should_Save_Exit_Without_Leave_Return_When_The_Exit_Ends_On_The_Leave_End_Date()
    {
        // Arrange
        SetNotReturnFromLeaveLogic(true);
        var employeeId = CreateEmployee("LR07");
        var reasonId = CreateReason("LRR07");
        AddLeave(employeeId);

        // Act
        await _appService.CreateOrEdit(Exit(employeeId, reasonId, LeaveEnd, LeaveEnd, exitWithoutLeaveReturn: true));

        // Assert
        var stored = StoredExit(employeeId);
        stored.ExitWithoutLeaveReturn.ShouldBeTrue();

        var forEdit = await _appService.GetEmployeeSeparationForEdit(new EntityDto(stored.Id));
        forEdit.EmployeeSeparation.ExitWithoutLeaveReturn.ShouldBeTrue();

        var list = await _appService.GetAll(new GetAllEmployeeSeparationsInput { EmployeeId = employeeId });
        list.Items.Single().ExitWithoutLeaveReturn.ShouldBeTrue();
    }

    [Theory]
    [InlineData(20, 31)] // last day in service is not the leave end date
    [InlineData(15, 20)] // submission date is not the leave end date
    public async Task Should_Refuse_Exit_Without_Leave_Return_Unless_Both_Dates_Are_The_Leave_End_Date(int submissionDay, int lastDay)
    {
        // Arrange
        SetNotReturnFromLeaveLogic(true);
        var employeeId = CreateEmployee("LR08" + submissionDay);
        var reasonId = CreateReason("LRR08" + submissionDay);
        AddLeave(employeeId);

        // Act
        var ex = await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(Exit(
            employeeId, reasonId, new DateTime(2023, 3, submissionDay), new DateTime(2023, 3, lastDay), exitWithoutLeaveReturn: true)));

        // Assert
        ex.Message.ShouldContain("must be same as Leave End Date");
    }

    [Fact]
    public async Task Should_Refuse_Exit_Without_Leave_Return_When_No_Leave_Is_Pending_Its_Return_Date()
    {
        // Arrange
        SetNotReturnFromLeaveLogic(true);
        var employeeId = CreateEmployee("LR09");
        var reasonId = CreateReason("LRR09");

        // Act
        var ex = await Should.ThrowAsync<UserFriendlyException>(() => _appService.CreateOrEdit(Exit(
            employeeId, reasonId, new DateTime(2023, 4, 1), new DateTime(2023, 4, 30), exitWithoutLeaveReturn: true)));

        // Assert
        ex.Message.ShouldContain("can be checked only when employee has a leave with pending Return Date");
    }

    [Fact]
    public async Task Should_Keep_The_Tick_Without_Checks_When_Not_Return_From_Leave_Logic_Is_Off()
    {
        // Arrange: legacy only validates the ticked box while the logic is switched on.
        SetNotReturnFromLeaveLogic(false);
        var employeeId = CreateEmployee("LR10");
        var reasonId = CreateReason("LRR10");

        // Act
        await _appService.CreateOrEdit(Exit(
            employeeId, reasonId, new DateTime(2023, 4, 1), new DateTime(2023, 4, 30), exitWithoutLeaveReturn: true));

        // Assert
        StoredExit(employeeId).ExitWithoutLeaveReturn.ShouldBeTrue();
    }
}
