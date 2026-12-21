using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.Workflow;
using HCMv3.Workflow.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.Workflow;

// ReSharper disable once InconsistentNaming
public class WorkflowGroupsAppService_Tests : WorkflowAppServiceTestBase
{
    private WorkflowGroupsAppService CreateAppService()
    {
        return CreateService(() => new WorkflowGroupsAppService(
            FakeRepository.For<WorkflowGroup>(Context),
            FakeRepository.For<WorkflowGroupDetail>(Context),
            FakeRepository.For<WorkflowGroupFieldAccess>(Context)));
    }

    [Fact]
    public async Task Should_Create_And_Retrieve_WorkflowGroup()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditWorkflowGroupDto
        {
            NameEn = "Default Group",
            NameAr = "المجموعة الافتراضية",
            IsDefault = true
        });

        var result = await service.GetAll(new GetAllWorkflowGroupsInput());
        result.TotalCount.ShouldBe(1);
        result.Items[0].IsDefault.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Throw_When_Second_Default_Group_Created()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditWorkflowGroupDto
        {
            NameEn = "Default Group",
            NameAr = "A",
            IsDefault = true
        });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            service.CreateOrEdit(new CreateOrEditWorkflowGroupDto
            {
                NameEn = "Another Group",
                NameAr = "B",
                IsDefault = true
            }));
    }

    [Fact]
    public async Task Should_Assign_The_Next_Code_When_Code_Is_Left_Blank()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditWorkflowGroupDto { Code = "7", NameEn = "Seven", NameAr = "S" });
        await service.CreateOrEdit(new CreateOrEditWorkflowGroupDto { NameEn = "Next", NameAr = "N" });

        Context.WorkflowGroups.Single(g => g.NameEn == "Next").Code.ShouldBe("8");
    }

    [Fact]
    public async Task Should_Use_English_Name_When_Arabic_Name_Is_Left_Blank()
    {
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditWorkflowGroupDto { NameEn = "Head Office" });

        Context.WorkflowGroups.Single().NameAr.ShouldBe("Head Office");
    }

    [Fact]
    public async Task Should_Throw_When_Code_Is_Already_Used()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditWorkflowGroupDto { Code = "A1", NameEn = "One", NameAr = "1" });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            service.CreateOrEdit(new CreateOrEditWorkflowGroupDto { Code = "A1", NameEn = "Two", NameAr = "2" }));
    }

    [Fact]
    public async Task Should_Throw_When_Name_Is_Already_Used()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditWorkflowGroupDto { NameEn = "One", NameAr = "1" });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            service.CreateOrEdit(new CreateOrEditWorkflowGroupDto { NameEn = "One", NameAr = "2" }));
    }

    [Fact]
    public async Task Should_Update_And_Delete_WorkflowGroup()
    {
        var service = CreateAppService();
        await service.CreateOrEdit(new CreateOrEditWorkflowGroupDto { NameEn = "One", NameAr = "1" });
        var id = Context.WorkflowGroups.Single().Id;

        var forEdit = await service.GetWorkflowGroupForEdit(new EntityDto(id));
        forEdit.WorkflowGroup.NameEn = "Renamed";
        await service.CreateOrEdit(forEdit.WorkflowGroup);

        Context.WorkflowGroups.Single().NameEn.ShouldBe("Renamed");

        await service.Delete(new EntityDto(id));

        (await service.GetAll(new GetAllWorkflowGroupsInput())).TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Copy_Group_With_Its_Details_And_Field_Access()
    {
        var service = CreateAppService();
        var sourceId = CreateGroupWithDetailAndFieldAccess();

        var copy = await service.Copy(new CopyWorkflowGroupInput { WorkflowGroupId = sourceId, NameEn = "Branch" });

        var group = Context.WorkflowGroups.Single(g => g.Id == copy.Id);
        group.NameEn.ShouldBe("Branch");
        group.NameAr.ShouldBe("Branch");
        group.IsDefault.ShouldBeFalse();
        group.Code.ShouldBe("2");

        var detail = Context.WorkflowGroupDetails.Single(d => d.WorkflowGroupId == copy.Id);
        detail.RequestTypeName.ShouldBe("EmployeeAbsence");
        detail.RequestSubTypeId.ShouldBe(5);
        detail.RequestAction.ShouldBe(WorkflowRequestAction.Cancellation);

        var fieldAccess = Context.WorkflowGroupFieldAccesses.Single(f => f.WorkflowGroupDetailId == detail.Id);
        fieldAccess.Step.ShouldBe(1);
        fieldAccess.Field.ShouldBe("Remarks");
        fieldAccess.IsVisible.ShouldBeTrue();
        fieldAccess.IsEditable.ShouldBeTrue();
        fieldAccess.IsRequired.ShouldBeFalse();

        // The source keeps its own line and field access.
        Context.WorkflowGroupDetails.Count(d => d.WorkflowGroupId == sourceId).ShouldBe(1);
    }

    [Fact]
    public async Task Should_Throw_When_Copy_Name_Is_Already_Used()
    {
        var service = CreateAppService();
        var sourceId = CreateGroupWithDetailAndFieldAccess();

        await Should.ThrowAsync<UserFriendlyException>(() =>
            service.Copy(new CopyWorkflowGroupInput { WorkflowGroupId = sourceId, NameEn = "Head Office" }));

        Context.WorkflowGroups.Count().ShouldBe(1);
    }

    private int CreateGroupWithDetailAndFieldAccess()
    {
        var tenantId = AbpSession.TenantId ?? 1;

        var requestMaster = new RequestMaster { TenantId = tenantId, Code = "1", NameEn = "Leave Chain", NameAr = "A" };
        var group = new WorkflowGroup { TenantId = tenantId, Code = "1", NameEn = "Head Office", NameAr = "HO", IsDefault = true };
        Context.RequestMasters.Add(requestMaster);
        Context.WorkflowGroups.Add(group);
        Context.SaveChanges();

        var detail = new WorkflowGroupDetail
        {
            TenantId = tenantId,
            WorkflowGroupId = group.Id,
            RequestMasterId = requestMaster.Id,
            RequestTypeName = "EmployeeAbsence",
            RequestSubTypeId = 5,
            RequestAction = WorkflowRequestAction.Cancellation
        };
        Context.WorkflowGroupDetails.Add(detail);
        Context.SaveChanges();

        Context.WorkflowGroupFieldAccesses.Add(new WorkflowGroupFieldAccess
        {
            TenantId = tenantId,
            WorkflowGroupDetailId = detail.Id,
            Step = 1,
            Field = "Remarks",
            IsVisible = true,
            IsEditable = true
        });
        Context.SaveChanges();

        return group.Id;
    }
}
