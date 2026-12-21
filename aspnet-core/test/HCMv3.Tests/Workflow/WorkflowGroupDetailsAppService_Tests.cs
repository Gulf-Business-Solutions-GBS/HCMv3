using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.Dependency;
using Abp.UI;
using HCMv3.Workflow;
using HCMv3.Workflow.Dto;
using NSubstitute;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.Workflow;

// ReSharper disable once InconsistentNaming
public class WorkflowGroupDetailsAppService_Tests : WorkflowAppServiceTestBase
{
    private WorkflowGroupDetailsAppService CreateAppService()
    {
        return CreateService(() => new WorkflowGroupDetailsAppService(
            FakeRepository.For<WorkflowGroupDetail>(Context),
            FakeRepository.For<RequestMaster>(Context),
            FakeRepository.For<WorkflowTransactionType>(Context),
            Substitute.For<IIocResolver>()));
    }

    private int CreateWorkflowGroup()
    {
        var entity = new WorkflowGroup
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = "1",
            NameEn = "Default",
            NameAr = "A"
        };
        Context.WorkflowGroups.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private int CreateRequestMaster(string code = "1", string nameEn = "Leave Request Workflow")
    {
        var entity = new RequestMaster
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            NameEn = nameEn,
            NameAr = nameEn
        };
        Context.RequestMasters.Add(entity);
        Context.SaveChanges();
        return entity.Id;
    }

    private void CreateTransactionType(string code, string nameEn, string subTypeSource = null, bool isActive = true)
    {
        Context.WorkflowTransactionTypes.Add(new WorkflowTransactionType
        {
            TenantId = AbpSession.TenantId ?? 1,
            Code = code,
            NameEn = nameEn,
            NameAr = nameEn,
            SubTypeSource = subTypeSource,
            IsActive = isActive
        });
        Context.SaveChanges();
    }

    [Fact]
    public async Task Should_Create_And_Retrieve_WorkflowGroupDetail()
    {
        var workflowGroupId = CreateWorkflowGroup();
        var requestMasterId = CreateRequestMaster();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditWorkflowGroupDetailDto
        {
            WorkflowGroupId = workflowGroupId,
            RequestMasterId = requestMasterId,
            RequestTypeName = "LeaveRequest"
        });

        var result = await service.GetAll(new GetAllWorkflowGroupDetailsInput { WorkflowGroupId = workflowGroupId });
        result.TotalCount.ShouldBe(1);
        result.Items[0].RequestTypeName.ShouldBe("LeaveRequest");
    }

    [Fact]
    public async Task Should_Throw_When_RequestType_Already_Assigned()
    {
        var workflowGroupId = CreateWorkflowGroup();
        var requestMasterId = CreateRequestMaster();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditWorkflowGroupDetailDto
        {
            WorkflowGroupId = workflowGroupId,
            RequestMasterId = requestMasterId,
            RequestTypeName = "LeaveRequest"
        });

        await Should.ThrowAsync<UserFriendlyException>(() =>
            service.CreateOrEdit(new CreateOrEditWorkflowGroupDetailDto
            {
                WorkflowGroupId = workflowGroupId,
                RequestMasterId = requestMasterId,
                RequestTypeName = "LeaveRequest"
            }));
    }

    [Fact]
    public async Task Should_Allow_Same_RequestType_For_A_Different_SubType()
    {
        var workflowGroupId = CreateWorkflowGroup();
        var requestMasterId = CreateRequestMaster();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditWorkflowGroupDetailDto
        {
            WorkflowGroupId = workflowGroupId,
            RequestMasterId = requestMasterId,
            RequestTypeName = "EmployeeAbsence",
            RequestSubTypeId = 1
        });
        await service.CreateOrEdit(new CreateOrEditWorkflowGroupDetailDto
        {
            WorkflowGroupId = workflowGroupId,
            RequestMasterId = requestMasterId,
            RequestTypeName = "EmployeeAbsence",
            RequestSubTypeId = 2
        });

        Context.WorkflowGroupDetails.Count().ShouldBe(2);
    }

    [Fact]
    public async Task Should_Clear_CustomSubType_When_RequestType_Has_None()
    {
        var workflowGroupId = CreateWorkflowGroup();
        var requestMasterId = CreateRequestMaster();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditWorkflowGroupDetailDto
        {
            WorkflowGroupId = workflowGroupId,
            RequestMasterId = requestMasterId,
            RequestTypeName = "EmployeeLoan",
            CustomSubTypeId = 9
        });

        Context.WorkflowGroupDetails.Single().CustomSubTypeId.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Keep_CustomSubType_On_An_Absence_Request_Type()
    {
        var workflowGroupId = CreateWorkflowGroup();
        var requestMasterId = CreateRequestMaster();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditWorkflowGroupDetailDto
        {
            WorkflowGroupId = workflowGroupId,
            RequestMasterId = requestMasterId,
            RequestTypeName = "AbsenceRequest",
            CustomSubTypeId = 9
        });

        Context.WorkflowGroupDetails.Single().CustomSubTypeId.ShouldBe(9);
    }

    [Fact]
    public async Task Should_Update_And_Delete_WorkflowGroupDetail()
    {
        var workflowGroupId = CreateWorkflowGroup();
        var requestMasterId = CreateRequestMaster();
        var otherMasterId = CreateRequestMaster("2", "Loan Workflow");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditWorkflowGroupDetailDto
        {
            WorkflowGroupId = workflowGroupId,
            RequestMasterId = requestMasterId,
            RequestTypeName = "EmployeeLoan"
        });
        var id = Context.WorkflowGroupDetails.Single().Id;

        var forEdit = await service.GetWorkflowGroupDetailForEdit(new EntityDto(id));
        forEdit.WorkflowGroupDetail.RequestMasterId = otherMasterId;
        await service.CreateOrEdit(forEdit.WorkflowGroupDetail);

        Context.WorkflowGroupDetails.Single().RequestMasterId.ShouldBe(otherMasterId);

        await service.Delete(new EntityDto(id));

        (await service.GetAll(new GetAllWorkflowGroupDetailsInput { WorkflowGroupId = workflowGroupId })).TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Should_List_Active_Request_Types_With_Their_SubType_Caption()
    {
        CreateTransactionType("EmployeeAbsence", "Leave Request", WorkflowSubTypeSources.AbsenceType);
        CreateTransactionType("EmployeeAsset", "Asset Request");
        CreateTransactionType("Retired", "Retired Request", isActive: false);
        var service = CreateAppService();

        var types = await service.GetRequestTypes();

        types.Select(t => t.Code).ShouldBe(new[] { "EmployeeAsset", "EmployeeAbsence" });

        var leave = types.Single(t => t.Code == "EmployeeAbsence");
        leave.NameEn.ShouldBe("Leave Request");
        leave.SubTypeSource.ShouldBe(WorkflowSubTypeSources.AbsenceType);
        leave.SubTypeCaptionKey.ShouldBe("LeaveType");
        leave.CustomSubTypeSource.ShouldBeNull();

        types.Single(t => t.Code == "EmployeeAsset").SubTypeCaptionKey.ShouldBe("RequestSubType");
    }

    [Fact]
    public async Task Should_Show_Request_Type_Name_In_The_List()
    {
        CreateTransactionType("EmployeeAsset", "Asset Request");
        var workflowGroupId = CreateWorkflowGroup();
        var requestMasterId = CreateRequestMaster();
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditWorkflowGroupDetailDto
        {
            WorkflowGroupId = workflowGroupId,
            RequestMasterId = requestMasterId,
            RequestTypeName = "EmployeeAsset"
        });
        await service.CreateOrEdit(new CreateOrEditWorkflowGroupDetailDto
        {
            WorkflowGroupId = workflowGroupId,
            RequestMasterId = requestMasterId,
            RequestTypeName = "NotInCatalog"
        });

        var items = (await service.GetAll(new GetAllWorkflowGroupDetailsInput { WorkflowGroupId = workflowGroupId })).Items;

        items.Single(i => i.RequestTypeName == "EmployeeAsset").RequestTypeNameEn.ShouldBe("Asset Request");
        items.Single(i => i.RequestTypeName == "NotInCatalog").RequestTypeNameEn.ShouldBe("NotInCatalog");
        items[0].RequestMasterNameEn.ShouldBe("Leave Request Workflow");
    }

    [Fact]
    public async Task Should_Return_No_SubTypes_For_A_Type_Without_A_Source()
    {
        CreateTransactionType("EmployeeAsset", "Asset Request");
        var service = CreateAppService();

        (await service.GetRequestSubTypeOptions("EmployeeAsset")).ShouldBeEmpty();
        (await service.GetRequestSubTypeOptions(null)).ShouldBeEmpty();
        (await service.GetCustomSubTypeOptions("EmployeeAsset")).ShouldBeEmpty();
    }
}
