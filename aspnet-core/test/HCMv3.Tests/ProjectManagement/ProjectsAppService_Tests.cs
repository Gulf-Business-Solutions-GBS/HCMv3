using System;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.ProjectManagement;
using HCMv3.ProjectManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.ProjectManagement;

// ReSharper disable once InconsistentNaming
public class ProjectsAppService_Tests : ProjectManagementAppServiceTestBase
{
    private ProjectsAppService CreateAppService()
    {
        return CreateService(() => new ProjectsAppService(FakeRepository.For<Project>(Context), FakeRepository.For<ProjectWageType>(Context)));
    }

    private int CreateProjectType()
    {
        var entity = new ProjectType
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = "PT1",
            NameEn = "Construction",
            NameAr = "بناء"
        };
        Context.ProjectTypes.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    [Fact]
    public async Task Should_Create_And_Retrieve_Project()
    {
        var projectTypeId = CreateProjectType();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditProjectDto
        {
            NameEn = "Tower A",
            NameAr = "برج أ",
            ProjectTypeId = projectTypeId,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31),
            Comments = "First project"
        });

        var result = await service.GetAll(new GetAllProjectsInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].NameEn.ShouldBe("Tower A");
        result.Items[0].Code.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task Should_Throw_When_NameEn_Duplicate()
    {
        var projectTypeId = CreateProjectType();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditProjectDto
        {
            NameEn = "Tower A",
            NameAr = "A",
            ProjectTypeId = projectTypeId,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31)
        });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            service.CreateOrEdit(new CreateOrEditProjectDto
            {
                NameEn = "Tower A",
                NameAr = "B",
                ProjectTypeId = projectTypeId,
                StartDate = new DateTime(2026, 1, 1),
                EndDate = new DateTime(2026, 12, 31)
            }));
    }

    private int CreateWageType(string code)
    {
        var wageType = new HCMv3.PayrollManagement.WageType
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            NameEn = code,
            NameAr = code
        };
        Context.WageTypes.Add(wageType);
        Context.SaveChanges();
        return wageType.Id;
    }

    private CreateOrEditProjectDto NewProject(int projectTypeId, System.Collections.Generic.List<int> wageTypeIds)
    {
        return new CreateOrEditProjectDto
        {
            NameEn = "Tower B",
            NameAr = "برج ب",
            ProjectTypeId = projectTypeId,
            StartDate = new DateTime(2026, 1, 1),
            EndDate = new DateTime(2026, 12, 31),
            WageTypeIds = wageTypeIds
        };
    }

    [Fact]
    public async Task Should_Save_And_Return_WageTypes_With_Project()
    {
        var projectTypeId = CreateProjectType();
        var w1 = CreateWageType("W1");
        var w2 = CreateWageType("W2");
        var service = CreateAppService();

        await service.CreateOrEdit(NewProject(projectTypeId, new() { w1, w2 }));
        var id = System.Linq.Enumerable.Single(Context.Projects).Id;

        var edit = await service.GetProjectForEdit(new Abp.Application.Services.Dto.EntityDto(id));

        edit.Project.WageTypeIds.ShouldBe(new[] { w1, w2 });
    }

    [Fact]
    public async Task Should_Replace_WageTypes_On_Update()
    {
        var projectTypeId = CreateProjectType();
        var w1 = CreateWageType("W1");
        var w2 = CreateWageType("W2");
        var w3 = CreateWageType("W3");
        var service = CreateAppService();
        await service.CreateOrEdit(NewProject(projectTypeId, new() { w1, w2 }));
        var id = System.Linq.Enumerable.Single(Context.Projects).Id;
        var edit = (await service.GetProjectForEdit(new Abp.Application.Services.Dto.EntityDto(id))).Project;

        edit.WageTypeIds = new() { w2, w3 };
        await service.CreateOrEdit(edit);

        var saved = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(Context.ProjectWageTypes, w => w.WageTypeId));
        saved.ShouldBe(new[] { w2, w3 }, ignoreOrder: true);
    }

    [Fact]
    public async Task Should_Leave_WageTypes_Unchanged_When_Null()
    {
        var projectTypeId = CreateProjectType();
        var w1 = CreateWageType("W1");
        var service = CreateAppService();
        await service.CreateOrEdit(NewProject(projectTypeId, new() { w1 }));
        var id = System.Linq.Enumerable.Single(Context.Projects).Id;
        var edit = (await service.GetProjectForEdit(new Abp.Application.Services.Dto.EntityDto(id))).Project;

        edit.WageTypeIds = null;
        edit.Comments = "changed";
        await service.CreateOrEdit(edit);

        System.Linq.Enumerable.Count(Context.ProjectWageTypes).ShouldBe(1);
    }

    [Fact]
    public async Task Should_Throw_When_WageType_Repeated()
    {
        var projectTypeId = CreateProjectType();
        var w1 = CreateWageType("W1");

        await Should.ThrowAsync<UserFriendlyException>(() =>
            CreateAppService().CreateOrEdit(NewProject(projectTypeId, new() { w1, w1 })));
    }

    [Fact]
    public async Task Should_Delete_WageTypes_With_Project()
    {
        var projectTypeId = CreateProjectType();
        var w1 = CreateWageType("W1");
        var service = CreateAppService();
        await service.CreateOrEdit(NewProject(projectTypeId, new() { w1 }));
        var id = System.Linq.Enumerable.Single(Context.Projects).Id;

        await service.Delete(new Abp.Application.Services.Dto.EntityDto(id));

        System.Linq.Enumerable.Count(Context.ProjectWageTypes).ShouldBe(0);
    }
}
