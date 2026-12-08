using System.Linq;
using System.Threading.Tasks;
using Abp.Application.Services.Dto;
using Abp.UI;
using HCMv3.PayrollManagement;
using HCMv3.PayrollManagement.Dto;
using HCMv3.TravelManagement;
using Shouldly;
using Xunit;

namespace HCMv3.Tests.PayrollManagement;

/// <summary>
/// <see cref="EmployeeGroupsAppService.Delete"/> (grades go with the profile; refused while in use), plus the
/// NameAr mirror on save.
/// </summary>
// ReSharper disable once InconsistentNaming
public class EmployeeGroupsAppService_Delete_Tests : PayrollManagementAppServiceTestBase
{
    private EmployeeGroupsAppService CreateAppService()
    {
        return CreateService(() => new EmployeeGroupsAppService(
            FakeRepository.For<EmployeeGroup>(Context),
            FakeRepository.For<EmployeeSubGroup>(Context),
            CreateEmployeeSubGroupManager()));
    }

    [Fact]
    public async Task Should_Delete_Profile_With_Its_Grades_And_Their_Tabs()
    {
        var grade = AddGrade("PD1");
        Context.EmployeeSubGroupBonuses.Add(new EmployeeSubGroupBonus { TenantId = grade.TenantId, EmployeeSubGroupId = grade.Id, Percentage = 5 });
        Context.SaveChanges();

        await CreateAppService().Delete(new EntityDto(grade.EmployeeGroupId));

        Context.EmployeeGroups.Any(g => g.Id == grade.EmployeeGroupId).ShouldBeFalse();
        Context.EmployeeSubGroups.Any(g => g.Id == grade.Id).ShouldBeFalse();
        Context.EmployeeSubGroupBonuses.Any(b => b.EmployeeSubGroupId == grade.Id).ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Refuse_Delete_When_A_Grade_Is_In_Use()
    {
        var grade = AddGrade("PD2");
        var from = new TravelDestination { TenantId = grade.TenantId, Code = "F", NameEn = "From", NameAr = "From" };
        var to = new TravelDestination { TenantId = grade.TenantId, Code = "T", NameEn = "To", NameAr = "To" };
        Context.Set<TravelDestination>().AddRange(from, to);
        Context.SaveChanges();
        Context.TravelPerDiems.Add(new TravelPerDiem
        {
            TenantId = grade.TenantId,
            FromDestinationId = from.Id,
            ToDestinationId = to.Id,
            EmployeeGroupId = grade.EmployeeGroupId,
            EmployeeSubGroupId = grade.Id,
            Amount = 10
        });
        Context.SaveChanges();

        await Should.ThrowAsync<UserFriendlyException>(() => CreateAppService().Delete(new EntityDto(grade.EmployeeGroupId)));

        Context.EmployeeGroups.Any(g => g.Id == grade.EmployeeGroupId).ShouldBeTrue();
        Context.EmployeeSubGroups.Any(g => g.Id == grade.Id).ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Use_English_Name_When_Arabic_Name_Blank()
    {
        await CreateAppService().CreateOrEdit(new CreateOrEditEmployeeGroupDto { NameEn = "Staff Profile" });

        Context.EmployeeGroups.Single(g => g.NameEn == "Staff Profile").NameAr.ShouldBe("Staff Profile");
    }
}
