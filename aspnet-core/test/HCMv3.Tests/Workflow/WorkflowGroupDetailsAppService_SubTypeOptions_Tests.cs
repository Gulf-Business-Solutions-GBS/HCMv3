using System.Linq;
using System.Threading.Tasks;
using HCMv3.GeneralMasterInfo;
using HCMv3.PayrollManagement;
using HCMv3.Workflow;
using HCMv3.Workflow.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.Workflow;

/// <summary>
/// The Request SubType dropdown and the names in the detail grid, against the real sub type tables and the
/// seeded transaction type catalog.
/// </summary>
// ReSharper disable once InconsistentNaming
public class WorkflowGroupDetailsAppService_SubTypeOptions_Tests : AppTestBase
{
    private readonly IWorkflowGroupDetailsAppService _service;

    public WorkflowGroupDetailsAppService_SubTypeOptions_Tests()
    {
        _service = Resolve<IWorkflowGroupDetailsAppService>();
    }

    [Fact]
    public async Task Should_Offer_Only_Active_Leave_Types_For_A_Leave_Request()
    {
        UsingDbContext(context =>
        {
            var tenantId = AbpSession.TenantId!.Value;
            context.Set<AbsenceType>().Add(new AbsenceType { TenantId = tenantId, Code = "WGD-ON", NameEn = "WGD Active Leave", NameAr = "A", IsActive = true });
            context.Set<AbsenceType>().Add(new AbsenceType { TenantId = tenantId, Code = "WGD-OFF", NameEn = "WGD Retired Leave", NameAr = "B", IsActive = false });
        });

        var options = await _service.GetRequestSubTypeOptions("EmployeeAbsence");

        options.ShouldContain(o => o.Code == "WGD-ON" && o.NameEn == "WGD Active Leave");
        options.ShouldNotContain(o => o.Code == "WGD-OFF");
    }

    [Fact]
    public async Task Should_Split_Document_Types_Between_Document_And_Letter_Requests()
    {
        UsingDbContext(context =>
        {
            var tenantId = AbpSession.TenantId!.Value;
            context.Set<DocumentType>().Add(new DocumentType { TenantId = tenantId, Code = "WGD-DOC", NameEn = "WGD Passport", NameAr = "A", IsLetterType = false });
            context.Set<DocumentType>().Add(new DocumentType { TenantId = tenantId, Code = "WGD-LET", NameEn = "WGD Salary Letter", NameAr = "B", IsLetterType = true });
        });

        var documents = await _service.GetRequestSubTypeOptions("EmployeeDocument");
        var letters = await _service.GetRequestSubTypeOptions("EmployeeLetterRequest");

        documents.ShouldContain(o => o.Code == "WGD-DOC");
        documents.ShouldNotContain(o => o.Code == "WGD-LET");
        letters.ShouldContain(o => o.Code == "WGD-LET");
        letters.ShouldNotContain(o => o.Code == "WGD-DOC");
    }

    [Fact]
    public async Task Should_Return_No_SubTypes_For_An_Unknown_Request_Type()
    {
        (await _service.GetRequestSubTypeOptions("NotARequestType")).ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Offer_Leave_Request_In_The_Request_Types()
    {
        var types = await _service.GetRequestTypes();

        var leave = types.Single(t => t.Code == "EmployeeAbsence");
        leave.SubTypeCaptionKey.ShouldBe("LeaveType");
        leave.CustomSubTypeSource.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Show_SubType_Name_In_The_List_Even_When_The_Leave_Type_Is_Inactive()
    {
        var tenantId = AbpSession.TenantId!.Value;
        var absenceTypeId = 0;
        var groupId = 0;

        UsingDbContext(context =>
        {
            var absenceType = new AbsenceType { TenantId = tenantId, Code = "WGD-OLD", NameEn = "WGD Old Leave", NameAr = "A", IsActive = false };
            var requestMaster = new RequestMaster { TenantId = tenantId, Code = "WGD-RM", NameEn = "WGD Chain", NameAr = "WGD Chain Ar" };
            var group = new WorkflowGroup { TenantId = tenantId, Code = "WGD-G", NameEn = "WGD Group", NameAr = "WGD Group Ar" };
            context.Set<AbsenceType>().Add(absenceType);
            context.Set<RequestMaster>().Add(requestMaster);
            context.Set<WorkflowGroup>().Add(group);
            context.SaveChanges();

            context.Set<WorkflowGroupDetail>().Add(new WorkflowGroupDetail
            {
                TenantId = tenantId,
                WorkflowGroupId = group.Id,
                RequestMasterId = requestMaster.Id,
                RequestTypeName = "EmployeeAbsence",
                RequestSubTypeId = absenceType.Id
            });

            absenceTypeId = absenceType.Id;
            groupId = group.Id;
        });

        var result = await _service.GetAll(new GetAllWorkflowGroupDetailsInput { WorkflowGroupId = groupId, MaxResultCount = 10 });

        var line = result.Items.Single();
        line.RequestSubTypeId.ShouldBe(absenceTypeId);
        line.RequestSubTypeName.ShouldBe("WGD Old Leave");
        line.RequestTypeNameEn.ShouldBe("Leave Request");
        line.RequestMasterNameEn.ShouldBe("WGD Chain");
    }
}
