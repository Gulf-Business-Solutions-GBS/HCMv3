using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.ProjectManagement;
using HCMv3.ProjectManagement.Dto;
using HCMv3.ProjectManagement.Services;
using HCMv3.SystemSettings;
using HCMv3.SystemSettings.Services;
using HCMv3.TimeManagement;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.ProjectManagement;

// ReSharper disable once InconsistentNaming
public class EmployeeProjectsAppService_Tests : ProjectManagementAppServiceTestBase
{
    private static readonly DateTime JanStart = new(2026, 1, 1);
    private static readonly DateTime JanEnd = new(2026, 1, 31);

    private EmployeeProjectsAppService CreateAppService()
    {
        var settings = Substitute.For<ISysSettingsAccessor>();
        settings.GetTimeSettingsAsync().Returns(Task.FromResult(new ManageTimeSettings()));
        var calculator = new EmployeeProjectDayCalculator(FakeRepository.For<TimeRegister>(Context), settings);

        return CreateService(() => new EmployeeProjectsAppService(
            FakeRepository.For<EmployeeProject>(Context),
            FakeRepository.For<EmployeeProjectDetail>(Context),
            FakeRepository.For<Project>(Context),
            calculator));
    }

    private int CreateProject(string code)
    {
        var projectType = new ProjectType
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = "PT" + code,
            NameEn = "Type " + code,
            NameAr = "Type " + code
        };
        Context.ProjectTypes.Add(projectType);
        Context.SaveChanges();

        var project = new Project
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            NameEn = code,
            NameAr = code,
            ProjectTypeId = projectType.Id,
            StartDate = JanStart,
            EndDate = new DateTime(2026, 12, 31)
        };
        Context.Projects.Add(project);
        Context.SaveChanges();
        return project.Id;
    }

    private static EmployeeProjectDetailLineDto Line(int projectId, DateTime start, DateTime end, double percentage = 0)
    {
        return new EmployeeProjectDetailLineDto
        {
            ProjectId = projectId,
            StartDate = start,
            EndDate = end,
            Percentage = percentage
        };
    }

    private static CreateOrEditEmployeeProjectDto Header(
        int employeeId,
        ProjectCostingMethod method,
        params EmployeeProjectDetailLineDto[] lines)
    {
        return new CreateOrEditEmployeeProjectDto
        {
            EmployeeId = employeeId,
            StartDate = JanStart,
            EndDate = JanEnd,
            CostingMethod = method,
            Details = lines.ToList()
        };
    }

    [Fact]
    public async Task Should_Create_Header_And_Details_Together()
    {
        var employeeId = CreateEmployee();
        var p1 = CreateProject("P1");
        var p2 = CreateProject("P2");
        var service = CreateAppService();
        Context.Employees.Single(e => e.Id == employeeId).FullNameEn = "Ali Hassan";
        Context.SaveChanges();

        await service.CreateOrEdit(Header(employeeId, ProjectCostingMethod.ActualDays,
            Line(p1, JanStart, new DateTime(2026, 1, 15)),
            Line(p2, new DateTime(2026, 1, 16), JanEnd)));

        var list = await service.GetAll(new GetAllEmployeeProjectsInput { EmployeeId = employeeId });
        list.TotalCount.ShouldBe(1);
        list.Items[0].CostingMethod.ShouldBe(ProjectCostingMethod.ActualDays);
        list.Items[0].EmployeeFullNameEn.ShouldBe("Ali Hassan");
        Context.EmployeeProjectDetails.Count(d => d.EmployeeProjectId == list.Items[0].Id).ShouldBe(2);
    }

    [Fact]
    public async Task Should_Return_Details_With_CalendarDays_And_WorkDays_For_Edit()
    {
        var employeeId = CreateEmployee();
        var p1 = CreateProject("P1");
        var service = CreateAppService();
        Context.TimeRegisters.Add(new TimeRegister
        {
            TenantId = AbpSession.TenantId ?? 1, EmployeeId = employeeId, DayDate = new DateTime(2026, 1, 2), ActualWorkingDay = 1
        });
        Context.TimeRegisters.Add(new TimeRegister
        {
            TenantId = AbpSession.TenantId ?? 1, EmployeeId = employeeId, DayDate = new DateTime(2026, 1, 3), RestDay = 1
        });
        Context.SaveChanges();

        await service.CreateOrEdit(Header(employeeId, ProjectCostingMethod.ActualDays, Line(p1, JanStart, new DateTime(2026, 1, 10))));
        var id = Context.EmployeeProjects.Single().Id;

        var output = await service.GetEmployeeProjectForEdit(new EntityDto(id));

        var detail = output.EmployeeProject.Details.ShouldHaveSingleItem();
        detail.ProjectNameEn.ShouldBe("P1");
        detail.CalendarDays.ShouldBe(10);
        detail.WorkDays.ShouldBe(2);
    }

    [Fact]
    public async Task Should_Update_Keep_Add_And_Remove_Detail_Rows()
    {
        var employeeId = CreateEmployee();
        var p1 = CreateProject("P1");
        var p2 = CreateProject("P2");
        var p3 = CreateProject("P3");
        var service = CreateAppService();
        await service.CreateOrEdit(Header(employeeId, ProjectCostingMethod.ActualDays,
            Line(p1, JanStart, new DateTime(2026, 1, 15)),
            Line(p2, new DateTime(2026, 1, 16), JanEnd)));
        var id = Context.EmployeeProjects.Single().Id;
        var edit = (await service.GetEmployeeProjectForEdit(new EntityDto(id))).EmployeeProject;
        var kept = edit.Details.Single(d => d.ProjectId == p1);
        kept.EndDate = new DateTime(2026, 1, 20);

        edit.Details = new List<EmployeeProjectDetailLineDto> { kept, Line(p3, new DateTime(2026, 1, 21), JanEnd) };
        await service.CreateOrEdit(edit);

        var rows = Context.EmployeeProjectDetails.Where(d => d.EmployeeProjectId == id).OrderBy(d => d.StartDate).ToList();
        rows.Count.ShouldBe(2);
        rows[0].Id.ShouldBe(kept.Id.Value);
        rows[0].EndDate.ShouldBe(new DateTime(2026, 1, 20));
        rows[1].ProjectId.ShouldBe(p3);
    }

    [Fact]
    public async Task Should_Throw_When_No_Detail_Rows()
    {
        var employeeId = CreateEmployee();
        var service = CreateAppService();

        await Should.ThrowAsync<UserFriendlyException>(() =>
            service.CreateOrEdit(Header(employeeId, ProjectCostingMethod.ActualDays)));
        Context.EmployeeProjects.Count().ShouldBe(0);
    }

    [Fact]
    public async Task Should_Throw_When_StartDate_Not_First_Day_Of_Month()
    {
        var employeeId = CreateEmployee();
        var p1 = CreateProject("P1");
        var input = Header(employeeId, ProjectCostingMethod.ActualDays, Line(p1, new DateTime(2026, 1, 5), JanEnd));
        input.StartDate = new DateTime(2026, 1, 5);

        await Should.ThrowAsync<UserFriendlyException>(() => CreateAppService().CreateOrEdit(input));
    }

    [Fact]
    public async Task Should_Throw_When_EndDate_Not_Last_Day_Of_Month()
    {
        var employeeId = CreateEmployee();
        var p1 = CreateProject("P1");
        var input = Header(employeeId, ProjectCostingMethod.ActualDays, Line(p1, JanStart, new DateTime(2026, 1, 30)));
        input.EndDate = new DateTime(2026, 1, 30);

        await Should.ThrowAsync<UserFriendlyException>(() => CreateAppService().CreateOrEdit(input));
    }

    [Fact]
    public async Task Should_Throw_When_Overlapping_With_Other_EmployeeProject_For_Same_Employee()
    {
        var employeeId = CreateEmployee();
        var p1 = CreateProject("P1");
        var service = CreateAppService();
        await service.CreateOrEdit(Header(employeeId, ProjectCostingMethod.ActualDays, Line(p1, JanStart, JanEnd)));

        await Should.ThrowAsync<UserFriendlyException>(() =>
            service.CreateOrEdit(Header(employeeId, ProjectCostingMethod.ActualDays, Line(p1, JanStart, JanEnd))));
    }

    [Fact]
    public async Task Should_Throw_When_Detail_Outside_Header_Period()
    {
        var employeeId = CreateEmployee();
        var p1 = CreateProject("P1");

        await Should.ThrowAsync<UserFriendlyException>(() =>
            CreateAppService().CreateOrEdit(Header(employeeId, ProjectCostingMethod.ActualDays,
                Line(p1, JanStart, new DateTime(2026, 2, 5)))));
    }

    [Fact]
    public async Task Should_Throw_When_Detail_EndDate_Before_StartDate()
    {
        var employeeId = CreateEmployee();
        var p1 = CreateProject("P1");

        await Should.ThrowAsync<UserFriendlyException>(() =>
            CreateAppService().CreateOrEdit(Header(employeeId, ProjectCostingMethod.ActualDays,
                Line(p1, new DateTime(2026, 1, 20), new DateTime(2026, 1, 10)))));
    }

    [Fact]
    public async Task Should_Throw_When_Detail_Project_Missing()
    {
        var employeeId = CreateEmployee();

        await Should.ThrowAsync<UserFriendlyException>(() =>
            CreateAppService().CreateOrEdit(Header(employeeId, ProjectCostingMethod.ActualDays, Line(0, JanStart, JanEnd))));
    }

    [Fact]
    public async Task Should_Throw_When_Same_Project_Overlaps_In_Detail_Rows()
    {
        var employeeId = CreateEmployee();
        var p1 = CreateProject("P1");

        await Should.ThrowAsync<UserFriendlyException>(() =>
            CreateAppService().CreateOrEdit(Header(employeeId, ProjectCostingMethod.ActualDays,
                Line(p1, JanStart, new DateTime(2026, 1, 15)),
                Line(p1, new DateTime(2026, 1, 10), JanEnd))));
    }

    [Fact]
    public async Task Should_Allow_Same_Project_In_Non_Overlapping_Rows()
    {
        var employeeId = CreateEmployee();
        var p1 = CreateProject("P1");

        await CreateAppService().CreateOrEdit(Header(employeeId, ProjectCostingMethod.ActualDays,
            Line(p1, JanStart, new DateTime(2026, 1, 15)),
            Line(p1, new DateTime(2026, 1, 16), JanEnd)));

        Context.EmployeeProjectDetails.Count().ShouldBe(2);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.5)]
    [InlineData(101)]
    public async Task Should_Throw_When_Percentage_Out_Of_Range(double percentage)
    {
        var employeeId = CreateEmployee();
        var p1 = CreateProject("P1");

        await Should.ThrowAsync<UserFriendlyException>(() =>
            CreateAppService().CreateOrEdit(Header(employeeId, ProjectCostingMethod.Percentage,
                Line(p1, JanStart, JanEnd, percentage))));
    }

    [Fact]
    public async Task Should_Throw_When_Percentage_Total_Exceeds_100()
    {
        var employeeId = CreateEmployee();
        var p1 = CreateProject("P1");
        var p2 = CreateProject("P2");

        await Should.ThrowAsync<UserFriendlyException>(() =>
            CreateAppService().CreateOrEdit(Header(employeeId, ProjectCostingMethod.Percentage,
                Line(p1, JanStart, JanEnd, 70),
                Line(p2, JanStart, JanEnd, 40))));
    }

    [Fact]
    public async Task Should_Allow_Percentage_Total_Of_Exactly_100()
    {
        var employeeId = CreateEmployee();
        var p1 = CreateProject("P1");
        var p2 = CreateProject("P2");

        await CreateAppService().CreateOrEdit(Header(employeeId, ProjectCostingMethod.Percentage,
            Line(p1, JanStart, JanEnd, 60),
            Line(p2, JanStart, JanEnd, 40)));

        Context.EmployeeProjectDetails.Sum(d => d.Percentage).ShouldBe(100);
    }

    [Fact]
    public async Task Should_Ignore_Percentage_Rules_When_Not_Percentage_Method()
    {
        var employeeId = CreateEmployee();
        var p1 = CreateProject("P1");

        await CreateAppService().CreateOrEdit(Header(employeeId, ProjectCostingMethod.ActualHours, Line(p1, JanStart, JanEnd, 0)));

        Context.EmployeeProjectDetails.Count().ShouldBe(1);
    }

    [Fact]
    public async Task Should_Delete_Header_And_Its_Details()
    {
        var employeeId = CreateEmployee();
        var p1 = CreateProject("P1");
        var service = CreateAppService();
        await service.CreateOrEdit(Header(employeeId, ProjectCostingMethod.ActualDays, Line(p1, JanStart, JanEnd)));
        var id = Context.EmployeeProjects.Single().Id;

        await service.Delete(new EntityDto(id));

        Context.EmployeeProjects.Count().ShouldBe(0);
        Context.EmployeeProjectDetails.Count().ShouldBe(0);
    }

    [Fact]
    public async Task Should_Filter_List_By_Employee_Code()
    {
        var employeeA = CreateEmployee();
        var employeeB = CreateEmployee();
        var p1 = CreateProject("P1");
        var service = CreateAppService();
        await service.CreateOrEdit(Header(employeeA, ProjectCostingMethod.ActualDays, Line(p1, JanStart, JanEnd)));
        await service.CreateOrEdit(Header(employeeB, ProjectCostingMethod.ActualDays, Line(p1, JanStart, JanEnd)));
        var employee = Context.Employees.Single(e => e.Id == employeeA);
        employee.Code = "EMP-A";
        Context.SaveChanges();

        var result = await service.GetAll(new GetAllEmployeeProjectsInput { Filter = "EMP-A" });

        result.Items.ShouldHaveSingleItem().EmployeeId.ShouldBe(employeeA);
    }

    [Fact]
    public async Task Should_Calculate_Days_For_Unsaved_Lines()
    {
        var employeeId = CreateEmployee();
        Context.TimeRegisters.Add(new TimeRegister
        {
            TenantId = AbpSession.TenantId ?? 1, EmployeeId = employeeId, DayDate = new DateTime(2026, 1, 5), ActualWorkingDay = 1
        });
        Context.SaveChanges();

        var result = await CreateAppService().CalculateDetailDays(new CalculateEmployeeProjectDaysInput
        {
            EmployeeId = employeeId,
            Lines = new List<EmployeeProjectDayRangeDto>
            {
                new() { StartDate = JanStart, EndDate = new DateTime(2026, 1, 10) },
                new() { StartDate = JanStart, EndDate = null }
            }
        });

        result.Items.Count.ShouldBe(2);
        result.Items[0].CalendarDays.ShouldBe(10);
        result.Items[0].WorkDays.ShouldBe(1);
        result.Items[1].CalendarDays.ShouldBe(0);
        result.Items[1].WorkDays.ShouldBe(0);
    }
}
