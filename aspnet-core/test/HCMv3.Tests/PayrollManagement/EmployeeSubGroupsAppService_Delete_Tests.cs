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
/// <see cref="EmployeeSubGroupsAppService.Delete"/> (setting tabs go with the grade; refused while in use),
/// plus the NameAr mirror and TicketClassName on the grade list.
/// </summary>
// ReSharper disable once InconsistentNaming
public class EmployeeSubGroupsAppService_Delete_Tests : PayrollManagementAppServiceTestBase
{
    private EmployeeSubGroupsAppService CreateAppService()
    {
        return CreateService(() => new EmployeeSubGroupsAppService(
            FakeRepository.For<EmployeeSubGroup>(Context),
            FakeRepository.For<TicketClass>(Context),
            CreateEmployeeSubGroupManager()));
    }

    [Fact]
    public async Task Should_Delete_Grade_With_Its_Setting_Tabs()
    {
        var grade = AddGrade("DEL1");
        Context.EmployeeSubGroupFunds.Add(new EmployeeSubGroupFund { TenantId = grade.TenantId, EmployeeSubGroupId = grade.Id, ToPay = 100 });
        Context.EmployeeSubGroupCommissions.Add(new EmployeeSubGroupCommission { TenantId = grade.TenantId, EmployeeSubGroupId = grade.Id, WageTypeId = 1 });
        Context.SaveChanges();

        await CreateAppService().Delete(new EntityDto(grade.Id));

        Context.EmployeeSubGroups.Any(g => g.Id == grade.Id).ShouldBeFalse();
        Context.EmployeeSubGroupFunds.Any(f => f.EmployeeSubGroupId == grade.Id).ShouldBeFalse();
        Context.EmployeeSubGroupCommissions.Any(c => c.EmployeeSubGroupId == grade.Id).ShouldBeFalse();
    }

    [Fact]
    public async Task Should_Refuse_Delete_When_Grade_Is_Used_By_Travel_Per_Diem()
    {
        var grade = AddGrade("DEL2");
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

        await Should.ThrowAsync<UserFriendlyException>(() => CreateAppService().Delete(new EntityDto(grade.Id)));

        Context.EmployeeSubGroups.Any(g => g.Id == grade.Id).ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Use_English_Name_When_Arabic_Name_Blank()
    {
        var grade = AddGrade("NM1");
        var service = CreateAppService();

        await service.CreateOrEdit(new CreateOrEditEmployeeSubGroupDto
        {
            EmployeeGroupId = grade.EmployeeGroupId,
            NameEn = "Supervisors"
        });

        Context.EmployeeSubGroups.Single(g => g.NameEn == "Supervisors").NameAr.ShouldBe("Supervisors");
    }

    [Fact]
    public async Task Should_Return_TicketClass_Name_In_List()
    {
        var grade = AddGrade("TC1");
        var ticketClass = new TicketClass { TenantId = grade.TenantId, Code = "BUS", NameEn = "Business", NameAr = "Business" };
        Context.TicketClasses.Add(ticketClass);
        Context.SaveChanges();
        grade.TicketClassId = ticketClass.Id;
        Context.SaveChanges();

        var result = await CreateAppService().GetAll(new GetAllEmployeeSubGroupsInput());

        result.Items.Single(g => g.Id == grade.Id).TicketClassName.ShouldBe("Business");
    }
}
