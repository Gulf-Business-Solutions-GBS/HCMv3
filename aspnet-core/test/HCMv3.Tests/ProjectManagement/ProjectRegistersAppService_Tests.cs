using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Domain.Entities;
using HCMv3.PayrollManagement;
using HCMv3.ProjectManagement;
using HCMv3.ProjectManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.ProjectManagement;

// ReSharper disable once InconsistentNaming
public class ProjectRegistersAppService_Tests : ProjectManagementAppServiceTestBase
{
    private ProjectRegistersAppService CreateAppService()
    {
        return CreateService(() => new ProjectRegistersAppService(
            FakeRepository.For<ProjectRegister>(Context),
            FakeRepository.For<ProjectRegisterDetail>(Context)));
    }

    private int CreateProject(string code = "P1")
    {
        var projectType = new ProjectType
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = "PT" + code,
            NameEn = "Type",
            NameAr = "Type"
        };
        Context.ProjectTypes.Add(projectType);
        Context.SaveChanges();

        var project = new Project
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            NameEn = "Project " + code,
            NameAr = "Project " + code,
            ProjectTypeId = projectType.Id,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31)
        };
        Context.Projects.Add(project);
        Context.SaveChanges();
        return project.Id;
    }

    private int CreateWageType(string code = "WT1")
    {
        var wageType = new WageType
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            NameEn = "Wage " + code,
            NameAr = "Wage " + code
        };
        Context.WageTypes.Add(wageType);
        Context.SaveChanges();
        return wageType.Id;
    }

    private async Task<int> CreateRegisterWithLines(ProjectRegistersAppService service, int employeeId,
        params ProjectRegisterLineDto[] lines)
    {
        await service.CreateOrEdit(new CreateOrEditProjectRegisterDto
        {
            EmployeeId = employeeId,
            Period = new DateTime(2026, 1, 1),
            Details = lines.ToList()
        });

        return Context.ProjectRegisters.Single(r => r.EmployeeId == employeeId).Id;
    }

    [Fact]
    public async Task Should_Create_And_Retrieve_ProjectRegister()
    {
        var employeeId = CreateEmployee();
        var employee = Context.Employees.Single(e => e.Id == employeeId);
        employee.Code = "E1";
        employee.FullNameEn = "First Last";
        Context.SaveChanges();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditProjectRegisterDto
        {
            EmployeeId = employeeId,
            Period = new DateTime(2026, 1, 1)
        });

        var result = await service.GetAll(new GetAllProjectRegistersInput { EmployeeId = employeeId });
        result.TotalCount.ShouldBe(1);
        result.Items[0].EmployeeCode.ShouldBe("E1");
        result.Items[0].EmployeeName.ShouldBe("First Last");
    }

    [Fact]
    public async Task Should_Filter_By_Employee_Code_Or_Name()
    {
        var firstId = CreateEmployee();
        var secondId = CreateEmployee();
        var first = Context.Employees.Single(e => e.Id == firstId);
        first.Code = "E100";
        first.FullNameEn = "Alice Smith";
        var second = Context.Employees.Single(e => e.Id == secondId);
        second.Code = "E200";
        second.FullNameEn = "Bob Jones";
        Context.SaveChanges();

        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditProjectRegisterDto { EmployeeId = firstId, Period = new DateTime(2026, 1, 1) });
        await service.CreateOrEdit(new CreateOrEditProjectRegisterDto { EmployeeId = secondId, Period = new DateTime(2026, 1, 1) });

        var byCode = await service.GetAll(new GetAllProjectRegistersInput { Filter = "E200" });
        byCode.TotalCount.ShouldBe(1);
        byCode.Items[0].EmployeeId.ShouldBe(secondId);

        var byName = await service.GetAll(new GetAllProjectRegistersInput { Filter = " Alice " });
        byName.TotalCount.ShouldBe(1);
        byName.Items[0].EmployeeId.ShouldBe(firstId);
    }

    [Fact]
    public async Task Should_Sort_By_Employee_Code()
    {
        var firstId = CreateEmployee();
        var secondId = CreateEmployee();
        Context.Employees.Single(e => e.Id == firstId).Code = "B";
        Context.Employees.Single(e => e.Id == secondId).Code = "A";
        Context.SaveChanges();

        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditProjectRegisterDto { EmployeeId = firstId, Period = new DateTime(2026, 1, 1) });
        await service.CreateOrEdit(new CreateOrEditProjectRegisterDto { EmployeeId = secondId, Period = new DateTime(2026, 1, 1) });

        var result = await service.GetAll(new GetAllProjectRegistersInput { Sorting = "employee.code asc" });

        result.Items.Select(i => i.EmployeeCode).ShouldBe(new[] { "A", "B" });
    }

    [Fact]
    public async Task Should_Create_Register_With_Its_Detail_Lines()
    {
        var employeeId = CreateEmployee();
        var projectId = CreateProject();
        var wageTypeId = CreateWageType();
        var service = CreateAppService();

        var registerId = await CreateRegisterWithLines(service, employeeId,
            new ProjectRegisterLineDto { ProjectId = projectId, WageTypeId = wageTypeId, Number = 5, Amount = 500 });

        var details = Context.ProjectRegisterDetails.Where(d => d.ProjectRegisterId == registerId).ToList();
        details.Count.ShouldBe(1);
        details[0].Number.ShouldBe(5);
        details[0].Amount.ShouldBe(500);
        details[0].TenantId.ShouldBe(AbpSession.TenantId ?? 0);
    }

    [Fact]
    public async Task Should_Return_Detail_Lines_With_Names_For_Edit()
    {
        var employeeId = CreateEmployee();
        var projectId = CreateProject();
        var wageTypeId = CreateWageType();
        var service = CreateAppService();
        var registerId = await CreateRegisterWithLines(service, employeeId,
            new ProjectRegisterLineDto { ProjectId = projectId, WageTypeId = wageTypeId, Number = 2, Amount = 20 });

        var output = await service.GetProjectRegisterForEdit(new EntityDto(registerId));

        output.ProjectRegister.EmployeeId.ShouldBe(employeeId);
        output.ProjectRegister.Details.Count.ShouldBe(1);
        output.ProjectRegister.Details[0].ProjectName.ShouldBe("Project P1");
        output.ProjectRegister.Details[0].WageTypeName.ShouldBe("Wage WT1");
        output.ProjectRegister.Details[0].Amount.ShouldBe(20);
    }

    [Fact]
    public async Task Should_Add_Change_And_Remove_Lines_On_Update()
    {
        var employeeId = CreateEmployee();
        var projectId = CreateProject();
        var otherProjectId = CreateProject("P2");
        var wageTypeId = CreateWageType();
        var service = CreateAppService();
        var registerId = await CreateRegisterWithLines(service, employeeId,
            new ProjectRegisterLineDto { ProjectId = projectId, WageTypeId = wageTypeId, Number = 1, Amount = 10 },
            new ProjectRegisterLineDto { ProjectId = projectId, WageTypeId = wageTypeId, Number = 2, Amount = 20 });
        var saved = Context.ProjectRegisterDetails.Where(d => d.ProjectRegisterId == registerId).OrderBy(d => d.Id).ToList();

        await service.CreateOrEdit(new CreateOrEditProjectRegisterDto
        {
            Id = registerId,
            EmployeeId = employeeId,
            Period = new DateTime(2026, 2, 1),
            Details = new List<ProjectRegisterLineDto>
            {
                new() { Id = saved[0].Id, ProjectId = otherProjectId, WageTypeId = wageTypeId, Number = 3, Amount = 30 },
                new() { ProjectId = projectId, WageTypeId = wageTypeId, Number = 4, Amount = 40 }
            }
        });

        var lines = Context.ProjectRegisterDetails.Where(d => d.ProjectRegisterId == registerId).OrderBy(d => d.Id).ToList();
        lines.Count.ShouldBe(2);
        lines[0].Id.ShouldBe(saved[0].Id);
        lines[0].ProjectId.ShouldBe(otherProjectId);
        lines[0].Amount.ShouldBe(30);
        lines[1].Amount.ShouldBe(40);
        Context.ProjectRegisters.Single(r => r.Id == registerId).Period.ShouldBe(new DateTime(2026, 2, 1));
    }

    [Fact]
    public async Task Should_Leave_Lines_Untouched_When_Details_Not_Sent()
    {
        var employeeId = CreateEmployee();
        var projectId = CreateProject();
        var wageTypeId = CreateWageType();
        var service = CreateAppService();
        var registerId = await CreateRegisterWithLines(service, employeeId,
            new ProjectRegisterLineDto { ProjectId = projectId, WageTypeId = wageTypeId, Number = 1, Amount = 10 });

        await service.CreateOrEdit(new CreateOrEditProjectRegisterDto
        {
            Id = registerId,
            EmployeeId = employeeId,
            Period = new DateTime(2026, 3, 1),
            Details = null
        });

        Context.ProjectRegisterDetails.Count(d => d.ProjectRegisterId == registerId).ShouldBe(1);
    }

    [Fact]
    public async Task Should_Not_Change_A_Line_Of_Another_Register()
    {
        var projectId = CreateProject();
        var wageTypeId = CreateWageType();
        var service = CreateAppService();
        var firstEmployeeId = CreateEmployee();
        var secondEmployeeId = CreateEmployee();
        var firstRegisterId = await CreateRegisterWithLines(service, firstEmployeeId,
            new ProjectRegisterLineDto { ProjectId = projectId, WageTypeId = wageTypeId, Number = 1, Amount = 10 });
        var secondRegisterId = await CreateRegisterWithLines(service, secondEmployeeId);
        var foreignLineId = Context.ProjectRegisterDetails.Single(d => d.ProjectRegisterId == firstRegisterId).Id;

        await Should.ThrowAsync<EntityNotFoundException>(() => service.CreateOrEdit(new CreateOrEditProjectRegisterDto
        {
            Id = secondRegisterId,
            EmployeeId = secondEmployeeId,
            Period = new DateTime(2026, 1, 1),
            Details = new List<ProjectRegisterLineDto>
            {
                new() { Id = foreignLineId, ProjectId = projectId, WageTypeId = wageTypeId, Number = 9, Amount = 99 }
            }
        }));

        Context.ProjectRegisterDetails.Single(d => d.Id == foreignLineId).Amount.ShouldBe(10);
    }

    [Fact]
    public async Task Should_Delete_Register_With_Its_Lines()
    {
        var employeeId = CreateEmployee();
        var projectId = CreateProject();
        var wageTypeId = CreateWageType();
        var service = CreateAppService();
        var registerId = await CreateRegisterWithLines(service, employeeId,
            new ProjectRegisterLineDto { ProjectId = projectId, WageTypeId = wageTypeId, Number = 1, Amount = 10 });

        await service.Delete(new EntityDto(registerId));

        Context.ProjectRegisters.Any(r => r.Id == registerId).ShouldBeFalse();
        Context.ProjectRegisterDetails.Any(d => d.ProjectRegisterId == registerId).ShouldBeFalse();
    }
}
