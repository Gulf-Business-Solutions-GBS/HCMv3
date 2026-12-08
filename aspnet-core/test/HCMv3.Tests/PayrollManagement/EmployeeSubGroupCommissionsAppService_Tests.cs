using System.Linq;
using System.Threading.Tasks;
using Abp.UI;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Dto;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

// ReSharper disable once InconsistentNaming
public class EmployeeSubGroupCommissionsAppService_Tests : PayrollManagementAppServiceTestBase
{
    private EmployeeSubGroupCommissionsAppService CreateAppService()
    {
        return CreateService(() => new EmployeeSubGroupCommissionsAppService(FakeRepository.For<EmployeeSubGroupCommission>(Context), FakeRepository.For<WageType>(Context)));
    }

    private int CreateEmployeeSubGroup(string code)
    {
        var group = new EmployeeGroup { TenantId = AbpSession.TenantId ?? 1, Code = code, NameEn = code, NameAr = code };
        Context.EmployeeGroups.Add(group);
        Context.SaveChanges();

        var subGroup = new EmployeeSubGroup
        {
            TenantId = AbpSession.TenantId ?? 1,
            EmployeeGroupId = group.Id,
            Code = code,
            NameEn = code,
            NameAr = code
        };
        Context.EmployeeSubGroups.Add(subGroup);
        Context.SaveChanges();
        return subGroup.Id;
    }

    [Fact]
    public async Task Should_Create_EmployeeSubGroupCommission()
    {
        var subGroupId = CreateEmployeeSubGroup("ESG1");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeSubGroupCommissionDto
        {
            EmployeeSubGroupId = subGroupId,
            WageTypeId = 100
        });

        var result = await service.GetAll(new GetAllEmployeeSubGroupCommissionsInput());
        result.TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Throw_On_Duplicate_WageType()
    {
        var subGroupId = CreateEmployeeSubGroup("ESG2");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeSubGroupCommissionDto
        {
            EmployeeSubGroupId = subGroupId,
            WageTypeId = 200
        });

        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await service.CreateOrEdit(new CreateOrEditEmployeeSubGroupCommissionDto
            {
                EmployeeSubGroupId = subGroupId,
                WageTypeId = 200
            }));
    }

    [Fact]
    public async Task Should_Throw_When_WageType_Missing()
    {
        var grade = AddGrade("REQCommission");

        await Should.ThrowAsync<UserFriendlyException>(() => CreateAppService().CreateOrEdit(new CreateOrEditEmployeeSubGroupCommissionDto
        {
            EmployeeSubGroupId = grade.Id
        }));
    }

    [Fact]
    public async Task Should_Return_WageType_Name_In_List()
    {
        var grade = AddGrade("NAMCommission");
        var wageType = AddWageType("N10");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeSubGroupCommissionDto
        {
            EmployeeSubGroupId = grade.Id,
            WageTypeId = wageType.Id
        });

        var result = await service.GetAll(new GetAllEmployeeSubGroupCommissionsInput { EmployeeSubGroupId = grade.Id });
        result.Items.Single().WageTypeName.ShouldBe(wageType.NameEn);
    }
}
