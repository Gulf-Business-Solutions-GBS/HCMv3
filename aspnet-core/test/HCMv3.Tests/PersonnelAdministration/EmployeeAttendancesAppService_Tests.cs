using System;
using System.Linq;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.GeneralMasterInfo;
using HCMv3.PayrollManagement;
using HCMv3.PersonnelAdministration;
using HCMv3.PersonnelAdministration.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PersonnelAdministration;

// ReSharper disable once InconsistentNaming
public class EmployeeAttendancesAppService_Tests : AppTestBase
{
    private readonly IEmployeeAttendancesAppService _appService;

    public EmployeeAttendancesAppService_Tests()
    {
        LoginAsDefaultTenantAdmin();
        _appService = Resolve<IEmployeeAttendancesAppService>();
    }

    private Employee CreateTestEmployee(string code)
    {
        Nationality nationality = null;
        Employee employee = null;
        UsingDbContext(context =>
        {
            nationality = context.Nationalities.Add(new Nationality
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = Guid.NewGuid().ToString("N").Substring(0, 8),
                NameEn = "N",
                NameAr = "N"
            }).Entity;
        });

        UsingDbContext(context =>
        {
            employee = context.Set<Employee>().Add(new Employee
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                FirstNameEn = "F",
                LastNameEn = "L",
                FirstNameAr = "ف",
                LastNameAr = "ل",
                FullNameEn = "F L",
                FullNameAr = "ف ل",
                BirthDate = new DateTime(1990, 1, 1),
                JoiningDate = new DateTime(2020, 1, 1),
                ProbationEndDate = new DateTime(2020, 4, 1),
                NationalityId = nationality.Id
            }).Entity;
        });
        return employee;
    }

    private AttendanceType CreateTestAttendanceType(string code)
    {
        AttendanceType attendanceType = null;
        UsingDbContext(context =>
        {
            attendanceType = context.Set<AttendanceType>().Add(new AttendanceType
            {
                TenantId = AbpSession.TenantId ?? 1,
                Code = code,
                NameEn = code,
                NameAr = code
            }).Entity;
        });
        return attendanceType;
    }

    /// <summary>
    /// Legacy lines 239-242 and 368-371: a Day entry keeps the days typed, sits on its Start Date only, and carries
    /// no times or hours.
    /// </summary>
    [Fact]
    public async Task Should_Keep_Typed_Days_And_Put_EndDate_On_StartDate_For_Day_Unit()
    {
        //Arrange
        var employee = CreateTestEmployee("EAT100");
        var attendanceType = CreateTestAttendanceType("ATT100");

        //Act
        await _appService.CreateOrEdit(new CreateOrEditEmployeeAttendanceDto
        {
            EmployeeId = employee.Id,
            AttendanceTypeId = attendanceType.Id,
            AttendanceUnit = AttendanceUnit.Day,
            StartDate = new DateTime(2024, 4, 1),
            EndDate = new DateTime(2024, 4, 3),
            StartTime = new DateTime(2024, 4, 1, 8, 0, 0),
            EndTime = new DateTime(2024, 4, 1, 10, 0, 0),
            AttendanceHours = 2,
            TotalAttendDays = 2.5
        });

        //Assert
        var result = await _appService.GetAll(new GetAllEmployeeAttendancesInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
        result.Items[0].TotalAttendDays.ShouldBe(2.5);
        result.Items[0].EndDate.ShouldBe(new DateTime(2024, 4, 1));
        result.Items[0].StartTime.ShouldBe(default);
        result.Items[0].EndTime.ShouldBe(default);
        result.Items[0].AttendanceHours.ShouldBe(0);
    }

    /// <summary>Legacy line 365: a Period without times counts every calendar day from Start to End Date.</summary>
    [Fact]
    public async Task Should_Count_Calendar_Days_For_Period_Without_Times()
    {
        var employee = CreateTestEmployee("EAT101");
        var attendanceType = CreateTestAttendanceType("ATT101");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeAttendanceDto
        {
            EmployeeId = employee.Id,
            AttendanceTypeId = attendanceType.Id,
            AttendanceUnit = AttendanceUnit.Period,
            StartDate = new DateTime(2024, 4, 1),
            EndDate = new DateTime(2024, 4, 3),
            TotalAttendDays = 99
        });

        var result = await _appService.GetAll(new GetAllEmployeeAttendancesInput { EmployeeId = employee.Id });
        result.Items[0].TotalAttendDays.ShouldBe(3);
    }

    /// <summary>Legacy lines 222-226: with a time entered the attendance is hourly, on one day.</summary>
    [Fact]
    public async Task Should_Refuse_Period_With_Times_Spanning_Several_Days()
    {
        var employee = CreateTestEmployee("EAT102");
        var attendanceType = CreateTestAttendanceType("ATT102");

        var exception = await Assert.ThrowsAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            new CreateOrEditEmployeeAttendanceDto
            {
                EmployeeId = employee.Id,
                AttendanceTypeId = attendanceType.Id,
                AttendanceUnit = AttendanceUnit.Period,
                StartDate = new DateTime(2024, 4, 1),
                EndDate = new DateTime(2024, 4, 2),
                StartTime = new DateTime(2024, 4, 1, 8, 0, 0),
                EndTime = new DateTime(2024, 4, 1, 12, 0, 0)
            }));

        exception.Message.ShouldContain("Start Date should be the same as End Date");
    }

    /// <summary>Legacy lines 219-220.</summary>
    [Fact]
    public async Task Should_Refuse_Period_With_EndTime_Before_StartTime()
    {
        var employee = CreateTestEmployee("EAT103");
        var attendanceType = CreateTestAttendanceType("ATT103");

        var exception = await Assert.ThrowsAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            new CreateOrEditEmployeeAttendanceDto
            {
                EmployeeId = employee.Id,
                AttendanceTypeId = attendanceType.Id,
                AttendanceUnit = AttendanceUnit.Period,
                StartDate = new DateTime(2024, 4, 1),
                EndDate = new DateTime(2024, 4, 1),
                StartTime = new DateTime(2024, 4, 1, 12, 0, 0),
                EndTime = new DateTime(2024, 4, 1, 8, 0, 0)
            }));

        exception.Message.ShouldContain("End Time cannot be earlier than Start Time");
    }

    /// <summary>Legacy lines 256-257.</summary>
    [Fact]
    public async Task Should_Refuse_Hours_Unit_Without_Hours()
    {
        var employee = CreateTestEmployee("EAT104");
        var attendanceType = CreateTestAttendanceType("ATT104");

        var exception = await Assert.ThrowsAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            new CreateOrEditEmployeeAttendanceDto
            {
                EmployeeId = employee.Id,
                AttendanceTypeId = attendanceType.Id,
                AttendanceUnit = AttendanceUnit.Hours,
                StartDate = new DateTime(2024, 4, 1),
                EndDate = new DateTime(2024, 4, 1),
                AttendanceHours = 0
            }));

        exception.Message.ShouldContain("Attendance Hours cannot be blank or zero");
    }

    /// <summary>
    /// Legacy lines 252-254 and 372-380: an Hours entry sits on its Start Date, and its days are the hours over the
    /// planned minutes of that day's duty (8:00-16:00 here, so 4 hours = 0.5 day).
    /// </summary>
    [Fact]
    public async Task Should_Put_Hours_Unit_On_StartDate_And_Convert_Hours_To_Days()
    {
        var employee = CreateTestEmployee("EAT105");
        var attendanceType = CreateTestAttendanceType("ATT105");
        GiveFridayOff(employee.Id);
        var monday = new DateTime(2024, 4, 1);

        await _appService.CreateOrEdit(new CreateOrEditEmployeeAttendanceDto
        {
            EmployeeId = employee.Id,
            AttendanceTypeId = attendanceType.Id,
            AttendanceUnit = AttendanceUnit.Hours,
            StartDate = monday,
            EndDate = monday.AddDays(5),
            StartTime = monday.AddHours(9),
            EndTime = monday.AddHours(10),
            AttendanceHours = 4
        });

        var item = (await _appService.GetAll(new GetAllEmployeeAttendancesInput { EmployeeId = employee.Id })).Items[0];
        item.EndDate.ShouldBe(monday);
        item.StartTime.ShouldBe(default);
        item.EndTime.ShouldBe(default);
        item.AttendanceHours.ShouldBe(4);
        item.TotalAttendDays.ShouldBe(0.5);
    }

    /// <summary>Legacy lines 279-290: two Day entries of one type may not share a date.</summary>
    [Fact]
    public async Task Should_Refuse_Second_Day_Entry_On_Same_Date_Of_Same_Type()
    {
        var employee = CreateTestEmployee("EAT106");
        var attendanceType = CreateTestAttendanceType("ATT106");
        var day = new DateTime(2024, 4, 1);

        await _appService.CreateOrEdit(DayEntry(employee.Id, attendanceType.Id, day));

        var exception = await Assert.ThrowsAsync<UserFriendlyException>(() =>
            _appService.CreateOrEdit(DayEntry(employee.Id, attendanceType.Id, day)));

        exception.Message.ShouldContain("Employee Attendance entry already present");
        exception.Details.ShouldContain("01/04/2024");
        exception.Details.ShouldContain("EAT106");
    }

    /// <summary>
    /// Legacy lines 267-290: duplicates are per attendance type, and a Day entry is only checked against Day
    /// entries, so a Day entry inside a Period of the same type, and the same date under another type, are fine.
    /// </summary>
    [Fact]
    public async Task Should_Allow_Day_Entry_Inside_A_Period_And_Same_Date_Under_Another_Type()
    {
        var employee = CreateTestEmployee("EAT107");
        var typeA = CreateTestAttendanceType("ATT107A");
        var typeB = CreateTestAttendanceType("ATT107B");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeAttendanceDto
        {
            EmployeeId = employee.Id,
            AttendanceTypeId = typeA.Id,
            AttendanceUnit = AttendanceUnit.Period,
            StartDate = new DateTime(2024, 4, 1),
            EndDate = new DateTime(2024, 4, 10)
        });

        await _appService.CreateOrEdit(DayEntry(employee.Id, typeA.Id, new DateTime(2024, 4, 5)));
        await _appService.CreateOrEdit(DayEntry(employee.Id, typeB.Id, new DateTime(2024, 4, 5)));

        var result = await _appService.GetAll(new GetAllEmployeeAttendancesInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(3);
    }

    /// <summary>Legacy lines 269-275: Period and Hours entries of one type may not overlap each other.</summary>
    [Fact]
    public async Task Should_Refuse_Hours_Entry_Inside_A_Period_Of_Same_Type()
    {
        var employee = CreateTestEmployee("EAT108");
        var attendanceType = CreateTestAttendanceType("ATT108");
        GiveFridayOff(employee.Id);

        await _appService.CreateOrEdit(new CreateOrEditEmployeeAttendanceDto
        {
            EmployeeId = employee.Id,
            AttendanceTypeId = attendanceType.Id,
            AttendanceUnit = AttendanceUnit.Period,
            StartDate = new DateTime(2024, 4, 1),
            EndDate = new DateTime(2024, 4, 3)
        });

        await Assert.ThrowsAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            new CreateOrEditEmployeeAttendanceDto
            {
                EmployeeId = employee.Id,
                AttendanceTypeId = attendanceType.Id,
                AttendanceUnit = AttendanceUnit.Hours,
                StartDate = new DateTime(2024, 4, 2),
                EndDate = new DateTime(2024, 4, 2),
                AttendanceHours = 2
            }));
    }

    /// <summary>Editing an entry does not trip the duplicate check against itself.</summary>
    [Fact]
    public async Task Should_Allow_Editing_An_Entry_Without_Tripping_Its_Own_Duplicate_Check()
    {
        var employee = CreateTestEmployee("EAT109");
        var attendanceType = CreateTestAttendanceType("ATT109");
        var day = new DateTime(2024, 4, 1);

        await _appService.CreateOrEdit(DayEntry(employee.Id, attendanceType.Id, day));
        var id = (await _appService.GetAll(new GetAllEmployeeAttendancesInput { EmployeeId = employee.Id })).Items[0].Id;

        var edit = DayEntry(employee.Id, attendanceType.Id, day);
        edit.Id = id;
        edit.TotalAttendDays = 0.5;
        await _appService.CreateOrEdit(edit);

        var forEdit = await _appService.GetEmployeeAttendanceForEdit(new Abp.Application.Services.Dto.EntityDto(id));
        forEdit.EmployeeAttendance.TotalAttendDays.ShouldBe(0.5);
        forEdit.EmployeeCode.ShouldBe("EAT109");
        forEdit.EmployeeFullNameEn.ShouldBe("F L");
    }

    /// <summary>The form's live calculation: what would be saved, without saving it.</summary>
    [Fact]
    public async Task Should_Calculate_Without_Saving()
    {
        var employee = CreateTestEmployee("EAT110");
        var attendanceType = CreateTestAttendanceType("ATT110");

        var result = await _appService.CalculateEmployeeAttendance(new CreateOrEditEmployeeAttendanceDto
        {
            EmployeeId = employee.Id,
            AttendanceTypeId = attendanceType.Id,
            AttendanceUnit = AttendanceUnit.Period,
            StartDate = new DateTime(2024, 4, 1),
            EndDate = new DateTime(2024, 4, 5)
        });

        result.Error.ShouldBeNull();
        result.TotalAttendDays.ShouldBe(5);
        (await _appService.GetAll(new GetAllEmployeeAttendancesInput { EmployeeId = employee.Id })).TotalCount.ShouldBe(0);
    }

    /// <summary>A rule the entry breaks comes back as text for the form, not as an error.</summary>
    [Fact]
    public async Task Should_Return_Calculation_Problem_As_Error_Text()
    {
        var employee = CreateTestEmployee("EAT111");
        var attendanceType = CreateTestAttendanceType("ATT111");

        var result = await _appService.CalculateEmployeeAttendance(new CreateOrEditEmployeeAttendanceDto
        {
            EmployeeId = employee.Id,
            AttendanceTypeId = attendanceType.Id,
            AttendanceUnit = AttendanceUnit.Hours,
            StartDate = new DateTime(2024, 4, 1),
            AttendanceHours = 0
        });

        result.Error.ShouldContain("Attendance Hours cannot be blank or zero");
        result.EndDate.ShouldBe(new DateTime(2024, 4, 1));
    }

    /// <summary>
    /// The form asks for a preview as soon as it opens, before the employee and type are chosen. That must give
    /// an empty result, not the "request is not valid" error the save-time rules would raise.
    /// </summary>
    [Fact]
    public async Task Should_Preview_Half_Filled_Form_Without_Validation_Error()
    {
        var result = await _appService.CalculateEmployeeAttendance(new CreateOrEditEmployeeAttendanceDto
        {
            EmployeeId = 0,
            AttendanceTypeId = 0,
            AttendanceUnit = AttendanceUnit.Period,
            StartDate = new DateTime(2024, 4, 1),
            EndDate = new DateTime(2024, 4, 1)
        });

        result.Error.ShouldBeNull();
        result.TotalAttendDays.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Filter_List_By_Employee_Code_And_Offer_Employees_For_Lookup()
    {
        var first = CreateTestEmployee("EATF01");
        var second = CreateTestEmployee("EATF02");
        var attendanceType = CreateTestAttendanceType("ATTF");

        await _appService.CreateOrEdit(DayEntry(first.Id, attendanceType.Id, new DateTime(2024, 4, 1)));
        await _appService.CreateOrEdit(DayEntry(second.Id, attendanceType.Id, new DateTime(2024, 4, 1)));

        var filtered = await _appService.GetAll(new GetAllEmployeeAttendancesInput { Filter = "EATF02" });
        filtered.TotalCount.ShouldBe(1);
        filtered.Items[0].EmployeeCode.ShouldBe("EATF02");

        var lookup = await _appService.GetEmployeesForLookup(new GetEmployeeAttendanceEmployeesInput { Filter = "EATF0" });
        lookup.Items.Select(e => e.Code).ShouldBe(new[] { "EATF01", "EATF02" });
    }

    private static CreateOrEditEmployeeAttendanceDto DayEntry(int employeeId, int attendanceTypeId, DateTime day) => new()
    {
        EmployeeId = employeeId,
        AttendanceTypeId = attendanceTypeId,
        AttendanceUnit = AttendanceUnit.Day,
        StartDate = day,
        EndDate = day,
        TotalAttendDays = 1
    };

    /// <summary>Gives the employee a weekly duty period whose Friday duty is a weekly off.</summary>
    private void GiveFridayOff(int employeeId)
    {
        UsingDbContext(context =>
        {
            var tenantId = AbpSession.TenantId ?? 1;
            var working = context.Set<HCMv3.TimeManagement.Duty>().Add(new HCMv3.TimeManagement.Duty
            {
                TenantId = tenantId,
                Code = Guid.NewGuid().ToString("N").Substring(0, 6),
                NameEn = "Work",
                NameAr = "Work",
                StartTime = new TimeSpan(8, 0, 0),
                EndTime = new TimeSpan(16, 0, 0)
            }).Entity;
            var off = context.Set<HCMv3.TimeManagement.Duty>().Add(new HCMv3.TimeManagement.Duty
            {
                TenantId = tenantId,
                Code = Guid.NewGuid().ToString("N").Substring(0, 6),
                NameEn = "Friday Off",
                NameAr = "Friday Off",
                IsWeeklyOff = true
            }).Entity;
            context.SaveChanges();

            var period = context.Set<HCMv3.TimeManagement.DutyPeriod>().Add(new HCMv3.TimeManagement.DutyPeriod
            {
                TenantId = tenantId,
                NameEn = "KW",
                NameAr = "KW",
                StartDate = new DateTime(2020, 1, 1),
                EndDate = new DateTime(2035, 12, 31),
                SundayDutyId = working.Id,
                MondayDutyId = working.Id,
                TuesdayDutyId = working.Id,
                WednesdayDutyId = working.Id,
                ThursdayDutyId = working.Id,
                FridayDutyId = off.Id,
                SaturdayDutyId = working.Id
            }).Entity;
            context.SaveChanges();

            context.Set<HCMv3.TimeManagement.EmployeeDutyPeriod>().Add(new HCMv3.TimeManagement.EmployeeDutyPeriod
            {
                TenantId = tenantId,
                EmployeeId = employeeId,
                DutyPeriodId = period.Id,
                StartDate = new DateTime(2020, 1, 1),
                EndDate = new DateTime(2035, 12, 31)
            });
        });
    }

    private void SetAttendanceOnWeekOff(bool enabled)
    {
        UsingDbContext(context =>
        {
            var tenantId = AbpSession.TenantId ?? 1;
            var settings = context.Set<HCMv3.SystemSettings.ManageTimeSettings>().FirstOrDefault(s => s.TenantId == tenantId);
            if (settings == null)
            {
                settings = context.Set<HCMv3.SystemSettings.ManageTimeSettings>()
                    .Add(new HCMv3.SystemSettings.ManageTimeSettings { TenantId = tenantId }).Entity;
            }

            settings.EnableAttendanceOnWeekOff = enabled;
            settings.EnableAttendanceOnRestDay = true;
        });
    }

    /// <summary>Legacy <c>GetPlannedminutes</c> (AMK #2267): hourly attendance may not start on a week-off unless allowed.</summary>
    [Fact]
    public async Task Should_Refuse_Attendance_Starting_On_A_Week_Off_Unless_Time_Settings_Allow_It()
    {
        var employee = CreateTestEmployee("EAT300");
        var attendanceType = CreateTestAttendanceType("ATT300");
        GiveFridayOff(employee.Id);
        var friday = new DateTime(2024, 4, 5);

        SetAttendanceOnWeekOff(false);
        var exception = await Assert.ThrowsAsync<UserFriendlyException>(() => _appService.CreateOrEdit(
            new CreateOrEditEmployeeAttendanceDto
            {
                EmployeeId = employee.Id,
                AttendanceTypeId = attendanceType.Id,
                AttendanceUnit = AttendanceUnit.Hours, AttendanceHours = 2,
                StartDate = friday,
                EndDate = friday
            }));
        exception.Message.ShouldContain("Friday Off");

        SetAttendanceOnWeekOff(true);
        await _appService.CreateOrEdit(new CreateOrEditEmployeeAttendanceDto
        {
            EmployeeId = employee.Id,
            AttendanceTypeId = attendanceType.Id,
            AttendanceUnit = AttendanceUnit.Hours, AttendanceHours = 2,
            StartDate = friday,
            EndDate = friday
        });

        var result = await _appService.GetAll(new GetAllEmployeeAttendancesInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(1);
    }

    /// <summary>
    /// Legacy checked the week-off only while turning hours into days (<c>GetPlannedminutes</c>), so a Day or
    /// plain Period entry on a week-off is accepted whatever the Time Settings say.
    /// </summary>
    [Fact]
    public async Task Should_Accept_Day_And_Period_Entries_On_A_Week_Off()
    {
        var employee = CreateTestEmployee("EAT301");
        var dayType = CreateTestAttendanceType("ATT301D");
        var periodType = CreateTestAttendanceType("ATT301P");
        GiveFridayOff(employee.Id);
        SetAttendanceOnWeekOff(false);
        var friday = new DateTime(2024, 4, 5);

        await _appService.CreateOrEdit(DayEntry(employee.Id, dayType.Id, friday));
        await _appService.CreateOrEdit(new CreateOrEditEmployeeAttendanceDto
        {
            EmployeeId = employee.Id,
            AttendanceTypeId = periodType.Id,
            AttendanceUnit = AttendanceUnit.Period,
            StartDate = friday,
            EndDate = friday.AddDays(2)
        });

        var result = await _appService.GetAll(new GetAllEmployeeAttendancesInput { EmployeeId = employee.Id });
        result.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Throw_When_EndDate_Earlier_Than_StartDate()
    {
        //Arrange
        var employee = CreateTestEmployee("EAT200");
        var attendanceType = CreateTestAttendanceType("ATT200");

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeAttendanceDto
            {
                EmployeeId = employee.Id,
                AttendanceTypeId = attendanceType.Id,
                AttendanceUnit = AttendanceUnit.Day,
                StartDate = new DateTime(2024, 4, 10),
                EndDate = new DateTime(2024, 4, 1)
            }));
    }

    [Fact]
    public async Task Should_Throw_On_Overlapping_Period_Attendance()
    {
        //Arrange
        var employee = CreateTestEmployee("EAT300");
        var attendanceType = CreateTestAttendanceType("ATT300");

        await _appService.CreateOrEdit(new CreateOrEditEmployeeAttendanceDto
        {
            EmployeeId = employee.Id,
            AttendanceTypeId = attendanceType.Id,
            AttendanceUnit = AttendanceUnit.Period,
            StartDate = new DateTime(2024, 5, 1),
            EndDate = new DateTime(2024, 5, 10)
        });

        //Act & Assert
        await Assert.ThrowsAsync<UserFriendlyException>(async () =>
            await _appService.CreateOrEdit(new CreateOrEditEmployeeAttendanceDto
            {
                EmployeeId = employee.Id,
                AttendanceTypeId = attendanceType.Id,
                AttendanceUnit = AttendanceUnit.Period,
                StartDate = new DateTime(2024, 5, 5),
                EndDate = new DateTime(2024, 5, 15)
            }));
    }
}
