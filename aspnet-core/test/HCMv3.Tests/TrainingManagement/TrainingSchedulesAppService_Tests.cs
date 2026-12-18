using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.TrainingManagement;
using HCMv3.TrainingManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.TrainingManagement;

// ReSharper disable once InconsistentNaming
public class TrainingSchedulesAppService_Tests : TrainingManagementAppServiceTestBase
{
    private TrainingSchedulesAppService CreateAppService()
    {
        return CreateService(() => new TrainingSchedulesAppService(
            FakeRepository.For<TrainingSchedule>(Context),
            FakeRepository.For<TrainingAttendance>(Context)));
    }

    private static CreateOrEditTrainingScheduleDto NewSchedule(int courseId, params TrainingScheduleAttendanceLineDto[] lines)
    {
        return new CreateOrEditTrainingScheduleDto
        {
            NameEn = "Batch 1",
            NameAr = "الدفعة 1",
            TrainingCourseId = courseId,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 1, 10),
            TrainingAttendances = lines.ToList()
        };
    }

    private static TrainingScheduleAttendanceLineDto Line(int employeeId, int day, TrainingAttendanceStatus status = TrainingAttendanceStatus.Present, int? id = null)
    {
        return new TrainingScheduleAttendanceLineDto
        {
            Id = id,
            EmployeeId = employeeId,
            DayDate = new DateTime(2026, 1, day),
            Attendance = status
        };
    }

    private int SingleScheduleId() => Context.TrainingSchedules.Single().Id;

    [Fact]
    public async Task Should_Create_And_Retrieve_TrainingSchedule()
    {
        var courseId = CreateTrainingCourse();
        var service = CreateAppService();

        await service.CreateOrEdit(NewSchedule(courseId));

        var result = await service.GetAll(new GetAllTrainingSchedulesInput { TrainingCourseId = courseId });
        result.TotalCount.ShouldBe(1);
        result.Items[0].NameEn.ShouldBe("Batch 1");
        result.Items[0].TrainingCourseId.ShouldBe(courseId);
    }

    [Fact]
    public void Should_Default_Unit_To_Hours()
    {
        new CreateOrEditTrainingScheduleDto().Unit.ShouldBe(TrainingDurationUnit.Hours);
    }

    [Fact]
    public async Task Should_Save_Unit_And_Number()
    {
        var courseId = CreateTrainingCourse();
        var service = CreateAppService();
        var input = NewSchedule(courseId);
        input.Unit = TrainingDurationUnit.Day;
        input.Number = 3.5;

        await service.CreateOrEdit(input);

        var list = await service.GetAll(new GetAllTrainingSchedulesInput());
        list.Items[0].Unit.ShouldBe(TrainingDurationUnit.Day);
        list.Items[0].Number.ShouldBe(3.5);

        var forEdit = await service.GetTrainingScheduleForEdit(new EntityDto(SingleScheduleId()));
        forEdit.TrainingSchedule.Unit.ShouldBe(TrainingDurationUnit.Day);
        forEdit.TrainingSchedule.Number.ShouldBe(3.5);
    }

    [Fact]
    public async Task Should_Assign_Next_Code_When_Code_Is_Blank()
    {
        var courseId = CreateTrainingCourse();
        var service = CreateAppService();

        await service.CreateOrEdit(NewSchedule(courseId));

        Context.TrainingSchedules.Single().Code.ShouldBe("1");
    }

    [Fact]
    public async Task Should_Throw_When_EndDate_Earlier_Than_StartDate()
    {
        var courseId = CreateTrainingCourse();
        var service = CreateAppService();
        var input = NewSchedule(courseId);
        input.StartDate = new DateTime(2026, 1, 10);
        input.EndDate = new DateTime(2026, 1, 1);

        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(input));
    }

    [Fact]
    public async Task Should_Throw_When_NameEn_Duplicate()
    {
        var courseId = CreateTrainingCourse();
        var service = CreateAppService();

        await service.CreateOrEdit(NewSchedule(courseId));

        var second = NewSchedule(courseId);
        second.NameAr = "Other";
        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(second));
    }

    [Fact]
    public async Task Should_Save_Attendance_Rows_With_The_Schedule_And_Return_Them_For_Edit()
    {
        var courseId = CreateTrainingCourse();
        var employeeId = CreateEmployee("E1");
        var employee = Context.Employees.Find(employeeId);
        employee.FullNameEn = "Sara Ahmad";
        Context.SaveChanges();
        var service = CreateAppService();

        await service.CreateOrEdit(NewSchedule(courseId,
            Line(employeeId, 2),
            Line(employeeId, 3, TrainingAttendanceStatus.Absent)));

        var forEdit = await service.GetTrainingScheduleForEdit(new EntityDto(SingleScheduleId()));
        var rows = forEdit.TrainingSchedule.TrainingAttendances;
        rows.Count.ShouldBe(2);
        rows[0].DayDate.ShouldBe(new DateTime(2026, 1, 2));
        rows[0].Attendance.ShouldBe(TrainingAttendanceStatus.Present);
        rows[0].EmployeeCode.ShouldBe("E1");
        rows[0].EmployeeFullNameEn.ShouldBe("Sara Ahmad");
        rows[1].Attendance.ShouldBe(TrainingAttendanceStatus.Absent);
        Context.TrainingAttendances.All(a => a.TrainingScheduleId == SingleScheduleId()).ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Insert_Update_And_Delete_Attendance_Rows_On_Edit()
    {
        var courseId = CreateTrainingCourse();
        var employeeId = CreateEmployee();
        var service = CreateAppService();
        await service.CreateOrEdit(NewSchedule(courseId, Line(employeeId, 2), Line(employeeId, 3)));

        var forEdit = (await service.GetTrainingScheduleForEdit(new EntityDto(SingleScheduleId()))).TrainingSchedule;
        var kept = forEdit.TrainingAttendances.Single(r => r.DayDate.Day == 2);
        kept.Attendance = TrainingAttendanceStatus.Absent;
        forEdit.TrainingAttendances = new List<TrainingScheduleAttendanceLineDto> { kept, Line(employeeId, 5) };

        await service.CreateOrEdit(forEdit);

        var rows = Context.TrainingAttendances.OrderBy(a => a.DayDate).ToList();
        rows.Select(r => r.DayDate.Day).ShouldBe(new[] { 2, 5 });
        rows[0].Id.ShouldBe(kept.Id.Value);
        rows[0].Attendance.ShouldBe(TrainingAttendanceStatus.Absent);
    }

    [Fact]
    public async Task Should_Throw_When_Attendance_DayDate_Is_Outside_The_Schedule()
    {
        var courseId = CreateTrainingCourse();
        var employeeId = CreateEmployee();
        var service = CreateAppService();
        var input = NewSchedule(courseId, new TrainingScheduleAttendanceLineDto
        {
            EmployeeId = employeeId,
            DayDate = new DateTime(2026, 1, 11)
        });

        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(input));
        Context.TrainingSchedules.Count().ShouldBe(0);
    }

    [Fact]
    public async Task Should_Throw_When_Schedule_Dates_Are_Narrowed_Past_Existing_Attendance()
    {
        var courseId = CreateTrainingCourse();
        var employeeId = CreateEmployee();
        var service = CreateAppService();
        await service.CreateOrEdit(NewSchedule(courseId, Line(employeeId, 9)));

        var forEdit = (await service.GetTrainingScheduleForEdit(new EntityDto(SingleScheduleId()))).TrainingSchedule;
        forEdit.EndDate = new DateTime(2026, 1, 5);

        await Should.ThrowAsync<UserFriendlyException>(() => service.CreateOrEdit(forEdit));
    }

    [Fact]
    public async Task Should_Throw_When_Same_Employee_Twice_On_The_Same_Day()
    {
        var courseId = CreateTrainingCourse();
        var employeeId = CreateEmployee();
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() =>
            service.CreateOrEdit(NewSchedule(courseId, Line(employeeId, 2), Line(employeeId, 2, TrainingAttendanceStatus.Absent))));
    }

    [Fact]
    public async Task Should_Throw_When_Attendance_Row_Has_No_Employee()
    {
        var courseId = CreateTrainingCourse();
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() =>
            service.CreateOrEdit(NewSchedule(courseId, Line(0, 2))));
    }

    [Fact]
    public async Task Should_Delete_Attendance_With_The_Schedule()
    {
        var courseId = CreateTrainingCourse();
        var employeeId = CreateEmployee();
        var service = CreateAppService();
        await service.CreateOrEdit(NewSchedule(courseId, Line(employeeId, 2)));

        await service.Delete(new EntityDto(SingleScheduleId()));

        Context.TrainingSchedules.Count().ShouldBe(0);
        Context.TrainingAttendances.Count().ShouldBe(0);
    }
}
